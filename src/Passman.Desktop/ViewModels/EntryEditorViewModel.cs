using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Core.Model;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// Edits a copy of an entry. Nothing in the vault changes until <see cref="SaveCommand"/> runs,
/// so Cancel simply drops the copy.
/// </summary>
/// <remarks>
/// Custom fields are not edited here yet, and <see cref="ApplyTo"/> leaves them as they are, so
/// editing an entry never loses fields it already has.
/// </remarks>
public sealed partial class EntryEditorViewModel : ViewModelBase
{
    private readonly Action<EntryEditorViewModel> _save;
    private readonly Action _cancel;

    /// <summary>Starts editing <paramref name="existing"/>, or a new login when it is <see langword="null"/>.</summary>
    /// <param name="existing">The entry to edit, or <see langword="null"/>.</param>
    /// <param name="save">Called with this editor when the user saves.</param>
    /// <param name="cancel">Called when the user cancels.</param>
    public EntryEditorViewModel(Entry? existing, Action<EntryEditorViewModel> save, Action cancel)
    {
        Existing = existing;
        _save = save;
        _cancel = cancel;
        Kinds = [.. Enum.GetValues<EntryKind>().Select(k => new KindOption(k, UiText.For(k)))];
        _selectedKind = Kinds.First(k => k.Kind == (existing?.Kind ?? EntryKind.Login));
        _title = existing?.Title ?? string.Empty;
        _username = existing?.Username ?? string.Empty;
        _secret = existing?.Secret ?? string.Empty;
        _url = existing?.Url ?? string.Empty;
        _notes = existing?.Notes ?? string.Empty;
    }

    /// <summary>The entry being edited, or <see langword="null"/> for a new one.</summary>
    public Entry? Existing { get; }

    /// <summary>The heading of the form.</summary>
    public string Heading => Existing is null ? Strings.Entry_NewHeading : Strings.Entry_EditHeading;

    /// <summary>The kinds to choose from.</summary>
    public IReadOnlyList<KindOption> Kinds { get; }

    /// <summary>The chosen kind.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SecretLabel))]
    [NotifyPropertyChangedFor(nameof(IsNote))]
    [NotifyPropertyChangedFor(nameof(CanOpenGenerator))]
    [NotifyCanExecuteChangedFor(nameof(OpenGeneratorCommand))]
    private KindOption _selectedKind;

    /// <summary>The title shown in the list.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitleMissing))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _title;

    /// <summary>The user name.</summary>
    [ObservableProperty]
    private string _username;

    /// <summary>The password, API key or note text.</summary>
    /// <remarks>A .NET string cannot be erased from memory; see docs/security-design.md, section 9.</remarks>
    [ObservableProperty]
    private string _secret;

    /// <summary>The URL or address.</summary>
    [ObservableProperty]
    private string _url;

    /// <summary>The notes.</summary>
    [ObservableProperty]
    private string _notes;

    /// <summary>Whether the secret is shown while typing.</summary>
    [ObservableProperty]
    private bool _isSecretRevealed;

    /// <summary>The open password generator, or <see langword="null"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanOpenGenerator))]
    [NotifyCanExecuteChangedFor(nameof(OpenGeneratorCommand))]
    private PasswordGeneratorViewModel? _generator;

    /// <summary>Whether the generator can be opened: not for a note, whose text nobody wants replaced by a password.</summary>
    public bool CanOpenGenerator => !IsNote && Generator is null;

    /// <summary>The label of the secret field for the chosen kind.</summary>
    public string SecretLabel => UiText.SecretLabel(SelectedKind.Kind);

    /// <summary>Whether the entry is a note, whose text may span several lines.</summary>
    public bool IsNote => SelectedKind.Kind == EntryKind.Note;

    /// <summary>Whether the title is empty, which is not allowed.</summary>
    public bool TitleMissing => string.IsNullOrWhiteSpace(Title);

    /// <summary>Makes a new entry from the edited values.</summary>
    /// <param name="nowUtc">The creation time, already truncated to seconds.</param>
    /// <returns>The new entry, with a new random id.</returns>
    public Entry CreateEntry(DateTime nowUtc)
    {
        var entry = new Entry
        {
            Id = Guid.NewGuid(),
            Kind = SelectedKind.Kind,
            Title = string.Empty,
            CreatedUtc = nowUtc,
            ModifiedUtc = nowUtc,
        };
        ApplyTo(entry, nowUtc);
        return entry;
    }

    /// <summary>Copies the edited values into <paramref name="entry"/>; its custom fields stay as they are.</summary>
    /// <param name="entry">The entry to change.</param>
    /// <param name="nowUtc">The modification time, already truncated to seconds.</param>
    public void ApplyTo(Entry entry, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(entry);
        entry.Kind = SelectedKind.Kind;
        entry.Title = Title.Trim();
        entry.Username = Username;
        entry.Secret = Secret;
        entry.Url = Url.Trim();
        entry.Notes = Notes;
        entry.ModifiedUtc = nowUtc;
    }

    partial void OnSelectedKindChanged(KindOption value)
    {
        if (IsNote)
        {
            CloseGenerator();
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpenGenerator))]
    private void OpenGenerator() => Generator = new PasswordGeneratorViewModel(UseGenerated, CloseGenerator);

    // Only the form's field changes here; the vault changes when the form is saved.
    private void UseGenerated(string value)
    {
        Secret = value;
        CloseGenerator();
    }

    private void CloseGenerator() => Generator = null;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save() => _save(this);

    private bool CanSave() => !TitleMissing;

    [RelayCommand]
    private void Cancel() => _cancel();
}

/// <summary>An entry kind with its name, for the kind list.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Text">Its name in the current language.</param>
public sealed record KindOption(EntryKind Kind, string Text);
