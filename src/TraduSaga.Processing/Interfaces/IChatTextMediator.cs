using System;
using TraduSaga.Infrastructure;

namespace TraduSaga.Processing.Interfaces
{
    public interface IChatTextMediator
    {
        event EventHandler DialogueObserved;

        event EventHandler<DialogueOrderEventArgs> DialogueConfirmed;

        event EventHandler<DialogueOrderEventArgs> NoDialogueConfirmed;

        event EventHandler DialogueDetectionUnavailable;

        void NotifyDialogueObserved();

        void NotifyDialogueConfirmed(long translationOrder);

        void NotifyNoDialogueConfirmed(long latestTranslationOrder);

        void NotifyDialogueDetectionUnavailable();

        void SendText(string text, bool successful);

        void SendTranslation(string text, long order);

        void SendText(string text, TextTypes textType);

        void ClearTexts();

        // New: send original + translated
        void SendText(string original, string translated);
    }
}
