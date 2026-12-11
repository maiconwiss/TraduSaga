using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TraduSaga.Configuration;

namespace TraduSaga.MVVM.Views
{
    internal static class TranslationSurfaceStyle
    {
        public static void ApplyTextPadding(RichTextBox text, ChatWindowConfiguration configuration)
        {
            text.Padding = new Thickness(configuration.TranslationPadding);
        }

        public static void ApplyTextClip(RichTextBox text, ChatWindowConfiguration configuration)
        {
            if (!configuration.TranslationRoundedCornersEnabled)
            {
                text.Clip = null;
                return;
            }

            var radius = Math.Min(configuration.TranslationCornerRadius,
                Math.Min(text.ActualWidth, text.ActualHeight) / 2);
            text.Clip = new RectangleGeometry(new Rect(0, 0, text.ActualWidth, text.ActualHeight), radius, radius);
        }

        public static void Apply(Border surface, ChatWindowConfiguration configuration)
        {
            surface.BorderBrush = new SolidColorBrush(configuration.TranslationBorderColor);
            surface.BorderThickness = configuration.TranslationBorderEnabled
                ? new Thickness(1)
                : new Thickness(0);
            surface.CornerRadius = new CornerRadius(configuration.TranslationRoundedCornersEnabled
                ? configuration.TranslationCornerRadius
                : 0);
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
