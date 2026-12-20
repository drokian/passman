using System.Globalization;
using Passman.Core.Storage;

namespace Passman.Desktop.ViewModels;

/// <summary>The main window as its pages see it: switches pages and the user interface language.</summary>
public interface INavigator
{
    /// <summary>Shows the start page.</summary>
    void ShowWelcome();

    /// <summary>Shows the security tips; closing them leads back to the start page.</summary>
    void ShowSecurityTips();

    /// <summary>Asks for a master password for a new vault at <paramref name="path"/>.</summary>
    /// <param name="path">Where the vault will be created.</param>
    void ShowCreateVault(string path);

    /// <summary>Asks for the master password of the vault at <paramref name="path"/>.</summary>
    /// <param name="path">The vault file.</param>
    void ShowUnlockVault(string path);

    /// <summary>Shows an unlocked vault. The page takes ownership of <paramref name="vault"/>.</summary>
    /// <param name="vault">The unlocked vault.</param>
    void ShowVault(UnlockedVault vault);

    /// <summary>
    /// Switches the user interface to <paramref name="language"/> at once, redraws the window in
    /// it and remembers it for the next start.
    /// </summary>
    /// <param name="language">One of <see cref="UiLanguage.Supported"/>.</param>
    /// <returns>Whether the choice could be remembered; the language changes either way.</returns>
    bool ChangeLanguage(CultureInfo language);

    /// <summary>Closes the main window without asking again. Used after the user agreed to lose unsaved changes.</summary>
    void CloseWindow();
}
