using System;

namespace TraduSaga.Processing.Interfaces
{
    public sealed class DialogueOrderEventArgs : EventArgs
    {
        public DialogueOrderEventArgs(long translationOrder)
        {
            TranslationOrder = translationOrder;
        }

        public long TranslationOrder { get; }
    }
}
