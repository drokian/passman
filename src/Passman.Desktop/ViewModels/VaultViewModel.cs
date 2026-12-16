using CommunityToolkit.Mvvm.Input;
using Passman.Core.Storage;

namespace Passman.Desktop.ViewModels;

/// <summary>An unlocked vault. For now it shows a summary and can be locked.</summary>
/// <param name="navigator">Switches pages.</param>
/// <param name="vault">The unlocked vault; this page owns it and locks it when it goes away.</param>
public sealed partial class VaultViewModel(INavigator navigator, UnlockedVault vault) : ViewModelBase, IDisposable
{
    /// <summary>The vault file.</summary>
    public string Path => vault.Path;

    /// <summary>The number of projects in the vault.</summary>
    public int ProjectCount => vault.Content.Projects.Count;

    /// <summary>Whether the vault has been locked.</summary>
    public bool IsLocked => vault.IsLocked;

    /// <summary>Zeroes the vault key and forgets the decrypted content.</summary>
    public void Dispose() => vault.Lock();

    [RelayCommand]
    private void Lock()
    {
        var path = vault.Path;
        vault.Lock();
        navigator.ShowUnlockVault(path);
    }
}
