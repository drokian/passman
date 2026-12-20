using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Passman.Core.Passwords;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// Choosing a master password: typed twice, with its strength estimated on every keystroke and
/// explained. Shared by creating a vault and changing its master password, so both follow the
/// same rule and look the same.
/// </summary>
public abstract partial class NewMasterPasswordViewModel : ViewModelBase
{
    /// <summary>Starts with empty fields.</summary>
    protected NewMasterPasswordViewModel() => UpdateStrength();

    /// <summary>The label of the password field.</summary>
    public abstract string PasswordLabel { get; }

    /// <summary>The label of the field that repeats the password.</summary>
    public abstract string ConfirmationLabel { get; }

    /// <summary>The new master password as typed.</summary>
    /// <remarks>A .NET string cannot be erased from memory; see docs/security-design.md, section 9.</remarks>
    [ObservableProperty]
    private string _password = string.Empty;

    /// <summary>The new master password typed a second time.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordsDiffer))]
    private string _confirmation = string.Empty;

    /// <summary>The score as a number from 0 (very weak) to 4 (very strong), for the meter.</summary>
    [ObservableProperty]
    private int _strengthLevel;

    /// <summary>The score in words, for example "Fair".</summary>
    [ObservableProperty]
    private string _strengthText = string.Empty;

    /// <summary>Whether the password meets the master password minimum.</summary>
    [ObservableProperty]
    private bool _isStrongEnough;

    /// <summary>An error from the last attempt, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>Whether the work is running. Set before any waiting starts, so Cancel is off at once.</summary>
    [ObservableProperty]
    private bool _isBusy;

    /// <summary>Why the password is weak, as advice. Empty when it is strong.</summary>
    public ObservableCollection<string> Reasons { get; } = [];

    /// <summary>Whether a confirmation was typed and differs from the password.</summary>
    public bool PasswordsDiffer => Confirmation.Length > 0 && Confirmation != Password;

    /// <summary>Whether the password is not empty and is below the minimum.</summary>
    public bool ShowTooWeak => Password.Length > 0 && !IsStrongEnough;

    /// <summary>Whether the new password may be used: strong enough and repeated correctly.</summary>
    protected bool IsNewPasswordReady => IsStrongEnough && Password == Confirmation;

    /// <summary>Called when a button may have become available or unavailable.</summary>
    protected abstract void RefreshCommands();

    /// <summary>Empties the fields, so the strings can be garbage collected.</summary>
    public virtual void ClearPasswords()
    {
        Password = string.Empty;
        Confirmation = string.Empty;
    }

    partial void OnPasswordChanged(string value)
    {
        UpdateStrength();
        OnPropertyChanged(nameof(PasswordsDiffer));
        RefreshCommands();
    }

    partial void OnConfirmationChanged(string value) => RefreshCommands();

    partial void OnIsBusyChanged(bool value) => RefreshCommands();

    private void UpdateStrength()
    {
        var strength = PasswordStrengthEstimator.Estimate(Password);
        StrengthLevel = (int)strength.Score;
        StrengthText = UiText.For(strength.Score);
        IsStrongEnough = MasterPasswordPolicy.IsAcceptable(strength);
        OnPropertyChanged(nameof(ShowTooWeak));

        Reasons.Clear();
        if (Password.Length > 0)
        {
            foreach (var reason in strength.Findings.Select(f => f.Reason).Distinct())
            {
                Reasons.Add(UiText.For(reason));
            }
        }
    }
}
