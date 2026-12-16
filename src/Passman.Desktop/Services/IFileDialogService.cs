namespace Passman.Desktop.Services;

/// <summary>
/// Asks the user for a vault file with the operating system's own file dialogs.
/// </summary>
/// <remarks>An interface, so view models can be tested without a window.</remarks>
public interface IFileDialogService
{
    /// <summary>Asks where to create a new vault.</summary>
    /// <returns>The full path, or <see langword="null"/> if the user cancelled.</returns>
    Task<string?> PickNewVaultPathAsync();

    /// <summary>Asks which existing vault to open.</summary>
    /// <returns>The full path, or <see langword="null"/> if the user cancelled.</returns>
    Task<string?> PickExistingVaultPathAsync();

    /// <summary>Asks for a new file to save an open vault to.</summary>
    /// <returns>The full path, or <see langword="null"/> if the user cancelled.</returns>
    Task<string?> PickSaveAsPathAsync();
}
