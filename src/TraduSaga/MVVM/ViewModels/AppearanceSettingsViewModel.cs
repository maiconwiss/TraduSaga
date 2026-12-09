using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Toolkit.Mvvm.Input;
using TraduSaga.Configuration;
using TraduSaga.MVVM.Common;
using TraduSaga.MVVM.Models;
using TraduSaga.Services;
using TraduSaga.Utils;
using RelayCommand = Microsoft.Toolkit.Mvvm.Input.RelayCommand;

namespace TraduSaga.MVVM.ViewModels
{
    public sealed class AppearanceSettingsViewModel : BindableBase, IAdditionalPanelController, IDisposable
    {
        public event EventHandler<bool> PanelStateIsChanged;

        public ChatWindowConfiguration Model
        {
            get => _model;
            set => SetProperty(ref _model, value);
        }

        public IList<DisplayAlignment> AvailableAlignments { get; set; }

        public IList<string> AvailableFontFamilies { get; }

        public bool ColorPickerIsOpened
        {
            get => _colorPickerIsOpened;
            set
            {
                SetProperty(ref _colorPickerIsOpened, value);
                PanelStateIsChanged?.Invoke(this, value);
            }
        }

        public bool IsBackgroundColorSelection
        {
            get => _isBackgroundColorSelection;
            private set => SetProperty(ref _isBackgroundColorSelection, value);
        }

        public Color SelectedColor
        {
            get => _selectedColor;
            set => SetProperty(ref _selectedColor, value);
        }

        public ICommand ChangeBackColorClickedCommand => new RelayCommand<Control>(OnChangeBackColorClicked);
        public ICommand ChangeFontColorClickedCommand => new RelayCommand<Control>(OnChangeFontColorClicked);
        public ICommand ChangeBorderColorClickedCommand => new RelayCommand<Control>(OnChangeBorderColorClicked);
        public ICommand SendTestTextCommand => new RelayCommand(OnSendTestTextCommand);
        public ICommand ColorIsPickedCommand => new RelayCommand<bool>(OnColorPickedCommand);

        private ChatWindowConfiguration _model;
       
        private Action<ChatWindowConfiguration, Color> _newColorSetter;
        private string _additionalPanelTriggerName;
        private bool _colorPickerIsOpened;
        private bool _isBackgroundColorSelection;
        private Color _selectedColor;

        private readonly ChatUITextMediator _chatMediator;
        public AppearanceSettingsViewModel(ChatWindowConfiguration model, ChatUITextMediator chatMediator)
        {
            this.Model = model;
            this._chatMediator = chatMediator;
            AvailableFontFamilies = new ObservableCollection<string>(Fonts.SystemFontFamilies
                .Select(font => font.Source)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase));
            if (!AvailableFontFamilies.Any(font => string.Equals(font, Model.TranslationFontFamily,
                StringComparison.OrdinalIgnoreCase)))
            {
                Model.TranslationFontFamily = SystemFonts.MessageFontFamily.Source;
            }
            this.AvailableAlignments = Enum.GetValues<TextAlignment>()
                .Select(alignment => new DisplayAlignment(alignment, GetDisplayAlignmentText(alignment)))
                .ToList();
        }

        private string GetDisplayAlignmentText(TextAlignment alignment)
        {
            return LocalizationManager.GetValue($"Str.AppearanceSettings.{alignment}", false,
                OnLocalizedValueChanged, this);
        }

        private void OnChangeBackColorClicked(Control sender)
        {
            OnChangeColorClicked(sender, (model, color) => model.BackgroundColor = color, Model.BackgroundColor, true);
        }

        private void OnChangeFontColorClicked(Control sender)
        {
            OnChangeColorClicked(sender, (model, color) => model.FontColor = color, Model.FontColor, false);
        }

        private void OnChangeBorderColorClicked(Control sender)
        {
            OnChangeColorClicked(sender, (model, color) => model.TranslationBorderColor = color,
                Model.TranslationBorderColor, false);
        }

        private void OnSendTestTextCommand()
        {
            _chatMediator.SendText($"Translated test text was sent", true);
        }

        private void OnColorPickedCommand(bool applyColor)
        {
            ClosePanel();
            if (applyColor)
            {
                _newColorSetter.Invoke(Model, SelectedColor);
            }

            SelectedColor = default(Color);
        }

        private void OnChangeColorClicked(Control sender, Action<ChatWindowConfiguration, Color> newColorSetter, Color currentColor, bool isBackgroundColor)
        {
            IsBackgroundColorSelection = isBackgroundColor;
            OpenCloseColorPanel(sender.Name);

            _newColorSetter = newColorSetter;
            SelectedColor = currentColor;
        }

        private void OpenCloseColorPanel(string triggerControlName)
        {
            var toOpen = _additionalPanelTriggerName != triggerControlName;
            _additionalPanelTriggerName = toOpen ? triggerControlName : null;
            ColorPickerIsOpened = toOpen;
        }

        public void ClosePanel()
        {
            _additionalPanelTriggerName = null;
            ColorPickerIsOpened = false;
            IsBackgroundColorSelection = false;
        }

        private void OnLocalizedValueChanged(string key, string oldValue)
        {
            var availableAlignment = AvailableAlignments.First(alig => alig.DisplayText == oldValue);
            availableAlignment.DisplayText = LocalizationManager.GetValue(key, false, OnLocalizedValueChanged, this);
        }

        public void Dispose()
        {
            LocalizationManager.ReleaseChangedValuesCallbacks(this);
        }
    }
}
