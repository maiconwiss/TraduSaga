using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using TraduSaga.Infrastructure.Language;
using TraduSaga.Infrastructure.MachineLearning;
using TraduSaga.OCR;
using TraduSaga.OCR.Configuration;
using TraduSaga.Processing;
using TraduSaga.Processing.Configuration;
using TraduSaga.Processing.Interfaces;
using TraduSaga.Processing.TextProcessing;
using TraduSaga.Services;
using TraduSaga.Translation;
using TraduSaga.Translation.Configuration;
using TraduSaga.TTS;
using TraduSaga.TTS.Engines;

namespace TraduSaga.IntegrationTests;

public sealed partial class StableDialoguePipelineTests
{
    [Fact]
    public async Task ContinuousNoDialogue_ConfirmsAbsenceAfterTwoSecondsAndKeepsCaptureRunning()
    {
        var harness = CreatePipeline([Array.Empty<OcrTextLine>()]);

        try
        {
            harness.Service.StartProcessing();
            var latestTranslationOrder = await harness.Mediator.NoDialogueConfirmedTask.Task
                .WaitAsync(TimeSpan.FromSeconds(6));
            await Task.Delay(250);

            Assert.Equal(0, latestTranslationOrder);
            Assert.Single(harness.Mediator.NoDialogueConfirmedOrders);
            Assert.Empty(harness.Mediator.OriginalTranslations);
            Assert.True(harness.Service.IsStarted);
            Assert.True(harness.CapturerFactory.Created.SelectMany(capture => capture.Frames).Any());
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task PartialCandidateIsDiscardedAfterConfirmedAbsenceAndNextDialogueStillTranslates()
    {
        const string partialDialogue = "The guard welcomes every traveler to the old";
        const string nextDialogue = "The guard welcomes every traveler to the old city";
        var harness = CreatePipeline(
            [CreateDialogueLines(partialDialogue), Array.Empty<OcrTextLine>()],
            translationSelector: text => $"Translated: {text}");

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.NoDialogueConfirmedTask.Task.WaitAsync(TimeSpan.FromSeconds(6));

            // The candidate's 10-second stabilization deadline is measured from before absence confirmation.
            await Task.Delay(TimeSpan.FromSeconds(9));

            Assert.Empty(harness.Translator.Inputs);
            Assert.Empty(harness.Mediator.DialogueConfirmationOrders);
            Assert.Empty(harness.Mediator.OriginalTranslations);

            harness.OcrEngine.EnqueueFrame(CreateDialogueLines(nextDialogue));
            harness.OcrEngine.EnqueueFrame(CreateDialogueLines(nextDialogue));
            await harness.Mediator.WaitForOriginalTranslationCountAsync(1, TimeSpan.FromSeconds(8));

            Assert.Equal([nextDialogue], harness.Translator.Inputs.ToArray());
            Assert.Equal([(nextDialogue, $"Translated: {nextDialogue}")],
                harness.Mediator.OriginalTranslations.ToArray());
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task ConfirmedDialogueTranslationStillPublishesAfterAbsenceIsDetected()
    {
        const string dialogue = "A valid line was confirmed before the screen went quiet";
        var pendingTranslation = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var harness = CreatePipeline(
            [CreateDialogueLines(dialogue), CreateDialogueLines(dialogue)],
            translationHandler: _ => pendingTranslation.Task);

        try
        {
            harness.Service.StartProcessing();
            await harness.Translator.FirstInputReceived.Task.WaitAsync(TimeSpan.FromSeconds(6));
            harness.OcrEngine.EnqueueFrame(Array.Empty<OcrTextLine>());

            var orderAtAbsence = await harness.Mediator.NoDialogueConfirmedTask.Task
                .WaitAsync(TimeSpan.FromSeconds(6));
            Assert.Equal(1, orderAtAbsence);

            pendingTranslation.SetResult("A tradução válida");
            await harness.Mediator.OriginalTranslationPublished.Task.WaitAsync(TimeSpan.FromSeconds(6));

            Assert.Equal([dialogue], harness.Translator.Inputs.ToArray());
            Assert.Equal([(dialogue, "A tradução válida")], harness.Mediator.OriginalTranslations.ToArray());
        }
        finally
        {
            pendingTranslation.TrySetCanceled();
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task DialogueAfterConfirmedAbsence_ResumesTranslationWithoutRestartingCapture()
    {
        const string dialogue = "The next chapter begins beneath the silver moon";
        var harness = CreatePipeline(
            [Array.Empty<OcrTextLine>()],
            translationSelector: text => $"Translated: {text}");

        try
        {
            harness.Service.StartProcessing();
            var lastOrderAtAbsence = await harness.Mediator.NoDialogueConfirmedTask.Task
                .WaitAsync(TimeSpan.FromSeconds(6));

            harness.OcrEngine.EnqueueFrame(CreateDialogueLines(dialogue));
            await harness.Mediator.WaitForDisplayCountAsync(1, TimeSpan.FromSeconds(8));

            Assert.Equal(0, lastOrderAtAbsence);
            Assert.Equal([1L], harness.Mediator.DialogueConfirmationOrders.ToArray());
            Assert.Equal([1L], harness.Mediator.DisplayOrders.ToArray());
            Assert.Single(harness.Mediator.OriginalTranslations);
            Assert.True(harness.Service.IsStarted);
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task StableRecognizedDialogue_UsesProductionDetectionAndPublishesTranslationOnce()
    {
        var harness = CreatePipeline([CreateDialogueLines()]);

        try
        {
            harness.Service.StartProcessing();
            try
            {
                await harness.Mediator.OriginalTranslationPublished.Task.WaitAsync(TimeSpan.FromSeconds(8));
            }
            catch (TimeoutException)
            {
                throw new Xunit.Sdk.XunitException(
                    $"No publication. Capture read: {harness.CapturerFactory.Created.SelectMany(capture => capture.Frames).Any()}; predictor inputs: {string.Join(" | ", harness.Predictor.Inputs)}; consent prompts: {harness.Prompt.CallCount}; translator inputs: {string.Join(" | ", harness.Translator.Inputs)}; messages: {string.Join(" | ", harness.Mediator.Messages)}");
            }
            await Task.Delay(700);

            Assert.Equal("The ancient gate opens", Assert.Single(harness.Translator.Inputs));
            Assert.Equal($"Aria{Environment.NewLine}O antigo portão se abre.", Assert.Single(harness.Mediator.DisplayTexts));
            Assert.Equal(("The ancient gate opens", "O antigo portão se abre."),
                Assert.Single(harness.Mediator.OriginalTranslations));
            Assert.Equal("O antigo portão se abre.", Assert.Single(harness.Tts.SpokenTexts));
            Assert.Equal(1, harness.Prompt.CallCount);
            Assert.Equal(ProviderConsentState.Granted, harness.Consent.GetState(Translators.Google));
            Assert.True(harness.CapturerFactory.Created.SelectMany(capture => capture.Frames).Any());
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task ProgressiveReads_TranslateEachDistinctConfirmedDialogueOnce()
    {
        var firstDialogue = "The guard welcomes every traveler to the old city";
        var nextDialogue = "The guard welcomes every traveler to the old harbor";
        var harness = CreatePipeline(
            [
                CreateDialogueLines("The guard welcomes every traveler to the old"),
                CreateDialogueLines(firstDialogue),
                CreateDialogueLines(firstDialogue),
                CreateDialogueLines(nextDialogue),
                CreateDialogueLines(nextDialogue)
            ],
            text => text.Contains("old harbor", StringComparison.Ordinal) ? 4.6f : 4.5f,
            text => $"Translated: {text}");

        try
        {
            harness.Service.StartProcessing();
            try
            {
                await harness.Mediator.WaitForOriginalTranslationCountAsync(2, TimeSpan.FromSeconds(8));
            }
            catch (Xunit.Sdk.XunitException ex)
            {
                throw new Xunit.Sdk.XunitException(
                    $"{ex.Message} Translator inputs: {string.Join(" | ", harness.Translator.Inputs)}. Predictor inputs: {string.Join(" | ", harness.Predictor.Inputs)}.");
            }

            Assert.Equal([firstDialogue, nextDialogue], harness.Translator.Inputs.ToArray());
            Assert.Equal(2, harness.Mediator.OriginalTranslations.Count);
            Assert.Equal(2, harness.Tts.SpokenTexts.Count);
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task OcrLineBreakAndPunctuationVariations_StabilizeWithoutMixingNextDialogue()
    {
        var firstDialogue = "The lantern keeper waits beside the ancient gate.";
        var nextDialogue = "A silver moon rises above the northern sea.";
        var harness = CreatePipeline(
            [
                CreateDialogueRows("The lantern keeper waits", "beside the ancient gate."),
                CreateDialogueRows("The lantern keeper waits beside", "the ancient gate"),
                CreateDialogueLines(nextDialogue),
                CreateDialogueLines(nextDialogue)
            ],
            text => text.Contains("silver moon", StringComparison.Ordinal) ? 4.6f : 4.5f,
            text => $"Translated: {text}");

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.WaitForOriginalTranslationCountAsync(2, TimeSpan.FromSeconds(8));

            Assert.Equal([firstDialogue, nextDialogue], harness.Translator.Inputs.ToArray());
            Assert.Equal(
                [
                    (firstDialogue, $"Translated: {firstDialogue}"),
                    (nextDialogue, $"Translated: {nextDialogue}")
                ],
                harness.Mediator.OriginalTranslations.ToArray());
            Assert.Equal(2, harness.Tts.SpokenTexts.Count);
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task ValidShortDialogueAfterRecentTranslation_RemainsEligible()
    {
        const string currentDialogue = "Twelve have mercy and your people";
        const string shortDialogue = "Help!";
        const string speaker = "Iphinaud";
        var harness = CreatePipeline(
            [
                CreateDialogueLines(currentDialogue, speaker),
                CreateDialogueLines(currentDialogue, speaker),
                CreateDialogueLines(shortDialogue, speaker),
                CreateDialogueLines(shortDialogue, speaker),
                CreateDialogueLines(shortDialogue, speaker)
            ],
            _ => 4.5f,
            text => text.StartsWith("Twelve have mercy", StringComparison.Ordinal)
                ? "Doze tenham piedade... E o seu povo?"
                : "Socorro!");

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.WaitForOriginalTranslationCountAsync(2, TimeSpan.FromSeconds(8));

            Assert.Equal([currentDialogue, shortDialogue], harness.Translator.Inputs.ToArray());
            Assert.Equal(2, harness.Mediator.DisplayTexts.Count);
            Assert.Equal(2, harness.Mediator.OriginalTranslations.Count);
            Assert.Equal(2, harness.Tts.SpokenTexts.Count);
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task ResidualPrefixOnUnchangedDialogueImage_IsNotTranslatedAgain()
    {
        const string fullDialogue = "Twelve have mercy and your people";
        const string residual = "Doze";
        const string speaker = "Iphinaud";
        var harness = CreatePipeline(
            [
                CreateDialogueLines(fullDialogue, speaker),
                CreateDialogueLines(fullDialogue, speaker),
                CreateDialogueLines(residual, speaker),
                CreateDialogueLines(residual, speaker),
                CreateDialogueLines(residual, speaker),
                CreateDialogueLines(residual, speaker)
            ],
            _ => 4.5f,
            text => text == fullDialogue ? "Doze tenham piedade... E o seu povo?" : "Doze",
            captureFrame: CreateDialogueCaptureFrame(fullDialogue));

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.OriginalTranslationPublished.Task.WaitAsync(TimeSpan.FromSeconds(8));
            var deadline = DateTime.UtcNow.AddSeconds(8);
            while (harness.Predictor.Inputs.Count(text => text.StartsWith(residual, StringComparison.Ordinal)) < 3
                && DateTime.UtcNow < deadline)
            {
                await Task.Delay(25);
            }

            Assert.True(harness.Predictor.Inputs.Count(text => text.StartsWith(residual, StringComparison.Ordinal)) >= 3);
            Assert.Equal([fullDialogue], harness.Translator.Inputs.ToArray());
            Assert.Equal([$"{speaker}{Environment.NewLine}Doze tenham piedade... E o seu povo?"], harness.Mediator.DisplayTexts.ToArray());
            Assert.Equal(["Doze tenham piedade... E o seu povo?"], harness.Tts.SpokenTexts.ToArray());
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task SimilarPrefixOnChangedDialogueImage_RemainsEligibleForTranslation()
    {
        const string fullDialogue = "Twelve have mercy and your people";
        const string residual = "Doze";
        const string speaker = "Iphinaud";
        var harness = CreatePipeline(
            [
                CreateDialogueLines(fullDialogue, speaker),
                CreateDialogueLines(fullDialogue, speaker),
                CreateDialogueLines(residual, speaker),
                CreateDialogueLines(residual, speaker),
                CreateDialogueLines(residual, speaker),
                CreateDialogueLines(residual, speaker)
            ],
            _ => 4.5f,
            text => text == fullDialogue ? "Doze tenham piedade... E o seu povo?" : "Doze",
            captureFrames:
            [
                CreateDialogueCaptureFrame(fullDialogue),
                CreateDialogueCaptureFrame(fullDialogue),
                CreateDialogueCaptureFrame("A completely different line appears"),
                CreateDialogueCaptureFrame("A completely different line appears"),
                CreateDialogueCaptureFrame("A completely different line appears"),
                CreateDialogueCaptureFrame("A completely different line appears")
            ]);

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.WaitForOriginalTranslationCountAsync(2, TimeSpan.FromSeconds(8));

            Assert.Equal([fullDialogue, residual], harness.Translator.Inputs.ToArray());
            Assert.Equal(2, harness.Mediator.DisplayTexts.Count);
            Assert.Equal(2, harness.Tts.SpokenTexts.Count);
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    private static byte[] CreateDialogueCaptureFrame(string text)
    {
        using var bitmap = new Bitmap(800, 100, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var font = new Font(FontFamily.GenericSansSerif, 10))
        {
            graphics.Clear(Color.FromArgb(90, 90, 90));
            graphics.DrawString(text, font, Brushes.White, 5, 45);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static PipelineHarness CreatePipeline(
        OcrTextLine[][] frames,
        Func<string, float>? scoreSelector = null,
        Func<string, string>? translationSelector = null,
        ProviderConsentDecision consentDecision = ProviderConsentDecision.Allow,
        Func<string, Task<string>>? translationHandler = null,
        bool ttsThrows = false,
        byte[]? captureFrame = null,
        IReadOnlyList<byte[]>? captureFrames = null)
    {
        var translationConfiguration = TranslationConfiguration.Default;
        translationConfiguration.TranslateToLang = Languages.PortugueseBrazil;
        var translatorContexts = new ConcurrentQueue<(Translators Provider, Languages Source, Languages Target)>();
        var prompt = new AllowConsentPrompt(consentDecision);
        var consent = new ProviderConsentService(translationConfiguration, prompt);
        var capturerFactory = new ScriptedCapturerFactory(captureFrame, captureFrames);
        var mediator = new RecordingMediator();
        var translator = new RecordingTranslator(translationHandler ??
            (text => Task.FromResult((translationSelector ?? (_ => "O antigo portão se abre."))(text))));
        var tts = new RecordingTtsEngine(ttsThrows);
        var ocrEngine = new ScriptedOcrEngine(frames);
        var predictor = new DeterministicPredictor(scoreSelector);
        var languageService = new LanguageService(new LanguageDescriptorFactory());
        var validityPredictor = new TextValidityPredictor(
            predictor,
            languageService,
            NullLogger<TextValidityPredictor>.Instance);
        var textProvider = new TextDetectionProvider(
            validityPredictor,
            languageService,
            TextProcessingConfiguration.Default);
        var service = new TranslationProcessingService(
            capturerFactory,
            new CaptureConfiguration(),
            mediator,
            (_, _) => [ocrEngine],
            configuration =>
            {
                translatorContexts.Enqueue((configuration.Translator, configuration.TranslateFromLang,
                    configuration.TranslateToLang));
                return translator;
            },
            _ => tts,
            TtsConfiguration.Default,
            textProvider,
            translationConfiguration,
            OcrGeneralConfiguration.Default,
            new TextResultCacheService(),
            TextProcessingConfiguration.Default,
            consent,
            NullLogger<TranslationProcessingService>.Instance);

        return new PipelineHarness(service, capturerFactory, mediator, translator, tts, prompt, consent,
            predictor, translationConfiguration, translatorContexts, ocrEngine);
    }

    private static OcrTextLine[] CreateDialogueLines(string dialogue = "The ancient gate opens", string speaker = "Aria")
        => CreateDialogueRowsWithSpeaker(speaker, dialogue);

    private static OcrTextLine[] CreateDialogueRows(params string[] dialogueRows)
        => CreateDialogueRowsWithSpeaker("Aria", dialogueRows);

    private static OcrTextLine[] CreateDialogueRowsWithSpeaker(string speaker, params string[] dialogueRows)
    {
        var lines = new List<OcrTextLine>
        {
            new(speaker, [new OcrTextWord(speaker, new RectangleF(5, 4, 35, 10))])
        };
        for (var rowIndex = 0; rowIndex < dialogueRows.Length; rowIndex++)
        {
            var row = dialogueRows[rowIndex];
            var words = row.Split(' ');
            var bounds = new List<OcrTextWord>(words.Length);
            var x = 5f;
            var y = 45 + (rowIndex * 18);
            foreach (var word in words)
            {
                var width = Math.Max(12, word.Length * 7);
                bounds.Add(new OcrTextWord(word, new RectangleF(x, y, width, 10)));
                x += width + 3;
            }

            lines.Add(new OcrTextLine(row, bounds));
        }

        return lines.ToArray();
    }

    private sealed class PipelineHarness(
        TranslationProcessingService service,
        ScriptedCapturerFactory capturerFactory,
        RecordingMediator mediator,
        RecordingTranslator translator,
        RecordingTtsEngine tts,
        AllowConsentPrompt prompt,
        ProviderConsentService consent,
        DeterministicPredictor predictor,
        TranslationConfiguration translationConfiguration,
        ConcurrentQueue<(Translators Provider, Languages Source, Languages Target)> translatorContexts,
        ScriptedOcrEngine ocrEngine)
    {
        public TranslationProcessingService Service { get; } = service;
        public ScriptedCapturerFactory CapturerFactory { get; } = capturerFactory;
        public RecordingMediator Mediator { get; } = mediator;
        public RecordingTranslator Translator { get; } = translator;
        public RecordingTtsEngine Tts { get; } = tts;
        public AllowConsentPrompt Prompt { get; } = prompt;
        public ProviderConsentService Consent { get; } = consent;
        public DeterministicPredictor Predictor { get; } = predictor;
        public TranslationConfiguration TranslationConfiguration { get; } = translationConfiguration;
        public ConcurrentQueue<(Translators Provider, Languages Source, Languages Target)> TranslatorContexts { get; } = translatorContexts;
        public ScriptedOcrEngine OcrEngine { get; } = ocrEngine;

        public async Task StopAndDisposeAsync()
        {
            Service.StopProcessing();
            if (Service.ProcessingTask is { } processingTask)
            {
                await processingTask.WaitAsync(TimeSpan.FromSeconds(3));
            }

            Service.Dispose();
        }
    }

    private sealed class DeterministicPredictor : IPredictor<InputTextPrediction, OutputTextPrediction>
    {
        private readonly Func<string, float> _scoreSelector;

        public DeterministicPredictor(Func<string, float>? scoreSelector = null) =>
            _scoreSelector = scoreSelector ?? (_ => 4.5f);

        public ConcurrentQueue<string> Inputs { get; } = new();
        public bool Loaded { get; private set; }

        public void LoadModel(string path) => Loaded = true;

        public void UnloadModel() => Loaded = false;

        public OutputTextPrediction PredictResult(InputTextPrediction input)
        {
            Inputs.Enqueue(input.Text);
            return new() { Validity = _scoreSelector(input.Text) };
        }

        public void Dispose() => Loaded = false;
    }

    private sealed class ScriptedOcrEngine : IOCREngine
    {
        private readonly ConcurrentQueue<OcrTextLine[]> _frames;
        private OcrTextLine[] _lastFrame;

        public ScriptedOcrEngine(OcrTextLine[][] frames)
        {
            _frames = new ConcurrentQueue<OcrTextLine[]>(frames);
            _lastFrame = frames[^1];
        }

        public byte PrimaryPriority => 1;
        public bool SecondaryPrimaryCheck => false;
        public int Confidence => 1;
        public Languages DetectionLanguage => Languages.English;

        public void EnqueueFrame(OcrTextLine[] frame) => _frames.Enqueue(frame);

        public OcrTextLine[] GetTextLines(byte[] image)
        {
            if (_frames.TryDequeue(out var frame))
            {
                Volatile.Write(ref _lastFrame, frame);
            }

            return Volatile.Read(ref _lastFrame);
        }
    }

    private sealed class ScriptedCapturerFactory : ICapturerFactory
    {
        private readonly byte[]? _captureFrame;
        private readonly IReadOnlyList<byte[]>? _captureFrames;

        public ScriptedCapturerFactory(byte[]? captureFrame, IReadOnlyList<byte[]>? captureFrames)
        {
            _captureFrame = captureFrame;
            _captureFrames = captureFrames;
        }

        public ConcurrentQueue<ScriptedScreenCapturer> Created { get; } = new();

        public IScreenCapturer CreateCapturer(bool reliabilityPrioritize)
        {
            var capturer = new ScriptedScreenCapturer(_captureFrame, _captureFrames);
            Created.Enqueue(capturer);
            return capturer;
        }
    }

    private sealed class ScriptedScreenCapturer : IScreenCapturer
    {
        private readonly byte[]? _captureFrame;
        private readonly IReadOnlyList<byte[]>? _captureFrames;
        private int _captureCount;

        public ScriptedScreenCapturer(byte[]? captureFrame, IReadOnlyList<byte[]>? captureFrames)
        {
            _captureFrame = captureFrame;
            _captureFrames = captureFrames;
        }

        public ConcurrentQueue<byte[]> Frames { get; } = new();
        public TaskCompletionSource Disposed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int CaptureAttempts { get; set; }

        public void Initialize() { }

        public byte[] CaptureScreen()
        {
            var captureIndex = Interlocked.Increment(ref _captureCount) - 1;
            byte[] frame = _captureFrames is { Count: > 0 }
                ? _captureFrames[Math.Min(captureIndex, _captureFrames.Count - 1)]
                : _captureFrame ?? [];
            Frames.Enqueue(frame);
            return frame;
        }

        public byte[] CaptureScreen(RectangleF captureArea) => CaptureScreen();

        public void Dispose() => Disposed.TrySetResult();
    }

    private sealed class CaptureConfiguration : ISpeakerAreaConfiguration
    {
        public RectangleF CaptureArea => new(0, 0, 800, 100);
        public RectangleF SpeakerArea => new(0, 0, 800, 20);
    }

    private sealed class RecordingTranslator(Func<string, Task<string>> translate) : ITranslator
    {
        public ConcurrentQueue<string> Inputs { get; } = new();
        public TaskCompletionSource FirstInputReceived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<string> TranslateTextAsync(string sourceText)
        {
            Inputs.Enqueue(sourceText);
            FirstInputReceived.TrySetResult();
            return translate(sourceText);
        }
    }

    private sealed class AllowConsentPrompt(ProviderConsentDecision decision) : IProviderConsentPrompt
    {
        public int CallCount { get; private set; }
        public TaskCompletionSource Prompted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ProviderConsentDecision> PromptAsync(Translators provider)
        {
            CallCount++;
            Prompted.TrySetResult();
            return Task.FromResult(decision);
        }
    }

    private sealed class RecordingMediator : IChatTextMediator
    {
        public event EventHandler? DialogueObserved;
        public event EventHandler<DialogueOrderEventArgs>? DialogueConfirmed;
        public event EventHandler<DialogueOrderEventArgs>? NoDialogueConfirmed;
        public event EventHandler? DialogueDetectionUnavailable;
        public ConcurrentQueue<string> Messages { get; } = new();
        public ConcurrentQueue<string> DisplayTexts { get; } = new();
        public ConcurrentQueue<long> DisplayOrders { get; } = new();
        public ConcurrentQueue<(string Original, string Translation)> OriginalTranslations { get; } = new();
        public TaskCompletionSource OriginalTranslationPublished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ConcurrentQueue<long> NoDialogueConfirmedOrders { get; } = new();
        public ConcurrentQueue<long> DialogueConfirmationOrders { get; } = new();
        public TaskCompletionSource<long> NoDialogueConfirmedTask { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void NotifyDialogueObserved() => DialogueObserved?.Invoke(this, EventArgs.Empty);

        public void NotifyDialogueConfirmed(long translationOrder)
        {
            DialogueConfirmationOrders.Enqueue(translationOrder);
            DialogueConfirmed?.Invoke(this, new DialogueOrderEventArgs(translationOrder));
        }

        public void NotifyNoDialogueConfirmed(long latestTranslationOrder)
        {
            NoDialogueConfirmedOrders.Enqueue(latestTranslationOrder);
            NoDialogueConfirmedTask.TrySetResult(latestTranslationOrder);
            NoDialogueConfirmed?.Invoke(this, new DialogueOrderEventArgs(latestTranslationOrder));
        }

        public void NotifyDialogueDetectionUnavailable() =>
            DialogueDetectionUnavailable?.Invoke(this, EventArgs.Empty);

        public void SendText(string text, bool successful)
        {
            Messages.Enqueue($"{successful}: {text}");
            if (successful)
            {
                DisplayTexts.Enqueue(text);
            }
        }

        public void SendTranslation(string text, long order)
        {
            DisplayTexts.Enqueue(text);
            DisplayOrders.Enqueue(order);
        }

        public void SendText(string text, TraduSaga.Infrastructure.TextTypes textType) => Messages.Enqueue($"{textType}: {text}");
        public void ClearTexts() { }

        public void SendText(string original, string translated)
        {
            OriginalTranslations.Enqueue((original, translated));
            OriginalTranslationPublished.TrySetResult();
        }

        public async Task WaitForOriginalTranslationCountAsync(int count, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (OriginalTranslations.Count < count && DateTime.UtcNow < deadline)
            {
                await Task.Delay(25);
            }

            Assert.True(OriginalTranslations.Count >= count,
                $"Expected {count} original/translation publications, received {OriginalTranslations.Count}.");
        }

        public async Task WaitForDisplayCountAsync(int count, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DisplayTexts.Count < count && DateTime.UtcNow < deadline)
            {
                await Task.Delay(25);
            }

            Assert.True(DisplayTexts.Count >= count,
                $"Expected {count} display publications, received {DisplayTexts.Count}.");
        }
    }

    private sealed class RecordingTtsEngine(bool throwOnSpeech) : ITTSEngine
    {
        public ConcurrentQueue<string> SpokenTexts { get; } = new();

        public void SpeechText(string text)
        {
            SpokenTexts.Enqueue(text);
            if (throwOnSpeech)
            {
                throw new InvalidOperationException("Deterministic TTS failure.");
            }
        }

        public void Dispose() { }
    }
}
