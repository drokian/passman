using System.ComponentModel;
using Passman.Core.Model;
using Passman.Core.Storage;
using Passman.Desktop.Resources;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// These tests change the UI language, which is global: run them one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class SettingsTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private readonly TempFolder _folder = new();
    private readonly FakeNavigator _navigator = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly List<UnlockedVault> _open = [];

    public SettingsTests() => UiLanguage.Apply(UiLanguage.English);

    public void Dispose()
    {
        UiLanguage.Apply(UiLanguage.Default);
        foreach (var vault in _open)
        {
            vault.Dispose();
        }

        _navigator.Dispose();
        _folder.Dispose();
    }

    private string VaultPath => _folder.File("vault.passman");

    private UnlockedVault CreateVault()
    {
        var vault = VaultService.Create(VaultPath, Password);
        _open.Add(vault);
        return vault;
    }

    private VaultViewModel Page(UnlockedVault vault) =>
        new(_navigator, new FakeFileDialogs(), new ClipboardGuard(_clipboard, new ManualDelay().Wait), vault);

    private VaultSettings ReadSettingsFromDisk()
    {
        Assert.True(VaultService.TryOpen(VaultPath, Password, out var reopened));
        _open.Add(reopened!);
        return reopened!.Content.Settings;
    }

    // ----- The form -----

    [Fact]
    public void Form_StartsWithTheValuesInUse()
    {
        var form = new SettingsEditorViewModel(new VaultSettings { AutoLockMinutes = 12, ClipboardClearSeconds = 45 }, _ => { }, () => { });

        Assert.Equal("12", form.AutoLockMinutesText);
        Assert.Equal("45", form.ClipboardClearSecondsText);
        Assert.Equal(UiLanguage.English, form.SelectedLanguage.Culture);
        Assert.Equal(["English", "Türkçe"], form.Languages.Select(l => l.Name));
        Assert.Null(form.AutoLockError);
        Assert.Null(form.ClipboardClearError);
        Assert.True(form.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void Form_ShowsTheDefaultsForStoredValuesOutsideTheRanges()
    {
        var form = new SettingsEditorViewModel(new VaultSettings { AutoLockMinutes = 0, ClipboardClearSeconds = 100_000 }, _ => { }, () => { });

        Assert.Equal(VaultSettings.DefaultAutoLockMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture), form.AutoLockMinutesText);
        Assert.Equal(VaultSettings.DefaultClipboardClearSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture), form.ClipboardClearSecondsText);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("60", 60)]
    [InlineData(" 15 ", 15)]
    [InlineData("0", null)]
    [InlineData("61", null)]
    [InlineData("-5", null)]
    [InlineData("+5", null)]
    [InlineData("5.0", null)]
    [InlineData("1,000", null)]
    [InlineData("five", null)]
    [InlineData("", null)]
    [InlineData("99999999999", null)]
    public void Form_AcceptsOnlyWholeMinutesInTheRange(string typed, int? expected)
    {
        var form = new SettingsEditorViewModel(new VaultSettings(), _ => { }, () => { }) { AutoLockMinutesText = typed };

        Assert.Equal(expected, form.AutoLockMinutes);
        Assert.Equal(expected is null, form.AutoLockError is not null);
        Assert.Equal(expected is not null, form.SaveCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("5", 5)]
    [InlineData("300", 300)]
    [InlineData("4", null)]
    [InlineData("301", null)]
    [InlineData("", null)]
    public void Form_AcceptsOnlyWholeSecondsInTheRange(string typed, int? expected)
    {
        var form = new SettingsEditorViewModel(new VaultSettings(), _ => { }, () => { }) { ClipboardClearSecondsText = typed };

        Assert.Equal(expected, form.ClipboardClearSeconds);
        Assert.Equal(expected is not null, form.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void Form_SaysWhichRangeIsAllowed()
    {
        var form = new SettingsEditorViewModel(new VaultSettings(), _ => { }, () => { }) { AutoLockMinutesText = "0", ClipboardClearSecondsText = "1" };

        Assert.Equal("Enter a whole number from 1 to 60.", form.AutoLockError);
        Assert.Equal("Enter a whole number from 5 to 300.", form.ClipboardClearError);
        Assert.Equal("From 1 to 60.", form.AutoLockRange);
        Assert.Equal("From 5 to 300.", form.ClipboardClearRange);
    }

    // ----- Settings on the vault page -----

    [Fact]
    public void Save_WritesTheTimesIntoTheVaultFile_AndUsesThemAtOnce()
    {
        var page = Page(CreateVault());

        page.OpenSettingsCommand.Execute(null);
        var form = page.SettingsEditor!;
        form.AutoLockMinutesText = "15";
        form.ClipboardClearSecondsText = "90";
        form.SaveCommand.Execute(null);

        Assert.Null(page.SettingsEditor);
        Assert.False(page.HasUnsavedChanges);
        Assert.Equal(TimeSpan.FromMinutes(15), page.AutoLockAfter);
        var stored = ReadSettingsFromDisk();
        Assert.Equal(15, stored.AutoLockMinutes);
        Assert.Equal(90, stored.ClipboardClearSeconds);
    }

    [Fact]
    public async Task Save_NewClipboardTime_IsUsedForTheNextCopy()
    {
        var vault = CreateVault();
        var now = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
        var project = new Project { Id = Guid.NewGuid(), Name = "p" };
        project.Entries.Add(new Entry { Id = Guid.NewGuid(), Kind = EntryKind.Login, Title = "e", Secret = "s", CreatedUtc = now, ModifiedUtc = now });
        vault.Content.Projects.Add(project);
        var page = Page(vault);

        page.OpenSettingsCommand.Execute(null);
        page.SettingsEditor!.ClipboardClearSecondsText = "10";
        page.SettingsEditor.SaveCommand.Execute(null);
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];
        await page.CopySecretCommand.ExecuteAsync(null);

        Assert.Equal("Copied. Passman clears the clipboard in 10 seconds.", page.ClipboardMessage);
    }

    [Fact]
    public void Cancel_ChangesNothing()
    {
        var vault = CreateVault();
        var page = Page(vault);

        page.OpenSettingsCommand.Execute(null);
        page.SettingsEditor!.AutoLockMinutesText = "30";
        page.SettingsEditor.SelectedLanguage = page.SettingsEditor.Languages[1];
        page.SettingsEditor.CancelCommand.Execute(null);

        Assert.Null(page.SettingsEditor);
        Assert.Equal(VaultSettings.DefaultAutoLockMinutes, vault.Content.Settings.AutoLockMinutes);
        Assert.Null(_navigator.Language);
    }

    [Fact]
    public void OpenForm_BlocksTheRestOfThePage_AndLockDropsIt()
    {
        var vault = CreateVault();
        var page = Page(vault);

        page.OpenSettingsCommand.Execute(null);

        Assert.False(page.IsIdle);
        Assert.False(page.NewProjectCommand.CanExecute(null));
        Assert.False(page.OpenSettingsCommand.CanExecute(null));

        page.LockCommand.Execute(null);
        Assert.True(vault.IsLocked);
        Assert.Equal("unlock", _navigator.Last);
    }

    [Fact]
    public void Settings_CannotOpenWhileAnotherFormIsOpen()
    {
        var page = Page(CreateVault());

        page.NewProjectCommand.Execute(null);

        Assert.False(page.OpenSettingsCommand.CanExecute(null));
    }

    [Fact]
    public void Save_AnotherLanguage_SwitchesIt()
    {
        var page = Page(CreateVault());

        page.OpenSettingsCommand.Execute(null);
        page.SettingsEditor!.SelectedLanguage = page.SettingsEditor.Languages.Single(l => l.Culture.Equals(UiLanguage.Turkish));
        page.SettingsEditor.SaveCommand.Execute(null);

        Assert.Equal(UiLanguage.Turkish, _navigator.Language);
        Assert.False(page.LanguageNotRemembered);
    }

    [Fact]
    public void Save_OnlyAnotherLanguage_DoesNotWriteTheVault()
    {
        var page = Page(CreateVault());

        // Every save encrypts with fresh nonces, so unchanged bytes mean nothing was written.
        var before = File.ReadAllBytes(VaultPath);
        page.OpenSettingsCommand.Execute(null);
        page.SettingsEditor!.SelectedLanguage = page.SettingsEditor.Languages[1];
        page.SettingsEditor.SaveCommand.Execute(null);

        Assert.Equal(before, File.ReadAllBytes(VaultPath));
        Assert.False(page.HasUnsavedChanges);
        Assert.Equal(UiLanguage.Turkish, _navigator.Language);
    }

    [Fact]
    public void Save_StoredValueOutsideTheRange_IsReplacedByTheValueShown()
    {
        var vault = CreateVault();
        vault.Content.Settings.AutoLockMinutes = 0;
        var page = Page(vault);

        page.OpenSettingsCommand.Execute(null);
        page.SettingsEditor!.SaveCommand.Execute(null);

        Assert.Equal(VaultSettings.DefaultAutoLockMinutes, ReadSettingsFromDisk().AutoLockMinutes);
    }

    [Fact]
    public void Save_TheSameLanguage_DoesNotSwitch()
    {
        var page = Page(CreateVault());

        page.OpenSettingsCommand.Execute(null);
        page.SettingsEditor!.SaveCommand.Execute(null);

        Assert.Null(_navigator.Language);
    }

    [Fact]
    public void Save_LanguageThatCannotBeRemembered_SaysSo()
    {
        _navigator.CanRememberLanguage = false;
        var page = Page(CreateVault());

        page.OpenSettingsCommand.Execute(null);
        page.SettingsEditor!.SelectedLanguage = page.SettingsEditor.Languages[1];
        page.SettingsEditor.SaveCommand.Execute(null);

        Assert.True(page.LanguageNotRemembered);
    }

    // ----- The welcome page -----

    [Fact]
    public void Welcome_ChangeLanguage_AsksTheWindowAndMarksTheNewLanguage()
    {
        var page = new WelcomeViewModel(_navigator, new FakeFileDialogs());
        Assert.False(page.Languages.Single(l => l.Culture.Equals(UiLanguage.Turkish)).IsCurrent);

        UiLanguage.Apply(UiLanguage.Turkish); // what the real window does
        page.ChangeLanguageCommand.Execute(UiLanguage.Turkish);

        Assert.Equal(UiLanguage.Turkish, _navigator.Language);
        Assert.True(page.Languages.Single(l => l.Culture.Equals(UiLanguage.Turkish)).IsCurrent);
        Assert.False(page.Languages.Single(l => l.Culture.Equals(UiLanguage.Turkish)).CanChoose);
        Assert.False(page.LanguageNotRemembered);
    }

    [Fact]
    public void Welcome_LanguageThatCannotBeRemembered_SaysSo()
    {
        _navigator.CanRememberLanguage = false;
        var page = new WelcomeViewModel(_navigator, new FakeFileDialogs());

        page.ChangeLanguageCommand.Execute(UiLanguage.Turkish);

        Assert.True(page.LanguageNotRemembered);
    }

    // ----- Switching the language in the window -----

    [Fact]
    public void Window_ChangeLanguage_SwitchesTheTexts_AndRemembersTheChoice()
    {
        var store = new PreferencesStore(_folder.File("preferences.json"));
        using var window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(_clipboard), preferences: store);

        Assert.True(window.ChangeLanguage(UiLanguage.Turkish));

        Assert.Equal(UiLanguage.Turkish, UiLanguage.Current);
        Assert.Equal("Kasa aç", Strings.Welcome_OpenVault);
        Assert.Equal("Sürüm " + Core.PassmanInfo.Version, window.VersionText);
        Assert.Equal(UiLanguage.Turkish, store.LoadLanguage());
    }

    [Fact]
    public void Window_ChangeLanguage_RedrawsThePage_AndKeepsItsState()
    {
        using var window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(_clipboard));
        var vault = CreateVault();
        window.ShowVault(vault);
        var page = Assert.IsType<VaultViewModel>(window.CurrentPage);
        page.SearchText = "something";
        var shown = new List<object?>();
        window.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.CurrentPage))
            {
                shown.Add(window.CurrentPage);
            }
        };

        window.ChangeLanguage(UiLanguage.Turkish);

        // Taken out and put back: the window builds a new view with texts in the new language.
        Assert.Equal([null, page], shown);
        Assert.False(vault.IsLocked);
        Assert.Equal("something", page.SearchText);
        Assert.Equal("Arama sonuçları", page.EntriesHeading);
    }

    [Fact]
    public void Window_ChangeLanguage_ToTheCurrentOne_DoesNotRedraw()
    {
        using var window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(_clipboard));
        var changed = new List<string?>();
        ((INotifyPropertyChanged)window).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        window.ChangeLanguage(UiLanguage.English);

        Assert.Empty(changed);
    }

    [Fact]
    public void Window_WithoutAPreferencesFile_ChangesTheLanguageButSaysItIsNotRemembered()
    {
        using var window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(_clipboard));

        Assert.False(window.ChangeLanguage(UiLanguage.Turkish));
        Assert.Equal(UiLanguage.Turkish, UiLanguage.Current);
    }

    [Fact]
    public async Task ClipboardMessage_FollowsTheLanguage()
    {
        var vault = CreateVault();
        var now = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
        var project = new Project { Id = Guid.NewGuid(), Name = "p" };
        project.Entries.Add(new Entry { Id = Guid.NewGuid(), Kind = EntryKind.Login, Title = "e", Secret = "s", CreatedUtc = now, ModifiedUtc = now });
        vault.Content.Projects.Add(project);
        using var window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(_clipboard, new ManualDelay().Wait));
        window.ShowVault(vault);
        var page = Assert.IsType<VaultViewModel>(window.CurrentPage);
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];
        await page.CopySecretCommand.ExecuteAsync(null);

        window.ChangeLanguage(UiLanguage.Turkish);

        Assert.Equal("Kopyalandı. Passman panoyu 30 saniye sonra temizleyecek.", page.ClipboardMessage);
    }

    [Fact]
    public void EveryLanguage_HasItsOwnName()
    {
        foreach (var language in UiLanguage.Supported)
        {
            Assert.False(string.IsNullOrWhiteSpace(UiLanguage.NativeName(language)));
            Assert.Equal(language, UiLanguage.Find(language.Name));
        }

        Assert.Null(UiLanguage.Find("de"));
        Assert.Null(UiLanguage.Find(null));
    }
}
