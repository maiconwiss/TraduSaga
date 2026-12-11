using Microsoft.Extensions.Logging.Abstractions;
using TraduSaga.Infrastructure.Language;
using TraduSaga.Translation;
using TraduSaga.Translation.Configuration;
using TraduSaga.Translation.Deepl;
using TraduSaga.Translation.Google;
using TraduSaga.Translation.Yandex;

namespace TraduSaga.UnitTests;

public class TranslatorFactoryTests
{
    [Theory]
    [InlineData(Translators.Google, typeof(GoogleTranslator))]
    [InlineData(Translators.Deepl, typeof(DeepLTranslator))]
    [InlineData(Translators.Yandex, typeof(YandexTranslator))]
    public void CreateTranslator_ReturnsTranslatorSelectedInConfiguration(Translators provider, Type expectedType)
    {
        var factory = new TranslatorFactory(
            new LanguageService(new LanguageDescriptorFactory()),
            NullLogger<TranslatorFactory>.Instance);

        var translator = factory.CreateTranslator(new TranslationConfiguration { Translator = provider });

        Assert.IsType(expectedType, translator);
    }

    [Fact]
    public void CreateTranslator_RejectsUnsupportedProvider()
    {
        var factory = new TranslatorFactory(
            new LanguageService(new LanguageDescriptorFactory()),
            NullLogger<TranslatorFactory>.Instance);

        Assert.Throws<NotSupportedException>(() => factory.CreateTranslator(
            new TranslationConfiguration { Translator = (Translators)byte.MaxValue }));
    }
}
