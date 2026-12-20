using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Core.Cryptography;
using Passman.Core.Model;
using Passman.Core.Storage;
using Passman.Desktop.Resources;
using Passman.Desktop.Services;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// An unlocked vault: its projects, their entries, and the forms that change them.
/// </summary>
/// <remarks>
/// <para>
/// Every confirmed change (saving a form, deleting something) is written to the file at once.
/// Unsaved changes exist only after a save failed; the page then says why and offers a way out:
/// "Save as" if someone else changed the file, "Try again" if it could not be written.
/// Locking or closing with unsaved changes asks first.
/// </para>
/// <para>
/// Saving runs on the UI thread. It derives no key, so it takes milliseconds, and the content
/// cannot change while it is being serialized (<see cref="UnlockedVault"/> is not thread-safe).
/// </para>
/// <para>
/// Changing the master password derives two keys, so it runs in the background. Until it is
/// done nothing else may use the vault: the form blocks the page, the Lock button is off, and an
/// automatic lock or closing the window waits (<see cref="IsChangingMasterPassword"/>). Locking
/// in the middle would let the change put a new key into a vault that is already locked.
/// </para>
/// </remarks>
public sealed partial class VaultViewModel : ViewModelBase, IDisposable
{
    private readonly INavigator _navigator;
    private readonly IFileDialogService _dialogs;
    private readonly ClipboardGuard _clipboard;
    private readonly UnlockedVault _vault;
    private PendingDiscard _pendingDiscard;

    // Why the automatic lock waits: the computer locked or slept, rather than the idle time ran out.
    private bool _waitingSinceComputerLock;

    // The project that holds the entry in the open entry form.
    private Project? _editingProject;

    // Set while the project list is rebuilt, so re-selecting a project does not end a search.
    private bool _refreshingProjects;

    // The project that was selected when a search started, selected again when it ends.
    private Project? _projectBeforeSearch;
    private bool _wasSearching;

    // What happened to the last copied value; the message is built from it in the current language.
    private ClipboardState _clipboardState;
    private int _copiedClearSeconds;

    // Asked for while the master password was being changed, and done right after it.
    private bool _lockAfterChange;
    private bool _closeAfterChange;
    private bool _disposed;

    /// <summary>Shows <paramref name="vault"/>; this page owns it and locks it when it goes away.</summary>
    /// <param name="navigator">Switches pages.</param>
    /// <param name="dialogs">The file dialogs, for "Save as".</param>
    /// <param name="clipboard">Copies values and clears the clipboard again.</param>
    /// <param name="vault">The unlocked vault.</param>
    public VaultViewModel(INavigator navigator, IFileDialogService dialogs, ClipboardGuard clipboard, UnlockedVault vault)
    {
        _navigator = navigator;
        _dialogs = dialogs;
        _clipboard = clipboard;
        _vault = vault;
        _clipboard.Cleared += OnClipboardCleared;
        RefreshProjects(select: null);
    }

    private enum ClipboardState
    {
        None,
        Copied,
        Cleared,
        CopyFailed,
    }

    private enum PendingDiscard
    {
        None,
        Lock,
        Reload,
        Close,
    }

    /// <summary>Why the last save failed.</summary>
    public enum SaveProblem
    {
        /// <summary>The last save succeeded.</summary>
        None,

        /// <summary>Another program changed or removed the file after it was opened.</summary>
        ChangedOnDisk,

        /// <summary>The file could not be written.</summary>
        WriteFailed,
    }

    /// <summary>The vault file.</summary>
    public string Path => _vault.Path;

    /// <summary>The vault's file name, as the page heading.</summary>
    public string FileName => System.IO.Path.GetFileName(_vault.Path);

    /// <summary>Whether the vault has been locked.</summary>
    public bool IsLocked => _vault.IsLocked;

    /// <summary>The projects, sorted by name.</summary>
    public ObservableCollection<ProjectItemViewModel> Projects { get; } = [];

