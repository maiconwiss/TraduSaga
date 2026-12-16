using System;
using TraduSaga.Infrastructure;
using TraduSaga.Processing.Interfaces;
using TraduSaga.Utils;

namespace TraduSaga.Services
{
    public class ChatUITextMediator : IChatTextMediator
    {
        public event EventHandler DialogueObserved;
        public event EventHandler<DialogueOrderEventArgs> DialogueConfirmed;
        public event EventHandler<DialogueOrderEventArgs> NoDialogueConfirmed;
        public event EventHandler DialogueDetectionUnavailable;
        public event EventHandler<TranslatedEventArgs> TextRaised;
        public event EventHandler ClearTextsRaised; 
        public event EventHandler<TranslatedWithOriginalEventArgs> TextWithOriginalRaised;

        public void NotifyDialogueObserved()
        {
            DialogueObserved?.RaiseOnUIThread(this);
        }

        public void NotifyDialogueConfirmed(long translationOrder)
        {
            DialogueConfirmed?.RaiseOnUIThread(this, new DialogueOrderEventArgs(translationOrder));
        }

        public void NotifyNoDialogueConfirmed(long latestTranslationOrder)
        {
            NoDialogueConfirmed?.RaiseOnUIThread(this, new DialogueOrderEventArgs(latestTranslationOrder));
        }

        public void NotifyDialogueDetectionUnavailable()
        {
            DialogueDetectionUnavailable?.RaiseOnUIThread(this);
        }

        public void SendText(string text, bool successful)
        {
            TextRaised?.RaiseOnUIThread(this, new TranslatedEventArgs(text, successful ? TextTypes.Translation : TextTypes.Error));
        }

        public void SendTranslation(string text, long order)
        {
            TextRaised?.RaiseOnUIThread(this, new TranslatedEventArgs(text, TextTypes.Translation) { Order = order });
        }

        public void SendText(string text, TextTypes textType)
        {
            TextRaised?.RaiseOnUIThread(this, new TranslatedEventArgs(text, textType));
        }

        public void ClearTexts()
        {
            ClearTextsRaised?.RaiseOnUIThread(this);
        }

        public void SendText(string original, string translated)
        {
            TextWithOriginalRaised?.RaiseOnUIThread(this, new TranslatedWithOriginalEventArgs(original, translated, TextTypes.Translation));
        }
    }
}
