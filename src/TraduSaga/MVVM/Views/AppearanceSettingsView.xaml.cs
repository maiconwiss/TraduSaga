using System.Windows.Controls;
using TraduSaga.Utils;

namespace TraduSaga.MVVM.Views
{
    /// <summary>
    /// Interaction logic for AppearanceSettingsView.xaml
    /// </summary>
    public partial class AppearanceSettingsView : UserControl
    {
        public AppearanceSettingsView()
        {
            InitializeComponent();
        }

        private void btnWidowColor_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            colorSelector.Caption = LocalizationManager.GetValue("Str.AppearanceSettings.WindowColorPanelCaption");
        }

        private void btnFontColor_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            colorSelector.Caption = LocalizationManager.GetValue("Str.AppearanceSettings.FontColorPanelCaption");
        }

        private void btnBorderColor_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            colorSelector.Caption = LocalizationManager.GetValue("Str.AppearanceSettings.BorderColor");
        }
    }
}
