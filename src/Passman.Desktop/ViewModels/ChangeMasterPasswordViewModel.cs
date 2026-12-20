using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Core.Storage;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// The form that changes the master password: the current one, and the new one typed twice.
/// </summary>
/// <remarks>
/// The current password is asked for although the vault is open, so someone at an unlocked
/// computer cannot lock the owner out. Passman.Core checks it, and the strength of the new
/// password, again (docs/security-design.md, section 7).
/// </remarks>
public sealed partial class ChangeMasterPasswordViewModel : NewMasterPasswordViewModel
{
    private readonly Func<string, string, Task<bool>> _change;
    private readonly Action<bool> _finished;
    private readonly Action _cancel;

    /// <summary>Creates an empty form.</summary>
    /// <param name="change">Changes the password from the first value to the second; <see langword="false"/> if the first is wrong.</param>
    /// <param name="finished">Called after every attempt, with whether the password was changed.</param>
    /// <param name="cancel">Called when the user cancels.</param>
    public ChangeMasterPasswordViewModel(Func<string, string, Task<bool>> change, Action<bool> finished, Action cancel)
    {
        _change = change;
        _finished = finished;
        _cancel = cancel;
    }

    /// <summary>The current master password as typed.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChangeCommand))]
    private string _currentPassword = string.Empty;

    /// <inheritdoc />
    public override string PasswordLabel => Strings.ChangePassword_New;

    /// <inheritdoc />
    public override string ConfirmationLabel => Strings.ChangePassword_NewConfirmation;

    /// <inheritdoc />
    public override void ClearPasswords()
    {
        CurrentPassword = string.Empty;
        base.ClearPasswords();
    }

    /// <inheritdoc />
    protected override void RefreshCommands()
    {
        ChangeCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    private bool CanChange() => !IsBusy && CurrentPassword.Length > 0 && IsNewPasswordReady;

    [RelayCommand(CanExecute = nameof(CanChange))]
    private async Task ChangeAsync()
    {
        ErrorMessage = null;
        IsBusy = true;
        var changed = false;
        try
        {
            changed = await _change(CurrentPassword, Password);
            if (!changed)
            {
                CurrentPassword = string.Empty;
                ErrorMessage = Strings.ChangePassword_WrongCurrent;
            }
        }
        catch (ArgumentException)
        {
            // Text that is not valid Unicode (for example a pasted lone surrogate) cannot be encoded.
            ErrorMessage = Strings.Common_InvalidPassword;
        }
        catch (VaultChangedOnDiskException)
        {
            ErrorMessage = Strings.ChangePassword_ChangedOnDisk;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = Strings.ChangePassword_WriteFailed;
        }
        finally
        {
            IsBusy = false;
            _finished(changed);
        }
    }

    // Cancelling halfway would leave the user unsure which password opens the vault.
    private bool CanCancel() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel() => _cancel();
}
