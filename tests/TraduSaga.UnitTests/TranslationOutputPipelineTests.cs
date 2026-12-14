using System.Collections.Generic;
using System.Threading.Tasks;
using TraduSaga.Processing.TextProcessing;

namespace TraduSaga.UnitTests;

public class TranslationOutputPipelineTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void IsUsableTranslation_RejectsEmptyProviderResponses(string translation)
    {
        Assert.False(TranslationOutputPipeline.IsUsableTranslation(translation));
    }

    [Fact]
    public void IsUsableTranslation_AcceptsNonWhitespaceResponse() =>
        Assert.True(TranslationOutputPipeline.IsUsableTranslation("Translated dialogue"));

    [Theory]
    [InlineData(true, false, false, false, true)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(false, false, false, false, false)]
    public void ShouldClearTexts_ClearsOnlyAfterDialogueProcessingIsIdle(bool clearDelayElapsed,
        bool hasPendingCandidate, bool hasReadyCandidate, bool hasActiveTranslation, bool expected) =>
        Assert.Equal(expected, TranslationOutputPipeline.ShouldClearTexts(clearDelayElapsed,
            hasPendingCandidate, hasReadyCandidate, hasActiveTranslation));

    [Fact]
    public async Task PublishInOrderAsync_WaitsForPreviousDialoguePublication()
    {
        var previousPublication = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var published = new List<string>();

        var nextPublication = TranslationOutputPipeline.PublishInOrderAsync(previousPublication.Task,
            () => published.Add("second"));

        Assert.Empty(published);
        previousPublication.SetResult();
        await nextPublication;

        Assert.Equal(new[] { "second" }, published);
    }

    [Fact]
    public async Task PublishInOrderAsync_DoesNotBlockWhenPreviousDialogueFailed()
    {
        var previousPublication = Task.FromException(new InvalidOperationException("provider failed"));
        var published = false;

        await TranslationOutputPipeline.PublishInOrderAsync(previousPublication, () => published = true);

        Assert.True(published);
    }

    [Fact]
    public async Task TranslateAsync_PropagatesProviderFailure()
    {
        var expected = new InvalidOperationException("provider failed");

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TranslationOutputPipeline.TranslateAsync("Dialogue", string.Empty,
                _ => Task.FromException<string>(expected)));

        Assert.Same(expected, actual);
    }

    [Fact]
    public async Task TranslateAsync_PropagatesDeterministicTimeout()
    {
        var expected = new TimeoutException("provider timed out");

        var actual = await Assert.ThrowsAsync<TimeoutException>(() =>
            TranslationOutputPipeline.TranslateAsync("Dialogue", string.Empty,
                _ => Task.FromException<string>(expected)));

        Assert.Same(expected, actual);
    }
}
