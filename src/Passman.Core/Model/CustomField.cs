namespace Passman.Core.Model;

/// <summary>
/// A named value attached to an entry, for example "Port" = "5432".
/// </summary>
public sealed class CustomField
{
    /// <summary>The field name.</summary>
    public required string Name { get; set; }

    /// <summary>The field value.</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>Whether the value is masked in the app like a password.</summary>
    public bool IsSecret { get; set; }
}
