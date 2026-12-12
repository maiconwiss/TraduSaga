using System.Drawing;
using System.Drawing.Imaging;
using TraduSaga.Infrastructure.Language;
using TraduSaga.OCR.WindowsOCR;
using Windows.Media.Ocr;
using Xunit.Sdk;

namespace TraduSaga.IntegrationTests;

public sealed class WindowsNativeOcrTests
{
    private const string FixtureDialogue = "The lantern keeper waits beside the ancient gate.";

    [Fact]
    [Trait("Category", "WindowsNative")]
    public void WindowsOcr_RecognizesGeneratedProjectAuthoredDialogue()
    {
        if (!OcrEngine.AvailableRecognizerLanguages.Any(language =>
                string.Equals(language.LanguageTag, "en-US", StringComparison.OrdinalIgnoreCase)))
        {
            throw SkipException.ForSkip("The Windows en-US OCR recognizer is not installed on this machine.");
        }

        var languageService = new LanguageService(new LanguageDescriptorFactory());
        var engine = new WindowsOCREngine(languageService.GetLanguageDescriptor(Languages.English));
        using var image = CreateFixtureImage();
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);

        var recognizedText = string.Join(" ", engine.GetTextLines(stream.ToArray()).Select(line => line.Text));

        Assert.Contains(FixtureDialogue.TrimEnd('.'), recognizedText, StringComparison.OrdinalIgnoreCase);
    }

    private static Bitmap CreateFixtureImage()
    {
        var image = new Bitmap(1600, 240);
        using var graphics = Graphics.FromImage(image);
        graphics.Clear(Color.White);
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        using var font = new Font(FontFamily.GenericSansSerif, 48, FontStyle.Bold, GraphicsUnit.Pixel);
        graphics.DrawString(FixtureDialogue, font, Brushes.Black, new PointF(40, 75));
        return image;
    }
}
