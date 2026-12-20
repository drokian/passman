using Passman.Core.Passwords;
using Passman.Core.Storage;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// The page texts depend on the UI language, which other tests change: run with them, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class VaultPagesTests : IDisposable
{
    private const string StrongPassword = "correct horse battery staple";

    private readonly TempFolder _folder = new();
    private readonly FakeNavigator _navigator = new();

    public VaultPagesTests() => UiLanguage.Apply(UiLanguage.English);

    public void Dispose()
    {
        _navigator.Dispose();
        _folder.Dispose();
    }

    private string VaultPath => _folder.File("vault.passman");

    [Fact]
    public async Task Welcome_CreateVault_GoesToTheCreatePageWithThePickedPath()
    {
        var page = new WelcomeViewModel(_navigator, new FakeFileDialogs(newVaultPath: VaultPath));

        await page.CreateVaultCommand.ExecuteAsync(null);

        Assert.Equal(("create", VaultPath), (_navigator.Last, _navigator.Path));
    }

    [Fact]
    public async Task Welcome_OpenVault_GoesToTheUnlockPageWithThePickedPath()
    {
        var page = new WelcomeViewModel(_navigator, new FakeFileDialogs(existingVaultPath: VaultPath));

        await page.OpenVaultCommand.ExecuteAsync(null);

        Assert.Equal(("unlock", VaultPath), (_navigator.Last, _navigator.Path));
    }

    [Fact]
    public async Task Welcome_CancelledDialog_StaysOnThePage()
    {
        var page = new WelcomeViewModel(_navigator, new FakeFileDialogs());

        await page.CreateVaultCommand.ExecuteAsync(null);
        await page.OpenVaultCommand.ExecuteAsync(null);

        Assert.Null(_navigator.Last);
    }

    [Theory]
    [InlineData("", "", false)]
    [InlineData("password", "password", false)] // too weak
    [InlineData("correct horse battery", "correct horse battery", false)] // three words: weak
    [InlineData(StrongPassword, "", false)] // not repeated
    [InlineData(StrongPassword, "correct horse battery stapler", false)] // different
    [InlineData(StrongPassword, StrongPassword, true)]
    public void Create_IsEnabledOnlyForAStrongRepeatedPassword(string password, string confirmation, bool enabled)
    {
        var page = new CreateVaultViewModel(_navigator, VaultPath) { Password = password, Confirmation = confirmation };

        Assert.Equal(enabled, page.CreateCommand.CanExecute(null));
        Assert.Equal(MasterPasswordPolicy.IsAcceptable(password), page.IsStrongEnough);
    }

    [Fact]
    public void Create_ShowsTheStrengthAndReasonsWhileTyping()
    {
        var page = new CreateVaultViewModel(_navigator, VaultPath) { Password = "P@ssw0rd2026!" };

        Assert.Equal((int)StrengthScore.VeryWeak, page.StrengthLevel);
        Assert.Equal("Very weak", page.StrengthText);
        Assert.True(page.ShowTooWeak);
        Assert.Contains("It contains a common password.", page.Reasons);
        Assert.Contains("It contains a year. Years are easy to guess.", page.Reasons);

        page.Password = StrongPassword;

        Assert.Equal("Fair", page.StrengthText);
        Assert.False(page.ShowTooWeak);
    }

    [Fact]
    public void Create_EmptyPassword_ShowsNoWarnings()
    {
        var page = new CreateVaultViewModel(_navigator, VaultPath);

        Assert.False(page.ShowTooWeak);
        Assert.Empty(page.Reasons);
        Assert.False(page.PasswordsDiffer);
    }

    [Fact]
    public void Create_PasswordsDiffer_OnlyOnceSomethingIsRepeated()
    {
        var page = new CreateVaultViewModel(_navigator, VaultPath) { Password = StrongPassword };
        Assert.False(page.PasswordsDiffer);

        page.Confirmation = "correct";
        Assert.True(page.PasswordsDiffer);

        page.Confirmation = StrongPassword;
        Assert.False(page.PasswordsDiffer);
    }

    [Fact]
    public async Task Create_CreatesTheVaultAndShowsIt()
    {
        var page = new CreateVaultViewModel(_navigator, VaultPath) { Password = StrongPassword, Confirmation = StrongPassword };

        await page.CreateCommand.ExecuteAsync(null);

        Assert.Equal("vault", _navigator.Last);
        Assert.Equal(VaultPath, _navigator.Vault!.Path);
        Assert.True(File.Exists(VaultPath));
        Assert.Equal((string.Empty, string.Empty), (page.Password, page.Confirmation));
    }

    [Fact]
    public async Task Create_ExistingFile_IsNeverOverwritten()
    {
        await File.WriteAllTextAsync(VaultPath, "not mine");
        var page = new CreateVaultViewModel(_navigator, VaultPath) { Password = StrongPassword, Confirmation = StrongPassword };

        await page.CreateCommand.ExecuteAsync(null);

        Assert.Null(_navigator.Last);
        Assert.Equal("not mine", await File.ReadAllTextAsync(VaultPath));
        Assert.StartsWith("A file with this name already exists.", page.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_MissingFolder_ShowsAWriteError()
    {
        var page = new CreateVaultViewModel(_navigator, _folder.File(Path.Combine("missing", "vault.passman")))
        {
            Password = StrongPassword,
            Confirmation = StrongPassword,
        };

        await page.CreateCommand.ExecuteAsync(null);

        Assert.Null(_navigator.Last);
        Assert.StartsWith("The vault could not be saved there.", page.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_Cancel_ClearsThePasswordsAndGoesBack()
    {
        var page = new CreateVaultViewModel(_navigator, VaultPath) { Password = StrongPassword, Confirmation = StrongPassword };

        page.CancelCommand.Execute(null);

        Assert.Equal("welcome", _navigator.Last);
        Assert.Equal((string.Empty, string.Empty), (page.Password, page.Confirmation));
    }

    [Fact]
    public async Task Create_WhileBusy_CannotBeCancelled()
    {
        var page = new CreateVaultViewModel(_navigator, VaultPath) { Password = StrongPassword, Confirmation = StrongPassword };

        var creating = page.CreateCommand.ExecuteAsync(null);

        // Escape and the Cancel button both go through this command.
        Assert.True(page.IsBusy);
        Assert.False(page.CancelCommand.CanExecute(null));
        await creating;
        Assert.False(page.IsBusy);
    }

    [Fact]
    public async Task Create_PasswordThatIsNotValidUnicode_ShowsAnErrorInsteadOfCrashing()
    {
        // A lone surrogate, as pasted text can contain. Built at run time: xUnit data is stored as UTF-8.
        var password = StrongPassword + " " + new string('\uD800', 1);
        var page = new CreateVaultViewModel(_navigator, VaultPath) { Password = password, Confirmation = password };

        await page.CreateCommand.ExecuteAsync(null);

        Assert.Null(_navigator.Last);
        Assert.False(File.Exists(VaultPath));
        Assert.StartsWith("This password contains characters that cannot be used.", page.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unlock_WhileBusy_CannotBeCancelled()
    {
        VaultService.Create(VaultPath, StrongPassword).Dispose();
        var page = new UnlockVaultViewModel(_navigator, VaultPath) { Password = StrongPassword };

        var unlocking = page.UnlockCommand.ExecuteAsync(null);

        Assert.True(page.IsBusy);
        Assert.False(page.CancelCommand.CanExecute(null));
        await unlocking;
        Assert.False(page.IsBusy);
        Assert.True(page.CancelCommand.CanExecute(null));
    }

    [Fact]
    public async Task Unlock_PasswordThatIsNotValidUnicode_ShowsAnErrorInsteadOfCrashing()
    {
        VaultService.Create(VaultPath, StrongPassword).Dispose();
        var page = new UnlockVaultViewModel(_navigator, VaultPath) { Password = new string('\uDC00', 1) };

        await page.UnlockCommand.ExecuteAsync(null);

        Assert.Null(_navigator.Last);
        Assert.StartsWith("This password contains characters that cannot be used.", page.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unlock_RightPassword_ShowsTheVault()
    {
        VaultService.Create(VaultPath, StrongPassword).Dispose();
        var page = new UnlockVaultViewModel(_navigator, VaultPath) { Password = StrongPassword };

        await page.UnlockCommand.ExecuteAsync(null);

        Assert.Equal("vault", _navigator.Last);
        Assert.False(_navigator.Vault!.IsLocked);
        Assert.Equal(string.Empty, page.Password);
    }

    [Fact]
    public async Task Unlock_WrongPassword_SaysSoAndClearsTheField()
    {
        VaultService.Create(VaultPath, StrongPassword).Dispose();
        var page = new UnlockVaultViewModel(_navigator, VaultPath) { Password = "wrong" };

        await page.UnlockCommand.ExecuteAsync(null);

        Assert.Null(_navigator.Last);
        Assert.Equal("Wrong master password or damaged file.", page.ErrorMessage);
        Assert.Equal(string.Empty, page.Password);
        Assert.False(page.UnlockCommand.CanExecute(null));
    }

    [Fact]
    public async Task Unlock_NotAVault_SaysSo()
    {
        await File.WriteAllTextAsync(VaultPath, "just some text, not a vault");
        var page = new UnlockVaultViewModel(_navigator, VaultPath) { Password = StrongPassword };

        await page.UnlockCommand.ExecuteAsync(null);

        Assert.Equal("This file is not a Passman vault, or it is damaged.", page.ErrorMessage);
    }

    [Fact]
    public async Task Unlock_MissingFile_SaysItCannotBeRead()
    {
        var page = new UnlockVaultViewModel(_navigator, VaultPath) { Password = StrongPassword };

        await page.UnlockCommand.ExecuteAsync(null);

        Assert.StartsWith("The file could not be read.", page.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Vault_Lock_LocksAndAsksForThePasswordAgain()
    {
        var vault = VaultService.Create(VaultPath, StrongPassword);
        var page = new VaultViewModel(_navigator, new FakeFileDialogs(), new ClipboardGuard(new FakeClipboard()), vault);
        Assert.Empty(page.Projects);

        page.LockCommand.Execute(null);

        Assert.True(vault.IsLocked);
        Assert.Equal(("unlock", VaultPath), (_navigator.Last, _navigator.Path));
    }

    [Fact]
    public void MainWindow_LeavingTheVaultPage_LocksTheVault()
    {
        var window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(new FakeClipboard()));
        var vault = VaultService.Create(VaultPath, StrongPassword);

        window.ShowVault(vault);
        Assert.IsType<VaultViewModel>(window.CurrentPage);

        window.ShowWelcome();

        Assert.True(vault.IsLocked);
        Assert.IsType<WelcomeViewModel>(window.CurrentPage);
    }

    [Fact]
    public void MainWindow_Dispose_LocksAnOpenVault()
    {
        var window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(new FakeClipboard()));
        var vault = VaultService.Create(VaultPath, StrongPassword);
        window.ShowVault(vault);

        window.Dispose();

        Assert.True(vault.IsLocked);
    }
}
