using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Core.FileFormat;
using Passman.Core.Storage;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>Asks for the master password and unlocks an existing vault.</summary>
/// <param name="navigator">Switches pages.</param>
/// <param name="path">The vault file.</param>
public sealed partial class UnlockVaultViewModel(INavigator navigator, string path) : ViewModelBase
{
    /// <summary>The vault file.</summary>
    public string Path { get; } = path;

    /// <summary>The master password as typed.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UnlockCommand))]
    private string _password = string.Empty;

    /// <summary>An error from the last attempt, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>Whether the vault is being unlocked. Set before any waiting starts, so Cancel is off at once.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UnlockCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isBusy;

    private bool CanUnlock() => !IsBusy && Password.Length > 0;

    // Cancelling while the key is derived would still unlock the vault a moment later.
    private bool CanCancel() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanUnlock))]
    private async Task UnlockAsync()
    {
        ErrorMessage = null;
        IsBusy = true;
        var password = Password;

        // Cleared at once: whatever happens next, the typed password should not stay on screen.
        Password = string.Empty;
        try
        {
            // The KDF takes a noticeable moment: run it off the UI thread so the window stays responsive.
            var vault = await Task.Run(() => VaultService.TryOpen(Path, password, out var opened) ? opened : null);
            if (vault is null)
            {
                // Passman cannot tell a wrong password from a modified file (security design, section 7).
                ErrorMessage = Strings.Open_WrongPasswordOrDamaged;
                return;
            }

            navigator.ShowVault(vault);
        }
        catch (VaultFormatException ex)
        {
            ErrorMessage = UiText.For(ex.Error);
        }
        catch (ArgumentException)
        {
            // Text that is not valid Unicode (for example a pasted lone surrogate) cannot be encoded.
            ErrorMessage = Strings.Common_InvalidPassword;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = Strings.Open_ReadFailed;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        Password = string.Empty;
        navigator.ShowWelcome();
    }
}
