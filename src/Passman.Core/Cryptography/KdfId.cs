namespace Passman.Core.Cryptography;

/// <summary>
/// Identifies a key derivation function in the vault header (byte at offset 9).
/// </summary>
/// <remarks>
/// Ids 1–127 are for production algorithms. Ids 128–255 are reserved for experimental
/// algorithms in <c>Passman.Lab</c>, which <c>Passman.Core</c> never accepts for a real vault
/// (docs/security-design.md, section 8).
/// </remarks>
public enum KdfId : byte
{
    /// <summary>Argon2id (RFC 9106). The default.</summary>
    Argon2id = 1,

    /// <summary>PBKDF2 with HMAC-SHA256 (RFC 8018).</summary>
    Pbkdf2Sha256 = 2,
}
