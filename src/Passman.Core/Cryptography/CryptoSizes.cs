using System.Security.Cryptography;

namespace Passman.Core.Cryptography;

/// <summary>
/// Fixed sizes used by vault format version 1, and a helper for allocating key buffers.
/// </summary>
public static class CryptoSizes
{
    /// <summary>Length of every key (KEK and vault key): 32 bytes = 256 bits, for AES-256.</summary>
    public const int KeySize = 32;

    /// <summary>
    /// Length of the KDF salt: 16 bytes. Large enough that two vaults never share a salt,
    /// which is what stops precomputed "password → key" tables.
    /// </summary>
    public const int SaltSize = 16;

    /// <summary>
    /// Allocates a buffer for a key that the garbage collector will never move.
    /// </summary>
    /// <remarks>
    /// The GC compacts the heap by copying objects. A copied key would leave an old copy behind
    /// that <see cref="CryptographicOperations.ZeroMemory"/> cannot reach. A pinned array stays
    /// where it is, so zeroing it really erases the key (docs/security-design.md, section 9).
    /// </remarks>
    /// <returns>A zero-filled, pinned array of <see cref="KeySize"/> bytes.</returns>
    public static byte[] AllocateKeyBuffer() => GC.AllocateArray<byte>(KeySize, pinned: true);

    /// <summary>Fills <paramref name="salt"/> with a new random salt.</summary>
    /// <param name="salt">Exactly <see cref="SaltSize"/> bytes.</param>
    public static void FillSalt(Span<byte> salt)
    {
        if (salt.Length != SaltSize)
        {
            throw new ArgumentException($"The salt must be {SaltSize} bytes.", nameof(salt));
        }

        RandomNumberGenerator.Fill(salt);
    }
}
