using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Passman.Core.Model;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>
/// Edits a copy of a project's name and description. Nothing in the vault changes until
/// <see cref="SaveCommand"/> runs, so Cancel simply drops the copy.
/// </summary>
public sealed partial class ProjectEditorViewModel : ViewModelBase
{
    private readonly Action<ProjectEditorViewModel> _save;
    private readonly Action _cancel;

    /// <summary>Starts editing <paramref name="existing"/>, or a new project when it is <see langword="null"/>.</summary>
    /// <param name="existing">The project to edit, or <see langword="null"/>.</param>
    /// <param name="save">Called with this editor when the user saves.</param>
    /// <param name="cancel">Called when the user cancels.</param>
    public ProjectEditorViewModel(Project? existing, Action<ProjectEditorViewModel> save, Action cancel)
    {
        Existing = existing;
        _save = save;
        _cancel = cancel;
        _name = existing?.Name ?? string.Empty;
        _description = existing?.Description ?? string.Empty;
    }

    /// <summary>The project being edited, or <see langword="null"/> for a new one.</summary>
    public Project? Existing { get; }

    /// <summary>The heading of the form.</summary>
    public string Heading => Existing is null ? Strings.Project_NewHeading : Strings.Project_EditHeading;

    /// <summary>The project name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameMissing))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name;

    /// <summary>An optional description.</summary>
    [ObservableProperty]
    private string _description;

    /// <summary>Whether the name is empty, which is not allowed.</summary>
    public bool NameMissing => string.IsNullOrWhiteSpace(Name);

    /// <summary>Copies the edited values into <paramref name="project"/>.</summary>
    /// <param name="project">The project to change.</param>
    public void ApplyTo(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        project.Name = Name.Trim();
        project.Description = Description.Trim();
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save() => _save(this);

    private bool CanSave() => !NameMissing;

    [RelayCommand]
    private void Cancel() => _cancel();
}
