using System.Text.Json.Serialization;

namespace Passman.Core.Model;

/// <summary>
/// Compile-time generated JSON serialization code for the vault payload.
/// </summary>
/// <remarks>
/// <para>
/// Source generation means no reflection at run time: the serializer only knows the types listed
/// here, which keeps the payload format explicit and works with trimming and AOT.
/// </para>
/// <para>The options make the format strict, because silent changes would lose data:</para>
/// <list type="bullet">
/// <item><c>UnmappedMemberHandling.Disallow</c>: an unknown property is an error. Otherwise an
/// older Passman would drop fields written by a newer one the next time it saves.</item>
/// <item><c>RespectNullableAnnotations</c>: <c>null</c> is refused for properties that are not
/// nullable, so a broken payload cannot produce objects the rest of the code does not expect.</item>
/// <item><c>required</c> members must be present in the JSON.</item>
/// <item><c>AllowDuplicateProperties = false</c>: a property that appears twice is an error, so
/// there is never a question of which value counts.</item>
/// <item>Dates must be UTC (<see cref="UtcDateTimeJsonConverter"/>).</item>
/// </list>
/// </remarks>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    AllowDuplicateProperties = false,
    Converters = [typeof(UtcDateTimeJsonConverter)],
    WriteIndented = false)]
[JsonSerializable(typeof(Vault))]
internal sealed partial class VaultJsonContext : JsonSerializerContext;
