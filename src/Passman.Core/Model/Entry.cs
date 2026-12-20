namespace Passman.Core.Model;

/// <summary>
/// One secret in a project: a login, an API key or a note, with optional custom fields.
/// </summary>
/// <remarks>
/// Values are .NET strings, which cannot be erased from memory; see docs/security-design.md,
/// section 9, for why this is an accepted limitation.
/// </remarks>
public sealed class Entry
{
    /// <summary>A stable, random identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>What the entry holds.</summary>
    public required EntryKind Kind { get; set; }

    /// <summary>The title shown in the list.</summary>
    public required string Title { get; set; }

    /// <summary>The user name, for logins.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>The password, API key or note text.</summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>An optional URL or connection address.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Optional notes.</summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>Additional named values, for anything the fixed fields do not cover.</summary>
    public IList<CustomField> Fields { get; init; } = [];

    /// <summary>When the entry was created (UTC).</summary>
    public required DateTime CreatedUtc { get; init; }

    /// <summary>When the entry was last changed (UTC).</summary>
    public required DateTime ModifiedUtc { get; set; }
}