    /// <summary>The entries of the selected project, sorted by title.</summary>
    public ObservableCollection<EntryItemViewModel> Entries { get; } = [];

    /// <summary>
    /// The search text. While it is not blank, the entry list shows matching entries from all
    /// projects instead of the selected project's entries (see <see cref="EntrySearch"/>).
    /// </summary>
    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>Whether a search is active.</summary>
    public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

    /// <summary>The heading of the entry list.</summary>
    public string EntriesHeading => IsSearching ? Strings.Vault_SearchResults : Strings.Vault_Entries;

    /// <summary>The selected project.</summary>
    [ObservableProperty]
    private ProjectItemViewModel? _selectedProject;

    /// <summary>The selected entry, shown in the details pane.</summary>
    [ObservableProperty]
    private EntryItemViewModel? _selectedEntry;

    /// <summary>The open project form, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private ProjectEditorViewModel? _projectEditor;

    /// <summary>The open entry form, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private EntryEditorViewModel? _entryEditor;

    /// <summary>The open Settings form, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private SettingsEditorViewModel? _settingsEditor;

    /// <summary>The open security tips, or <see langword="null"/>. The vault stays open and still locks itself.</summary>
    [ObservableProperty]
    private SecurityTipsViewModel? _securityTips;

    /// <summary>
    /// The open form for changing the master password, or <see langword="null"/>. It covers the
    /// Settings form, which stays open behind it and keeps what was typed there.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSettingsForm))]
    private ChangeMasterPasswordViewModel? _masterPasswordEditor;

    /// <summary>Whether the master password is being changed in the background right now.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LockCommand))]
    private bool _isChangingMasterPassword;

    /// <summary>Whether to say that the master password was changed.</summary>
    [ObservableProperty]
    private bool _masterPasswordChanged;

    /// <summary>Whether the Settings form itself is shown.</summary>
    public bool ShowSettingsForm => SettingsEditor is not null && MasterPasswordEditor is null;

    /// <summary>Whether the last language choice could not be remembered for the next start.</summary>
    [ObservableProperty]
    private bool _languageNotRemembered;

    /// <summary>Whether the page asks to confirm deleting the selected project.</summary>
    [ObservableProperty]
    private bool _isConfirmingProjectDelete;

    /// <summary>Whether the page asks to confirm deleting the selected entry.</summary>
    [ObservableProperty]
    private bool _isConfirmingEntryDelete;

    /// <summary>Whether the page asks to confirm losing unsaved changes.</summary>
    [ObservableProperty]
    private bool _isConfirmingDiscard;

    /// <summary>Why the last save failed, or <see cref="SaveProblem.None"/>.</summary>
    [ObservableProperty]
    private SaveProblem _lastSaveProblem;

    /// <summary>Why "Save as" failed, or <see langword="null"/>.</summary>
    [ObservableProperty]
    private string? _saveAsError;

