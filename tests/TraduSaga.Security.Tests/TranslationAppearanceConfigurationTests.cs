using System;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TraduSaga.Configuration;
using TraduSaga.Infrastructure;
using TraduSaga.MVVM.Views;

namespace TraduSaga.Security.Tests;

public class TranslationAppearanceConfigurationTests
{
    [Fact]
    public void NewConfiguration_PreservesCurrentAppearanceByDefault()
    {
        var configuration = new ChatWindowConfiguration();

        Assert.False(configuration.TranslationBorderEnabled);
        Assert.False(configuration.WindowShadowEnabled);
        Assert.False(configuration.TextShadowEnabled);
        Assert.Equal(SystemFonts.MessageFontFamily.Source, configuration.TranslationFontFamily);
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
            Assert.Equal(new Thickness(0, 0, 0, 21), container.Margin);

            configuration.TextShadowBlur = 3;
            TranslationHistoryStyler.Apply(new FlowDocument { Blocks = { block } }, new Run(), configuration,
                400, 14, TextAlignment.Left);
            Assert.Equal(new Thickness(0, 0, 0, 17), container.Margin);
        });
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
            Assert.Equal(new Thickness(0, 0, 0,
                configuration.LineSpacing + configuration.TextShadowBlur), shadowedTranslation.Margin);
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
}
