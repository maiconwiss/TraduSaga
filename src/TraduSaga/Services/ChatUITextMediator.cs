using System;
using TraduSaga.Infrastructure;
using TraduSaga.Processing.Interfaces;
using TraduSaga.Utils;

namespace TraduSaga.Services
{
    public class ChatUITextMediator : IChatTextMediator
    {
        public event EventHandler<TranslatedEventArgs> TextRaised;
        public event EventHandler ClearTextsRaised; 
        public event EventHandler<TranslatedWithOriginalEventArgs> TextWithOriginalRaised;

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
