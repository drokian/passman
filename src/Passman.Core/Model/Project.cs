namespace Passman.Core.Model;

/// <summary>
/// A group of secrets that belong to one software project, for example "my-web-app".
/// </summary>
public sealed class Project
{
    /// <summary>A stable, random identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>The project name shown in the list.</summary>
    public required string Name { get; set; }

    /// <summary>An optional description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>The entries of this project.</summary>
    public IList<Entry> Entries { get; init; } = [];
}
