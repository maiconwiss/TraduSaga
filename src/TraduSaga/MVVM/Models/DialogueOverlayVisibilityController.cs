using System;

namespace TraduSaga.MVVM.Models
{
    internal sealed class DialogueOverlayVisibilityController
    {
        public bool IsVisible { get; private set; } = true;

        private bool _manualOverride;
        private bool _noDialogueConfirmed;
        private bool _awaitingConfirmedDialogueAfterAbsence;
        private long _lastOrderAtAbsence;
        private long _latestConfirmedDialogueOrder;

        public void ObserveNoDialogue(bool autoHideEnabled, long latestTranslationOrder)
        {
            _noDialogueConfirmed = true;
            _awaitingConfirmedDialogueAfterAbsence = true;
            _lastOrderAtAbsence = latestTranslationOrder;
            if (autoHideEnabled && !_manualOverride)
            {
                IsVisible = false;
            }
        }

        public void ObserveDialogue()
        {
            _noDialogueConfirmed = false;
        }

        public void ConfirmDialogue(long translationOrder)
        {
            _noDialogueConfirmed = false;
            _awaitingConfirmedDialogueAfterAbsence = false;
            _manualOverride = false;
            _latestConfirmedDialogueOrder = Math.Max(_latestConfirmedDialogueOrder, translationOrder);
        }

        public void ObserveUnknown()
        {
            _noDialogueConfirmed = false;
        }

        public void ToggleManually(bool autoHideEnabled)
        {
            IsVisible = !IsVisible;
            _manualOverride = autoHideEnabled;
        }

        public void ApplyVisibilityShortcut(bool autoHideEnabled, Action onShow, Action onHide)
        {
            ToggleManually(autoHideEnabled);
            if (autoHideEnabled)
            {
                return;
            }

            if (IsVisible)
            {
                onShow();
            }
            else
            {
                onHide();
            }
        }

        public void AutoHideSettingChanged(bool autoHideEnabled)
        {
            if (!autoHideEnabled)
            {
                if (_noDialogueConfirmed && !_manualOverride && !IsVisible)
                {
                    IsVisible = true;
                }

                _manualOverride = false;
                return;
            }

            if (_noDialogueConfirmed && !_manualOverride)
            {
                IsVisible = false;
            }
        }

        public void TranslationPublished(bool autoHideEnabled, long? translationOrder)
        {
            if (!autoHideEnabled)
            {
                return;
            }

            if (translationOrder.HasValue
                && (_awaitingConfirmedDialogueAfterAbsence
                    || translationOrder.Value <= _lastOrderAtAbsence
                    || translationOrder.Value < _latestConfirmedDialogueOrder))
            {
                return;
            }

            IsVisible = true;
            _manualOverride = false;
            _noDialogueConfirmed = false;
        }

        public void SetVisibility(bool isVisible)
        {
            IsVisible = isVisible;
        }

        public void HideForTranslationStop(bool autoHideEnabled)
        {
            if (autoHideEnabled)
            {
                IsVisible = false;
            }
        }
    }
}
