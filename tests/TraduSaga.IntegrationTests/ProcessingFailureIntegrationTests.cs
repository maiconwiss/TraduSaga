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
    [Theory]
    [InlineData(ProviderConsentDecision.Deny, ProviderConsentState.Denied)]
    [InlineData(ProviderConsentDecision.Cancel, ProviderConsentState.Unknown)]
    public async Task DeniedOrCancelledConsent_NeverCallsTranslatorOrPublishes(
        ProviderConsentDecision decision,
        ProviderConsentState expectedState)
    {
        var harness = CreatePipeline([CreateDialogueLines(), CreateDialogueLines()], consentDecision: decision);

        try
        {
            harness.Service.StartProcessing();
            await harness.Prompt.Prompted.Task.WaitAsync(TimeSpan.FromSeconds(8));
            await Task.Delay(350);

            Assert.Empty(harness.Translator.Inputs);
            Assert.Empty(harness.Mediator.DisplayTexts);
            Assert.Empty(harness.Mediator.OriginalTranslations);
            Assert.Equal(expectedState, harness.Consent.GetState(Translators.Google));
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task TranslatorTimeout_DoesNotBlockTheNextDialogue()
    {
        var firstDialogue = "The guard welcomes every traveler to the old city";
        var nextDialogue = "The guard welcomes every traveler to the old harbor";
        var callCount = 0;
        var harness = CreatePipeline(
            [
                CreateDialogueLines(firstDialogue),
                CreateDialogueLines(firstDialogue),
                CreateDialogueLines(nextDialogue),
                CreateDialogueLines(nextDialogue)
            ],
            text => text.Contains("old harbor", StringComparison.Ordinal) ? 4.6f : 4.5f,
            consentDecision: ProviderConsentDecision.Allow,
            translationHandler: text => Interlocked.Increment(ref callCount) == 1
                ? Task.FromException<string>(new TimeoutException("Deterministic translator timeout."))
                : Task.FromResult($"Translated: {text}"));

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.WaitForOriginalTranslationCountAsync(1, TimeSpan.FromSeconds(8));

            Assert.Equal([firstDialogue, nextDialogue], harness.Translator.Inputs.ToArray());
            Assert.Equal((nextDialogue, $"Translated: {nextDialogue}"),
                Assert.Single(harness.Mediator.OriginalTranslations));
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task LateEarlierTranslation_IsPublishedAfterwardWithItsOriginalOrder()
    {
        const string earlierDialogue = "Twelve have mercy";
        const string currentDialogue = "Twelve have mercy and your people";
        var earlierTranslation = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var harness = CreatePipeline(
            [
                CreateDialogueLines(earlierDialogue),
                CreateDialogueLines(earlierDialogue),
                CreateDialogueLines(currentDialogue),
                CreateDialogueLines(currentDialogue),
                CreateDialogueLines(currentDialogue)
            ],
            text => text.Contains("your people", StringComparison.Ordinal) ? 4.6f : 4.5f,
            translationHandler: text => text == earlierDialogue
                ? earlierTranslation.Task
                : Task.FromResult("Doze tenham piedade... E o seu povo?"));

        try
        {
            harness.Service.StartProcessing();
            await harness.Translator.FirstInputReceived.Task.WaitAsync(TimeSpan.FromSeconds(8));
            await harness.Mediator.OriginalTranslationPublished.Task.WaitAsync(TimeSpan.FromSeconds(8));
            Assert.Equal($"Aria{Environment.NewLine}Doze tenham piedade... E o seu povo?",
                Assert.Single(harness.Mediator.DisplayTexts));

            earlierTranslation.TrySetResult("Doze tenham piedade");
            await Task.Delay(500);

            Assert.Equal([currentDialogue, earlierDialogue], harness.Mediator.OriginalTranslations.Select(item => item.Original).ToArray());
            Assert.Equal(
                [$"Aria{Environment.NewLine}Doze tenham piedade... E o seu povo?", $"Aria{Environment.NewLine}Doze tenham piedade"],
                harness.Mediator.DisplayTexts.ToArray());
            Assert.Equal([2L, 1L], harness.Mediator.DisplayOrders.ToArray());
            Assert.Equal(["Doze tenham piedade... E o seu povo?"], harness.Tts.SpokenTexts.ToArray());
        }
        finally
        {
            earlierTranslation.TrySetCanceled();
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task TtsFailure_DoesNotPreventSuccessfulTranslationFromDisplaying()
    {
        var firstDialogue = "The guard welcomes every traveler to the old city";
        var nextDialogue = "The guard welcomes every traveler to the old harbor";
        var harness = CreatePipeline(
            [
                CreateDialogueLines(firstDialogue),
                CreateDialogueLines(firstDialogue),
                CreateDialogueLines(nextDialogue),
                CreateDialogueLines(nextDialogue)
            ],
            text => text.Contains("old harbor", StringComparison.Ordinal) ? 4.6f : 4.5f,
            text => $"Translated: {text}",
            ttsThrows: true);

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.WaitForDisplayCountAsync(2, TimeSpan.FromSeconds(8));

            Assert.Equal(2, harness.Translator.Inputs.Count);
            Assert.Equal(2, harness.Tts.SpokenTexts.Count);
            Assert.Equal(2, harness.Mediator.DisplayTexts.Count);
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task StopDuringTranslation_ReleasesCaptureAndAllowsFreshRestart()
    {
        var pendingTranslation = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var translatorCalls = 0;
        var harness = CreatePipeline(
            [CreateDialogueLines(), CreateDialogueLines()],
            translationHandler: _ => Interlocked.Increment(ref translatorCalls) == 1
                ? pendingTranslation.Task
                : Task.FromResult("Translation after restart."));

        try
        {
            harness.Service.StartProcessing();
            await harness.Translator.FirstInputReceived.Task.WaitAsync(TimeSpan.FromSeconds(8));
            var firstProcessingTask = harness.Service.ProcessingTask;
            var firstCapturer = Assert.Single(harness.CapturerFactory.Created);

            harness.Service.StopProcessing();
            await firstCapturer.Disposed.Task.WaitAsync(TimeSpan.FromSeconds(3));
            pendingTranslation.TrySetResult("Late translation from the stopped run.");
            await firstProcessingTask.WaitAsync(TimeSpan.FromSeconds(3));
            await Task.Delay(100);

            Assert.Empty(harness.Mediator.DisplayTexts);
            Assert.Empty(harness.Mediator.OriginalTranslations);

            harness.Service.StartProcessing();
            await harness.Mediator.OriginalTranslationPublished.Task.WaitAsync(TimeSpan.FromSeconds(8));

            Assert.Equal(2, harness.CapturerFactory.Created.Count);
            Assert.Equal($"Aria{Environment.NewLine}Translation after restart.",
                Assert.Single(harness.Mediator.DisplayTexts));
            Assert.True(harness.CapturerFactory.Created.Last().Frames.Any());
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

    [Fact]
    public async Task LanguageAndProviderChanges_BetweenRequestsUseNewContext()
    {
        var firstDialogue = "The guard welcomes every traveler to the old city";
        var nextDialogue = "The guard welcomes every traveler to the old harbor";
        var harness = CreatePipeline(
            [CreateDialogueLines(firstDialogue), CreateDialogueLines(firstDialogue)],
            text => text.Contains("old harbor", StringComparison.Ordinal) ? 4.6f : 4.5f,
            text => $"Translated: {text}");

        try
        {
            harness.Service.StartProcessing();
            await harness.Mediator.WaitForOriginalTranslationCountAsync(1, TimeSpan.FromSeconds(8));

            harness.TranslationConfiguration.TranslateToLang = Languages.French;
            harness.TranslationConfiguration.Translator = Translators.Deepl;
            harness.OcrEngine.EnqueueFrame(CreateDialogueLines(nextDialogue));
            harness.OcrEngine.EnqueueFrame(CreateDialogueLines(nextDialogue));
            await harness.Mediator.WaitForOriginalTranslationCountAsync(2, TimeSpan.FromSeconds(8));

            Assert.Equal(
                [(firstDialogue, $"Translated: {firstDialogue}"), (nextDialogue, $"Translated: {nextDialogue}")],
                harness.Mediator.OriginalTranslations.ToArray());
            Assert.Contains(harness.TranslatorContexts,
                context => context.Provider == Translators.Deepl
                    && context.Source == Languages.English
                    && context.Target == Languages.French);
        }
        finally
        {
            await harness.StopAndDisposeAsync();
        }
    }

}
