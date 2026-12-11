using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using TraduSaga.Configuration;
using TraduSaga.Infrastructure;
using TraduSaga.MVVM.Models;
using TraduSaga.MVVM.ViewModels;
using TraduSaga.Services;
using TraduSaga.Utils;

namespace TraduSaga.MVVM.Views
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class ChatWindowView : Window
    {
        [DllImport("user32.dll")]
        private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

        private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
        private bool _restoringGeometry;
        private ChatWindowConfiguration _configuration;

        public ChatWindowView()
        {
            InitializeComponent();
        }

        private void ModelOnChatFirstItemsRemoved(object sender, ChatFirstItemsRemovedEventArgs e)
        {
            RemoveFirstTextBlocks(e.NumberRemoved);
        }

        private void ModelOnChatItemAdded(object sender, ChatItemAddedEventArgs e)
        {
            AppendTextBlock(e.Text, e.TextType);
        }

        private void RemoveFirstTextBlocks(int numberBlocks)
        {
            var blocksCollection = rtbChat.Document.Blocks;
            var toDelete = Math.Min(numberBlocks, blocksCollection.Count);
            for (var i = 0; i < toDelete; i++)
            {
                blocksCollection.Remove(blocksCollection.FirstBlock);
            }
        }

        private void AppendTextBlock(string text, TextTypes textType)
        {
            var translationWidth = textType == TextTypes.Translation && _configuration.TextShadowEnabled
                ? GetTranslationTextWidth()
                : 0;
            var block = ChatTextBlockFactory.Create(text, textType, GetRunInstance(textType), _configuration,
                translationWidth, fontTextBlockInstance.LineHeight, fontTextBlockInstance.TextAlignment);
            if (block == null)
            {
                return;
            }

            rtbChat.CaretPosition = rtbChat.CaretPosition.DocumentEnd;
            rtbChat.Document.Blocks.Add(block);

            rtbChat.ScrollToEnd();
        }

        private void rtbChat_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                this.DragMove();
            }
        }

        private void Window_Activated(object sender, EventArgs e)
        {
            this.Topmost = true;
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            if (!ScreenColorSamplingSession.ShouldReactivateChatWindow)
            {
                return;
            }

            this.Topmost = true;
            this.Activate();
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            var viewModel = DataContext as ChatWindowViewModel;

            RestoreWindowGeometry(viewModel.Model.WindowGeometry);

            viewModel.Model.ChatItemAdded += ModelOnChatItemAdded;
            viewModel.Model.ChatFirstItemsRemoved += ModelOnChatFirstItemsRemoved;
            _configuration = viewModel.Model.Configuration;
            _configuration.ExcludeFromCaptueChanged += Configuration_ExcludeFromCaptueChanged;
            _configuration.PropertyChanged += ConfigurationOnPropertyChanged;
            Closed += ChatWindowView_Closed;
            UpdateTranslationSurface();

            ExcludeFromCapture(viewModel.Model.Configuration.ExcludeFromCaptue);
        }

        private void ChatWindowView_Closed(object sender, EventArgs e)
        {
            if (_configuration != null)
            {
                _configuration.ExcludeFromCaptueChanged -= Configuration_ExcludeFromCaptueChanged;
                _configuration.PropertyChanged -= ConfigurationOnPropertyChanged;
            }
        }

        private void ConfigurationOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChatWindowConfiguration.BackgroundColor)
                || e.PropertyName == nameof(ChatWindowConfiguration.BackgroundOpacity)
                || e.PropertyName == nameof(ChatWindowConfiguration.TranslationBorderEnabled)
                || e.PropertyName == nameof(ChatWindowConfiguration.TranslationBorderColor)
                || e.PropertyName == nameof(ChatWindowConfiguration.TranslationRoundedCornersEnabled)
                || e.PropertyName == nameof(ChatWindowConfiguration.TranslationCornerRadius)
                || e.PropertyName == nameof(ChatWindowConfiguration.TranslationPadding)
                || e.PropertyName == nameof(ChatWindowConfiguration.WindowShadowEnabled)
                || e.PropertyName == nameof(ChatWindowConfiguration.WindowShadowOpacity)
                || e.PropertyName == nameof(ChatWindowConfiguration.WindowShadowBlur))
            {
                UpdateTranslationSurface();
            }

            if (e.PropertyName == nameof(ChatWindowConfiguration.FontSize)
                || e.PropertyName == nameof(ChatWindowConfiguration.FontBold)
                || e.PropertyName == nameof(ChatWindowConfiguration.FontColor)
                || e.PropertyName == nameof(ChatWindowConfiguration.TextAlignment)
                || e.PropertyName == nameof(ChatWindowConfiguration.LineSpacing)
                || e.PropertyName == nameof(ChatWindowConfiguration.TranslationFontFamily)
                || e.PropertyName == nameof(ChatWindowConfiguration.TranslationPadding)
                || e.PropertyName == nameof(ChatWindowConfiguration.TextShadowEnabled)
                || e.PropertyName == nameof(ChatWindowConfiguration.TextShadowOpacity)
                || e.PropertyName == nameof(ChatWindowConfiguration.TextShadowBlur))
            {
                UpdateTranslationBlocks();
            }
        }

        private void UpdateTranslationSurface()
        {
            TranslationSurfaceStyle.Apply(TranslationSurface, _configuration);
            rtbChat.Margin = TranslationSurface.Margin;
            TranslationSurfaceStyle.ApplyTextPadding(rtbChat, _configuration);
            TranslationSurfaceStyle.ApplyTextClip(rtbChat, _configuration);
        }

        private double GetTranslationTextWidth()
        {
            return Math.Max(0, rtbChat.ActualWidth - rtbChat.Padding.Left - rtbChat.Padding.Right);
        }

        private void UpdateTranslationBlocks()
        {
            TranslationHistoryStyler.Apply(rtbChat.Document, GetRunInstance(TextTypes.Translation), _configuration,
                GetTranslationTextWidth(), fontTextBlockInstance.LineHeight, fontTextBlockInstance.TextAlignment);
        }

        private void rtbChat_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateTranslationBlockWidths();
        }

        private void UpdateTranslationBlockWidths()
        {
            foreach (var translationBlock in rtbChat.Document.Blocks
                .OfType<BlockUIContainer>()
                .Select(block => block.Child)
                .OfType<TranslationTextBlock>())
            {
                translationBlock.MaxWidth = GetTranslationTextWidth();
            }
        }

        private void RestoreWindowGeometry(TranslationWindowGeometry geometry)
        {
            var bounds = WindowGeometryPolicy.Restore(
                geometry.Left,
                geometry.Top,
                geometry.Width,
                geometry.Height,
                WindowGeometryPolicy.GetMonitorWorkAreas(),
                Width,
                Height);

            _restoringGeometry = true;
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;
            _restoringGeometry = false;

            geometry.Left = Left;
            geometry.Top = Top;
            geometry.Width = Width;
            geometry.Height = Height;
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            SaveWindowGeometry();
            if (_configuration != null)
            {
                TranslationSurfaceStyle.ApplyTextClip(rtbChat, _configuration);
            }
            UpdateTranslationBlockWidths();
        }

        private void Window_LocationChanged(object sender, EventArgs e)
        {
            SaveWindowGeometry();
        }

        private void SaveWindowGeometry(TranslationWindowGeometry geometry = null)
        {
            if (_restoringGeometry || WindowState != WindowState.Normal || !IsLoaded)
            {
                return;
            }

            geometry ??= (DataContext as ChatWindowViewModel)?.Model.WindowGeometry;
            if (geometry == null || double.IsNaN(Left) || double.IsInfinity(Left)
                || double.IsNaN(Top) || double.IsInfinity(Top)
                || double.IsNaN(ActualWidth) || double.IsInfinity(ActualWidth) || ActualWidth <= 0
                || double.IsNaN(ActualHeight) || double.IsInfinity(ActualHeight) || ActualHeight <= 0)
            {
                return;
            }

            geometry.Left = Left;
            geometry.Top = Top;
            geometry.Width = ActualWidth;
            geometry.Height = ActualHeight;
        }

        private void Configuration_ExcludeFromCaptueChanged(object sender, EventArgs e)
        {
            if (sender is ChatWindowConfiguration config)
            {
                bool exclude = config.ExcludeFromCaptue;
                ExcludeFromCapture(exclude);
            }
        }

        // Delay setting display affinity until window handle is created
        // Exclude ChatWindow to be captured in screenshot
        // Requires build 10.0.19041
        private void ExcludeFromCapture(bool exclude)
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;

            if (exclude)
                SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
            else
                SetWindowDisplayAffinity(hwnd, 0); // allow capture
        }

        private Run GetRunInstance(TextTypes textType)
        {
            return textType switch
            {
                TextTypes.Info => fontRunInfoInstance,
                TextTypes.Error => fontRunErrorInstance,
                _ => fontRunInstance,
            };
        }
    }
}
