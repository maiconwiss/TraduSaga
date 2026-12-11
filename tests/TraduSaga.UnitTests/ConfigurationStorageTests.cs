using Microsoft.Extensions.Logging.Abstractions;
using TraduSaga.Configuration;
using TraduSaga.Infrastructure.Encryption;
using TraduSaga.Infrastructure.Language;
using TraduSaga.Translation.Configuration;

namespace TraduSaga.UnitTests;

public class ConfigurationStorageTests
{
    [Fact]
    public void LoadConfiguration_RoundTripsSettingsAndLoadsSecretsFromSecretStore()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings");
        var protection = new IdentityDataProtectionService();
        var secrets = new TestSecretStore();
        var saved = new TranslationConfiguration
        {
            TranslateFromLang = Languages.English,
            TranslateToLang = Languages.French,
            Translator = TraduSaga.Translation.Translators.Deepl,
            DeeplConsent = ProviderConsentState.Granted
        };
        saved.DeeplApiKey = "test-secret";
        secrets.SetSecret(DpapiSecretStore.DeepLApiKeyName, "test-secret");
        var storage = CreateStorage(saved, settingsPath, protection, secrets);

        Assert.True(storage.LoadConfiguration());
        storage.SaveConfiguration();

        var restored = new TranslationConfiguration();
        var restoredStorage = CreateStorage(restored, settingsPath, protection, secrets);
        Assert.True(restoredStorage.LoadConfiguration());

        Assert.Equal(saved.TranslateFromLang, restored.TranslateFromLang);
        Assert.Equal(saved.TranslateToLang, restored.TranslateToLang);
        Assert.Equal(saved.Translator, restored.Translator);
        Assert.Equal(ProviderConsentState.Granted, restored.DeeplConsent);
        Assert.Equal("test-secret", restored.DeeplApiKey);
    }

    [Fact]
    public void LoadConfiguration_PreservesInvalidSettingsAndDisablesSaving()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings");
        byte[] original = [0x54, 0x52, 0x53, 0x41, 0xFF, 0x00, 0x01];
        File.WriteAllBytes(settingsPath, original);
        var storage = CreateStorage(new TranslationConfiguration(), settingsPath,
            new IdentityDataProtectionService(), new TestSecretStore());

        Assert.False(storage.LoadConfiguration());
        Assert.False(storage.CanSaveConfiguration);
        storage.SaveConfiguration();

        Assert.Equal(original, File.ReadAllBytes(settingsPath));
    }

    [Fact]
    public void LoadConfiguration_DoesNotMigrateOrOverwriteLegacySettings()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings");
        var legacyPath = Path.Combine(directory.Path, "legacy-settings");
        byte[] original = [0x54, 0x4C, 0x4D, 0x4F, 0x01, 0x02];
        File.WriteAllBytes(legacyPath, original);
        var storage = new ConfigurationStorage(
            new TestServiceProvider(new TranslationConfiguration()), new IdentityDataProtectionService(),
            new TestSecretStore(), NullLogger<ConfigurationStorage>.Instance, settingsPath, legacyPath);
        storage.RegisterConfiguration<TranslationConfiguration>();

        Assert.False(storage.LoadConfiguration());
        storage.SaveConfiguration();

        Assert.False(File.Exists(settingsPath));
        Assert.Equal(original, File.ReadAllBytes(legacyPath));
    }

    private static ConfigurationStorage CreateStorage(
        TranslationConfiguration configuration,
        string settingsPath,
        IDataProtectionService protection,
        ISecretStore secretStore)
    {
        var storage = new ConfigurationStorage(
            new TestServiceProvider(configuration), protection, secretStore,
            NullLogger<ConfigurationStorage>.Instance, settingsPath);
        storage.RegisterConfiguration<TranslationConfiguration>();
        return storage;
    }

    private sealed class IdentityDataProtectionService : IDataProtectionService
    {
        public byte[] Protect(byte[] plaintext, string purpose) => plaintext;

        public byte[] Unprotect(byte[] protectedData, string purpose) => protectedData;
    }

    private sealed class TestSecretStore : ISecretStore
    {
        private readonly Dictionary<string, string> _secrets = new();

        public string GetSecret(string name) => _secrets.TryGetValue(name, out var value) ? value : null!;

        public void SetSecret(string name, string value) => _secrets[name] = value;

        public void DeleteSecret(string name) => _secrets.Remove(name);
    }

    private sealed class TestServiceProvider : IServiceProvider
    {
        private readonly TranslationConfiguration _configuration;

        public TestServiceProvider(TranslationConfiguration configuration)
        {
            _configuration = configuration;
        }

        public object? GetService(Type serviceType) => serviceType == typeof(TranslationConfiguration)
            ? _configuration
            : null;
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "TraduSaga.UnitTests", Guid.NewGuid().ToString("N"));

        public TemporaryDirectory()
        {
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
