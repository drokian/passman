using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Passman.Core;
using Passman.Core.Storage;
using Passman.Desktop.Resources;
using Passman.Desktop.Services;

namespace Passman.Desktop.ViewModels;

/// <summary>The main window: shows one page at a time and switches between them.</summary>
public sealed partial class MainWindowViewModel : ViewModelBase, INavigator, IDisposable
{
    private readonly IFileDialogService _dialogs;

    /// <summary>Starts on the welcome page.</summary>
    /// <param name="dialogs">The file dialogs.</param>
    public MainWindowViewModel(IFileDialogService dialogs)
    {
        _dialogs = dialogs;
        _currentPage = new WelcomeViewModel(this, dialogs);
    }

    /// <summary>The window title.</summary>
    public string Title { get; } = Strings.MainWindow_Title;

    /// <summary>The app version, from the VERSION file through <see cref="PassmanInfo.Version"/>.</summary>
    public string VersionText { get; } = string.Format(
        CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.About_Version), PassmanInfo.Version);

    /// <summary>The page shown in the window.</summary>
    [ObservableProperty]
    private ViewModelBase _currentPage;

    /// <inheritdoc />
    public void ShowWelcome() => Show(new WelcomeViewModel(this, _dialogs));

    /// <inheritdoc />
    public void ShowCreateVault(string path) => Show(new CreateVaultViewModel(this, path));

    /// <inheritdoc />
    public void ShowUnlockVault(string path) => Show(new UnlockVaultViewModel(this, path));

    /// <inheritdoc />
    public void ShowVault(UnlockedVault vault) => Show(new VaultViewModel(this, vault));

    /// <summary>Locks an open vault, for example when the app closes.</summary>
    public void Dispose() => (CurrentPage as IDisposable)?.Dispose();

    private void Show(ViewModelBase page)
    {
        // Leaving a page that holds an unlocked vault locks it.
        if (!ReferenceEquals(page, CurrentPage))
        {
            (CurrentPage as IDisposable)?.Dispose();
        }

        CurrentPage = page;
    }
}
