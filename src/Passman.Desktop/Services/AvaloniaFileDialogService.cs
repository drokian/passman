using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Passman.Desktop.Resources;

namespace Passman.Desktop.Services;

/// <summary>File dialogs through Avalonia's storage provider, attached to a window.</summary>
/// <param name="owner">The window the dialogs belong to.</param>
internal sealed class AvaloniaFileDialogService(TopLevel owner) : IFileDialogService
{
    /// <summary>Extension of vault files, without the dot.</summary>
    public const string VaultExtension = "passman";

    private static FilePickerFileType VaultFileType => new(Strings.FileDialog_VaultFileType)
    {
        Patterns = ["*." + VaultExtension],
    };

    /// <inheritdoc />
    public Task<string?> PickNewVaultPathAsync() => PickNewFileAsync(Strings.FileDialog_CreateTitle);

    /// <inheritdoc />
    public Task<string?> PickSaveAsPathAsync() => PickNewFileAsync(Strings.FileDialog_SaveAsTitle);

    private async Task<string?> PickNewFileAsync(string title)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = Strings.FileDialog_SuggestedName + "." + VaultExtension,
            DefaultExtension = VaultExtension,
            FileTypeChoices = [VaultFileType],
            ShowOverwritePrompt = false, // Passman never overwrites a file; it says so instead.
        });

        return file?.TryGetLocalPath();
    }

    /// <inheritdoc />
    public async Task<string?> PickExistingVaultPathAsync()
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Strings.FileDialog_OpenTitle,
            AllowMultiple = false,
            FileTypeFilter = [VaultFileType, FilePickerFileTypes.All],
        });

        return files.Count == 1 ? files[0].TryGetLocalPath() : null;
    }
}
