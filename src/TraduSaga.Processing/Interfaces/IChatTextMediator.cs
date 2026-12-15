using TraduSaga.Infrastructure;

namespace TraduSaga.Processing.Interfaces
{
    public interface IChatTextMediator
    {
        void SendText(string text, bool successful);

        void SendTranslation(string text, long order);

        void SendText(string text, TextTypes textType);

        void ClearTexts();

        // New: send original + translated
        void SendText(string original, string translated);
    }
}
