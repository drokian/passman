using Passman.Core.Model;
using Passman.Core.Storage;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// The page texts depend on the UI language, which other tests change: run with them, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class VaultAutoLockTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private readonly TempFolder _folder = new();
    private readonly FakeTime _time = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly MainWindowViewModel _window;
    private readonly List<UnlockedVault> _open = [];

    public VaultAutoLockTests()
    {
        UiLanguage.Apply(UiLanguage.English);
        _window = new MainWindowViewModel(new FakeFileDialogs(saveAsPath: CopyPath), new ClipboardGuard(_clipboard), _time);
    }

    public void Dispose()
    {
        _window.Dispose();
        foreach (var vault in _open)
        {
            vault.Dispose();
        }

        _folder.Dispose();
    }

    private string VaultPath => _folder.File("vault.passman");

    private string CopyPath => _folder.File("copy.passman");

    private (UnlockedVault Vault, VaultViewModel Page) ShowVault(int? autoLockMinutes = null)
    {
        var vault = VaultService.Create(VaultPath, Password);
        _open.Add(vault);
        if (autoLockMinutes is { } minutes)
        {
            vault.Content.Settings.AutoLockMinutes = minutes;
        }

        _window.ShowVault(vault);
        return (vault, Assert.IsType<VaultViewModel>(_window.CurrentPage));
    }

    [Fact]
    public void Idle_LocksAfterTheDefaultTime_AndAsksForThePassword()
    {
        var (vault, _) = ShowVault();

        _time.Advance(TimeSpan.FromMinutes(VaultSettings.DefaultAutoLockMinutes) - TimeSpan.FromSeconds(1));
        _window.CheckIdle();
        Assert.False(vault.IsLocked);

        _time.Advance(TimeSpan.FromSeconds(1));
        _window.CheckIdle();

        Assert.True(vault.IsLocked);
        var unlock = Assert.IsType<UnlockVaultViewModel>(_window.CurrentPage);
        Assert.Equal(VaultPath, unlock.Path);
    }

    [Fact]
    public void Idle_UsesTheTimeSetInTheVault()
    {
        var (vault, page) = ShowVault(autoLockMinutes: 2);
        Assert.Equal(TimeSpan.FromMinutes(2), page.AutoLockAfter);

        _time.Advance(TimeSpan.FromMinutes(2));
        _window.CheckIdle();

        Assert.True(vault.IsLocked);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Idle_WithAnInvalidStoredTime_UsesTheDefault(int minutes)
    {
        var (_, page) = ShowVault(autoLockMinutes: minutes);

        Assert.Equal(TimeSpan.FromMinutes(VaultSettings.DefaultAutoLockMinutes), page.AutoLockAfter);
    }

    [Fact]
    public void FirstInputAfterSleep_LocksInsteadOfKeepingTheVaultOpen()
    {
        var (vault, _) = ShowVault();
        _time.Sleep(TimeSpan.FromHours(1)); // no timer check ran while the computer slept

        Assert.True(_window.RecordActivity());

        Assert.True(vault.IsLocked);
        Assert.IsType<UnlockVaultViewModel>(_window.CurrentPage);
    }

    [Fact]
    public void Activity_KeepsTheVaultOpen()
    {
        var (vault, _) = ShowVault();

        _time.Advance(TimeSpan.FromMinutes(4));
        Assert.False(_window.RecordActivity());
        _time.Advance(TimeSpan.FromMinutes(4));
        _window.CheckIdle();

        Assert.False(vault.IsLocked);
    }

    [Fact]
    public void Idle_DropsAnOpenForm()
    {
        var (vault, page) = ShowVault();
        page.NewProjectCommand.Execute(null);
        page.ProjectEditor!.Name = "not confirmed";

        _time.Advance(TimeSpan.FromMinutes(5));
        _window.CheckIdle();

        Assert.True(vault.IsLocked);
        Assert.Empty(Open().Content.Projects);
    }

    [Fact]
    public async Task Idle_ClearsACopiedValue()
    {
        var (vault, page) = ShowVault();
        page.NewProjectCommand.Execute(null);
        page.ProjectEditor!.Name = "web";
        page.ProjectEditor.SaveCommand.Execute(null);
        page.NewEntryCommand.Execute(null);
        page.EntryEditor!.Title = "Database";
        page.EntryEditor.Secret = "s3cr3t";
        page.EntryEditor.SaveCommand.Execute(null);
        await page.CopySecretCommand.ExecuteAsync(null);
        Assert.Equal("s3cr3t", _clipboard.Text);

        _time.Advance(TimeSpan.FromMinutes(5));
        _window.CheckIdle();

        Assert.True(vault.IsLocked);
        Assert.Null(_clipboard.Text);
    }

    [Fact]
    public void Idle_WithUnsavedChanges_WaitsAndSaysWhy()
    {
        var (vault, page) = ShowVault();
        OpenAndSave(); // another session saves, so the page's next save is refused
        page.NewProjectCommand.Execute(null);
        page.ProjectEditor!.Name = "mine";
        page.ProjectEditor.SaveCommand.Execute(null);
        Assert.True(page.HasUnsavedChanges);

        _time.Advance(TimeSpan.FromMinutes(5));
        _window.CheckIdle();

        Assert.False(vault.IsLocked);
        Assert.Same(page, _window.CurrentPage);
        Assert.True(page.IsAutoLockWaiting);
        Assert.StartsWith("Passman did not lock itself after 5 minutes", page.AutoLockWaitingText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Idle_AfterTheChangesAreSavedAs_Locks()
    {
        var (vault, page) = ShowVault();
        OpenAndSave();
        page.NewProjectCommand.Execute(null);
        page.ProjectEditor!.Name = "mine";
        page.ProjectEditor.SaveCommand.Execute(null);
        _time.Advance(TimeSpan.FromMinutes(5));
        _window.CheckIdle();
        Assert.True(page.IsAutoLockWaiting);

        await page.SaveAsCommand.ExecuteAsync(null);
        Assert.False(page.HasUnsavedChanges);
        _window.CheckIdle();

        Assert.False(page.IsAutoLockWaiting);
        Assert.True(vault.IsLocked);
    }

    // ----- The computer locks or sleeps -----

    [Fact]
    public void ComputerLock_LocksAtOnce_AndDropsAnOpenForm()
    {
        var (vault, page) = ShowVault();
        page.NewProjectCommand.Execute(null);

        _window.LockWithComputer();
        _window.LockWithComputer(); // sleep often follows the lock: the second event changes nothing

        Assert.True(vault.IsLocked);
        Assert.Equal(VaultPath, Assert.IsType<UnlockVaultViewModel>(_window.CurrentPage).Path);
    }

    [Fact]
    public void ComputerLock_WithoutAnOpenVault_DoesNothing()
    {
        var page = _window.CurrentPage;

        _window.LockWithComputer();

        Assert.Same(page, _window.CurrentPage);
    }

    [Fact]
    public void ComputerLock_WithUnsavedChanges_WaitsAndGivesTheRealReason()
    {
        var (vault, page) = ShowVault();
        OpenAndSave();
        page.NewProjectCommand.Execute(null);
        page.ProjectEditor!.Name = "mine";
        page.ProjectEditor.SaveCommand.Execute(null);

        _window.LockWithComputer();

        Assert.False(vault.IsLocked);
        Assert.True(page.IsAutoLockWaiting);
        Assert.StartsWith("The computer was locked or went to sleep", page.AutoLockWaitingText, StringComparison.Ordinal);

        // The idle time runs out too: the first reason stays.
        _time.Advance(TimeSpan.FromMinutes(5));
        _window.CheckIdle();
        Assert.StartsWith("The computer was locked or went to sleep", page.AutoLockWaitingText, StringComparison.Ordinal);
    }

    private UnlockedVault Open()
    {
        Assert.True(VaultService.TryOpen(VaultPath, Password, out var vault));
        _open.Add(vault!);
        return vault!;
    }

    private void OpenAndSave() => Open().Save();
}
