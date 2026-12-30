using CommunityToolkit.Mvvm.ComponentModel;
using Passman.Core.Model;

namespace Passman.Desktop.ViewModels;

/// <summary>An entry as shown in the entry list and, when selected, in the details pane.</summary>
/// <param name="model">The entry in the vault.</param>
/// <param name="project">The project that holds the entry.</param>
/// <param name="showProjectName">Whether the list shows the project name too, as in search results.</param>
/// <remarks>
/// Secrets are hidden until the user asks to see them. The mask has a fixed length, so it does
/// not reveal how long the secret is.
/// </remarks>
public sealed partial class EntryItemViewModel(Entry model, Project project, bool showProjectName) : ViewModelBase
{
    /// <summary>What is shown instead of a hidden secret.</summary>
    public const string Mask = "••••••••";

    /// <summary>The entry in the vault.</summary>
    public Entry Model { get; } = model;

    /// <summary>The project that holds the entry.</summary>
    public Project Project { get; } = project;

    /// <summary>The project name.</summary>
    public string ProjectName => Project.Name;

    /// <summary>Whether the list shows the project name.</summary>
    public bool ShowProjectName { get; } = showProjectName;

    /// <summary>Whether the secret values are shown. Off for every newly selected entry.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SecretDisplay))]
    [NotifyPropertyChangedFor(nameof(Fields))]
    private bool _isSecretRevealed;

    /// <summary>The title.</summary>
    public string Title => Model.Title;

    /// <summary>The kind, in words.</summary>
    public string KindText => UiText.For(Model.Kind);

    /// <summary>The label of the secret, which depends on the kind ("Password", "API key", "Note").</summary>
    public string SecretLabel => UiText.SecretLabel(Model.Kind);

    /// <summary>The user name.</summary>
    public string Username => Model.Username;

    /// <summary>The URL or address.</summary>
    public string Url => Model.Url;

    /// <summary>The notes.</summary>
    public string Notes => Model.Notes;

    /// <summary>Whether a user name is set.</summary>
    public bool HasUsername => Model.Username.Length > 0;

    /// <summary>Whether a secret is set.</summary>
    public bool HasSecret => Model.Secret.Length > 0;

    /// <summary>Whether a URL is set.</summary>
    public bool HasUrl => Model.Url.Length > 0;

    /// <summary>Whether notes are set.</summary>
    public bool HasNotes => Model.Notes.Length > 0;

    /// <summary>Whether the entry has custom fields.</summary>
    public bool HasFields => Model.Fields.Count > 0;

    /// <summary>
    /// Whether the fields need their own "Show" box: there is a hidden field, but no secret whose
    /// box would show it.
    /// </summary>
    public bool ShowFieldsReveal => !HasSecret && Model.Fields.Any(f => f.IsSecret && f.Value.Length > 0);

    /// <summary>The secret, or <see cref="Mask"/> while it is hidden.</summary>
    public string SecretDisplay => IsSecretRevealed ? Model.Secret : Mask;

    /// <summary>The custom fields; secret values are masked while hidden.</summary>
    public IReadOnlyList<FieldDisplay> Fields =>
        [.. Model.Fields.Select(f => new FieldDisplay(f.Name, f.IsSecret && !IsSecretRevealed && f.Value.Length > 0 ? Mask : f.Value, f))];

    /// <summary>What a screen reader calls the list row: Avalonia uses the item's text.</summary>
    /// <returns>The title; never a secret value.</returns>
    public override string ToString() => Title;
}

/// <summary>A custom field as shown in the details pane.</summary>
/// <param name="Name">The field name.</param>
/// <param name="Value">The value, or a mask.</param>
/// <param name="Model">The field in the vault, for copying the real value while it is masked.</param>
public sealed record FieldDisplay(string Name, string Value, CustomField Model)
{
    /// <summary>Whether a value is set.</summary>
    public bool HasValue => Model.Value.Length > 0;
}
