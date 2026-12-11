using TraduSaga.Processing.TextProcessing;

namespace TraduSaga.UnitTests;

public class OcrTextNormalizerTests
{
    [Fact]
    public void Normalize_CollapsesWhitespaceAcrossLinesAndConvertsPunctuation()
    {
        var result = OcrTextNormalizer.Normalize(
            new[] { "  Hello   adventurer  ", "Wait…  what？" },
            useEndPunctuation: false);

        Assert.Equal("Hello adventurer Wait... what?", result);
    }

    [Fact]
    public void Normalize_PreservesExistingTerminalPunctuation()
    {
        var result = OcrTextNormalizer.Normalize(new[] { "First line", "Second line!" }, useEndPunctuation: true);

        Assert.Equal("First line Second line!", result);
    }

    [Fact]
    public void Normalize_AddsTerminalPeriodOnlyWhenRequestedAndMissing()
    {
        var result = OcrTextNormalizer.Normalize(new[] { "Dialogue line" }, useEndPunctuation: true);

        Assert.Equal("Dialogue line.", result);
    }
}
