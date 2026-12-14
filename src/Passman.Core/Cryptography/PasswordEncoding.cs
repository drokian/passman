using System.Text;

namespace Passman.Core.Cryptography;

/// <summary>
/// Turns master password text into the bytes given to a key derivation function.
/// </summary>
/// <remarks>
/// <para>
/// The same visible password can be different code points: <c>ü</c> is either U+00FC or
/// <c>u</c> + U+0308 (combining diaeresis), and macOS input often produces the second form.
/// Normalizing to NFC first makes a vault open with the same password on every operating
/// system. This rule is part of vault format version 1 (docs/security-design.md, section 3).
/// </para>
/// <para>
/// The intermediate normalized <see cref="string"/> cannot be erased; see section 9 for why
/// strings are an accepted limitation.
/// </para>
/// </remarks>
public static class PasswordEncoding
{
    // Throws on invalid input (for example a lone surrogate) instead of replacing it with U+FFFD:
    // two different invalid passwords must never turn into the same key.
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Normalizes <paramref name="password"/> to NFC and encodes it as UTF-8.</summary>
    /// <param name="password">The master password as typed.</param>
    /// <returns>
    /// A pinned array holding the bytes. Zero it with
    /// <see cref="System.Security.Cryptography.CryptographicOperations.ZeroMemory"/> after deriving the key.
    /// </returns>
    /// <exception cref="ArgumentException">The password is not valid Unicode.</exception>
    public static byte[] GetBytes(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        string normalized;
        try
        {
            normalized = password.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException ex)
        {
            throw new ArgumentException("The password is not valid Unicode.", nameof(password), ex);
        }

        try
        {
            var bytes = GC.AllocateArray<byte>(StrictUtf8.GetByteCount(normalized), pinned: true);
            StrictUtf8.GetBytes(normalized, bytes);
            return bytes;
        }
        catch (EncoderFallbackException ex)
        {
            throw new ArgumentException("The password is not valid Unicode.", nameof(password), ex);
        }
    }
}
