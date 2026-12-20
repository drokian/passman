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
    private readonly ClipboardGuard _clipboard;
    private readonly IdleTracker _idle;
    private readonly PreferencesStore _preferences;
    private bool _closeConfirmed;

    /// <summary>Starts on the welcome page.</summary>
    /// <param name="dialogs">The file dialogs.</param>
    /// <param name="clipboard">Copies values from the vault and clears them again.</param>
    /// <param name="time">The clocks for the automatic lock; tests pass their own. Default: the system clocks.</param>
    /// <param name="preferences">
    /// Remembers the language. Default: nothing is remembered, so tests never touch the user's
    /// real preferences; the app passes <see cref="PreferencesStore.ForCurrentUser"/>.
    /// </param>
    public MainWindowViewModel(
        IFileDialogService dialogs, ClipboardGuard clipboard, TimeProvider? time = null, PreferencesStore? preferences = null)
    {
        _dialogs = dialogs;
        _clipboard = clipboard;
        _idle = new IdleTracker(time ?? TimeProvider.System);
        _preferences = preferences ?? new PreferencesStore(null);
        _currentPage = new WelcomeViewModel(this, dialogs);
    }

    /// <summary>The window title.</summary>
    [ObservableProperty]
    private string _title = Strings.MainWindow_Title;

    /// <summary>The app version, from the VERSION file through <see cref="PassmanInfo.Version"/>.</summary>
    [ObservableProperty]
    private string _versionText = FormatVersion();

    /// <summary>
    /// The page shown in the window. It is <see langword="null"/> only for a moment while the
    /// window is redrawn in a new language.
    /// </summary>
    [ObservableProperty]
    private ViewModelBase? _currentPage;

    /// <inheritdoc />
    public void ShowWelcome() => Show(new WelcomeViewModel(this, _dialogs));

    /// <inheritdoc />
    public void ShowSecurityTips() => Show(new SecurityTipsViewModel(ShowWelcome));

    /// <inheritdoc />
    public void ShowCreateVault(string path) => Show(new CreateVaultViewModel(this, path));

    /// <inheritdoc />
    public void ShowUnlockVault(string path) => Show(new UnlockVaultViewModel(this, path));

    /// <inheritdoc />
    public void ShowVault(UnlockedVault vault)
    {
        _idle.RecordActivity(); // the idle time starts when the vault opens
        Show(new VaultViewModel(this, _dialogs, _clipboard, vault));
    }

    /// <summary>
    /// Called on keyboard and mouse input in the window. If the idle time ran out before this
    /// input (for example while the computer slept, between two timer checks), the vault is
    /// locked first: the first touch after waking must not keep it open.
    /// </summary>
    /// <returns>
    /// Whether this input locked the vault. The window then ignores the input, so it cannot act
    /// on the page that was just locked.
    /// </returns>
    public bool RecordActivity()
    {
        if (CheckIdle())
        {
            return true;
        }

        _idle.RecordActivity();
        return false;
    }

    /// <summary>
    /// Called regularly by a timer. Locks an open vault once the user has been inactive for its
    /// <see cref="VaultViewModel.AutoLockAfter"/>.
    /// </summary>
    /// <returns>Whether the vault was locked now.</returns>
    public bool CheckIdle()
    {
        if (CurrentPage is VaultViewModel { IsLocked: false } vault && _idle.IsIdleFor(vault.AutoLockAfter))
        {
            vault.AutoLock();
            return vault.IsLocked;
        }

        return false;
    }

    /// <summary>
    /// Called when the computer locks, switches to another user or goes to sleep. Locks an open
    /// vault at once, however short the user has been inactive.
    /// </summary>
    public void LockWithComputer() => (CurrentPage as VaultViewModel)?.AutoLock(computerLocked: true);

    /// <inheritdoc />
    public bool ChangeLanguage(CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(language);
        var remembered = _preferences.SaveLanguage(language);
        if (Equals(language, UiLanguage.Current))
        {
            return remembered;
        }

        UiLanguage.Apply(language);
        (CurrentPage as VaultViewModel)?.OnLanguageChanged();

        // The views read their texts when they are built, so the page is built again: taking it
        // out of the window and putting it back makes the window create a fresh view for it. The
        // page keeps its state (what is selected, typed or open), because that lives here in the
        // view model, not in the view.
        var page = CurrentPage;
        CurrentPage = null;
        CurrentPage = page;
        Title = Strings.MainWindow_Title;
        VersionText = FormatVersion();
        return remembered;
    }

    /// <inheritdoc />
    public void CloseWindow()
    {
        _closeConfirmed = true;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Raised when the window should close; the window then closes itself.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Called when the user tries to close the window. Returns <see langword="false"/> if the
    /// page first asks whether unsaved changes may be lost.
    /// </summary>
    /// <returns>Whether the window may close now.</returns>
    public bool TryClose() => _closeConfirmed || CurrentPage is not VaultViewModel vault || vault.TryClose();

    /// <summary>Whether a copied value may still be on the clipboard, so closing must clear it first.</summary>
    public bool HoldsClipboardCopy => _clipboard.HoldsCopy;

    /// <summary>
    /// Removes a copied value from the clipboard before the app closes, so the result does not
    /// depend on what each platform does with an exiting app's clipboard data.
    /// </summary>
    /// <returns>A task that completes when the clipboard has been checked; it never fails.</returns>
    public Task ClearClipboardAsync() => _clipboard.ClearAsync();

    /// <summary>Locks an open vault, for example when the app closes.</summary>
    public void Dispose() => (CurrentPage as IDisposable)?.Dispose();

    private static string FormatVersion() => string.Format(
        CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.About_Version), PassmanInfo.Version);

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
