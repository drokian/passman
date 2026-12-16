using Passman.Core.Storage;

namespace Passman.Desktop.ViewModels;

/// <summary>Switches the page shown in the main window.</summary>
public interface INavigator
{
    /// <summary>Shows the start page.</summary>
    void ShowWelcome();

    /// <summary>Asks for a master password for a new vault at <paramref name="path"/>.</summary>
    /// <param name="path">Where the vault will be created.</param>
    void ShowCreateVault(string path);

    /// <summary>Asks for the master password of the vault at <paramref name="path"/>.</summary>
    /// <param name="path">The vault file.</param>
    void ShowUnlockVault(string path);

    /// <summary>Shows an unlocked vault. The page takes ownership of <paramref name="vault"/>.</summary>
    /// <param name="vault">The unlocked vault.</param>
    void ShowVault(UnlockedVault vault);

    /// <summary>Closes the main window without asking again. Used after the user agreed to lose unsaved changes.</summary>
    void CloseWindow();
}
