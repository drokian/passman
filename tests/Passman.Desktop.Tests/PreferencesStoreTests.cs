using System.Text.Json;
using Passman.Desktop.Services;

namespace Passman.Desktop.Tests;

public sealed class PreferencesStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private string FilePath => _folder.File(Path.Combine("Passman", "preferences.json"));

    [Fact]
    public void Load_WithoutAFile_GivesTheDefault() =>
        Assert.Equal(UiLanguage.Default, new PreferencesStore(FilePath).LoadLanguage());

    [Fact]
    public void Save_ThenLoad_GivesTheSavedLanguage()
    {
        Assert.True(new PreferencesStore(FilePath).SaveLanguage(UiLanguage.Turkish));

        Assert.Equal(UiLanguage.Turkish, new PreferencesStore(FilePath).LoadLanguage());
    }

    [Fact]
    public void Save_WritesOnlyTheLanguage_AndLeavesNoTemporaryFile()
    {
        new PreferencesStore(FilePath).SaveLanguage(UiLanguage.Turkish);

        using var document = JsonDocument.Parse(File.ReadAllBytes(FilePath));
        var property = Assert.Single(document.RootElement.EnumerateObject());
        Assert.Equal("language", property.Name);
        Assert.Equal("tr", property.Value.GetString());
        Assert.Equal(["preferences.json"], Directory.GetFiles(Path.GetDirectoryName(FilePath)!).Select(Path.GetFileName));
    }

    [Fact]
    public void Save_ReplacesAnEarlierChoice()
    {
        var store = new PreferencesStore(FilePath);
        store.SaveLanguage(UiLanguage.Turkish);
        store.SaveLanguage(UiLanguage.English);

        Assert.Equal(UiLanguage.English, store.LoadLanguage());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"language\":")]
    [InlineData("[\"tr\"]")]
    [InlineData("\"tr\"")]
    [InlineData("{}")]
    [InlineData("{\"language\":null}")]
    [InlineData("{\"language\":1}")]
    [InlineData("{\"language\":\"de\"}")]
    [InlineData("{\"language\":\"\"}")]
    public void Load_WithAnUnusableFile_GivesTheDefault(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);

        Assert.Equal(UiLanguage.Default, new PreferencesStore(FilePath).LoadLanguage());
    }

    [Fact]
    public void Load_IgnoresTheCaseOfTheLanguageName()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{\"language\":\"TR\"}");

        Assert.Equal(UiLanguage.Turkish, new PreferencesStore(FilePath).LoadLanguage());
    }

    [Fact]
    public void Load_WithATooLargeFile_GivesTheDefault()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{\"language\":\"tr\"}" + new string(' ', PreferencesStore.MaxFileBytes));

        Assert.Equal(UiLanguage.Default, new PreferencesStore(FilePath).LoadLanguage());
    }

    [Fact]
    public void Save_WhenTheFileCannotBeWritten_ReturnsFalse()
    {
        // A folder where the file should be: it cannot be replaced by a file.
        Directory.CreateDirectory(FilePath);

        Assert.False(new PreferencesStore(FilePath).SaveLanguage(UiLanguage.Turkish));
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void WithoutAPath_RemembersNothing()
    {
        var store = new PreferencesStore(null);

        Assert.False(store.SaveLanguage(UiLanguage.Turkish));
        Assert.Equal(UiLanguage.Default, store.LoadLanguage());
    }

    [Fact]
    public void ForCurrentUser_UsesAPassmanFolder()
    {
        var path = PreferencesStore.ForCurrentUser().FilePath;

        // Only checked, never written: tests must not touch the user's real preferences.
        Assert.NotNull(path);
        Assert.Equal("preferences.json", Path.GetFileName(path));
        Assert.Equal("Passman", Path.GetFileName(Path.GetDirectoryName(path)));
    }
}
