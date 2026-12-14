using System.Security.Cryptography;

namespace Passman.Core.Cryptography;

/// <summary>
/// AES-256-GCM authenticated encryption, and key wrapping built on it.
/// </summary>
/// <remarks>
/// <para>
/// GCM produces a ciphertext and a 16-byte tag. The tag covers the ciphertext <em>and</em> the
/// associated data (AAD), so any change to either, or a wrong key, makes decryption fail
/// without returning plaintext (docs/security-design.md, section 5).
/// </para>
/// <para>
/// <b>The nonce rule:</b> never encrypt twice with the same key and nonce. Callers pass the
/// nonce explicitly because the vault header stores it inside the associated data; always fill
/// it with <see cref="FillNonce"/> immediately before encrypting.
/// </para>
/// </remarks>
public static class AesGcmCipher
{
    /// <summary>Nonce length: 12 bytes, the size GCM is designed for.</summary>
    public const int NonceSize = 12;

    /// <summary>Tag length: 16 bytes, the full GCM tag.</summary>
    public const int TagSize = 16;

    /// <summary>Length of a wrapped key: 32 bytes of ciphertext followed by the 16-byte tag.</summary>
    public const int WrappedKeySize = CryptoSizes.KeySize + TagSize;

    /// <summary>Fills <paramref name="nonce"/> with a fresh random nonce.</summary>
    /// <param name="nonce">Exactly <see cref="NonceSize"/> bytes.</param>
    public static void FillNonce(Span<byte> nonce)
    {
        RequireLength(nonce.Length, NonceSize, nameof(nonce));
        RandomNumberGenerator.Fill(nonce);
    }

    /// <summary>Encrypts and authenticates <paramref name="plaintext"/>.</summary>
    /// <param name="key">A 32-byte key.</param>
    /// <param name="nonce">A 12-byte nonce never used before with this key.</param>
    /// <param name="plaintext">The data to encrypt.</param>
    /// <param name="associatedData">Data that is authenticated but not encrypted.</param>
    /// <param name="ciphertext">Receives the ciphertext; same length as <paramref name="plaintext"/>.</param>
    /// <param name="tag">Receives the 16-byte tag.</param>
    public static void Encrypt(
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> plaintext,
        ReadOnlySpan<byte> associatedData,
        Span<byte> ciphertext,
        Span<byte> tag)
    {
        RequireLength(key.Length, CryptoSizes.KeySize, nameof(key));
        RequireLength(nonce.Length, NonceSize, nameof(nonce));
        RequireLength(ciphertext.Length, plaintext.Length, nameof(ciphertext));
        RequireLength(tag.Length, TagSize, nameof(tag));

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);
    }

    /// <summary>Checks the tag and, only if it is valid, decrypts <paramref name="ciphertext"/>.</summary>
    /// <param name="key">A 32-byte key.</param>
    /// <param name="nonce">The 12-byte nonce used for encryption.</param>
    /// <param name="ciphertext">The ciphertext.</param>
    /// <param name="tag">The 16-byte tag.</param>
    /// <param name="associatedData">The same associated data used for encryption.</param>
    /// <param name="plaintext">Receives the plaintext; same length as <paramref name="ciphertext"/>. Zeroed on failure.</param>
    /// <returns>
    /// <see langword="false"/> if the key is wrong or anything was modified. The two cases cannot
    /// be told apart, which is why the app shows a single message for both (section 7).
    /// </returns>
    public static bool TryDecrypt(
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> ciphertext,
        ReadOnlySpan<byte> tag,
        ReadOnlySpan<byte> associatedData,
        Span<byte> plaintext)
    {
        RequireLength(key.Length, CryptoSizes.KeySize, nameof(key));
        RequireLength(nonce.Length, NonceSize, nameof(nonce));
        RequireLength(plaintext.Length, ciphertext.Length, nameof(plaintext));
        RequireLength(tag.Length, TagSize, nameof(tag));

        using var aes = new AesGcm(key, TagSize);
        try
        {
            aes.Decrypt(nonce, ciphertext, tag, plaintext, associatedData);
            return true;
        }
        catch (AuthenticationTagMismatchException)
        {
            // .NET already clears the output on failure; zero again so this guarantee does not
            // depend on a platform detail.
            CryptographicOperations.ZeroMemory(plaintext);
            return false;
        }
    }

    /// <summary>Wraps (encrypts) a 32-byte key with a key-encryption key.</summary>
    /// <param name="keyEncryptionKey">The 32-byte KEK derived from the master password.</param>
    /// <param name="nonce">A fresh 12-byte nonce.</param>
    /// <param name="keyToWrap">The 32-byte vault key.</param>
    /// <param name="associatedData">The header bytes the wrapped key is bound to.</param>
    /// <param name="wrappedKey">Receives <see cref="WrappedKeySize"/> bytes: ciphertext, then tag.</param>
    public static void WrapKey(
        ReadOnlySpan<byte> keyEncryptionKey,
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> keyToWrap,
        ReadOnlySpan<byte> associatedData,
        Span<byte> wrappedKey)
    {
        RequireLength(keyToWrap.Length, CryptoSizes.KeySize, nameof(keyToWrap));
        RequireLength(wrappedKey.Length, WrappedKeySize, nameof(wrappedKey));

        Encrypt(
            keyEncryptionKey,
            nonce,
            keyToWrap,
            associatedData,
            wrappedKey[..CryptoSizes.KeySize],
            wrappedKey[CryptoSizes.KeySize..]);
    }

    /// <summary>Unwraps a key produced by <see cref="WrapKey"/>.</summary>
    /// <param name="keyEncryptionKey">The 32-byte KEK derived from the master password.</param>
    /// <param name="nonce">The 12-byte nonce stored with the wrapped key.</param>
    /// <param name="wrappedKey"><see cref="WrappedKeySize"/> bytes: ciphertext, then tag.</param>
    /// <param name="associatedData">The same header bytes used for wrapping.</param>
    /// <param name="key">Receives the 32-byte key. Zeroed on failure.</param>
    /// <returns><see langword="false"/> if the master password is wrong or the file was modified.</returns>
    public static bool TryUnwrapKey(
        ReadOnlySpan<byte> keyEncryptionKey,
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> wrappedKey,
        ReadOnlySpan<byte> associatedData,
        Span<byte> key)
    {
        RequireLength(wrappedKey.Length, WrappedKeySize, nameof(wrappedKey));
        RequireLength(key.Length, CryptoSizes.KeySize, nameof(key));

        return TryDecrypt(
            keyEncryptionKey,
            nonce,
            wrappedKey[..CryptoSizes.KeySize],
            wrappedKey[CryptoSizes.KeySize..],
            associatedData,
            key);
    }

    private static void RequireLength(int actual, int expected, string name)
    {
        if (actual != expected)
        {
            throw new ArgumentException($"Expected {expected} bytes, got {actual}.", name);
        }
    }
}
