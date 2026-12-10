using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TraduSaga.Configuration;

namespace TraduSaga.MVVM.Views
{
    internal static class TranslationSurfaceStyle
    {
        public static void Apply(Border surface, ChatWindowConfiguration configuration)
        {
            surface.BorderBrush = new SolidColorBrush(configuration.TranslationBorderColor);
            surface.BorderThickness = configuration.TranslationBorderEnabled
                ? new Thickness(1)
                : new Thickness(0);
            surface.CornerRadius = new CornerRadius(0);
            surface.Margin = configuration.WindowShadowEnabled
                ? new Thickness(32)
                : new Thickness(0);
            surface.Background = new SolidColorBrush(configuration.BackgroundColor)
            {
                Opacity = configuration.BackgroundOpacity
            };
            surface.Effect = configuration.WindowShadowEnabled
                ? new DropShadowEffect
                {
                    BlurRadius = configuration.WindowShadowBlur,
                    Color = Colors.Black,
                    Opacity = configuration.WindowShadowOpacity / 100,
                    ShadowDepth = 0
                }
                : null;
        }
    }
}
