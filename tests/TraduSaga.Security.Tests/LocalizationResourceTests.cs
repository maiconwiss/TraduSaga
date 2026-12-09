using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using TraduSaga.Configuration;
using TraduSaga.MVVM.Common;
using TraduSaga.MVVM.Views;
using TraduSaga.Utils;

namespace TraduSaga.Security.Tests;

public class LocalizationResourceTests
{
    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    [InlineData("es-ES")]
    public void LocalizationDictionaryCoversEnglishKeysAndPlaceholders(string culture)
    {
        RunOnSta(() =>
        {
            var english = LoadDictionary("Resources/Localization/lang.en-US.xaml");
            var localized = LoadDictionary($"Resources/Localization/lang.{culture}.xaml");

            Assert.Equal(
                english.Keys.Cast<string>().OrderBy(key => key),
                localized.Keys.Cast<string>().OrderBy(key => key));

            foreach (var key in english.Keys.Cast<string>())
            {
                var englishValue = Assert.IsType<string>(english[key]);
                var translatedValue = Assert.IsType<string>(localized[key]);

                Assert.False(string.IsNullOrWhiteSpace(translatedValue), $"Missing translation for {key}.");
                Assert.Equal(GetPlaceholders(englishValue), GetPlaceholders(translatedValue));
                Assert.Equal(GetLineBreaks(englishValue), GetLineBreaks(translatedValue));
            }
        });
    }

    [Fact]
    public void SpanishDictionaryFallsBackToEnglishForMissingKeys()
    {
        RunOnSta(() =>
        {
            var spanish = LoadDictionary("Resources/Localization/lang.es-ES.xaml");
            var english = LoadDictionary("Resources/Localization/lang.en-US.xaml");
            var expected = Assert.IsType<string>(english["Str.Login"]);

            spanish.Remove("Str.Login");

            Assert.Equal(expected, spanish["Str.Login"]);
        });
    }

    [Fact]
    public void SettingsLanguageSelectorIsAccessibleAndUpdatesCultureImmediately()
    {
        RunOnSta(() =>
        {
            var application = new Application();
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/MaterialDesignThemes.Wpf;component/Themes/Generic.xaml", UriKind.Absolute)
            });
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/MaterialDesignThemes.Wpf;component/Themes/MaterialDesignTheme.Defaults.xaml", UriKind.Absolute)
            });
            application.Resources.MergedDictionaries.Add(LoadDictionary("Themes/Label.xaml"));
            application.Resources.MergedDictionaries.Add(LoadDictionary("Themes/ComboBox.xaml"));
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("/TraduSaga;component/Resources/Localization/lang.en-US.xaml", UriKind.Relative)
            });

            var settingsView = new SettingsView();
            var systemConfiguration = new SystemConfiguration { ApplicationCulture = "en-US" };
            settingsView.DataContext = new
            {
                AvailableLanguages = LocalizationManager.AvailableLocalizations.ToArray(),
                SystemConfiguration = systemConfiguration
            };
            var selector = Assert.IsType<ComboBox>(settingsView.FindName("ApplicationLanguageSelector"));
            var selectedValueBinding = Assert.IsType<System.Windows.Data.Binding>(
                System.Windows.Data.BindingOperations.GetBinding(selector, ComboBox.SelectedValueProperty));

            Assert.Equal("Application language", AutomationProperties.GetName(selector));
            Assert.True(KeyboardNavigation.GetIsTabStop(selector));
            Assert.Equal(HorizontalAlignment.Center, selector.HorizontalContentAlignment);
            Assert.Equal(new Thickness(12, 0, 12, 0), selector.Padding);
            Assert.Equal("SystemConfiguration.ApplicationCulture", selectedValueBinding.Path.Path);
            Assert.Equal(System.Windows.Data.BindingMode.TwoWay, selectedValueBinding.Mode);

            systemConfiguration.ApplicationCulture = "es-ES";

            var expectedSpanishLogin = LoadDictionary("Resources/Localization/lang.es-ES.xaml")["Str.Login"];
            Assert.Equal(expectedSpanishLogin, application.TryFindResource("Str.Login"));
        });
    }

    [Fact]
    public void PortugueseWindowsCultureSelectsPortugueseBrazilianLocalization()
    {
        Assert.Contains(
            LocalizationManager.AvailableLocalizations,
            culture => culture.Name == "pt-BR");
        Assert.Equal(
            "pt-BR",
            LocalizationManager.GetLocalizationForCulture(new CultureInfo("pt-BR")).Name);
        Assert.Equal(
            "pt-BR",
            LocalizationManager.GetLocalizationForCulture(new CultureInfo("pt-PT")).Name);
    }

    [Fact]
    public void SpanishWindowsCultureSelectsSpanishLocalization()
    {
        Assert.Contains(
            LocalizationManager.AvailableLocalizations,
            culture => culture.Name == "es-ES");
        Assert.Equal(
            "es-ES",
            LocalizationManager.GetLocalizationForCulture(new CultureInfo("es-ES")).Name);
        Assert.Equal(
            "es-ES",
            LocalizationManager.GetLocalizationForCulture(new CultureInfo("es-MX")).Name);
    }

    [Fact]
    public void LanguageSelectorUsesNativeNamesForEverySupportedCulture()
    {
        var converter = new NativeCultureNameConverter();
        var expectedNames = new Dictionary<string, string>
        {
            ["en-US"] = "English",
            ["pt-BR"] = "Português",
            ["ru-RU"] = "Русский",
            ["zh-CN"] = "中文",
            ["es-ES"] = "Español"
        };

        foreach (var culture in LocalizationManager.AvailableLocalizations)
        {
            Assert.Equal(
                expectedNames[culture.Name],
                converter.Convert(culture, typeof(string), null, CultureInfo.InvariantCulture));
        }
    }

    [Fact]
    public void SystemLocalizationUsesCurrentUserInterfaceCulture()
    {
        var originalCulture = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("pt-BR");

            Assert.Equal("pt-BR", LocalizationManager.GetSystemLocalization().Name);
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }

    [Fact]
    public void AboutIdentityUsesTradusagaNameAndOwnerInEveryLocalization()
    {
        RunOnSta(() =>
        {
            foreach (var culture in new[] { "en-US", "pt-BR", "ru-RU", "zh-CN", "es-ES" })
            {
                var dictionary = LoadDictionary($"Resources/Localization/lang.{culture}.xaml");
                Assert.Contains("TraduSaga", Assert.IsType<string>(dictionary["Str.Title.SettingWindow"]));
                Assert.Contains("Maicon Wissmann", Assert.IsType<string>(dictionary["Str.About.Authors"]));
                Assert.False(string.IsNullOrWhiteSpace(Assert.IsType<string>(dictionary["Str.Settings.InterfaceLanguage"])));
            }
        });
    }

    private static ResourceDictionary LoadDictionary(string relativePath)
    {
        var uri = new Uri($"/TraduSaga;component/{relativePath}", UriKind.Relative);
        return Assert.IsType<ResourceDictionary>(Application.LoadComponent(uri));
    }

    private static string[] GetPlaceholders(string value)
    {
        return Regex.Matches(value, @"\{\d+\}")
            .Select(match => match.Value)
            .ToArray();
    }

    private static string[] GetLineBreaks(string value)
    {
        return Regex.Matches(value, @"\r\n|\r|\n")
            .Select(match => match.Value)
            .ToArray();
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure != null)
        {
            throw new InvalidOperationException("The localization resource check failed.", failure);
        }
    }
}
