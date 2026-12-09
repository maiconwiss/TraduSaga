using System.Windows.Documents;
using TraduSaga.Configuration;

namespace TraduSaga.MVVM.Views
{
    internal sealed class TranslationRun : Run
    {
        public TranslationRun(string text, Run style, ChatWindowConfiguration configuration) : base(text)
        {
            Background = style.Background;
            FontStyle = style.FontStyle;
            Foreground = style.Foreground;
            ApplyConfiguration(configuration);
        }

        public void ApplyConfiguration(ChatWindowConfiguration configuration)
        {
            FontFamily = TranslationTextBlock.ResolveFontFamily(configuration.TranslationFontFamily);
            FontSize = configuration.FontSize;
            FontWeight = configuration.FontBold ? System.Windows.FontWeights.Bold : System.Windows.FontWeights.Normal;
        }
    }
}
