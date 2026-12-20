using System.Text.Json.Serialization;

namespace Passman.Core.Model;

/// <summary>
/// What an entry holds. Stored in JSON as a fixed string, not a number, so the file stays
/// readable and reordering this enum can never change the meaning of existing vaults.
/// </summary>
[JsonConverter(typeof(EntryKindJsonConverter))]
public enum EntryKind
{
    /// <summary>A user name and password, usually with a URL.</summary>
    [JsonStringEnumMemberName("login")]
    Login,

    /// <summary>An API key or token.</summary>
    [JsonStringEnumMemberName("apiKey")]
    ApiKey,

    /// <summary>Free text, for example recovery codes.</summary>
    [JsonStringEnumMemberName("note")]
    Note,
}

/// <summary>
/// Reads and writes <see cref="EntryKind"/> as its name only. Numbers such as <c>"kind": 0</c>
/// are refused: they depend on the order of the enum members, which is exactly what storing
/// names avoids.
/// </summary>
internal sealed class EntryKindJsonConverter : JsonStringEnumConverter<EntryKind>
{
    public EntryKindJsonConverter()
        : base(namingPolicy: null, allowIntegerValues: false)
    {
    }
}
