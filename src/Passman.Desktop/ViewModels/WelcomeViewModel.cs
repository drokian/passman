using CommunityToolkit.Mvvm.Input;
using Passman.Desktop.Services;

namespace Passman.Desktop.ViewModels;

/// <summary>The start page: create a new vault or open an existing one.</summary>
/// <param name="navigator">Switches pages.</param>
/// <param name="dialogs">The file dialogs.</param>
public sealed partial class WelcomeViewModel(INavigator navigator, IFileDialogService dialogs) : ViewModelBase
{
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
