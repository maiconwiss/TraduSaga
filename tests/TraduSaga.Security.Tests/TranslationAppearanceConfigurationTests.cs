using System;
using System.Linq;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using TraduSaga.Configuration;
using TraduSaga.Infrastructure;
using TraduSaga.MVVM.Views;
using System.Xml.Serialization;

namespace TraduSaga.Security.Tests;

public class TranslationAppearanceConfigurationTests
{
    private const int RenderedGapTolerancePixels = 3;

    [Fact]
    public void NewConfiguration_PreservesCurrentAppearanceByDefault()
    {
        var configuration = new ChatWindowConfiguration();

        Assert.False(configuration.TranslationBorderEnabled);
        Assert.False(configuration.WindowShadowEnabled);
        Assert.False(configuration.TextShadowEnabled);
        Assert.False(configuration.TranslationRoundedCornersEnabled);
        Assert.Equal(8, configuration.TranslationCornerRadius);
        Assert.Equal(10, configuration.TranslationPadding);
        Assert.Equal(SystemFonts.MessageFontFamily.Source, configuration.TranslationFontFamily);
    }

    [Fact]
    public void ConfigurationDeserializationWithoutNewProperties_PreservesCurrentDefaults()
    {
        var serializer = new XmlSerializer(typeof(ChatWindowConfiguration));
        using var reader = new StringReader("<ChatWindowConfiguration><TranslationBorderEnabled>true</TranslationBorderEnabled></ChatWindowConfiguration>");

        var configuration = Assert.IsType<ChatWindowConfiguration>(serializer.Deserialize(reader));

        Assert.True(configuration.TranslationBorderEnabled);
        Assert.False(configuration.TranslationRoundedCornersEnabled);
        Assert.Equal(8, configuration.TranslationCornerRadius);
        Assert.Equal(10, configuration.TranslationPadding);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(33, 32)]
    public void TranslationCornerRadius_IsClampedToZeroThroughThirtyTwo(int input, int expected)
    {
        var configuration = new ChatWindowConfiguration { TranslationCornerRadius = input };

        Assert.Equal(expected, configuration.TranslationCornerRadius);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(41, 40)]
    public void TranslationPadding_IsClampedToZeroThroughForty(int input, int expected)
    {
        var configuration = new ChatWindowConfiguration { TranslationPadding = input };

        Assert.Equal(expected, configuration.TranslationPadding);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(101, 100)]
    public void ShadowOpacity_IsClampedToPercentageRange(double input, double expected)
    {
        var configuration = new ChatWindowConfiguration { WindowShadowOpacity = input, TextShadowOpacity = input };

        Assert.Equal(expected, configuration.WindowShadowOpacity);
        Assert.Equal(expected, configuration.TextShadowOpacity);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(21, 20)]
    public void ShadowBlur_IsClampedToTwentyPixels(int input, int expected)
    {
        var configuration = new ChatWindowConfiguration { WindowShadowBlur = input, TextShadowBlur = input };

        Assert.Equal(expected, configuration.WindowShadowBlur);
        Assert.Equal(expected, configuration.TextShadowBlur);
    }

    [Fact]
    public void DefaultTranslation_UsesParagraphAndRunWithoutShadowVisuals()
    {
        RunOnSta(() =>
        {
            var configuration = new ChatWindowConfiguration();
            var block = ChatTextBlockFactory.Create("translated", TextTypes.Translation, new Run(), configuration,
                400, 14, TextAlignment.Left);

            var paragraph = Assert.IsType<Paragraph>(block);
            var translationRun = Assert.IsType<TranslationRun>(paragraph.Inlines.FirstInline);
            Assert.Equal(SystemFonts.MessageFontFamily.Source, translationRun.FontFamily.Source);
        });
    }

    [Fact]
    public void TextShadow_UsesShadowBlockOnlyWhenEnabled()
    {
        RunOnSta(() =>
        {
            var configuration = new ChatWindowConfiguration
            {
                TextShadowEnabled = true,
                TextShadowOpacity = 45,
                TextShadowBlur = 7
            };
            var block = ChatTextBlockFactory.Create("translated", TextTypes.Translation, new Run(), configuration,
                400, 14, TextAlignment.Left);

            var container = Assert.IsType<BlockUIContainer>(block);
            var textBlock = Assert.IsType<TranslationTextBlock>(container.Child);
            var shadow = Assert.IsType<DropShadowEffect>(textBlock.Effect);
            Assert.Equal(0.45, shadow.Opacity);
            Assert.Equal(7, shadow.BlurRadius);
            Assert.Equal(ChatTextBlockFactory.GetTextShadowMargin(configuration), container.Margin);

            configuration.LineSpacing = 20;
            TranslationHistoryStyler.Apply(new FlowDocument { Blocks = { block } }, new Run(), configuration,
                400, 14, TextAlignment.Left);
            Assert.Equal(ChatTextBlockFactory.GetTextShadowMargin(configuration), container.Margin);
        });
    }

