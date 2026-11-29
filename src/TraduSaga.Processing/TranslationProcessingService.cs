using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OpenCvSharp;
using TraduSaga.Infrastructure;
using TraduSaga.OCR;
using TraduSaga.OCR.Configuration;
using TraduSaga.Processing.Configuration;
using TraduSaga.Processing.Exceptions;
using TraduSaga.Processing.Interfaces;
using TraduSaga.Processing.TextProcessing;
using TraduSaga.Translation;
using TraduSaga.Translation.Configuration;
using TraduSaga.Translation.Exceptions;
using TraduSaga.TTS;
using TraduSaga.TTS.Engines;

namespace TraduSaga.Processing
{

    public class TranslationProcessingService : IProcessingService, IDisposable
    {
        public bool IsStarted => !_ctSource?.IsCancellationRequested ?? false;

        private readonly ICapturerFactory _capturerFactory;
        private readonly ISpeakerAreaConfiguration _captureConfiguration;
        private readonly IChatTextMediator _chatTextMediator;
        private readonly OcrEnginesFactory _enginesFactory;
        private readonly TranslatorFactory _translatorFactory;
        private readonly TtsFactory _ttsFactory;
        private readonly TtsConfiguration _ttsConfiguration;
        private readonly TextDetectionProvider _textProvider;
        private readonly TextResultCacheService _textResultCacheService;
        private readonly IProviderConsentService _providerConsentService;
        private readonly ILogger _logger;
        private readonly object _obj = new object();
        private readonly object _ttsLock = new object();

        private ITTSEngine _ttsEngine;
        private volatile IOCREngine[] _engines;
        private volatile TranslatorContext _translatorContext;
        private TranslationConfiguration _translationConfiguration;
        private OcrGeneralConfiguration _ocrGeneralConfiguration;
        private TextProcessingConfiguration _textProcessingConfiguration;

        private CancellationTokenSource _ctSource;
        private IScreenCapturer _capturer;
        private IScreenCapturer _onceTimeCapturer;

        private long _lastTranslatedTextTicks;
        private readonly RecentTranslationCache _recentTranslations = new RecentTranslationCache();

        private const float MIN_SCORE_THRESHOLD = 2.1f;
        
        public TranslationProcessingService(ICapturerFactory capturerFactory, ISpeakerAreaConfiguration captureConfiguration, IChatTextMediator chatTextMediator, OcrEnginesFactory ocrEnginesFactory,
            TranslatorFactory translationFactory, TtsFactory ttsFactory, TtsConfiguration ttsConfiguration,
            TextDetectionProvider textProvider, TranslationConfiguration translationConfiguration, OcrGeneralConfiguration ocrConfiguration, 
            TextResultCacheService textResultCacheService, TextProcessingConfiguration textConfiguration,
            IProviderConsentService providerConsentService, ILogger<TranslationProcessingService> logger)
        {
            _logger = logger;
            _captureConfiguration = captureConfiguration;
            _chatTextMediator = chatTextMediator;
            _capturerFactory = capturerFactory;
            _translationConfiguration = translationConfiguration;
            _ocrGeneralConfiguration = ocrConfiguration;
            _enginesFactory = ocrEnginesFactory;
            _textProvider = textProvider;
            _textResultCacheService = textResultCacheService;
            _providerConsentService = providerConsentService;
            _translatorFactory = translationFactory;
            _ttsFactory = ttsFactory;
            _ttsConfiguration = ttsConfiguration;
            _ttsEngine = ttsFactory.CreateTtsEngine(ttsConfiguration);
            _textProcessingConfiguration = textConfiguration;
            _engines = InitializeEngines();
            _translatorContext = CreateTranslatorContext();
            _textProvider.Language = translationConfiguration.TranslateFromLang;

            _translationConfiguration.PropertyChanged += TranslationConfigurationOnPropertyChanged;
            _ocrGeneralConfiguration.PropertyChanged += OcrGeneralConfigurationOnPropertyChanged;
            _ttsConfiguration.PropertyChanged += TtsConfigurationOnPropertyChanged;
        }

