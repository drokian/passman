namespace Passman.Core.Cryptography;

/// <summary>
/// Identifies the cipher in the vault header (byte at offset 8).
/// </summary>
public enum CipherId : byte
{
    /// <summary>AES-256 in Galois/Counter Mode with a 12-byte nonce and a 16-byte tag.</summary>
    Aes256Gcm = 1,
}