    [Fact]
    public void OuterShadowNarrowing_ConstrictsShadowedTranslationToAvailableWidth()
    {
        RunOnSta(() =>
        {
            const double width = 500;
            const double height = 220;
            var configuration = new ChatWindowConfiguration { TextShadowEnabled = true };
            var root = new Grid { Width = width, Height = height };
            var surface = new Border();
            var chat = new RichTextBox
            {
                Padding = new Thickness(10),
                BorderThickness = new Thickness(0),
                IsReadOnly = true,
                IsUndoEnabled = false
            };
            root.Children.Add(surface);
            root.Children.Add(chat);

            TranslationSurfaceStyle.Apply(surface, configuration);
            chat.Margin = surface.Margin;
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();

            var initialAvailableWidth = chat.ActualWidth - chat.Padding.Left - chat.Padding.Right;
            var container = Assert.IsType<BlockUIContainer>(ChatTextBlockFactory.Create(new string('W', 100),
                TextTypes.Translation, new Run(), configuration, initialAvailableWidth, 14, TextAlignment.Left));
            chat.Document.Blocks.Add(container);
            root.UpdateLayout();

            var textBlock = Assert.IsType<TranslationTextBlock>(container.Child);
            Assert.True(double.IsNaN(textBlock.Width));
            Assert.Equal(initialAvailableWidth, textBlock.MaxWidth);

            configuration.WindowShadowEnabled = true;
            TranslationSurfaceStyle.Apply(surface, configuration);
            chat.Margin = surface.Margin;
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();

            var availableWidthWithOuterShadow = chat.ActualWidth - chat.Padding.Left - chat.Padding.Right;
            Assert.True(availableWidthWithOuterShadow < initialAvailableWidth);
            Assert.True(textBlock.ActualWidth <= availableWidthWithOuterShadow);
        });
    }

    [Theory]
    [InlineData(14, 2)]
    [InlineData(14, 7)]
    [InlineData(14, 20)]
    [InlineData(20, 0)]
    [InlineData(20, 2)]
    [InlineData(20, 7)]
    [InlineData(28, 0)]
    [InlineData(28, 2)]
    [InlineData(28, 4)]
    [InlineData(28, 7)]
    [InlineData(28, 20)]
    public void TextShadow_PreservesRenderedSpacingBetweenConsecutiveTranslations(int lineSpacing, int blur)
    {
        var spacingWithoutShadow = GetRenderedTranslationSpacing(textShadowEnabled: false, lineSpacing, blur);
        var spacingWithShadow = GetRenderedTranslationSpacing(textShadowEnabled: true, lineSpacing, blur);

        Assert.True(Math.Abs(spacingWithShadow - spacingWithoutShadow) <= RenderedGapTolerancePixels,
            $"Expected similar rendered gaps, but shadow off was {spacingWithoutShadow}px and shadow on was {spacingWithShadow}px.");
    }

    [Fact]
    public void RemovingShadowTranslationFromReadOnlyChat_DoesNotSerializeCustomTextBlock()
    {
        RunOnSta(() =>
        {
            var configuration = new ChatWindowConfiguration { TextShadowEnabled = true };
            var chat = new RichTextBox { IsReadOnly = true, IsUndoEnabled = false };
            var translation = ChatTextBlockFactory.Create("translated", TextTypes.Translation, new Run(),
                configuration, 400, 14, TextAlignment.Left);
            chat.Document.Blocks.Add(translation);

            chat.Document.Blocks.Remove(translation);

            var remainingBlock = Assert.IsType<Paragraph>(Assert.Single(chat.Document.Blocks));
            Assert.Empty(remainingBlock.Inlines);
        });
    }

