using Passman.Core.Storage;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

/// <summary>File dialogs that return preset answers.</summary>
internal sealed class FakeFileDialogs(string? newVaultPath = null, string? existingVaultPath = null, string? saveAsPath = null) : IFileDialogService
{
    public Task<string?> PickNewVaultPathAsync() => Task.FromResult(newVaultPath);

    public Task<string?> PickExistingVaultPathAsync() => Task.FromResult(existingVaultPath);

    public Task<string?> PickSaveAsPathAsync() => Task.FromResult(saveAsPath);
}

/// <summary>Records where a page asked to go.</summary>
internal sealed class FakeNavigator : INavigator, IDisposable
{
    public string? Last { get; private set; }

    public string? Path { get; private set; }

    public UnlockedVault? Vault { get; private set; }

    public void ShowWelcome() => Last = "welcome";

    public void ShowCreateVault(string path) => (Last, Path) = ("create", path);

    public void ShowUnlockVault(string path) => (Last, Path) = ("unlock", path);

    public void ShowVault(UnlockedVault vault) => (Last, Vault) = ("vault", vault);

    public void CloseWindow() => Last = "close";

    public void Dispose() => Vault?.Dispose();
}

/// <summary>A temporary folder, deleted afterwards.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("passman-desktop-tests-").FullName;

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Leftovers in the temp folder are harmless.
        }
    }
}
