using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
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
public sealed partial class CreateVaultViewModel : ViewModelBase
{
    private readonly INavigator _navigator;

    /// <summary>Creates the page for a new vault at <paramref name="path"/>.</summary>
    /// <param name="navigator">Switches pages.</param>
    /// <param name="path">Where the vault will be created.</param>
    public CreateVaultViewModel(INavigator navigator, string path)
    {
        _navigator = navigator;
        Path = path;
        UpdateStrength();
    }

    /// <summary>Where the vault will be created.</summary>
    public string Path { get; }

    /// <summary>The master password as typed.</summary>
    /// <remarks>A .NET string cannot be erased from memory; see docs/security-design.md, section 9.</remarks>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _password = string.Empty;

    /// <summary>The master password typed a second time.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordsDiffer))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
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

    /// <summary>Whether the vault is being created. Set before any waiting starts, so Cancel is off at once.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isBusy;

    /// <summary>Why the password is weak, as advice. Empty when it is strong.</summary>
    public ObservableCollection<string> Reasons { get; } = [];

    /// <summary>Whether a confirmation was typed and differs from the password.</summary>
    public bool PasswordsDiffer => Confirmation.Length > 0 && Confirmation != Password;

    /// <summary>Whether the password is not empty and is below the minimum.</summary>
    public bool ShowTooWeak => Password.Length > 0 && !IsStrongEnough;

    partial void OnPasswordChanged(string value)
    {
        UpdateStrength();
        OnPropertyChanged(nameof(PasswordsDiffer));
    }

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

    private bool CanCreate() => !IsBusy && IsStrongEnough && Password == Confirmation;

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

    private void ClearPasswords()
    {
        Password = string.Empty;
        Confirmation = string.Empty;
    }
}