    [Fact]
    public void TogglingTextShadow_RebuildsVisibleTranslationsAndPreservesOtherMessages()
    {
        RunOnSta(() =>
        {
            var configuration = new ChatWindowConfiguration();
            var translationStyle = new Run { FontSize = 15, Foreground = Brushes.White };
            var document = new FlowDocument();
            var infoBlock = ChatTextBlockFactory.Create("info", TextTypes.Info, new Run(), configuration,
                400, 14, TextAlignment.Left);
            var translation = ChatTextBlockFactory.Create("first line\nsecond line", TextTypes.Translation,
                translationStyle, configuration, 400, 14, TextAlignment.Left);
            var errorBlock = ChatTextBlockFactory.Create("error", TextTypes.Error, new Run(), configuration,
                400, 14, TextAlignment.Left);
            document.Blocks.Add(infoBlock);
            document.Blocks.Add(translation);
            document.Blocks.Add(errorBlock);

            configuration.TextShadowEnabled = true;
            TranslationHistoryStyler.Apply(document, translationStyle, configuration, 400, 14, TextAlignment.Left);

            var shadowedBlocks = document.Blocks.ToList();
            Assert.Equal(3, shadowedBlocks.Count);
            Assert.Same(infoBlock, shadowedBlocks[0]);
            var shadowedTranslation = Assert.IsType<BlockUIContainer>(shadowedBlocks[1]);
            Assert.Equal("first line\nsecond line", Assert.IsType<TranslationTextBlock>(shadowedTranslation.Child).Text);
            Assert.IsType<DropShadowEffect>(Assert.IsType<TranslationTextBlock>(shadowedTranslation.Child).Effect);
            Assert.Equal(ChatTextBlockFactory.GetTextShadowMargin(configuration), shadowedTranslation.Margin);
            Assert.Same(errorBlock, shadowedBlocks[2]);

            configuration.TextShadowEnabled = false;
            TranslationHistoryStyler.Apply(document, translationStyle, configuration, 400, 14, TextAlignment.Left);

            var unshadowedBlocks = document.Blocks.ToList();
            Assert.Equal(3, unshadowedBlocks.Count);
            Assert.Same(infoBlock, unshadowedBlocks[0]);
            var unshadowedTranslation = Assert.IsType<Paragraph>(unshadowedBlocks[1]);
            Assert.IsType<TranslationRun>(unshadowedTranslation.Inlines.FirstInline);
            Assert.Contains(unshadowedTranslation.Inlines, inline => inline is LineBreak);
            Assert.Equal("second line", unshadowedTranslation.Inlines.OfType<TranslationRun>().Last().Text);
            Assert.Same(errorBlock, unshadowedBlocks[2]);
        });
    }

    [Theory]
    [InlineData(TextTypes.Info)]
    [InlineData(TextTypes.Error)]
    public void InformationAndErrorText_KeepTheirExistingRunStyleWhenTextShadowIsEnabled(TextTypes textType)
    {
        RunOnSta(() =>
        {
            var configuration = new ChatWindowConfiguration
            {
                TextShadowEnabled = true,
                TranslationFontFamily = "Arial",
                FontColor = Colors.Magenta
            };
            var style = new Run { FontSize = 14, FontStyle = FontStyles.Italic, Foreground = Brushes.Red };
            var block = ChatTextBlockFactory.Create("message", textType, style, configuration,
                400, 14, TextAlignment.Left);

            var paragraph = Assert.IsType<Paragraph>(block);
            var run = Assert.IsType<Run>(paragraph.Inlines.FirstInline);
            Assert.IsNotType<TranslationRun>(run);
            Assert.Equal(14, run.FontSize);
            Assert.Equal(FontStyles.Italic, run.FontStyle);
            Assert.Equal(Brushes.Red, run.Foreground);
        });
    }

    [Fact]
    public void MissingInstalledFont_FallsBackToCurrentSystemFont()
    {
        RunOnSta(() =>
        {
            var resolved = TranslationTextBlock.ResolveFontFamily("TraduSaga Missing Test Font");

            Assert.Equal(SystemFonts.MessageFontFamily.Source, resolved.Source);
        });
    }

    [Fact]
    public void TranslationSurface_AppliesBorderAndWindowShadowIndependently()
    {
        RunOnSta(() =>
        {
            var configuration = new ChatWindowConfiguration
            {
                TranslationBorderEnabled = true,
                TranslationBorderColor = Colors.Orange,
                WindowShadowEnabled = false
            };
            var surface = new Border();

            TranslationSurfaceStyle.Apply(surface, configuration);

            Assert.Equal(new Thickness(1), surface.BorderThickness);
            Assert.Equal(Colors.Orange, ((SolidColorBrush)surface.BorderBrush).Color);
            Assert.Null(surface.Effect);

            configuration.TranslationBorderEnabled = false;
            configuration.WindowShadowEnabled = true;
            configuration.WindowShadowOpacity = 25;
            configuration.WindowShadowBlur = 9;
            TranslationSurfaceStyle.Apply(surface, configuration);

            Assert.Equal(new Thickness(0), surface.BorderThickness);
            var shadow = Assert.IsType<DropShadowEffect>(surface.Effect);
            Assert.Equal(0.25, shadow.Opacity);
            Assert.Equal(9, shadow.BlurRadius);
        });
    }

