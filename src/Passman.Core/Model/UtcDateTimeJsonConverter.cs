using System.Text.Json;
using System.Text.Json.Serialization;

namespace Passman.Core.Model;

/// <summary>
/// Reads and writes <see cref="DateTime"/> values only in UTC, as ISO 8601 with a <c>Z</c>
/// suffix (for example <c>2026-12-13T16:00:00Z</c>).
/// </summary>
/// <remarks>
/// A local time such as <c>2026-12-13T19:00:00+03:00</c> or one with no zone at all means
/// different moments on different computers. The payload accepts neither, so a vault reads
/// the same everywhere.
/// </remarks>
internal sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // GetDateTime returns Kind == Utc only for a "Z" suffix; an offset gives Local and no zone gives Unspecified.
        var value = reader.GetDateTime();
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new JsonException("Dates in the vault payload must be UTC with a 'Z' suffix.");
        }

        return value;
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new JsonException("Dates in the vault payload must have DateTimeKind.Utc.");
        }

        writer.WriteStringValue(value);
    }
}
