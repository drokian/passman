using Passman.Core.Model;
using Passman.Core.Storage;
using Passman.Desktop.Resources;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// The messages depend on the UI language, which other tests change: run with them, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class ChangeMasterPasswordTests : IDisposable
{
    private const string OldPassword = "correct horse battery staple";
    private const string NewPassword = "violet tractor humming lantern";

    private readonly TempFolder _folder = new();
    private readonly FakeNavigator _navigator = new();
    private readonly List<UnlockedVault> _open = [];

    public ChangeMasterPasswordTests() => UiLanguage.Apply(UiLanguage.English);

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

    private (UnlockedVault Vault, VaultViewModel Page, ChangeMasterPasswordViewModel Form) OpenForm(
        string current = OldPassword, string password = NewPassword, string confirmation = NewPassword)
    {
        var vault = VaultService.Create(VaultPath, OldPassword);
        _open.Add(vault);
        var page = new VaultViewModel(
            _navigator, new FakeFileDialogs(), new ClipboardGuard(new FakeClipboard(), new ManualDelay().Wait), vault);
        page.OpenSettingsCommand.Execute(null);
        page.OpenChangeMasterPasswordCommand.Execute(null);
        var form = page.MasterPasswordEditor!;
        (form.CurrentPassword, form.Password, form.Confirmation) = (current, password, confirmation);
        return (vault, page, form);
    }

    private bool Opens(string password)
    {
        var opened = VaultService.TryOpen(VaultPath, password, out var vault);
        vault?.Dispose();
        return opened;
    }

    private static void AssertEmpty(ChangeMasterPasswordViewModel form)
    {
        Assert.Empty(form.CurrentPassword);
        Assert.Empty(form.Password);
        Assert.Empty(form.Confirmation);
    }

    [Theory]
    [InlineData(OldPassword, NewPassword, NewPassword, true)]
    [InlineData("", NewPassword, NewPassword, false)]
    [InlineData(OldPassword, NewPassword, "", false)]
    [InlineData(OldPassword, NewPassword, "violet tractor humming lanterm", false)]
    [InlineData(OldPassword, "123456", "123456", false)]
    public void Change_NeedsTheCurrentAndAStrongRepeatedPassword(string current, string password, string confirmation, bool enabled)
    {
        var form = new ChangeMasterPasswordViewModel((_, _) => Task.FromResult(true), _ => { }, () => { })
        {
            CurrentPassword = current,
            Password = password,
            Confirmation = confirmation,
        };

        Assert.Equal(enabled, form.ChangeCommand.CanExecute(null));
    }

    [Fact]
    public async Task Change_ReplacesThePassword_AndReturnsToSettings()
    {
        var (vault, page, form) = OpenForm();
        vault.Save(); // makes a .bak that the old password opens
        Assert.True(File.Exists(VaultPath + ".bak"));

        await form.ChangeCommand.ExecuteAsync(null);

        Assert.True(Opens(NewPassword));
        Assert.False(Opens(OldPassword));
        Assert.False(File.Exists(VaultPath + ".bak"));
        Assert.Null(page.MasterPasswordEditor);
        Assert.True(page.ShowSettingsForm);
        Assert.True(page.MasterPasswordChanged);
        Assert.False(page.HasUnsavedChanges);
        AssertEmpty(form);

        // The session goes on with the new key.
        vault.Content.Projects.Add(new Project { Id = Guid.NewGuid(), Name = "After" });
        vault.Save();
        Assert.True(Opens(NewPassword));
    }

    [Fact]
    public async Task Change_WithAWrongCurrentPassword_ChangesNothing()
    {
        var (_, page, form) = OpenForm(current: "not the password");

        await form.ChangeCommand.ExecuteAsync(null);

        Assert.Equal(Strings.ChangePassword_WrongCurrent, form.ErrorMessage);
        Assert.Empty(form.CurrentPassword);
        Assert.Equal(NewPassword, form.Password);
        Assert.Same(form, page.MasterPasswordEditor);
        Assert.False(page.MasterPasswordChanged);
        Assert.True(page.LockCommand.CanExecute(null));
        Assert.True(Opens(OldPassword));
    }

    [Fact]
    public async Task Change_WhenAnotherProgramChangedTheFile_IsRefused()
    {
        var (_, page, form) = OpenForm();
        Assert.True(VaultService.TryOpen(VaultPath, OldPassword, out var other));
        _open.Add(other!);
        other!.Save();

        await form.ChangeCommand.ExecuteAsync(null);

        Assert.Equal(Strings.ChangePassword_ChangedOnDisk, form.ErrorMessage);
        Assert.False(page.HasUnsavedChanges);
        Assert.True(Opens(OldPassword));
    }

    [Fact]
    public async Task Change_WhenTheFileCannotBeWritten_KeepsTheOldPassword()
    {
        var (_, page, form) = OpenForm();
        Directory.CreateDirectory(VaultPath + ".tmp"); // blocks the temporary file

        await form.ChangeCommand.ExecuteAsync(null);

        Assert.Equal(Strings.ChangePassword_WriteFailed, form.ErrorMessage);
        Assert.False(page.HasUnsavedChanges);
        Assert.True(Opens(OldPassword));
    }

    [Fact]
    public async Task Change_WithTextThatIsNotValidUnicode_ShowsAnError()
    {
        var (_, _, form) = OpenForm(current: "abc" + (char)0xD800);

        await form.ChangeCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Common_InvalidPassword, form.ErrorMessage);
        Assert.False(form.IsBusy);
    }

    [Fact]
    public async Task WhileChanging_LockAndCancelAreOff_AndAutoLockWaits()
    {
        var (vault, page, form) = OpenForm();

        var changing = form.ChangeCommand.ExecuteAsync(null);
        Assert.True(page.IsChangingMasterPassword);
        Assert.False(page.LockCommand.CanExecute(null));
        Assert.False(form.CancelCommand.CanExecute(null));
        page.AutoLock();
        Assert.False(vault.IsLocked);
        await changing;

        Assert.True(vault.IsLocked);
        Assert.Equal("unlock", _navigator.Last);
        Assert.True(Opens(NewPassword));
    }

    [Fact]
    public async Task WhileChanging_ClosingWaitsUntilThePasswordIsChanged()
    {
        var (_, page, form) = OpenForm();

        var changing = form.ChangeCommand.ExecuteAsync(null);
        Assert.False(page.TryClose());
        Assert.Null(_navigator.Last);
        await changing;

        Assert.Equal("close", _navigator.Last);
        Assert.True(page.TryClose());
    }

    [Fact]
    public async Task WhileChanging_ClosingIsDroppedIfTheChangeFails()
    {
        var (_, page, form) = OpenForm(current: "not the password");

        var changing = form.ChangeCommand.ExecuteAsync(null);
        Assert.False(page.TryClose());
        await changing;

        Assert.Null(_navigator.Last);
        Assert.Equal(Strings.ChangePassword_WrongCurrent, form.ErrorMessage);
    }

    [Fact]
    public async Task AppExitWhileChanging_LeavesTheVaultLocked()
    {
        var (vault, page, form) = OpenForm();

        var changing = form.ChangeCommand.ExecuteAsync(null);
        page.Dispose();
        await changing;

        Assert.True(vault.IsLocked);
        Assert.Null(_navigator.Last);
    }

    [Fact]
    public void Cancel_ClearsTheFields_AndKeepsWhatWasTypedInSettings()
    {
        var (_, page, form) = OpenForm();
        page.SettingsEditor!.AutoLockMinutesText = "15";
        Assert.False(page.ShowSettingsForm);

        form.CancelCommand.Execute(null);

        AssertEmpty(form);
        Assert.Null(page.MasterPasswordEditor);
        Assert.True(page.ShowSettingsForm);
        Assert.Equal("15", page.SettingsEditor.AutoLockMinutesText);
        Assert.False(page.MasterPasswordChanged);
    }

    [Fact]
    public void Lock_DropsTheOpenForm()
    {
        var (vault, page, form) = OpenForm();

        page.LockCommand.Execute(null);

        Assert.True(vault.IsLocked);
        AssertEmpty(form);
    }

    [Fact]
    public void Open_IsOffWhileChangesAreUnsaved()
    {
        var (_, page, form) = OpenForm();
        form.CancelCommand.Execute(null);
        Directory.CreateDirectory(VaultPath + ".tmp");
        page.SettingsEditor!.AutoLockMinutesText = "15";
        page.SettingsEditor.SaveCommand.Execute(null);
        Assert.True(page.HasUnsavedChanges);

        page.OpenSettingsCommand.Execute(null);

        Assert.False(page.OpenChangeMasterPasswordCommand.CanExecute(null));
    }
}
