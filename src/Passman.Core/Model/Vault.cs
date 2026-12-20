using System.Text.Json.Serialization;

namespace Passman.Core.Model;

/// <summary>
/// The decrypted content of a vault: settings and projects. Serialized to the JSON payload
/// described in docs/security-design.md, section 6.
/// </summary>
public sealed class Vault
{
    /// <summary>The payload schema version this class reads and writes.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>
    /// The schema version of the JSON payload. It is independent of the binary format version,
    /// so the data model can change without changing the file layout. Every change to the
    /// JSON shape increases it.
    /// </summary>
    /// <remarks>Must be present in the JSON: a payload without it is rejected, not assumed to be version 1.</remarks>
    [JsonRequired]
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>When the vault was created (UTC).</summary>
    public required DateTime CreatedUtc { get; init; }

    /// <summary>Per-vault settings.</summary>
    public VaultSettings Settings { get; init; } = new();

    /// <summary>The projects in this vault.</summary>
    public IList<Project> Projects { get; init; } = [];
}
