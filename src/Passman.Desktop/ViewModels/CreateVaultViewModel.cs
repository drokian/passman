using CommunityToolkit.Mvvm.Input;
using Passman.Core.Passwords;
using Passman.Core.Storage;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// Chooses the master password of a new vault and creates it.
/// </summary>
/// <remarks>
/// The strength is estimated on every keystroke and explained. "Create" is enabled only when
/// the password meets <see cref="MasterPasswordPolicy"/> and both fields match; Passman.Core
/// checks the same rule again when the vault is created.
/// </remarks>
public sealed partial class CreateVaultViewModel : NewMasterPasswordViewModel
{
    private readonly INavigator _navigator;

    /// <summary>Creates the page for a new vault at <paramref name="path"/>.</summary>
    /// <param name="navigator">Switches pages.</param>
    /// <param name="path">Where the vault will be created.</param>
    public CreateVaultViewModel(INavigator navigator, string path)
    {
        _navigator = navigator;
        Path = path;
    }

    /// <summary>Where the vault will be created.</summary>
    public string Path { get; }

    /// <inheritdoc />
    public override string PasswordLabel => Strings.Create_Password;

    /// <inheritdoc />
    public override string ConfirmationLabel => Strings.Create_Confirmation;

    /// <inheritdoc />
    protected override void RefreshCommands()
    {
        CreateCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    private bool CanCreate() => !IsBusy && IsNewPasswordReady;

    // Cancelling while the vault is being created would leave a vault the user thinks they cancelled.
    private bool CanCancel() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        ErrorMessage = null;
        IsBusy = true;
        var password = Password;
        try
        {
            // The KDF takes a noticeable moment: run it off the UI thread so the window stays responsive.
            var vault = await Task.Run(() => VaultService.Create(Path, password));
            ClearPasswords();
            _navigator.ShowVault(vault);
        }
        catch (ArgumentException)
        {
            // Text that is not valid Unicode (for example a pasted lone surrogate) cannot be encoded.
            ErrorMessage = Strings.Common_InvalidPassword;
        }
        catch (IOException) when (File.Exists(Path))
        {
            ErrorMessage = Strings.Create_FileExists;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = Strings.Create_WriteFailed;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        ClearPasswords();
        _navigator.ShowWelcome();
    }
}
