using Passman.Core.FileFormat;
using Passman.Core.Passwords;

namespace Passman.Desktop.Tests;

// Changes the UI language: run with the other language tests, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class UiTextTests : IDisposable
{
    public void Dispose() => UiLanguage.Apply(UiLanguage.Default);

    public static TheoryData<string> Languages => [.. UiLanguage.Supported.Select(c => c.Name)];

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryScoreReasonAndError_HasAText(string language)
    {
        UiLanguage.Apply(UiLanguage.Supported.Single(c => c.Name == language));

        // Codes added to Passman.Core later must get a text too; this fails until they do.
        Assert.All(Enum.GetValues<StrengthScore>(), s => Assert.False(string.IsNullOrWhiteSpace(UiText.For(s))));
        Assert.All(Enum.GetValues<StrengthReason>(), r => Assert.False(string.IsNullOrWhiteSpace(UiText.For(r))));
        Assert.All(Enum.GetValues<VaultFormatError>(), e => Assert.False(string.IsNullOrWhiteSpace(UiText.For(e))));
    }

    [Fact]
    public void ReasonTexts_AreAllDifferent()
    {
        var texts = Enum.GetValues<StrengthReason>().Select(UiText.For).ToList();

        Assert.Equal(texts.Count, texts.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void NewerVersion_HasItsOwnMessage()
    {
        UiLanguage.Apply(UiLanguage.English);

        Assert.Equal(UiText.For(VaultFormatError.UnsupportedVersion), UiText.For(VaultFormatError.UnsupportedSchemaVersion));
        Assert.NotEqual(UiText.For(VaultFormatError.NotAVault), UiText.For(VaultFormatError.UnsupportedVersion));
    }
}
