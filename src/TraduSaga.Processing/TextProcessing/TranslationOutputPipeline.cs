using System;
using System.Threading.Tasks;

namespace TraduSaga.Processing.TextProcessing
{
    internal static class TranslationOutputPipeline
    {
        public static bool IsUsableTranslation(string translation) => !string.IsNullOrWhiteSpace(translation);

        public static bool ShouldClearTexts(bool clearDelayElapsed, bool hasPendingCandidate,
            bool hasReadyCandidate, bool hasActiveTranslation) =>
            clearDelayElapsed && !hasPendingCandidate && !hasReadyCandidate && !hasActiveTranslation;

        public static async Task PublishInOrderAsync(Task previousPublication, Action publish)
        {
            if (previousPublication != null)
            {
                try
                {
                    await previousPublication.ConfigureAwait(false);
                }
                catch
                {
                    // A failed earlier translation must not block later completed dialogue.
                }
            }

            publish();
        }

        public static async Task<(string Translation, string DisplayText)> TranslateAsync(
            string dialogueText, string speakerText, Func<string, Task<string>> translate)
        {
            var translation = await translate(dialogueText).ConfigureAwait(false);
            var displayText = string.IsNullOrWhiteSpace(speakerText)
                ? translation
                : speakerText + Environment.NewLine + translation;
            return (translation, displayText);
        }

        public static void Publish(string translation, string displayText, Action<string> display, Action<string> speak)
        {
            display(displayText);
            speak(translation);
        }
    }
}
