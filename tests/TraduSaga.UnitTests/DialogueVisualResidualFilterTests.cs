using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using TraduSaga.OCR;
using TraduSaga.Processing.TextProcessing;

namespace TraduSaga.UnitTests;

public class DialogueVisualResidualFilterTests
{
    private static readonly RectangleF DialogueBounds = new(12, 12, 90, 24);

    [Fact]
    public void SameSpeakerPrefix_IsResidualWhenTheDialoguePixelsAreUnchanged()
    {
        var frame = CreateFrame("Twelve have mercy... And your people?");
        var filter = new DialogueVisualResidualFilter();
        filter.RecordPublished(CreateResult("Twelve have mercy... And your people?", frame, "Iphinaud"),
            "Doze tenham piedade... E o seu povo?", 1);

        var candidate = CreateResult("Doze", frame, "Iphinaud");

        Assert.True(filter.IsSameVisibleDialogueResidual(candidate));
    }

    [Fact]
    public void SpeakerAndTranslatedPrefix_IsResidualWhenTheDialoguePixelsAreUnchanged()
    {
        var frame = CreateFrame("Twelve have mercy... And your people?");
        var filter = new DialogueVisualResidualFilter();
        filter.RecordPublished(CreateResult("Twelve have mercy... And your people?", frame, "Iphinaud"),
            "Doze tenham piedade... E o seu povo?", 1);

        var candidate = CreateResult("Iphinaud Doze", frame, string.Empty);

        Assert.True(filter.IsSameVisibleDialogueResidual(candidate));
    }

    [Fact]
    public void PrefixFromChangedDialogue_RemainsEligibleForTranslation()
    {
        var previousFrame = CreateFrame("Twelve have mercy... And your people?");
        var nextFrame = CreateFrame("Twelve have pity... And your people?");
        var filter = new DialogueVisualResidualFilter();
        filter.RecordPublished(CreateResult("Twelve have mercy... And your people?", previousFrame, "Iphinaud"),
            "Doze tenham piedade... E o seu povo?", 1);

        var candidate = CreateResult("Doze", nextFrame, "Iphinaud");

        Assert.False(filter.IsSameVisibleDialogueResidual(candidate));
    }

    [Fact]
    public void UnrelatedCandidate_RemainsEligibleEvenWhenDialoguePixelsAreUnchanged()
    {
        var frame = CreateFrame("Twelve have mercy... And your people?");
        var filter = new DialogueVisualResidualFilter();
        filter.RecordPublished(CreateResult("Twelve have mercy... And your people?", frame, "Iphinaud"),
            "Doze tenham piedade... E o seu povo?", 1);

        var candidate = CreateResult("Help!", frame, "Iphinaud");

        Assert.False(filter.IsSameVisibleDialogueResidual(candidate));
    }

    [Fact]
    public void DifferentSpeaker_RemainsEligibleEvenWhenTextAndDialoguePixelsMatch()
    {
        var frame = CreateFrame("Twelve have mercy... And your people?");
        var filter = new DialogueVisualResidualFilter();
        filter.RecordPublished(CreateResult("Twelve have mercy... And your people?", frame, "Iphinaud"),
            "Doze tenham piedade... E o seu povo?", 1);

        var candidate = CreateResult("Doze", frame, "Alphinaud");

        Assert.False(filter.IsSameVisibleDialogueResidual(candidate));
    }

    [Fact]
    public void NewerPublicationWithoutReadableImage_ClearsOldVisualState()
    {
        var frame = CreateFrame("Twelve have mercy... And your people?");
        var filter = new DialogueVisualResidualFilter();
        filter.RecordPublished(CreateResult("Twelve have mercy... And your people?", frame, "Iphinaud"),
            "Doze tenham piedade... E o seu povo?", 1);
        filter.RecordPublished(CreateResult("Another confirmed line", [], "Iphinaud"), "Outra fala", 2);

        var staleCandidate = CreateResult("Doze", frame, "Iphinaud");

        Assert.False(filter.IsSameVisibleDialogueResidual(staleCandidate));
    }

    [Fact]
    public void LateOlderPublication_DoesNotReplaceVisualStateOfNewerPublication()
    {
        var frame = CreateFrame("Twelve have mercy... And your people?");
        var filter = new DialogueVisualResidualFilter();
        filter.RecordPublished(CreateResult("A different source sentence", frame, "Iphinaud"), "A different translation", 2);
        filter.RecordPublished(CreateResult("Twelve have mercy... And your people?", frame, "Iphinaud"),
            "Doze tenham piedade... E o seu povo?", 1);

        var staleCandidate = CreateResult("Doze", frame, "Iphinaud");

        Assert.False(filter.IsSameVisibleDialogueResidual(staleCandidate));
    }

    [Fact]
    public void OutOfBoundsDialogueRegion_FailsOpen()
    {
        var frame = CreateFrame("Twelve have mercy... And your people?");
        var invalidBounds = new RectangleF(110, 12, 30, 24);
        var filter = new DialogueVisualResidualFilter();
        filter.RecordPublished(CreateResult("Twelve have mercy... And your people?", frame, "Iphinaud", invalidBounds),
            "Doze tenham piedade... E o seu povo?", 1);

        var candidate = CreateResult("Doze", frame, "Iphinaud");

        Assert.False(filter.IsSameVisibleDialogueResidual(candidate));
    }

    private static TextDetectionResult CreateResult(string text, byte[] frame, string speaker, RectangleF? bounds = null)
    {
        var detectedBounds = bounds ?? DialogueBounds;
        return new TextDetectionResult(null, null)
        {
            ValidatedText = text,
            SourceImage = frame,
            SourceLines = [new OcrTextLine(text, [new OcrTextWord(text, detectedBounds)])],
            SpeakerText = speaker,
            CaptureArea = RectangleF.Empty,
            SpeakerArea = RectangleF.Empty
        };
    }

    private static byte[] CreateFrame(string text)
    {
        using var bitmap = new Bitmap(120, 50, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var font = new Font(FontFamily.GenericSansSerif, 10))
        {
            graphics.Clear(Color.FromArgb(90, 90, 90));
            graphics.DrawString(text, font, Brushes.White, 12, 12);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }
}
