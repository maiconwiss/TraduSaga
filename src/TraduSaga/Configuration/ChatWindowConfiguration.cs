using System;
using System.Windows;
using System.Windows.Media;
using TraduSaga.MVVM.Models;
using TraduSaga.Processing.Configuration;
using TraduSaga.Utils;

namespace TraduSaga.Configuration
{
    public class ChatWindowConfiguration : BindableBase
    {
        public event EventHandler ExcludeFromCaptueChanged;

        public Color BackgroundColor
        {
            get => _backgroundColor; 
            set
            {
                SetProperty(ref _backgroundColor, value);
            }
        }

        public Color FontColor
        {
            get => _fontColor;
            set
            {
                SetProperty(ref _fontColor, value);
            }
        }

        public Color TranslationBorderColor
        {
            get => _translationBorderColor;
            set => SetProperty(ref _translationBorderColor, value);
        }

        public bool TranslationBorderEnabled
        {
            get => _translationBorderEnabled;
            set => SetProperty(ref _translationBorderEnabled, value);
        }

        public bool AutoHideWhenNoDialogueEnabled
        {
            get => _autoHideWhenNoDialogueEnabled;
            set => SetProperty(ref _autoHideWhenNoDialogueEnabled, value);
        }

        public bool TranslationRoundedCornersEnabled
        {
            get => _translationRoundedCornersEnabled;
            set => SetProperty(ref _translationRoundedCornersEnabled, value);
        }

        public int TranslationCornerRadius
        {
            get => _translationCornerRadius;
            set => SetProperty(ref _translationCornerRadius, Math.Clamp(value, 0, 32));
        }

        public int TranslationPadding
        {
            get => _translationPadding;
            set => SetProperty(ref _translationPadding, Math.Clamp(value, 0, 40));
        }

        public bool WindowShadowEnabled
        {
            get => _windowShadowEnabled;
            set => SetProperty(ref _windowShadowEnabled, value);
        }

        public double WindowShadowOpacity
        {
            get => _windowShadowOpacity;
            set => SetProperty(ref _windowShadowOpacity, Math.Clamp(value, 0, 100));
        }

        public int WindowShadowBlur
        {
            get => _windowShadowBlur;
            set => SetProperty(ref _windowShadowBlur, Math.Clamp(value, 0, 20));
        }

        public bool TextShadowEnabled
        {
            get => _textShadowEnabled;
            set => SetProperty(ref _textShadowEnabled, value);
        }

        public double TextShadowOpacity
        {
            get => _textShadowOpacity;
            set => SetProperty(ref _textShadowOpacity, Math.Clamp(value, 0, 100));
        }

        public int TextShadowBlur
        {
            get => _textShadowBlur;
            set => SetProperty(ref _textShadowBlur, Math.Clamp(value, 0, 20));
        }

        public string TranslationFontFamily
        {
            get => _translationFontFamily;
            set => SetProperty(ref _translationFontFamily, string.IsNullOrWhiteSpace(value)
                ? SystemFonts.MessageFontFamily.Source
                : value);
        }

        public float BackgroundOpacity
        {
            get => _backgroundOpacity;
            set
            {
                SetProperty(ref _backgroundOpacity, value);
            }
        }

        public int FontSize
        {
            get => _fontSize;
            set
            {
                SetProperty(ref _fontSize, value);
            }
        }

        public bool FontBold
        {
            get => _fontBold;
            set
            {
                SetProperty(ref _fontBold, value);
            }
        }

        public bool ExcludeFromCaptue
        {
            get => _excludeFromCaptue;
            set
            {
                SetProperty(ref _excludeFromCaptue, value);
                // Only raise the event if the property actually changed
                ExcludeFromCaptueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public int LineSpacing
        {
            get => _lineSpacing;
            set
            {
                SetProperty(ref _lineSpacing, value);
            }
        }

        public TextAlignment TextAlignment
        {
            get => _textAlignment;
            set
            {
                SetProperty(ref _textAlignment, value);
            }
        }

        [MapInternal]
        public TextProcessingConfiguration TextProcessing
        {
            get => _textProcessing;
            set
            {
                SetProperty(ref _textProcessing, value);
            }
        }

        public static ChatWindowConfiguration Default => new()
        {
            BackgroundColor = Color.FromRgb(0, 0, 0),
            FontColor = Color.FromRgb(255, 255, 255),
            BackgroundOpacity = 0.65f,
            FontSize = 15,
            FontBold = true,
            ExcludeFromCaptue = true,
            LineSpacing = 14,
            TextAlignment = TextAlignment.Left
        };

        private Color _backgroundColor = Color.FromRgb(0, 0, 0);
        private Color _fontColor = Color.FromRgb(255, 255, 255);
        private Color _translationBorderColor = Color.FromRgb(255, 255, 255);
        private bool _translationBorderEnabled;
        private bool _autoHideWhenNoDialogueEnabled = true;
        private bool _translationRoundedCornersEnabled;
        private int _translationCornerRadius = 8;
        private int _translationPadding = 10;
        private bool _windowShadowEnabled;
        private double _windowShadowOpacity = 35;
        private int _windowShadowBlur = 8;
        private bool _textShadowEnabled;
        private double _textShadowOpacity = 60;
        private int _textShadowBlur = 2;
        private string _translationFontFamily = SystemFonts.MessageFontFamily.Source;
        private float _backgroundOpacity = 0.65f;
        private int _fontSize = 15;
        private bool _fontBold = true;
        private bool _excludeFromCaptue = true;
        private int _lineSpacing = 14;
        private TextProcessingConfiguration _textProcessing = TextProcessingConfiguration.Default;
        private TextAlignment _textAlignment;
    }
}
