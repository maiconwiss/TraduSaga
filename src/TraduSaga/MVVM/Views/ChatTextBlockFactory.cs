using System;
using System.Windows;
using System.Windows.Documents;
using TraduSaga.Configuration;
using TraduSaga.Infrastructure;
using TraduSaga.Utils;

namespace TraduSaga.MVVM.Views
{
    internal static class ChatTextBlockFactory
    {
        private const int BaseTextShadowSpacingCompensation = 2;
        private const int BlurPixelsPerCompensationPixel = 5;

        internal static Thickness GetTextShadowMargin(ChatWindowConfiguration configuration)
        {
            var shadowCompensation = configuration.TextShadowBlur > 0
                && (configuration.LineSpacing > configuration.FontSize || configuration.TextShadowBlur >= 5)
                    ? BaseTextShadowSpacingCompensation
                        + ((configuration.TextShadowBlur + BlurPixelsPerCompensationPixel - 1)
                            / BlurPixelsPerCompensationPixel)
                    : 0;
            return new Thickness(0, 0, 0, configuration.LineSpacing + shadowCompensation);
        }

        public static Block Create(string text, TextTypes textType, Run style, ChatWindowConfiguration configuration,
            double translationWidth, double lineHeight, TextAlignment textAlignment)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            if (textType == TextTypes.Translation && configuration.TextShadowEnabled)
            {
                var translationBlock = new TranslationTextBlock(text, configuration)
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    MaxWidth = translationWidth
                };
                return new BlockUIContainer(translationBlock)
                {
                    Margin = GetTextShadowMargin(configuration)
                };
            }

            var paragraph = new Paragraph { LineHeight = lineHeight, TextAlignment = textAlignment };
            var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (var index = 0; index < lines.Length; index++)
            {
                if (index > 0)
                {
                    paragraph.Inlines.Add(new LineBreak());
                }

                if (textType == TextTypes.Translation)
                {
                    paragraph.Inlines.Add(new TranslationRun(lines[index], style, configuration));
                }
                else
                {
                    paragraph.Inlines.Add(style.Clone(lines[index]));
                }
            }

            return paragraph;
        }
    }
}
