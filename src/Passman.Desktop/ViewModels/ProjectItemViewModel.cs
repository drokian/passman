using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using Passman.Core.Model;
using Passman.Desktop.Resources;

namespace Passman.Desktop.ViewModels;

/// <summary>A project as shown in the project list.</summary>
/// <param name="model">The project in the vault.</param>
public sealed class ProjectItemViewModel(Project model) : ObservableObject
{
    /// <summary>The project in the vault.</summary>
    public Project Model { get; } = model;

    /// <summary>The project name.</summary>
    public string Name => Model.Name;

    /// <summary>The number of entries, as text.</summary>
    public string EntryCountText => string.Format(
        CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.Vault_EntryCount), Model.Entries.Count);

    /// <summary>Tells the list that the project changed.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    /// <summary>What a screen reader calls the list row: Avalonia uses the item's text.</summary>
    /// <returns>The project name.</returns>
    public override string ToString() => Name;
}
