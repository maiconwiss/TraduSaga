using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Documents;
using TraduSaga.Configuration;
using TraduSaga.Infrastructure;

namespace TraduSaga.MVVM.Views
{
    internal static class TranslationHistoryStyler
    {
        public static void Apply(FlowDocument document, Run translationStyle, ChatWindowConfiguration configuration,
            double translationWidth, double defaultLineHeight, TextAlignment defaultTextAlignment)
        {
            foreach (var block in document.Blocks.ToList())
            {
                if (block is BlockUIContainer { Child: TranslationTextBlock textBlock })
                {
                    if (!configuration.TextShadowEnabled)
                    {
                        ReplaceBlock(document, block, ChatTextBlockFactory.Create(textBlock.Text,
                            TextTypes.Translation, translationStyle, configuration, translationWidth,
                            textBlock.LineHeight, textBlock.TextAlignment));
                    }
                    else
                    {
                        textBlock.Width = translationWidth;
                        textBlock.ApplyConfiguration(configuration);
                        ((BlockUIContainer)block).Margin = new Thickness(0, 0, 0,
                            configuration.LineSpacing + configuration.TextShadowBlur);
                    }

                    continue;
                }

                if (block is not Paragraph paragraph)
                {
                    continue;
                }

                var translationRuns = paragraph.Inlines.OfType<TranslationRun>().ToList();
                if (translationRuns.Count == 0)
                {
                    continue;
                }

                if (configuration.TextShadowEnabled)
                {
                    var text = GetTranslationText(paragraph);
                    ReplaceBlock(document, block, ChatTextBlockFactory.Create(text, TextTypes.Translation,
                        translationStyle, configuration, translationWidth, paragraph.LineHeight,
                        paragraph.TextAlignment));
                }
                else
                {
                    paragraph.LineHeight = defaultLineHeight;
                    paragraph.TextAlignment = defaultTextAlignment;
                    foreach (var translationRun in translationRuns)
                    {
                        translationRun.ApplyConfiguration(configuration);
                    }
                }
            }
        }

        private static string GetTranslationText(Paragraph paragraph)
        {
            var text = new StringBuilder();
            foreach (var inline in paragraph.Inlines)
            {
                if (inline is TranslationRun translationRun)
                {
                    text.Append(translationRun.Text);
                }
                else if (inline is LineBreak)
                {
                    text.Append('\n');
                }
            }

            return text.ToString();
        }

        private static void ReplaceBlock(FlowDocument document, Block current, Block replacement)
        {
            if (replacement == null)
            {
                return;
            }

            document.Blocks.InsertBefore(current, replacement);
            document.Blocks.Remove(current);
        }
    }
}
