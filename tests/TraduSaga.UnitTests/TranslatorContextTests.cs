using Microsoft.Extensions.Logging.Abstractions;
using TraduSaga.Infrastructure.Language;
using TraduSaga.Processing;
using TraduSaga.Translation;
using TraduSaga.Translation.Configuration;
using TraduSaga.Translation.Deepl;
using TraduSaga.Translation.Google;
using TraduSaga.Translation.Yandex;

namespace TraduSaga.UnitTests;

public class TranslatorContextTests
{
    [Theory]
    [InlineData(Translators.Google, typeof(GoogleTranslator))]
    [InlineData(Translators.Deepl, typeof(DeepLTranslator))]
    [InlineData(Translators.Yandex, typeof(YandexTranslator))]
    public void Create_UsesConfiguredProviderAndTranslator(Translators provider, Type translatorType)
    {
        var configuration = new TranslationConfiguration
        {
            Translator = provider,
            TranslateFromLang = Languages.English,
            TranslateToLang = Languages.French
        };
        var factory = new TranslatorFactory(
            new LanguageService(new LanguageDescriptorFactory()),
            NullLogger<TranslatorFactory>.Instance);

        var context = TranslatorContext.Create(configuration, factory);

        Assert.Equal(provider, context.Provider);
        Assert.Equal(Languages.English, context.SourceLanguage);
        Assert.Equal(Languages.French, context.TargetLanguage);
        Assert.IsType(translatorType, context.Translator);
    }

    [Fact]
    public async Task GoogleTranslator_ReturnsOriginalTextWhenSourceAndTargetLanguagesMatch()
    {
        var configuration = new TranslationConfiguration
        {
            Translator = Translators.Google,
            TranslateFromLang = Languages.English,
            TranslateToLang = Languages.English
        };
        var factory = new TranslatorFactory(
            new LanguageService(new LanguageDescriptorFactory()),
            NullLogger<TranslatorFactory>.Instance);
        var context = TranslatorContext.Create(configuration, factory);

        var result = await context.Translator.TranslateTextAsync("Original dialogue");

        Assert.Equal("Original dialogue", result);
    }
}
