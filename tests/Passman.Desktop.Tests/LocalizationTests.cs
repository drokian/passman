using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Passman.Desktop.Resources;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// These tests change the UI language, which is global: run them one at a time.
[Collection(UiLanguageTests.Name)]
public sealed partial class LocalizationTests : IDisposable
{
    public void Dispose() => UiLanguage.Apply(UiLanguage.Default);

    [Fact]
    public void Default_IsEnglish() => Assert.Equal("en", UiLanguage.Default.Name);

    [Fact]
    public void Supported_IsEnglishThenTurkish() =>
        Assert.Equal(["en", "tr"], UiLanguage.Supported.Select(c => c.Name));

    [Fact]
    public void EveryLanguage_HasEveryTextAndNothingElse()
    {
        var english = ReadTexts(CultureInfo.InvariantCulture);

        foreach (var language in UiLanguage.Supported.Where(c => c.Name != "en"))
        {
            var translated = ReadTexts(language);
            Assert.Equal(english.Keys.Order(StringComparer.Ordinal), translated.Keys.Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void EveryText_IsNonEmptyAndKeepsItsPlaceholders()
    {
        var english = ReadTexts(CultureInfo.InvariantCulture);
        foreach (var language in UiLanguage.Supported.Where(c => c.Name != "en"))
        {
            foreach (var (key, translated) in ReadTexts(language))
            {
                Assert.False(string.IsNullOrWhiteSpace(translated), $"{language.Name}: {key} is empty.");
                Assert.Equal(Placeholders(english[key]), Placeholders(translated));
            }
        }
    }

    [Fact]
    public void Apply_SwitchesTheText()
    {
        UiLanguage.Apply(UiLanguage.Turkish);
        Assert.Equal("Kasa aç", Strings.Welcome_OpenVault);
        Assert.Equal("Sürüm " + Core.PassmanInfo.Version, new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(new FakeClipboard())).VersionText);

        UiLanguage.Apply(UiLanguage.English);
        Assert.Equal("Open a vault", Strings.Welcome_OpenVault);
    }

    [Fact]
    public void Apply_RefusesUnsupportedLanguages() =>
        Assert.Throws<ArgumentException>(() => UiLanguage.Apply(CultureInfo.GetCultureInfo("de")));

    // Only the texts of exactly this language, without falling back to English.
    private static Dictionary<string, string> ReadTexts(CultureInfo culture)
    {
        var set = Strings.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
            ?? throw new MissingManifestResourceException($"No texts for '{culture.Name}'.");
        return set.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!, StringComparer.Ordinal);
    }

    private static string[] Placeholders(string text) =>
        [.. PlaceholderPattern().Matches(text).Select(m => m.Value).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"\{\d+(?:[,:][^}]*)?\}")]
    private static partial Regex PlaceholderPattern();
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UiLanguageTests
{
    public const string Name = "UI language";
}
