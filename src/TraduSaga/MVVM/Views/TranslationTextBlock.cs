using System.Collections.Generic;
using System.Linq;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TraduSaga.Configuration;

namespace TraduSaga.MVVM.Views
{
    internal sealed class TranslationTextBlock : TextBlock
    {
        private static readonly IReadOnlyDictionary<string, FontFamily> InstalledFontFamilies = Fonts.SystemFontFamilies
            .GroupBy(font => font.Source, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        public TranslationTextBlock(string text, ChatWindowConfiguration configuration)
        {
            Text = text;
            TextWrapping = System.Windows.TextWrapping.Wrap;
            ApplyConfiguration(configuration);
        }

        public void ApplyConfiguration(ChatWindowConfiguration configuration)
        {
            FontFamily = ResolveFontFamily(configuration.TranslationFontFamily);
            FontSize = configuration.FontSize;
            FontWeight = configuration.FontBold ? System.Windows.FontWeights.Bold : System.Windows.FontWeights.Normal;
            Foreground = new SolidColorBrush(configuration.FontColor);
            TextAlignment = configuration.TextAlignment;
            LineHeight = configuration.LineSpacing;
            Effect = configuration.TextShadowEnabled
                ? new DropShadowEffect
                {
                    BlurRadius = configuration.TextShadowBlur,
                    Color = Colors.Black,
                    Opacity = configuration.TextShadowOpacity / 100,
                    ShadowDepth = 0
                }
                : null;
        }

        internal static FontFamily ResolveFontFamily(string source)
        {
            if (source != null && InstalledFontFamilies.TryGetValue(source, out var font))
            {
                return font;
            }

            return SystemFonts.MessageFontFamily;
        }
    }
}