    /// <summary>What happened to the last copied value, or <see langword="null"/>.</summary>
    public string? ClipboardMessage => _clipboardState switch
    {
        ClipboardState.Copied => string.Format(
            CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Clipboard_Copied), _copiedClearSeconds),
        ClipboardState.Cleared => Strings.Clipboard_Cleared,
        ClipboardState.CopyFailed => Strings.Clipboard_CopyFailed,
        _ => null,
    };

    /// <summary>
    /// Whether to remind the user that other clipboard tools may keep their own copy. Shown while
    /// a copied value may be on the clipboard.
    /// </summary>
    [ObservableProperty]
    private bool _showClipboardNote;

    /// <summary>Whether <see cref="ClipboardMessage"/> is shown.</summary>
    public bool HasClipboardMessage => ClipboardMessage is not null;

    /// <summary>
    /// Whether the automatic lock is due but waits, because locking now would lose changes that
    /// could not be saved. Nobody is there to answer a question, so the page says so instead.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoLockWaitingText))]
    private bool _isAutoLockWaiting;

    /// <summary>
    /// How long the user may be inactive before the vault locks itself. A stored value outside
    /// the allowed range falls back to the default instead of locking at once or hardly ever.
    /// </summary>
    public TimeSpan AutoLockAfter => TimeSpan.FromMinutes(_vault.Content.Settings.AutoLockMinutesOrDefault());

    /// <summary>Why the automatic lock waits, in words.</summary>
    public string AutoLockWaitingText => _waitingSinceComputerLock
        ? Strings.AutoLock_WaitingComputer
        : string.Format(
            CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.AutoLock_Waiting), (int)AutoLockAfter.TotalMinutes);

    /// <summary>Whether the vault in memory has changes that are not in the file.</summary>
    public bool HasUnsavedChanges => LastSaveProblem != SaveProblem.None;

    /// <summary>Why the last save failed, in words.</summary>
    public string? SaveProblemText => LastSaveProblem switch
    {
        SaveProblem.ChangedOnDisk => Strings.Save_ChangedOnDisk,
        SaveProblem.WriteFailed => Strings.Save_WriteFailed,
        _ => null,
    };

    /// <summary>Whether trying the same save again can help (not when someone else changed the file).</summary>
    public bool CanRetrySave => LastSaveProblem == SaveProblem.WriteFailed;

    /// <summary>Whether no form or question is open, so the lists and buttons can be used.</summary>
    public bool IsIdle =>
        ProjectEditor is null && EntryEditor is null && SettingsEditor is null && SecurityTips is null
        && !IsConfirmingProjectDelete && !IsConfirmingEntryDelete && !IsConfirmingDiscard;

    /// <summary>Whether the vault has any projects.</summary>
    public bool HasProjects => Projects.Count > 0;

    /// <summary>Whether to say that a project must be selected first.</summary>
    public bool ShowSelectProject => HasProjects && SelectedProject is null && !IsSearching;

    /// <summary>Whether to say that the selected project has no entries.</summary>
    public bool ShowNoEntries => !IsSearching && SelectedProject is not null && Entries.Count == 0;

    /// <summary>Whether to say that nothing matches the search.</summary>
    public bool ShowNoMatches => IsSearching && Entries.Count == 0;

    /// <summary>Whether the details of the selected entry are shown.</summary>
    public bool ShowEntryDetails => EntryEditor is null && SettingsEditor is null && SecurityTips is null && SelectedEntry is not null;

    /// <summary>Whether to say that an entry can be selected.</summary>
    public bool ShowSelectEntry =>
        EntryEditor is null && SettingsEditor is null && SecurityTips is null && SelectedEntry is null && Entries.Count > 0;

    /// <summary>The question asked before deleting the selected project.</summary>
    public string ProjectDeleteQuestion => SelectedProject is null
        ? string.Empty
        : string.Format(
            CultureInfo.CurrentCulture,
            CompositeFormat.Parse(Strings.Project_ConfirmDelete),
            SelectedProject.Name,
            SelectedProject.Model.Entries.Count);

    /// <summary>The question asked before deleting the selected entry.</summary>
    public string EntryDeleteQuestion => SelectedEntry is null
        ? string.Empty
        : string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Entry_ConfirmDelete), SelectedEntry.Title);

    /// <summary>
    /// Called before the window closes. Returns <see langword="false"/> and asks the user first
    /// if closing would lose unsaved changes.
    /// </summary>
    /// <returns>Whether the window may close now.</returns>
    public bool TryClose()
    {
        if (IsChangingMasterPassword)
        {
            _closeAfterChange = true;
            return false;
        }

        if (!HasUnsavedChanges)
        {
            return true;
        }

        AskToDiscard(PendingDiscard.Close);
        return false;
    }

    /// <summary>
    /// Zeroes the vault key, forgets the decrypted content and removes a copied value from the
    /// clipboard. Every way of leaving the page (Lock, Reload, closing the app) ends here.
    /// </summary>
    public void Dispose()
    {
        _clipboard.Cleared -= OnClipboardCleared;

        // Runs on: the clipboard is used asynchronously. When the app closes, the window first
        // waits for this (MainWindowViewModel.ClearClipboardAsync), so it is not cut short.
        _ = _clipboard.ClearAsync();
        _disposed = true;
        _vault.Lock();
    }

    partial void OnSearchTextChanged(string value)
    {
        var keepEntry = SelectedEntry?.Model;
        if (IsSearching && !_wasSearching)
        {
            // Results come from all projects: no project is selected while searching, so the
            // project buttons cannot act on a project the results are not limited to.
            _projectBeforeSearch = SelectedProject?.Model;
            SelectProjectQuietly(null);
        }
        else if (!IsSearching && _wasSearching && SelectedProject is null)
        {
            SelectProjectQuietly(_projectBeforeSearch);
        }

        _wasSearching = IsSearching;
        RefreshEntries(select: keepEntry);
        OnPropertyChanged(nameof(IsSearching));
        OnPropertyChanged(nameof(EntriesHeading));
        OnPropertyChanged(nameof(ShowSelectProject));
        RefreshCommands();
    }

    partial void OnSelectedProjectChanged(ProjectItemViewModel? value)
    {
        if (IsSearching && value is not null && !_refreshingProjects)
        {
            // Choosing a project ends the search and shows that project's entries.
            SearchText = string.Empty;
        }
        else
        {
            RefreshEntries(select: null);
        }

        OnPropertyChanged(nameof(ShowSelectProject));
        OnPropertyChanged(nameof(ProjectDeleteQuestion));
        RefreshCommands();
    }

    partial void OnSelectedEntryChanged(EntryItemViewModel? value)
    {
        OnPropertyChanged(nameof(ShowEntryDetails));
        OnPropertyChanged(nameof(ShowSelectEntry));
        OnPropertyChanged(nameof(EntryDeleteQuestion));
        RefreshCommands();
    }

    partial void OnProjectEditorChanged(ProjectEditorViewModel? value) => OnStateChanged();

    partial void OnEntryEditorChanged(EntryEditorViewModel? value)
    {
        OnPropertyChanged(nameof(ShowEntryDetails));
        OnPropertyChanged(nameof(ShowSelectEntry));
        OnStateChanged();
    }

    partial void OnSettingsEditorChanged(SettingsEditorViewModel? value)
    {
        MasterPasswordChanged = false; // the message belongs to the form that was open
        OnPropertyChanged(nameof(ShowSettingsForm));
        OnPropertyChanged(nameof(ShowEntryDetails));
        OnPropertyChanged(nameof(ShowSelectEntry));
        OnStateChanged();
    }

    partial void OnSecurityTipsChanged(SecurityTipsViewModel? value)
    {
        OnPropertyChanged(nameof(ShowEntryDetails));
        OnPropertyChanged(nameof(ShowSelectEntry));
        OnStateChanged();
    }

    partial void OnIsConfirmingProjectDeleteChanged(bool value) => OnStateChanged();

    partial void OnIsConfirmingEntryDeleteChanged(bool value) => OnStateChanged();

    partial void OnIsConfirmingDiscardChanged(bool value) => OnStateChanged();

    partial void OnLastSaveProblemChanged(SaveProblem value)
    {
        if (value == SaveProblem.None)
        {
            IsAutoLockWaiting = false; // the next idle check locks as usual
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(SaveProblemText));
        OnPropertyChanged(nameof(CanRetrySave));
        RefreshCommands();
    }

    // ----- Projects -----

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void NewProject() => ProjectEditor = new ProjectEditorViewModel(null, SaveProject, CloseForms);

    [RelayCommand(CanExecute = nameof(CanChangeProject))]
    private void EditProject() => ProjectEditor = new ProjectEditorViewModel(SelectedProject!.Model, SaveProject, CloseForms);

    [RelayCommand(CanExecute = nameof(CanChangeProject))]
    private void DeleteProject() => IsConfirmingProjectDelete = true;

    [RelayCommand]
    private void ConfirmDeleteProject()
    {
        if (SelectedProject is { } project)
        {
            _vault.Content.Projects.Remove(project.Model);
            TrySave();
            RefreshProjects(select: null);
        }

        IsConfirmingProjectDelete = false;
    }

    private void SaveProject(ProjectEditorViewModel editor)
    {
        var project = editor.Existing;
        if (project is null)
        {
            project = new Project { Id = Guid.NewGuid(), Name = string.Empty };
            editor.ApplyTo(project);
            _vault.Content.Projects.Add(project);
        }
        else
        {
            editor.ApplyTo(project);
        }

        TrySave();
        ProjectEditor = null;
        RefreshProjects(select: project);
    }

    // ----- Entries -----

    [RelayCommand(CanExecute = nameof(CanAddEntry))]
    private void NewEntry()
    {
        _editingProject = SelectedProject!.Model;
        EntryEditor = new EntryEditorViewModel(null, SaveEntry, CloseForms);
    }

    [RelayCommand(CanExecute = nameof(CanChangeEntry))]
    private void EditEntry()
    {
        _editingProject = SelectedEntry!.Project;
        EntryEditor = new EntryEditorViewModel(SelectedEntry.Model, SaveEntry, CloseForms);
    }

    [RelayCommand(CanExecute = nameof(CanChangeEntry))]
    private void DeleteEntry() => IsConfirmingEntryDelete = true;

    [RelayCommand]
    private void ConfirmDeleteEntry()
    {
        if (SelectedEntry is { } entry)
        {
            entry.Project.Entries.Remove(entry.Model);
            TrySave();
            RefreshProjectItem(entry.Project);
            RefreshEntries(select: null);
        }

        IsConfirmingEntryDelete = false;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        IsConfirmingProjectDelete = false;
        IsConfirmingEntryDelete = false;
    }

    private void SaveEntry(EntryEditorViewModel editor)
    {
        var project = _editingProject;
        if (project is null)
        {
            return;
        }

        var now = NowUtc();
        var entry = editor.Existing;
        if (entry is null)
        {
            entry = editor.CreateEntry(now);
            project.Entries.Add(entry);
        }
        else
        {
            editor.ApplyTo(entry, now);
        }

        TrySave();
        EntryEditor = null;
        RefreshProjectItem(project);
        RefreshEntries(select: entry);
    }

    // ----- Clipboard -----

    [RelayCommand]
    private Task CopyUsernameAsync() => CopyAsync(SelectedEntry?.Model.Username);

    [RelayCommand]
    private Task CopySecretAsync() => CopyAsync(SelectedEntry?.Model.Secret);

    [RelayCommand]
    private Task CopyUrlAsync() => CopyAsync(SelectedEntry?.Model.Url);

    [RelayCommand]
    private Task CopyFieldAsync(FieldDisplay? field) => CopyAsync(field?.Model.Value);

    /// <summary>
    /// Copies a value of the selected entry. Every value copied from the vault is treated alike:
    /// it is marked for clipboard tools to skip and is cleared again after the configured time.
    /// </summary>
    private async Task CopyAsync(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        // A stored value outside the allowed range falls back to the default instead of
        // clearing at once or leaving the value for hours.
        var seconds = _vault.Content.Settings.ClipboardClearSecondsOrDefault();
        if (await _clipboard.CopyAsync(value, TimeSpan.FromSeconds(seconds)))
        {
            _copiedClearSeconds = seconds;
            SetClipboardState(ClipboardState.Copied);
            ShowClipboardNote = true;
        }
        else
        {
            SetClipboardState(ClipboardState.CopyFailed);
        }
    }

    private void OnClipboardCleared(object? sender, bool removed)
    {
        SetClipboardState(removed ? ClipboardState.Cleared : ClipboardState.None);
        ShowClipboardNote = false;
    }

    private void SetClipboardState(ClipboardState state)
    {
        _clipboardState = state;
        OnPropertyChanged(nameof(ClipboardMessage));
        OnPropertyChanged(nameof(HasClipboardMessage));
    }

    // ----- Security tips -----

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void OpenSecurityTips() => SecurityTips = new SecurityTipsViewModel(CloseForms);

    // ----- Settings -----

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void OpenSettings() => SettingsEditor = new SettingsEditorViewModel(_vault.Content.Settings, SaveSettings, CloseForms);

    /// <summary>
    /// Saves changed times into the vault, which is written at once like every other change, and
    /// switches the language if another one was chosen. The language is not part of the vault:
    /// the main window remembers it on this computer. So changing only the language does not
    /// write the vault file.
    /// </summary>
    private void SaveSettings(SettingsEditorViewModel editor)
    {
        var settings = _vault.Content.Settings;
        if (editor.AutoLockMinutes != settings.AutoLockMinutes || editor.ClipboardClearSeconds != settings.ClipboardClearSeconds)
        {
            editor.ApplyTo(settings);
            TrySave();
        }

        SettingsEditor = null;
        OnPropertyChanged(nameof(AutoLockAfter));
        OnPropertyChanged(nameof(AutoLockWaitingText));

        var language = editor.SelectedLanguage.Culture;
        LanguageNotRemembered = !Equals(language, UiLanguage.Current) && !_navigator.ChangeLanguage(language);
    }

    /// <summary>
    /// Called by the main window after the user interface language changed, before the page is
    /// drawn again. Texts built from codes follow the new language by themselves; a message
    /// about an earlier "Save as" attempt is dropped rather than shown in the old language.
    /// </summary>
    public void OnLanguageChanged() => SaveAsError = null;

    // ----- Master password -----

    // With unsaved changes the page first needs a decision about them: if another program changed
    // the file, changing the password would be refused as well.
    private bool CanOpenChangeMasterPassword() => SettingsEditor is not null && !HasUnsavedChanges;

    [RelayCommand(CanExecute = nameof(CanOpenChangeMasterPassword))]
    private void OpenChangeMasterPassword()
    {
        MasterPasswordChanged = false;
        MasterPasswordEditor = new ChangeMasterPasswordViewModel(
            ChangeMasterPasswordAsync, OnChangeMasterPasswordFinished, CloseMasterPasswordEditor);
    }

    private async Task<bool> ChangeMasterPasswordAsync(string currentPassword, string newPassword)
    {
        // A vault may be protected by weaker key derivation than new vaults need today. It still
        // opens, but a new password gets at least the current minimum, so use the default then.
        var kdf = _vault.Kdf.MeetsMinimumForNewVault ? null : KeyDerivationFunctions.Default;
        IsChangingMasterPassword = true;
        try
        {
            return await Task.Run(() => _vault.ChangeMasterPassword(currentPassword, newPassword, kdf));
        }
        catch (ObjectDisposedException) when (_disposed)
        {
            // The app exited before the change began: nothing was written.
            return false;
        }
        finally
        {
            IsChangingMasterPassword = false;
        }
    }

    private void OnChangeMasterPasswordFinished(bool changed)
    {
        var (lockNow, closeNow) = (_lockAfterChange, _closeAfterChange);
        (_lockAfterChange, _closeAfterChange) = (false, false);

        if (_disposed)
        {
            // The app is exiting. The change may have stored its new key after Dispose locked
            // the vault: lock again, so that key is zeroed too.
            _vault.Lock();
            return;
        }

        if (changed)
        {
            CloseMasterPasswordEditor();
            MasterPasswordChanged = true;
        }

        if (lockNow)
        {
            AutoLock();
        }

        // After a failure the window stays open, so nobody leaves believing the password changed.
        if (closeNow && changed)
        {
            _navigator.CloseWindow();
        }
    }

    private void CloseMasterPasswordEditor()
    {
        MasterPasswordEditor?.ClearPasswords();
        MasterPasswordEditor = null;
    }

    // ----- Saving, locking, closing -----

    [RelayCommand(CanExecute = nameof(CanRetrySave))]
    private void RetrySave() => TrySave();

    [RelayCommand(CanExecute = nameof(HasUnsavedChanges))]
    private async Task SaveAsAsync()
    {
        SaveAsError = null;
        var path = await _dialogs.PickSaveAsPathAsync();
        if (path is null)
        {
            return;
        }

        try
        {
            _vault.SaveAs(path);
            LastSaveProblem = SaveProblem.None;
            OnPropertyChanged(nameof(Path));
            OnPropertyChanged(nameof(FileName));
        }
        catch (IOException) when (File.Exists(path))
        {
            SaveAsError = Strings.Save_FileExists;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SaveAsError = Strings.Save_SaveAsFailed;
        }
    }

    [RelayCommand(CanExecute = nameof(HasUnsavedChanges))]
    private void Reload() => AskToDiscard(PendingDiscard.Reload);

    private bool CanLock() => !IsChangingMasterPassword;

    // Locking must never be blocked by an open form. A form's unconfirmed input is dropped; only
    // changes that failed to save need a question. The one exception is the moment in which the
    // master password is being changed.
    [RelayCommand(CanExecute = nameof(CanLock))]
    private void Lock()
    {
        if (HasUnsavedChanges)
        {
            AskToDiscard(PendingDiscard.Lock);
            return;
        }

        LockAndUnlockAgain();
    }

    /// <summary>
    /// Locks because the user has been inactive for <see cref="AutoLockAfter"/>, or because the
    /// computer itself locked or goes to sleep. An open form or
    /// question is dropped, as with Lock. If changes could not be saved, the vault stays open
    /// and the page says why: locking would lose them without anyone having agreed.
    /// </summary>
    /// <param name="computerLocked">Whether the computer locked or goes to sleep; otherwise the idle time ran out.</param>
    public void AutoLock(bool computerLocked = false)
    {
        if (IsLocked)
        {
            return;
        }

        if (IsChangingMasterPassword)
        {
            _lockAfterChange = true;
            return;
        }

        if (HasUnsavedChanges)
        {
            if (!IsAutoLockWaiting) // the first reason stays; the idle check comes here again and again
            {
                _waitingSinceComputerLock = computerLocked;
                IsAutoLockWaiting = true;
            }

            return;
        }

        LockAndUnlockAgain();
    }

    [RelayCommand]
    private void ConfirmDiscard()
    {
        var pending = _pendingDiscard;
        _pendingDiscard = PendingDiscard.None;
        IsConfirmingDiscard = false;
        switch (pending)
        {
            case PendingDiscard.Lock:
            case PendingDiscard.Reload:
                // Reload asks for the master password again instead of reusing the key in memory:
                // the other session may have changed the password (security design, section 7).
                LockAndUnlockAgain();
                break;
            case PendingDiscard.Close:
                _navigator.CloseWindow();
                break;
        }
    }

    [RelayCommand]
    private void CancelDiscard()
    {
        _pendingDiscard = PendingDiscard.None;
        IsConfirmingDiscard = false;
    }

    private void AskToDiscard(PendingDiscard action)
    {
        CloseForms();
        CancelDelete();
        _pendingDiscard = action;
        IsConfirmingDiscard = true;
    }

    private void LockAndUnlockAgain()
    {
        var path = _vault.Path;
        CloseMasterPasswordEditor();
        _vault.Lock();
        _navigator.ShowUnlockVault(path);
    }

    /// <summary>Writes the vault. A failure is shown on the page; the changes stay in memory.</summary>
    private void TrySave()
    {
        SaveAsError = null;
        try
        {
            _vault.Save();
            LastSaveProblem = SaveProblem.None;
        }
        catch (VaultChangedOnDiskException)
        {
            LastSaveProblem = SaveProblem.ChangedOnDisk;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastSaveProblem = SaveProblem.WriteFailed;
        }
    }

    // ----- Helpers -----

    private bool CanStart() => IsIdle;

    private bool CanChangeProject() => IsIdle && SelectedProject is not null;

    private bool CanAddEntry() => IsIdle && SelectedProject is not null && !IsSearching;

    private bool CanChangeEntry() => IsIdle && SelectedEntry is not null;

    private void CloseForms()
    {
        ProjectEditor = null;
        EntryEditor = null;
        CloseMasterPasswordEditor();
        SettingsEditor = null;
        SecurityTips = null;
    }

    private void OnStateChanged()
    {
        OnPropertyChanged(nameof(IsIdle));
        RefreshCommands();
    }

    private void RefreshCommands()
    {
        NewProjectCommand.NotifyCanExecuteChanged();
        EditProjectCommand.NotifyCanExecuteChanged();
        DeleteProjectCommand.NotifyCanExecuteChanged();
        NewEntryCommand.NotifyCanExecuteChanged();
        EditEntryCommand.NotifyCanExecuteChanged();
        DeleteEntryCommand.NotifyCanExecuteChanged();
        OpenSecurityTipsCommand.NotifyCanExecuteChanged();
        OpenSettingsCommand.NotifyCanExecuteChanged();
        OpenChangeMasterPasswordCommand.NotifyCanExecuteChanged();
        RetrySaveCommand.NotifyCanExecuteChanged();
        SaveAsCommand.NotifyCanExecuteChanged();
        ReloadCommand.NotifyCanExecuteChanged();
    }

    private void RefreshProjects(Project? select)
    {
        var comparer = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);
        Projects.Clear();
        foreach (var project in _vault.Content.Projects.OrderBy(p => p.Name, comparer))
        {
            Projects.Add(new ProjectItemViewModel(project));
        }

        if (IsSearching)
        {
            // Stays unselected until the search ends; then this project is shown.
            _projectBeforeSearch = select;
            select = null;
        }

        // Set to null first, so the entry list is rebuilt even if the same project is selected again.
        SelectProjectQuietly(null);
        SelectProjectQuietly(select);

        OnPropertyChanged(nameof(HasProjects));
        OnPropertyChanged(nameof(ShowSelectProject));
    }

    private void RefreshEntries(Entry? select)
    {
        var comparer = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);
        Entries.Clear();
        if (IsSearching)
        {
            var matches =
                from project in _vault.Content.Projects
                from entry in project.Entries
                where EntrySearch.Matches(project, entry, SearchText)
                select new EntryItemViewModel(entry, project, showProjectName: true);
            foreach (var match in matches.OrderBy(m => m.Title, comparer).ThenBy(m => m.ProjectName, comparer))
            {
                Entries.Add(match);
            }
        }
        else if (SelectedProject is { } selected)
        {
            foreach (var entry in selected.Model.Entries.OrderBy(e => e.Title, comparer))
            {
                Entries.Add(new EntryItemViewModel(entry, selected.Model, showProjectName: false));
            }
        }

        SelectedEntry = Entries.FirstOrDefault(e => ReferenceEquals(e.Model, select));
        OnPropertyChanged(nameof(ShowNoEntries));
        OnPropertyChanged(nameof(ShowNoMatches));
        OnPropertyChanged(nameof(ShowSelectEntry));
    }

    // Selects a project without ending a search.
    private void SelectProjectQuietly(Project? project)
    {
        _refreshingProjects = true;
        try
        {
            SelectedProject = Projects.FirstOrDefault(p => ReferenceEquals(p.Model, project));
        }
        finally
        {
            _refreshingProjects = false;
        }
    }

    private void RefreshProjectItem(Project project) =>
        Projects.FirstOrDefault(p => ReferenceEquals(p.Model, project))?.Refresh();

    /// <summary>The payload stores dates to the second, in UTC.</summary>
    private static DateTime NowUtc()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
    }
}
