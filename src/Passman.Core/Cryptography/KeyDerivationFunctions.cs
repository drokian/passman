using System.Globalization;

namespace Passman.Core.Cryptography;

/// <summary>
/// The allow-list of key derivation functions that may protect a real vault.
/// </summary>
/// <remarks>
/// This is the only place that turns a header KDF id into an implementation. Ids that are not
/// listed here are refused, including the range 128–255 reserved for experimental Lab
/// algorithms: an algorithm earns trust through years of public analysis, not because it
/// compiled (docs/security-design.md, section 8).
/// </remarks>
public static class KeyDerivationFunctions
{
    /// <summary>The first id of the range reserved for <c>Passman.Lab</c>.</summary>
    public const byte FirstLabId = 128;

    /// <summary>The KDF used for new vaults: Argon2id with the default parameters.</summary>
    public static IKeyDerivationFunction Default => Argon2idKdf.Default;

    /// <summary>Whether <paramref name="id"/> names a KDF allowed for real vaults.</summary>
    /// <param name="id">The KDF id from a vault header.</param>
    /// <returns><see langword="true"/> for Argon2id and PBKDF2-HMAC-SHA256.</returns>
    public static bool IsAllowed(byte id) => id is (byte)KdfId.Argon2id or (byte)KdfId.Pbkdf2Sha256;

    /// <summary>
    /// Creates the KDF described by a vault header, after checking the id against the allow-list
    /// and the parameters against the hostile-file limits.
    /// </summary>
    /// <param name="id">The KDF id byte (offset 9).</param>
    /// <param name="parameters">The KDF parameter block.</param>
    /// <returns>A KDF that is safe to run.</returns>
    /// <exception cref="InvalidDataException">The id is not allowed or the parameters are invalid.</exception>
    public static IKeyDerivationFunction ReadFromHeader(byte id, ReadOnlySpan<byte> parameters) => id switch
    {
        (byte)KdfId.Argon2id => Argon2idKdf.ReadParameters(parameters),
        (byte)KdfId.Pbkdf2Sha256 => Pbkdf2Sha256Kdf.ReadParameters(parameters),
        >= FirstLabId => throw new InvalidDataException(string.Create(
            CultureInfo.InvariantCulture,
            $"KDF id {id} is reserved for experimental Lab algorithms and cannot be used for a real vault.")),
        _ => throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"Unknown KDF id {id}.")),
    };
}
