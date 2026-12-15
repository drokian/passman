using System.Buffers.Binary;
using System.Security.Cryptography;
using Passman.Core.Cryptography;

namespace Passman.Core.FileFormat;

/// <summary>
/// Reads and writes complete vault files: the <see cref="VaultHeader"/> followed by the
/// encrypted payload (docs/security-design.md, section 6).
/// </summary>
/// <remarks>
/// <para>After the header (<em>H</em> = 13 + <em>P</em> + <em>S</em>):</para>
/// <code>
/// H+60     12 payload nonce (new on every save)
/// H+72     4  N, payload ciphertext length (u32)
/// H+76     N  payload ciphertext
/// H+76+N   16 payload tag
/// </code>
/// <para>
/// The payload tag also authenticates bytes 0 to <em>H</em>+75, so every unencrypted byte of
/// the file is protected by at least one tag.
/// </para>
/// <para>
/// Before encryption the payload is padded with zero bytes to a multiple of
/// <see cref="PaddingBlockSize"/> (at least one block), so the file size reveals only roughly
/// how much is stored. Padding is removed by dropping trailing zero bytes, which is unambiguous
/// because the payload is JSON text and never ends with a zero byte.
/// </para>
/// </remarks>
public sealed class VaultFile
{
    /// <summary>Payloads are padded to a multiple of this many bytes (4 KiB).</summary>
    public const int PaddingBlockSize = 4096;

    /// <summary>
    /// The largest vault file Passman reads or writes: 256 MiB. A vault of passwords and notes
    /// is far smaller; the limit stops a hostile file from making Passman read gigabytes into
    /// memory before anything else can be checked.
    /// </summary>
    public const int MaximumFileSize = 256 * 1024 * 1024;

    private const int LengthFieldSize = 4;

    private readonly byte[] _payloadAssociatedData;
    private readonly byte[] _payloadNonce;
    private readonly byte[] _payloadCiphertext;
    private readonly byte[] _payloadTag;

    private VaultFile(VaultHeader header, byte[] payloadAssociatedData, byte[] payloadNonce, byte[] payloadCiphertext, byte[] payloadTag)
    {
        Header = header;
        _payloadAssociatedData = payloadAssociatedData;
        _payloadNonce = payloadNonce;
        _payloadCiphertext = payloadCiphertext;
        _payloadTag = payloadTag;
    }

    /// <summary>The header: algorithms, parameters, salt and wrapped vault key.</summary>
    public VaultHeader Header { get; }

    /// <summary>
    /// Validates the structure of a vault file. Derives nothing and decrypts nothing.
    /// </summary>
    /// <param name="file">The complete file.</param>
    /// <returns>The parsed file, ready for <see cref="VaultHeader.TryUnwrapVaultKey"/> and <see cref="TryDecryptPayload"/>.</returns>
    /// <exception cref="VaultFormatException">The file is not a valid vault.</exception>
    public static VaultFile Parse(ReadOnlySpan<byte> file)
    {
        if (file.Length > MaximumFileSize)
        {
            throw new VaultFormatException(VaultFormatError.FileTooLarge);
        }

        var header = VaultHeader.Read(file);
        var h = header.Length;

        var lengthOffset = h + AesGcmCipher.NonceSize;
        var ciphertextOffset = lengthOffset + LengthFieldSize;
        if (file.Length < ciphertextOffset)
        {
            throw new VaultFormatException(VaultFormatError.Truncated);
        }

        // Validate the length as a 64-bit value against the actual file size before allocating
        // anything, so a forged length cannot make Passman allocate gigabytes.
        long payloadLength = BinaryPrimitives.ReadUInt32LittleEndian(file[lengthOffset..]);
        if (payloadLength == 0 || payloadLength % PaddingBlockSize != 0)
        {
            throw new VaultFormatException(VaultFormatError.InvalidPayloadLength);
        }

        long expectedLength = ciphertextOffset + payloadLength + AesGcmCipher.TagSize;
        if (file.Length < expectedLength)
        {
            throw new VaultFormatException(VaultFormatError.Truncated);
        }

        if (file.Length > expectedLength)
        {
            throw new VaultFormatException(VaultFormatError.TrailingData);
        }

        var n = (int)payloadLength;
        return new VaultFile(
            header,
            file[..ciphertextOffset].ToArray(),
            file.Slice(h, AesGcmCipher.NonceSize).ToArray(),
            file.Slice(ciphertextOffset, n).ToArray(),
            file.Slice(ciphertextOffset + n, AesGcmCipher.TagSize).ToArray());
    }

