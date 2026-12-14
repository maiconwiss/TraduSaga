using TraduSaga.Processing.TextProcessing;

namespace TraduSaga.UnitTests;

public class OcrLineTemporalConsensusTests
{
    [Fact]
    public void Observe_RequiresALineInTwoObservations()
    {
        var consensus = new OcrLineTemporalConsensus();

        Assert.Empty(consensus.Observe(["Transient fragment", "Stable dialogue"]));
        Assert.Equal(["Stable dialogue"], consensus.Observe(["Stable dialogue"]));
    }

    [Fact]
    public void Observe_ExcludesLinesPresentOnlyOnceInTheCurrentThreeObservationWindow()
    {
        var consensus = new OcrLineTemporalConsensus();
        consensus.Observe(["Stable line", "Transient line"]);
        consensus.Observe(["Stable line"]);

        Assert.Equal(["Stable line"], consensus.Observe(["Stable line"]));
    }

    [Fact]
    public void Observe_PreservesTheOrderFromTheMostRecentObservation()
    {
        var consensus = new OcrLineTemporalConsensus();
        consensus.Observe(["First line", "Second line"]);

        var stable = consensus.Observe(["Second line", "First line"]);

        Assert.Equal(["Second line", "First line"], stable);
    }

    [Fact]
    public void Observe_DropsLinesAfterTheyLeaveTheThreeObservationWindow()
    {
        var consensus = new OcrLineTemporalConsensus();
        consensus.Observe(["Old line", "Current line"]);
        consensus.Observe(["Old line", "Current line"]);
        Assert.Equal(["Current line"], consensus.Observe(["Current line"]));

        Assert.Empty(consensus.Observe(["New line"]));
    }

    [Fact]
    public void Observe_NormalizesCaseWhitespaceAndTerminalPunctuationForMatching()
    {
        var consensus = new OcrLineTemporalConsensus();
        consensus.Observe(["The dialogue."]);

        Assert.Equal([" the  Dialogue! "], consensus.Observe([" the  Dialogue! "]));
    }

    [Fact]
    public void Observe_MatchesDialogueWhenOcrLineBreaksMoveBetweenFrames()
    {
        var consensus = new OcrLineTemporalConsensus();
        consensus.Observe(["The lantern keeper waits", "beside the ancient gate."]);

        Assert.Equal(["The lantern keeper waits beside", "the ancient gate"],
            consensus.Observe(["The lantern keeper waits beside", "the ancient gate"]));
    }

    [Fact]
    public void Observe_NormalizesPunctuationBetweenWrappedLines()
    {
        var consensus = new OcrLineTemporalConsensus();
        consensus.Observe(["First line.", "Stable dialogue.", "Another line"]);

        Assert.Equal(["Stable dialogue!"],
            consensus.Observe(["Different first", "Stable dialogue!", "Different ending"]));
    }

    [Fact]
    public void Observe_DoesNotTreatWordInsideLongerPunctuatedLineAsMatchingLine()
    {
        var consensus = new OcrLineTemporalConsensus();
        consensus.Observe(["No, traveler"]);

        Assert.Empty(consensus.Observe(["No"]));
    }
}
