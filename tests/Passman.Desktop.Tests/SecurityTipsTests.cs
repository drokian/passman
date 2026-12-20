using Passman.Core.Model;
using Passman.Core.Storage;
using Passman.Desktop.Resources;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// The texts depend on the UI language, which other tests change: run with them, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class SecurityTipsTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeTime _time = new();
    private readonly MainWindowViewModel _window;

    public SecurityTipsTests()
    {
        UiLanguage.Apply(UiLanguage.English);
        _window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(new FakeClipboard()), _time);
    }

    public void Dispose()
    {
        _window.Dispose();
        _folder.Dispose();
        UiLanguage.Apply(UiLanguage.Default);
    }

    // An open vault with one project and one entry, which is selected.
    private VaultViewModel ShowVault()
    {
        var vault = VaultService.Create(_folder.File("vault.passman"), "correct horse battery staple");
        vault.Content.Projects.Add(new Project
        {
            Id = Guid.NewGuid(),
            Name = "my-web-app",
            Entries =
            [
                new Entry
                {
                    Id = Guid.NewGuid(),
                    Kind = EntryKind.Login,
                    Title = "Database",
                    CreatedUtc = DateTime.UnixEpoch,
                    ModifiedUtc = DateTime.UnixEpoch,
                },
            ],
        });
        _window.ShowVault(vault);
        var page = Assert.IsType<VaultViewModel>(_window.CurrentPage);
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];
        return page;
    }

    [Fact]
    public void Tips_AreDifferentAndFollowTheLanguage()
    {
        var english = new SecurityTipsViewModel(() => { }).Tips;
        Assert.Equal(8, english.Count);
        Assert.Equal(16, english.SelectMany(t => new[] { t.Title, t.Text }).Distinct().Count());

        UiLanguage.Apply(UiLanguage.Turkish);
        var turkish = new SecurityTipsViewModel(() => { }).Tips;

        Assert.Equal(Strings.Tip_Master_Title, turkish[0].Title);
        Assert.Empty(english.Select(t => t.Text).Intersect(turkish.Select(t => t.Text)));
    }

    [Fact]
    public void FromTheStartPage_TipsOpenWithoutAVault_AndLeadBack()
    {
        Assert.IsType<WelcomeViewModel>(_window.CurrentPage).ShowSecurityTipsCommand.Execute(null);

        Assert.IsType<SecurityTipsViewModel>(_window.CurrentPage).CloseCommand.Execute(null);

        Assert.IsType<WelcomeViewModel>(_window.CurrentPage);
    }

    [Fact]
    public void InTheVault_TipsReplaceTheDetails_AndCloseBackToThem()
    {
        var page = ShowVault();

        page.OpenSecurityTipsCommand.Execute(null);

        Assert.False(page.IsLocked);
        Assert.False(page.ShowEntryDetails);
        Assert.False(page.EditEntryCommand.CanExecute(null));
        Assert.False(page.OpenSettingsCommand.CanExecute(null));
        Assert.True(page.LockCommand.CanExecute(null));

        page.SecurityTips!.CloseCommand.Execute(null);

        Assert.Null(page.SecurityTips);
        Assert.True(page.ShowEntryDetails);
        Assert.True(page.EditEntryCommand.CanExecute(null));
    }

    [Fact]
    public void InTheVault_TipsWaitWhileAFormIsOpen()
    {
        var page = ShowVault();

        page.EditEntryCommand.Execute(null);

        Assert.False(page.OpenSecurityTipsCommand.CanExecute(null));
    }

    [Fact]
    public void InTheVault_OpenTipsDoNotStopTheAutomaticLock()
    {
        var page = ShowVault();
        page.OpenSecurityTipsCommand.Execute(null);

        _time.Advance(page.AutoLockAfter);

        Assert.True(_window.CheckIdle());
        Assert.True(page.IsLocked);
        Assert.IsType<UnlockVaultViewModel>(_window.CurrentPage);
    }
}