    [Fact]
    public void TranslationSurface_AppliesConfiguredCornerRadiusAndUniformTextPadding()
    {
        RunOnSta(() =>
        {
            var configuration = new ChatWindowConfiguration
            {
                TranslationRoundedCornersEnabled = true,
                TranslationCornerRadius = 12,
                TranslationPadding = 24
            };
            var surface = new Border();
            var text = new RichTextBox();
            text.Measure(new Size(200, 100));
            text.Arrange(new Rect(0, 0, 200, 100));

            TranslationSurfaceStyle.Apply(surface, configuration);
            TranslationSurfaceStyle.ApplyTextPadding(text, configuration);
            TranslationSurfaceStyle.ApplyTextClip(text, configuration);

            Assert.Equal(new CornerRadius(12), surface.CornerRadius);
            Assert.Equal(new Thickness(24), text.Padding);
            var clip = Assert.IsType<RectangleGeometry>(text.Clip);
            Assert.Equal(new Rect(0, 0, text.ActualWidth, text.ActualHeight), clip.Rect);
            Assert.Equal(12, clip.RadiusX);
            Assert.Equal(12, clip.RadiusY);

            configuration.TranslationRoundedCornersEnabled = false;
            TranslationSurfaceStyle.Apply(surface, configuration);
            TranslationSurfaceStyle.ApplyTextClip(text, configuration);
            Assert.Equal(new CornerRadius(0), surface.CornerRadius);
            Assert.Null(text.Clip);
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (exception != null)
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }
    }

    private static int GetRenderedTranslationSpacing(bool textShadowEnabled, int lineSpacing, int blur)
    {
        var spacing = -1;
        RunOnSta(() =>
        {
            const int width = 320;
            const int height = 160;
            const int backgroundShade = 64;
            const int minimumPixelDeviation = 4;
            var configuration = new ChatWindowConfiguration
            {
                TextShadowEnabled = textShadowEnabled,
                TextShadowOpacity = 60,
                TextShadowBlur = blur,
                FontColor = Colors.White,
                FontSize = 15,
                FontBold = true,
                LineSpacing = lineSpacing,
                TextAlignment = TextAlignment.Left
            };
            var document = new FlowDocument
            {
                PagePadding = new Thickness(0),
                PageWidth = width,
                ColumnWidth = width
            };
            var style = new Run { FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            document.Blocks.Add(ChatTextBlockFactory.Create("Spacing sample", TextTypes.Translation, style,
                configuration, width, configuration.LineSpacing, TextAlignment.Left));
            document.Blocks.Add(ChatTextBlockFactory.Create("Spacing sample", TextTypes.Translation, style,
                configuration, width, configuration.LineSpacing, TextAlignment.Left));

            var chat = new RichTextBox
            {
                Width = width,
                Height = height,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Color.FromRgb(backgroundShade, backgroundShade, backgroundShade)),
                IsReadOnly = true,
                IsUndoEnabled = false,
                Document = document
            };
            chat.Measure(new Size(width, height));
            chat.Arrange(new Rect(0, 0, width, height));
            chat.UpdateLayout();

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(chat);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);

            var occupiedRows = new List<int>();
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var pixel = (y * width + x) * 4;
                    if (pixels[pixel + 3] > 0 && (Math.Abs(pixels[pixel] - backgroundShade) > minimumPixelDeviation
                        || Math.Abs(pixels[pixel + 1] - backgroundShade) > minimumPixelDeviation
                        || Math.Abs(pixels[pixel + 2] - backgroundShade) > minimumPixelDeviation))
                    {
                        occupiedRows.Add(y);
                        break;
                    }
                }
            }

            var groups = new List<(int Start, int End)>();
            foreach (var row in occupiedRows.Distinct().Order())
            {
                if (groups.Count == 0 || row > groups[^1].End + 1)
                {
                    groups.Add((row, row));
                }
                else
                {
                    groups[^1] = (groups[^1].Start, row);
                }
            }

            Assert.Equal(2, groups.Count);
            spacing = groups[1].Start - groups[0].End - 1;
        });

        return spacing;
    }
}