        public void StartProcessing()
        {
            if (IsStarted)
            {
                return;
            }

            if (!_engines.Any())
            {
                _chatTextMediator.SendText("No OCR engine is selected!", false);
                return;
            }

            _lastTranslatedTextTicks = DateTime.UtcNow.Ticks;
            _ctSource = new CancellationTokenSource();
            Task.Factory.StartNew(() => TranslateInternal(_ctSource.Token));

            _chatTextMediator.SendText("Translation started", TextTypes.Info);
        }

        public void ProcessOnce(RectangleF captureArea)
        {
            if (!_engines.Any())
            {
                _chatTextMediator.SendText("No OCR engine is selected!", false);
                return;
            }

            Task.Factory.StartNew(() => TranslateOnceInternal(captureArea));
        }

        public void StopProcessing()
        {
            _ctSource.Cancel();

            _chatTextMediator.SendText("Translation finished", TextTypes.Info);
        }

        private void TranslateInternal(CancellationToken cancellationToken)
        {
            const int MAX_TRANSLATE_TASK_POOL = 4;
            const int SEQUENTIAL_DIFF_LETTERS = 3;

            IOCREngine[] appliedEngines = null;
            IOCREngine primaryOcr = null;
            IOCREngine[] otherOcr = null;
            Task<TextDetectionResult>[] detectedResults = null;
            var activeTranslationTasks = new List<Task>();
            Mat cachedImg = null;
            Guid iterationId;
            IterationType lastIterationType = IterationType.None;
            bool sequentialText = false;
            var progressiveCandidate = new ProgressiveTextCandidate<TextDetectionResult>();
            var processingStopwatch = Stopwatch.StartNew();
            TextDetectionResult readyCandidate = null;
            Guid readyCandidateIterationId = Guid.Empty;
            Guid pendingIterationId = Guid.Empty;
            string confirmedSpeakerText = null;
            int clearTextDelayMs = _textProcessingConfiguration.AutoClearTexts
                ? (int)_textProcessingConfiguration.AutoClearTextsDelayMs * -1
                : int.MaxValue * -1;

            TextDetectionResult GetSecondaryCheckText(byte[] screen)
            {
                Mat grayScaleScreen = ImageHelper.ToGrayScale(screen);
                if (cachedImg != null)
                {
                    var unitedScreen = ImageHelper.UnionImages(cachedImg, grayScaleScreen);

                    cachedImg?.Dispose();
                    cachedImg = grayScaleScreen;

                    return _textProvider.GetText(primaryOcr, unitedScreen, _captureConfiguration.CaptureArea, _captureConfiguration.SpeakerArea);
                }

                cachedImg = grayScaleScreen;

                return null;
            }

            bool EnginesEnsureActual()
            {
                var actualEngines = _engines;
                if (!ReferenceEquals(actualEngines, appliedEngines))
                {
                    appliedEngines = actualEngines;
                    primaryOcr = actualEngines.OrderByDescending(e => e.PrimaryPriority).FirstOrDefault();
                    otherOcr = primaryOcr == null
                        ? Array.Empty<IOCREngine>()
                        : actualEngines.Except(new[] { primaryOcr }).ToArray();
                    detectedResults = new Task<TextDetectionResult>[otherOcr.Length + 1];
                    cachedImg?.Dispose();
                    cachedImg = null;
                }

                return primaryOcr != null;
            }

            void CapturerEnsureInitialized()
            {
                lock (_obj)
                {
                    if (_capturer == null)
                    {
                        _capturer = _capturerFactory.CreateCapturer(false);
                        if (_capturer == null)
                        {
                            _chatTextMediator.SendText("Failed to initialize capturer. Please check logs for details", false);
                            _ctSource.Cancel();
                        }
                    }
                }
            }

            CapturerEnsureInitialized();
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var iterationDelayMs = GetIterationDelayMs(lastIterationType, sequentialText);
                    var remainingWait = progressiveCandidate.RemainingWait(processingStopwatch.Elapsed);
                    if (remainingWait.HasValue)
                    {
                        iterationDelayMs = Math.Min(iterationDelayMs, Math.Max(0, (int)Math.Ceiling(remainingWait.Value.TotalMilliseconds)));
                    }

                    Thread.Sleep(iterationDelayMs);
                    var timedOutCandidate = progressiveCandidate.Observe(string.Empty, null, processingStopwatch.Elapsed);
                    if (timedOutCandidate.Status == ProgressiveTextCandidateStatus.Confirmed
                        && timedOutCandidate.Result != null)
                    {
                        readyCandidate = timedOutCandidate.Result;
                        readyCandidateIterationId = pendingIterationId;
                        pendingIterationId = Guid.Empty;
                    }

                    lock (_obj)
                    {
                        if (!EnginesEnsureActual())
                        {
                            continue;
                        }

                        if (Interlocked.Read(ref _lastTranslatedTextTicks) < DateTime.UtcNow.AddMilliseconds(clearTextDelayMs).Ticks
                            && !cancellationToken.IsCancellationRequested)
                        {
                            _chatTextMediator.ClearTexts();
                        }

                        _textResultCacheService.EndIteration();

                        var faultedTask = activeTranslationTasks.FirstOrDefault(t => t.IsFaulted);
                        activeTranslationTasks.RemoveAll(task => task.IsCompleted);
                        if (faultedTask != null)
                        {
                            throw faultedTask.Exception.InnerException;
                        }

                        if (readyCandidate != null && activeTranslationTasks.Count < MAX_TRANSLATE_TASK_POOL)
                        {
                            activeTranslationTasks.Add(TranslateTextAsync(readyCandidate.Text, readyCandidateIterationId, readyCandidate.SpeakerText));
                            readyCandidate = null;
                            readyCandidateIterationId = Guid.Empty;
                        }

                        if (activeTranslationTasks.Count >= MAX_TRANSLATE_TASK_POOL)
                        {
                            continue;
                        }

                        byte[] screenshot = _capturer.CaptureScreen();
                        var primaryDetected = _textProvider.GetText(primaryOcr, screenshot, _captureConfiguration.CaptureArea, _captureConfiguration.SpeakerArea);
                        lastIterationType = IterationType.Short;
                        if (primaryDetected.ValidityScore == 0)
                        {
                            continue;
                        }

                        if (progressiveCandidate.IsSpeakerChangeForConfirmed(
                            primaryDetected.ValidatedText, confirmedSpeakerText, primaryDetected.SpeakerText))
                        {
                            if (!PublishSpeakerChange(primaryDetected.ValidatedText, primaryDetected.SpeakerText))
                            {
                                activeTranslationTasks.Add(TranslateTextAsync(primaryDetected.ValidatedText, Guid.NewGuid(), primaryDetected.SpeakerText));
                            }

                            confirmedSpeakerText = primaryDetected.SpeakerText;
                            continue;
                        }

                        if (progressiveCandidate.IsDuplicateOfConfirmed(primaryDetected.ValidatedText))
                        {
                            continue;
                        }

                        var hadPendingCandidate = progressiveCandidate.HasPending;
                        var primaryIsCached = _textResultCacheService.IsCached(primaryDetected.Text, sequentialText);
                        var candidateUpdate = progressiveCandidate.Observe(primaryDetected.ValidatedText, primaryDetected,
                            processingStopwatch.Elapsed);
                        var newCandidateStarted = !hadPendingCandidate
                            && candidateUpdate.Status == ProgressiveTextCandidateStatus.Pending;
                        if (candidateUpdate.Status == ProgressiveTextCandidateStatus.Ignored)
                        {
                            continue;
                        }

                        if (candidateUpdate.Status == ProgressiveTextCandidateStatus.Confirmed)
                        {
                            if (candidateUpdate.Result != null)
                            {
                                confirmedSpeakerText = candidateUpdate.Result.SpeakerText;
                                activeTranslationTasks.Add(TranslateTextAsync(candidateUpdate.Result.Text, pendingIterationId, candidateUpdate.Result.SpeakerText));
                            }

                            if (progressiveCandidate.HasPending)
                            {
                                pendingIterationId = Guid.NewGuid();
                                newCandidateStarted = true;
                            }
                            else
                            {
                                pendingIterationId = Guid.Empty;
                                continue;
                            }
                        }
                        else if (hadPendingCandidate)
                        {
                            continue;
                        }
                        else if (primaryIsCached
                            && !progressiveCandidate.PendingWasExtended)
                        {
                            if (newCandidateStarted)
                            {
                                progressiveCandidate.DiscardPending();
                            }

                            continue;
                        }

                        if (primaryOcr.SecondaryPrimaryCheck)
                        {
                            var res = GetSecondaryCheckText(screenshot);
                            if (res != null && _textResultCacheService.IsCached(res.Text, false))
                            {
                                if (newCandidateStarted)
                                {
                                    progressiveCandidate.DiscardPending();
                                    pendingIterationId = Guid.Empty;
                                }

                                if (primaryDetected.Text.Length - res.Text.Length > SEQUENTIAL_DIFF_LETTERS)
                                {
                                    sequentialText = true;
                                }

                                continue;
                            }
                        }

                        for (var i = 0; i < otherOcr.Length; i++)
                        {
                            detectedResults[i] = _textProvider.GetTextAsync(otherOcr[i], screenshot, _captureConfiguration.CaptureArea, _captureConfiguration.SpeakerArea);
                        }

                        detectedResults[^1] = Task.FromResult(primaryDetected);
                        lastIterationType = IterationType.Full;
                        Task.WaitAll(detectedResults);

                        TextDetectionResult bestDetected = GetBestDetectionResult(detectedResults, 3);
                        if (bestDetected.ValidityScore <= MIN_SCORE_THRESHOLD)
                        {
                            if (newCandidateStarted)
                            {
                                progressiveCandidate.DiscardPending();
                                pendingIterationId = Guid.Empty;
                            }

                            sequentialText = false;
                            continue;
                        }

                        var bestIsCached = _textResultCacheService.IsCached(bestDetected.Text, bestDetected.ValidityScore, sequentialText,
                            bestDetected.Language.Asian, out iterationId);
                        if (bestIsCached && !progressiveCandidate.PendingWasExtended)
                        {
                            if (newCandidateStarted)
                            {
                                progressiveCandidate.DiscardPending();
                                pendingIterationId = Guid.Empty;
                            }

                            sequentialText = false;
                            continue;
                        }

                        progressiveCandidate.UpdatePendingWithBestText(bestDetected.ValidatedText, bestDetected);

                        if (newCandidateStarted || pendingIterationId == Guid.Empty)
                        {
                            pendingIterationId = iterationId;
                        }
                        sequentialText = false;
                    }
                }
                catch (CaptureException ex)
                {
                    if (lastIterationType == IterationType.None)
                    {
                        _chatTextMediator.SendText($"Failed to capture screen ({ex.Message})", false);
                        lastIterationType = IterationType.Short;
                    }

                    _logger.LogError(ex, $"Screen capture failed (code: {ex.ErrorCode})");
                    
                    _capturer.Dispose();
                    _capturer = null;
                    CapturerEnsureInitialized();
                }
                catch (TranslationException ex)
                {
                    _chatTextMediator.SendText(ex.Message, false);
                }
                catch (AggregateException ex) when (ex.InnerException is TextDetectionException innerEx)
                {
                    _chatTextMediator.SendText($"Text detection is failed ({innerEx.SourceOCREngineType.Name})", false);
                    _logger.LogError(ex, $"Unexpected error during text detection ({innerEx.SourceOCREngineType})");
                }
                catch (Exception ex)
                {
                    _chatTextMediator.SendText($"{_translatorContext.Translator.GetType().Name} failed. Try to change translator, use a proxy or switch VPN location.", false);
                    _logger.LogError(ex, $"Processing iteration failed due to unknown error");
                }
            }
            _textResultCacheService.Reset();
            _logger.LogTrace("Translation finished");
        }

        private void TranslateOnceInternal(RectangleF captureArea)
        {
            const int TRANSLATION_TIMEOUT_MS = 10000;

            if (_onceTimeCapturer == null)
            {
                _onceTimeCapturer = _capturerFactory.CreateCapturer(true);
                if (_onceTimeCapturer == null)
                {
                    _chatTextMediator.SendText("Failed to initialize capturer. Please check logs for details", false);

                    return;
                }
            }

            try
            {
                Task translationTask;
                lock (_obj)
                {
                    byte[] screenshot = _onceTimeCapturer.CaptureScreen(captureArea);
                    var effectiveSpeakerArea = IsSpeakerAreaInside(_captureConfiguration.SpeakerArea, captureArea)
                        ? _captureConfiguration.SpeakerArea : RectangleF.Empty;
                    var taskResults = _engines.Select(engine => _textProvider.GetTextAsync(engine, screenshot, captureArea, effectiveSpeakerArea)).ToArray();
                    if (taskResults.Length == 0)
                    {
                        return;
                    }

                    // TODO: sometimes one of task (win tts) is not complete long time and translation is not working
                    Task.WaitAll(taskResults);
                    TextDetectionResult bestDetected = GetBestDetectionResult(taskResults, 3);
                    translationTask = TranslateTextAsync(bestDetected.Text, Guid.NewGuid(), bestDetected.SpeakerText);
                }

                translationTask.Wait(TRANSLATION_TIMEOUT_MS);
            }
            catch (CaptureException ex)
            {
                _chatTextMediator.SendText($"Failed to capture screen ({ex.Message})", false);
                _logger.LogError(ex, $"Screen capture failed (code: {ex.ErrorCode})");
            }
            catch (AggregateException ex) when (ex.InnerException is TextDetectionException innerEx)
            {
                _chatTextMediator.SendText($"Text detection is failed ({innerEx.SourceOCREngineType.Name})", false);
                _logger.LogError(ex, $"Unexpected error during text detection ({innerEx.SourceOCREngineType})");
            }
            catch (Exception ex)
            {
                _chatTextMediator.SendText($"{_translatorContext.Translator.GetType().Name} failed. Try to change translator, use a proxy or switch VPN location.", false);
                _logger.LogError(ex, $"Processing iteration failed due to unknown error");
            }
        }

        private async Task TranslateTextAsync(string text, Guid iterationId, string speakerText = null)
        {
            var translatorContext = _translatorContext;
            if (_translationConfiguration.TranslateFromLang != _translationConfiguration.TranslateToLang
                && !await _providerConsentService.EnsureGrantedAsync(translatorContext.Provider).ConfigureAwait(false))
            {
                return;
            }

            if (!ReferenceEquals(translatorContext, _translatorContext))
            {
                return;
            }

            if (_recentTranslations.TryGetDisplayText(text, speakerText, out var cachedDisplayText))
            {
                _chatTextMediator.SendText(cachedDisplayText, true);
                return;
            }

            var (translation, displayedTranslation) = await TranslationOutputPipeline.TranslateAsync(
                text, speakerText, dialogue => translatorContext.Translator.TranslateTextAsync(dialogue)).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(translation) && !_textResultCacheService.IsTranslatedCached(translation, iterationId))
            {
                _recentTranslations.Store(text, translation);
                Interlocked.Exchange(ref _lastTranslatedTextTicks, DateTime.UtcNow.Ticks);
                TranslationOutputPipeline.Publish(translation, displayedTranslation,
                    displayed => _chatTextMediator.SendText(displayed, true),
                    speech =>
                    {
                        lock (_ttsLock)
                        {
                            _ttsEngine.SpeechText(speech);
                        }
                    });

                try
                {
                    _chatTextMediator.SendText(text, translation);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to raise translated-with-original event");
                }
            }
        }

        private bool PublishSpeakerChange(string text, string speakerText)
        {
            if (!_recentTranslations.TryGetDisplayText(text, speakerText, out var displayText))
            {
                return false;
            }

            _chatTextMediator.SendText(displayText, true);
            return true;
        }

        private int GetIterationDelayMs(IterationType lastIterationType, bool withSequentialText)
        {
            if (withSequentialText)
            {
                return 620;
            }

            switch (lastIterationType)
            {
                case IterationType.Full:
                    return 320;
                case IterationType.Short:
                    return 115;
                default:
                    return 0;
            }
        }

        private static bool IsSpeakerAreaInside(RectangleF speakerArea, RectangleF captureArea)
        {
            return !speakerArea.IsEmpty && !captureArea.IsEmpty && captureArea.Contains(speakerArea);
        }

        private TextDetectionResult GetBestDetectionResult(Task<TextDetectionResult>[] results, int minCountSameResults)
        {
            var maxScoreIndex = 0;
            for (var i = 0; i < results.Length; i++)
            {
                maxScoreIndex = results[maxScoreIndex].Result.CompareTo(results[i].Result) > 0 ? maxScoreIndex : i;
                if (i > results.Length - minCountSameResults || results[i].Result.ValidityScore == 0)
                {
                    continue;
                }

                var intRowCount = 1;
                var inRowIndex = i;
                for (var j = i + 1; j < results.Length; j++)
                {
                    if (results[i].Result.ValidatedText == results[j].Result.ValidatedText)
                    {
                        intRowCount++;
                        inRowIndex = results[inRowIndex].Result.SourceEngine.Confidence > results[j].Result.SourceEngine.Confidence
                            ? inRowIndex
                            : j;
                    }
                }
                //If array contains multiple (=minCountSameResults) same results, consider it as the best
                if (intRowCount >= minCountSameResults)
                {
                    results[inRowIndex].Result.ValidityScore = float.MaxValue;
                    return results[inRowIndex].Result;
                }
            }

            return results[maxScoreIndex].Result;
        }

        private void TranslationConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            _recentTranslations.Clear();

            if (e.PropertyName == nameof(_translationConfiguration.TranslateFromLang))
            {
                _engines = InitializeEngines();
                _textProvider.Language = _translationConfiguration.TranslateFromLang;
            }

            _translatorContext = CreateTranslatorContext();
        }

        private TranslatorContext CreateTranslatorContext()
        {
            return new TranslatorContext(
                _translationConfiguration.Translator,
                _translatorFactory.CreateTranslator(_translationConfiguration));
        }

        private void TtsConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(_ttsConfiguration.TtsLanguage)
                || e.PropertyName == nameof(_ttsConfiguration.TtsSystem))
            {
                var newTtsEngine = _ttsFactory.CreateTtsEngine(_ttsConfiguration);
                lock (_ttsLock)
                {
                    _ttsEngine.Dispose();
                    _ttsEngine = newTtsEngine;
                }
            }
        }

        private void OcrGeneralConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            _engines = InitializeEngines();
        }

        private IOCREngine[] InitializeEngines()
        {
            return _enginesFactory
                .GetEngines(_ocrGeneralConfiguration.OcrConfigurations, _translationConfiguration.TranslateFromLang)
                .ToArray();
        }

        private sealed class TranslatorContext
        {
            public Translators Provider { get; }
            public ITranslator Translator { get; }

            public TranslatorContext(Translators provider, ITranslator translator)
            {
                Provider = provider;
                Translator = translator;
            }
        }

        public void Dispose()
        {
            lock (_ttsLock)
            {
                _ttsEngine.Dispose();
            }

            _textProvider.Dispose();
            _capturer?.Dispose();
            _onceTimeCapturer?.Dispose();
        }

        private enum IterationType : byte
        {
            None = 0,
            Full = 1,
            Short = 2
        }
    }
}