    /// <summary>
    /// Writes a complete vault file: pads and encrypts <paramref name="payload"/> with a new
    /// random nonce.
    /// </summary>
    /// <param name="header">The header with the wrapped vault key.</param>
    /// <param name="vaultKey">The 32-byte vault key that <paramref name="header"/> wraps.</param>
    /// <param name="payload">The UTF-8 JSON payload. Must not end with a zero byte.</param>
    /// <returns>The file bytes.</returns>
    /// <exception cref="ArgumentException">
    /// The payload ends with a zero byte, or the file would be larger than <see cref="MaximumFileSize"/>
    /// and could not be opened again.
    /// </exception>
    public static byte[] Write(VaultHeader header, ReadOnlySpan<byte> vaultKey, ReadOnlySpan<byte> payload)
    {
        Span<byte> nonce = stackalloc byte[AesGcmCipher.NonceSize];
        AesGcmCipher.FillNonce(nonce);
        return WriteCore(header, vaultKey, payload, nonce);
    }

    /// <summary>Writes a file with a given payload nonce. Only for tests that need reproducible bytes.</summary>
    internal static byte[] WriteCore(VaultHeader header, ReadOnlySpan<byte> vaultKey, ReadOnlySpan<byte> payload, ReadOnlySpan<byte> payloadNonce)
    {
        ArgumentNullException.ThrowIfNull(header);
        if (!payload.IsEmpty && payload[^1] == 0)
        {
            throw new ArgumentException("The payload must not end with a zero byte; it would be lost when the padding is removed.", nameof(payload));
        }

        // Checked before padding so the rounding below cannot overflow.
        if (payload.Length > MaximumFileSize)
        {
            throw new ArgumentException($"The vault would be larger than {MaximumFileSize} bytes.", nameof(payload));
        }

        var paddedLength = PaddedLength(payload.Length);
        var h = header.Length;
        var lengthOffset = h + AesGcmCipher.NonceSize;
        var ciphertextOffset = lengthOffset + LengthFieldSize;
        if ((long)ciphertextOffset + paddedLength + AesGcmCipher.TagSize > MaximumFileSize)
        {
            // Refuse to write what Parse would refuse to read: a saved vault must always open again.
            throw new ArgumentException($"The vault would be larger than {MaximumFileSize} bytes.", nameof(payload));
        }
        var file = new byte[ciphertextOffset + paddedLength + AesGcmCipher.TagSize];

        header.WriteTo(file);
        payloadNonce.CopyTo(file.AsSpan(h, AesGcmCipher.NonceSize));
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(lengthOffset), (uint)paddedLength);

        var padded = GC.AllocateArray<byte>(paddedLength, pinned: true);
        try
        {
            payload.CopyTo(padded);
            AesGcmCipher.Encrypt(
                vaultKey,
                payloadNonce,
                padded,
                file.AsSpan(0, ciphertextOffset),
                file.AsSpan(ciphertextOffset, paddedLength),
                file.AsSpan(ciphertextOffset + paddedLength, AesGcmCipher.TagSize));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(padded);
        }

        return file;
    }

    /// <summary>Decrypts the payload and removes the padding.</summary>
    /// <param name="vaultKey">The vault key from <see cref="VaultHeader.TryUnwrapVaultKey"/>.</param>
    /// <param name="payload">
    /// The UTF-8 JSON payload in a pinned array, or <see langword="null"/> on failure. Zero it
    /// when it is no longer needed.
    /// </param>
    /// <returns><see langword="false"/> if the key is wrong or the file was modified.</returns>
    public bool TryDecryptPayload(ReadOnlySpan<byte> vaultKey, out byte[]? payload)
    {
        var padded = GC.AllocateArray<byte>(_payloadCiphertext.Length, pinned: true);
        try
        {
            if (!AesGcmCipher.TryDecrypt(vaultKey, _payloadNonce, _payloadCiphertext, _payloadTag, _payloadAssociatedData, padded))
            {
                payload = null;
                return false;
            }

            var length = padded.AsSpan().LastIndexOfAnyExcept((byte)0) + 1;
            payload = GC.AllocateArray<byte>(length, pinned: true);
            padded.AsSpan(0, length).CopyTo(payload);
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(padded);
        }
    }

    /// <summary>The padded payload length: a multiple of <see cref="PaddingBlockSize"/>, at least one block.</summary>
    internal static int PaddedLength(int payloadLength) =>
        Math.Max(1, (payloadLength + PaddingBlockSize - 1) / PaddingBlockSize) * PaddingBlockSize;
}
