using System.Text.Json;
using Passman.Core.FileFormat;

namespace Passman.Core.Model;

/// <summary>
/// Converts a <see cref="Vault"/> to and from the UTF-8 JSON payload that is encrypted inside
/// the vault file.
/// </summary>
public static class VaultPayload
{
    /// <summary>Serializes <paramref name="vault"/> to UTF-8 JSON.</summary>
    /// <param name="vault">The vault content.</param>
    /// <returns>
    /// The JSON in a pinned array. It contains every secret in plain text: pass it to
    /// <see cref="VaultFile.Write"/> and then zero it with
    /// <see cref="System.Security.Cryptography.CryptographicOperations.ZeroMemory"/>.
    /// </returns>
    public static byte[] Serialize(Vault vault)
    {
        ArgumentNullException.ThrowIfNull(vault);
        if (vault.SchemaVersion != Vault.CurrentSchemaVersion)
        {
            throw new ArgumentException($"Only schema version {Vault.CurrentSchemaVersion} can be written.", nameof(vault));
        }

        using var buffer = new PinnedBufferWriter();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            try
            {
                JsonSerializer.Serialize(writer, vault, VaultJsonContext.Default.Vault);
            }
            catch (JsonException ex)
            {
                throw new ArgumentException("The vault cannot be serialized: " + ex.Message, nameof(vault), ex);
            }
        }

        return buffer.ToPinnedArray();
    }

    /// <summary>Parses the UTF-8 JSON payload of a decrypted vault.</summary>
    /// <param name="json">The payload from <see cref="VaultFile.TryDecryptPayload"/>.</param>
    /// <returns>The vault content.</returns>
    /// <exception cref="VaultFormatException">
    /// <see cref="VaultFormatError.UnsupportedSchemaVersion"/> for a vault written by a newer
    /// Passman, <see cref="VaultFormatError.InvalidPayload"/> for anything else that does not
    /// match schema version 1.
    /// </exception>
    public static Vault Deserialize(ReadOnlySpan<byte> json)
    {
        // Check the version first. A payload from a newer Passman will contain properties or
        // values that schema version 1 does not know, so the strict parse below would fail and
        // report a damaged file instead of "made by a newer version".
        var schemaVersion = ReadSchemaVersion(json);
        if (schemaVersion > Vault.CurrentSchemaVersion)
        {
            throw new VaultFormatException(VaultFormatError.UnsupportedSchemaVersion);
        }

        if (schemaVersion != Vault.CurrentSchemaVersion)
        {
            throw new VaultFormatException(VaultFormatError.InvalidPayload);
        }

        Vault? vault;
        try
        {
            vault = JsonSerializer.Deserialize(json, VaultJsonContext.Default.Vault);
        }
        catch (JsonException ex)
        {
            throw new VaultFormatException(VaultFormatError.InvalidPayload, ex);
        }

        if (vault is null)
        {
            throw new VaultFormatException(VaultFormatError.InvalidPayload);
        }

        return vault;
    }

    /// <summary>
    /// Finds the top-level <c>schemaVersion</c> without deserializing anything else. The reader
    /// works on the bytes directly, so no strings (and no copies of secrets) are created.
    /// </summary>
    private static int ReadSchemaVersion(ReadOnlySpan<byte> json)
    {
        try
        {
            var reader = new Utf8JsonReader(json);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                throw new VaultFormatException(VaultFormatError.InvalidPayload);
            }

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                if (reader.ValueTextEquals("schemaVersion"u8))
                {
                    if (reader.Read() && reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var version))
                    {
                        return version;
                    }

                    throw new VaultFormatException(VaultFormatError.InvalidPayload);
                }

                reader.Read();
                reader.Skip();
            }
        }
        catch (JsonException ex)
        {
            throw new VaultFormatException(VaultFormatError.InvalidPayload, ex);
        }

        throw new VaultFormatException(VaultFormatError.InvalidPayload);
    }
}
