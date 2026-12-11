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
