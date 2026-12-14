using System.Collections.Concurrent;
using System.Drawing;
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
    public async Task LowValidityOcrResidueIsRemovedBeforeTranslationAndTts()
    {
        const string dialogue = "The dialogue remains clear";
        var harness = CreatePipeline(
            [
                CreateDialogueRows("R#ya 0-S3nna ???", dialogue),
                CreateDialogueLines(dialogue), CreateDialogueLines(dialogue)
            ],
            _ => 4.5f,
            text => $"Translated: {text}");

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.OriginalTranslationPublished.Task.WaitAsync(TimeSpan.FromSeconds(8));

            Assert.Equal(dialogue, Assert.Single(harness.Translator.Inputs));
            Assert.Equal($"Aria{Environment.NewLine}Translated: {dialogue}",
                Assert.Single(harness.Mediator.DisplayTexts));
            Assert.Equal($"Translated: {dialogue}", Assert.Single(harness.Tts.SpokenTexts));
            Assert.DoesNotContain(harness.Translator.Inputs, input => input.Contains("R#ya", StringComparison.Ordinal));
            Assert.Contains(harness.Predictor.Inputs, input => input.Contains(dialogue, StringComparison.Ordinal));
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task SecondaryOcrValidityPredictorReceivesOnlyPrimaryStableLines()
    {
        const string dialogue = "The dialogue remains clear";
        var harness = CreatePipeline(
            [CreateDialogueRows("R#ya 0-S3nna ???"), CreateDialogueLines(dialogue), CreateDialogueLines(dialogue)],
            _ => 4.5f,
            text => $"Translated: {text}",
            secondaryFrames:
            [
                CreateDialogueRows("R#ya 0-S3nna ???", dialogue),
                CreateDialogueRows("R#ya 0-S3nna ???", dialogue),
                CreateDialogueRows("R#ya 0-S3nna ???", dialogue)
            ]);

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.OriginalTranslationPublished.Task.WaitAsync(TimeSpan.FromSeconds(8));

            Assert.Equal(dialogue, Assert.Single(harness.Translator.Inputs));
            Assert.DoesNotContain(harness.Predictor.Inputs, input => input.Contains("R#ya", StringComparison.Ordinal));
            Assert.Contains(harness.Predictor.Inputs, input => input.Contains(dialogue, StringComparison.Ordinal));
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task EmptyProviderResponseDoesNotReplaceTheLastPublishedDialogue()
    {
        var firstDialogue = "The guard welcomes every traveler to the old city";
        var nextDialogue = "The guard welcomes every traveler to the old harbor";
        var harness = CreatePipeline(
            [
                CreateDialogueLines("The guard welcomes every traveler to the old"),
                CreateDialogueLines(firstDialogue), CreateDialogueLines(firstDialogue),
                CreateDialogueLines("No, traveler"),
                CreateDialogueLines(nextDialogue), CreateDialogueLines(nextDialogue)
            ],
            text => text.Contains("old harbor", StringComparison.Ordinal) ? 4.6f : 4.5f,
            text => text.Contains("old harbor", StringComparison.Ordinal) ? string.Empty : $"Translated: {text}");

        try
        {
            harness.Service.StartProcessing();
            await WaitForTranslatorInputCountAsync(harness.Translator, 2, TimeSpan.FromSeconds(8));
            await Task.Delay(100);

            Assert.Equal([firstDialogue, nextDialogue], harness.Translator.Inputs.ToArray());
            Assert.DoesNotContain(harness.Translator.Inputs, input => input.Contains("No, traveler", StringComparison.Ordinal));
            Assert.Equal($"Aria{Environment.NewLine}Translated: {firstDialogue}",
                Assert.Single(harness.Mediator.DisplayTexts));
            Assert.Equal($"Translated: {firstDialogue}", Assert.Single(harness.Tts.SpokenTexts));
            Assert.Equal((firstDialogue, $"Translated: {firstDialogue}"),
                Assert.Single(harness.Mediator.OriginalTranslations));
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task DiscardedCachedCandidateIsNotTranslatedOrSpoken()
    {
        var discardedDialogue = "A stale line already translated";
        var validDialogue = "The actual dialogue follows after";
        var textCache = new TextResultCacheService();
        textCache.IsCached(discardedDialogue, isSequentialText: false);
        textCache.EndIteration();
        var harness = CreatePipeline(
            [
                CreateDialogueLines(discardedDialogue),
                CreateDialogueLines(validDialogue), CreateDialogueLines(validDialogue)
            ],
            text => 4.5f,
            text => $"Translated: {text}",
            textResultCacheService: textCache);

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.OriginalTranslationPublished.Task.WaitAsync(TimeSpan.FromSeconds(8));

            Assert.Equal(validDialogue, Assert.Single(harness.Translator.Inputs));
            Assert.Equal($"Translated: {validDialogue}", Assert.Single(harness.Tts.SpokenTexts));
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
        var firstDialogue = "The lantern keeper waits beside the ancient gate";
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

    private static PipelineHarness CreatePipeline(
        OcrTextLine[][] frames,
        Func<string, float>? scoreSelector = null,
        Func<string, string>? translationSelector = null,
        ProviderConsentDecision consentDecision = ProviderConsentDecision.Allow,
        Func<string, Task<string>>? translationHandler = null,
        bool ttsThrows = false,
        TextResultCacheService? textResultCacheService = null,
        OcrTextLine[][]? secondaryFrames = null)
    {
        var translationConfiguration = TranslationConfiguration.Default;
        translationConfiguration.TranslateToLang = Languages.PortugueseBrazil;
        var translatorContexts = new ConcurrentQueue<(Translators Provider, Languages Source, Languages Target)>();
        var prompt = new AllowConsentPrompt(consentDecision);
        var consent = new ProviderConsentService(translationConfiguration, prompt);
        var capturerFactory = new ScriptedCapturerFactory();
        var mediator = new RecordingMediator();
        var translator = new RecordingTranslator(translationHandler ??
            (text => Task.FromResult((translationSelector ?? (_ => "O antigo portão se abre."))(text))));
        var tts = new RecordingTtsEngine(ttsThrows);
        var ocrEngine = new ScriptedOcrEngine(frames);
        var secondaryOcrEngine = secondaryFrames == null ? null : new ScriptedOcrEngine(secondaryFrames, primaryPriority: 0);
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
            (_, _) => secondaryOcrEngine == null ? [ocrEngine] : [ocrEngine, secondaryOcrEngine],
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
            textResultCacheService ?? new TextResultCacheService(),
            TextProcessingConfiguration.Default,
            consent,
            NullLogger<TranslationProcessingService>.Instance);

        return new PipelineHarness(service, capturerFactory, mediator, translator, tts, prompt, consent,
            predictor, translationConfiguration, translatorContexts, ocrEngine);
    }

    private static async Task WaitForTranslatorInputCountAsync(
        RecordingTranslator translator, int count, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (translator.Inputs.Count < count && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25);
        }

        Assert.True(translator.Inputs.Count >= count,
            $"Expected {count} translator inputs, received {translator.Inputs.Count}.");
    }

    private static OcrTextLine[] CreateDialogueLines(string dialogue = "The ancient gate opens")
        => CreateDialogueRows(dialogue);

    private static OcrTextLine[] CreateDialogueRows(params string[] dialogueRows)
    {
        var lines = new List<OcrTextLine>
        {
            new("Aria", [new OcrTextWord("Aria", new RectangleF(5, 4, 35, 10))])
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

        private readonly byte _primaryPriority;

        public ScriptedOcrEngine(OcrTextLine[][] frames, byte primaryPriority = 1)
        {
            _frames = new ConcurrentQueue<OcrTextLine[]>(frames);
            _lastFrame = frames[^1];
            _primaryPriority = primaryPriority;
        }

        public byte PrimaryPriority => _primaryPriority;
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
        public ConcurrentQueue<ScriptedScreenCapturer> Created { get; } = new();

        public IScreenCapturer CreateCapturer(bool reliabilityPrioritize)
        {
            var capturer = new ScriptedScreenCapturer();
            Created.Enqueue(capturer);
            return capturer;
        }
    }

    private sealed class ScriptedScreenCapturer : IScreenCapturer
    {
        public ConcurrentQueue<byte[]> Frames { get; } = new();
        public TaskCompletionSource Disposed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int CaptureAttempts { get; set; }

        public void Initialize() { }

        public byte[] CaptureScreen()
        {
            byte[] frame = [];
            Frames.Enqueue(frame);
            return frame;
        }

        public byte[] CaptureScreen(RectangleF captureArea) => CaptureScreen();

        public void Dispose() => Disposed.TrySetResult();
    }

    private sealed class CaptureConfiguration : ISpeakerAreaConfiguration
    {
        public RectangleF CaptureArea => new(0, 0, 200, 100);
        public RectangleF SpeakerArea => new(0, 0, 200, 20);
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
        public ConcurrentQueue<string> Messages { get; } = new();
        public ConcurrentQueue<string> DisplayTexts { get; } = new();
        public ConcurrentQueue<(string Original, string Translation)> OriginalTranslations { get; } = new();
        public TaskCompletionSource OriginalTranslationPublished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void SendText(string text, bool successful)
        {
            Messages.Enqueue($"{successful}: {text}");
            if (successful)
            {
                DisplayTexts.Enqueue(text);
            }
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
