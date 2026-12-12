using TraduSaga.Translation;
using TraduSaga.Translation.Configuration;
using TraduSaga.Infrastructure.Language;

namespace TraduSaga.Processing
{
    internal sealed class TranslatorContext
    {
        public Translators Provider { get; }
        public Languages SourceLanguage { get; }
        public Languages TargetLanguage { get; }
        public ITranslator Translator { get; }

        private TranslatorContext(
            Translators provider,
            Languages sourceLanguage,
            Languages targetLanguage,
            ITranslator translator)
        {
            Provider = provider;
            SourceLanguage = sourceLanguage;
            TargetLanguage = targetLanguage;
            Translator = translator;
        }

        public static TranslatorContext Create(
            TranslationConfiguration configuration,
            TranslatorFactory translatorFactory)
        {
            return Create(configuration, translatorFactory.CreateTranslator(configuration));
        }

        public static TranslatorContext Create(
            TranslationConfiguration configuration,
            ITranslator translator)
        {
            return new TranslatorContext(
                configuration.Translator,
                configuration.TranslateFromLang,
                configuration.TranslateToLang,
                translator);
        }
    }
}
