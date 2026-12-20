using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Desktop.Services;

namespace Passman.Desktop.ViewModels;

/// <summary>The start page: create a new vault or open an existing one, and choose the language.</summary>
/// <param name="navigator">Switches pages and the language.</param>
/// <param name="dialogs">The file dialogs.</param>
public sealed partial class WelcomeViewModel(INavigator navigator, IFileDialogService dialogs) : ViewModelBase
{
    /// <summary>The languages, so one can be chosen before a vault exists.</summary>
    [ObservableProperty]
    private IReadOnlyList<LanguageOption> _languages = LanguageOption.All();

    /// <summary>Whether the last language choice could not be remembered for the next start.</summary>
    [ObservableProperty]
    private bool _languageNotRemembered;

    [RelayCommand]
    private void ChangeLanguage(CultureInfo language)
    {
        LanguageNotRemembered = !navigator.ChangeLanguage(language);
        Languages = LanguageOption.All(); // marks the language now in use
    }

    [RelayCommand]
    private void ShowSecurityTips() => navigator.ShowSecurityTips();

    [RelayCommand]
    private async Task CreateVaultAsync()
    {
        var path = await dialogs.PickNewVaultPathAsync();
        if (path is not null)
        {
            navigator.ShowCreateVault(path);
        }
    }

    [RelayCommand]
    private async Task OpenVaultAsync()
    {
        var path = await dialogs.PickExistingVaultPathAsync();
        if (path is not null)
        {
            navigator.ShowUnlockVault(path);
        }
    }
}
