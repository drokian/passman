using System.Buffers.Binary;
using System.Security.Cryptography;
using Passman.Core.Cryptography;

namespace Passman.Core.FileFormat;

/// <summary>
/// The part of a vault file that unlocks it: algorithm ids, KDF parameters, salt and the
/// wrapped vault key (docs/security-design.md, sections 4 and 6).
/// </summary>
/// <remarks>
/// <para>Layout, all integers little-endian (<em>P</em> = parameter length, <em>S</em> = salt length, <em>H</em> = 13 + <em>P</em> + <em>S</em>):</para>
/// <code>
/// 0      4  magic "PSMV"
/// 4      2  format version (1)
/// 6      2  flags (0)
/// 8      1  cipher id (1 = AES-256-GCM)
/// 9      1  KDF id
/// 10     2  P
/// 12     P  KDF parameters
/// 12+P   1  S (16)
/// 13+P   S  salt
/// H      12 key-wrap nonce
/// H+12   48 wrapped vault key (ciphertext + tag)
/// </code>
/// <para>
/// The wrapped vault key is authenticated together with bytes 0 to <em>H</em>−1, so nobody can
/// weaken the KDF parameters or swap the salt without the unwrap failing.
/// </para>
/// </remarks>
public sealed class VaultHeader
{
    /// <summary>The format version this class reads and writes.</summary>
    public const ushort CurrentFormatVersion = 1;

    /// <summary>Offset of the KDF parameter block.</summary>
    internal const int KdfParametersOffset = 12;

    private const int MagicLength = 4;

    // Bytes 0..H-1: everything before the key-wrap nonce. Also the key-wrap associated data.
    private readonly byte[] _prefix;
    private readonly byte[] _keyWrapNonce;
    private readonly byte[] _wrappedVaultKey;

    private VaultHeader(byte[] prefix, IKeyDerivationFunction kdf, byte[] keyWrapNonce, byte[] wrappedVaultKey)
    {
        _prefix = prefix;
        Kdf = kdf;
        _keyWrapNonce = keyWrapNonce;
        _wrappedVaultKey = wrappedVaultKey;
    }

    /// <summary>The ASCII magic <c>PSMV</c> that starts every vault file.</summary>
    public static ReadOnlySpan<byte> Magic => "PSMV"u8;

    /// <summary>The cipher that encrypts the vault key and the payload.</summary>
    public CipherId Cipher => (CipherId)_prefix[8];

    /// <summary>The key derivation function and its parameters.</summary>
    public IKeyDerivationFunction Kdf { get; }

    /// <summary>The random salt for the KDF.</summary>
    public ReadOnlySpan<byte> Salt => _prefix.AsSpan(_prefix.Length - CryptoSizes.SaltSize);

    /// <summary>Total length of the header in bytes (<em>H</em> + 60).</summary>
    public int Length => _prefix.Length + AesGcmCipher.NonceSize + AesGcmCipher.WrappedKeySize;

    /// <summary>
    /// Creates the header of a new vault: picks a new random salt, derives the KEK from the
    /// master password and wraps <paramref name="vaultKey"/> with it.
    /// </summary>
    /// <param name="kdf">The KDF; must meet <see cref="IKeyDerivationFunction.MeetsMinimumForNewVault"/>.</param>
    /// <param name="password">The master password bytes, from <see cref="PasswordEncoding.GetBytes"/>.</param>
    /// <param name="vaultKey">The 32-byte random vault key.</param>
    /// <returns>The new header.</returns>
    /// <exception cref="ArgumentException">The KDF parameters are below the minimum for a new vault.</exception>
    public static VaultHeader Create(IKeyDerivationFunction kdf, ReadOnlySpan<byte> password, ReadOnlySpan<byte> vaultKey)
    {
        ArgumentNullException.ThrowIfNull(kdf);
        if (!kdf.MeetsMinimumForNewVault)
        {
            throw new ArgumentException("The KDF parameters are below the minimum for a new vault.", nameof(kdf));
        }

        return CreateWithoutMinimum(kdf, password, vaultKey);
    }

    /// <summary>
    /// Creates a header with a new random salt and nonce but without the new-vault minimum.
    /// Only for tests, which need small KDF parameters to stay fast.
    /// </summary>
    internal static VaultHeader CreateWithoutMinimum(IKeyDerivationFunction kdf, ReadOnlySpan<byte> password, ReadOnlySpan<byte> vaultKey)
    {
        ArgumentNullException.ThrowIfNull(kdf);

        Span<byte> salt = stackalloc byte[CryptoSizes.SaltSize];
        CryptoSizes.FillSalt(salt);
        Span<byte> nonce = stackalloc byte[AesGcmCipher.NonceSize];
        AesGcmCipher.FillNonce(nonce);

        return CreateCore(kdf, password, vaultKey, salt, nonce);
    }

    /// <summary>
    /// Creates a header with a given salt and nonce and without the new-vault minimum. Only for
    /// tests, which need small KDF parameters and reproducible bytes.
    /// </summary>
    internal static VaultHeader CreateCore(
        IKeyDerivationFunction kdf,
        ReadOnlySpan<byte> password,
        ReadOnlySpan<byte> vaultKey,
        ReadOnlySpan<byte> salt,
        ReadOnlySpan<byte> keyWrapNonce)
    {
        if (salt.Length != CryptoSizes.SaltSize)
        {
            throw new ArgumentException($"The salt must be {CryptoSizes.SaltSize} bytes.", nameof(salt));
        }

        var prefix = new byte[KdfParametersOffset + kdf.ParametersLength + 1 + CryptoSizes.SaltSize];
        Magic.CopyTo(prefix);
        BinaryPrimitives.WriteUInt16LittleEndian(prefix.AsSpan(4), CurrentFormatVersion);
        BinaryPrimitives.WriteUInt16LittleEndian(prefix.AsSpan(6), 0);
        prefix[8] = (byte)CipherId.Aes256Gcm;
        prefix[9] = (byte)kdf.Id;
        BinaryPrimitives.WriteUInt16LittleEndian(prefix.AsSpan(10), (ushort)kdf.ParametersLength);
        kdf.WriteParameters(prefix.AsSpan(KdfParametersOffset, kdf.ParametersLength));
        prefix[KdfParametersOffset + kdf.ParametersLength] = CryptoSizes.SaltSize;
        salt.CopyTo(prefix.AsSpan(prefix.Length - CryptoSizes.SaltSize));

        var kek = CryptoSizes.AllocateKeyBuffer();
        try
        {
            kdf.DeriveKey(password, salt, kek);
            var wrapped = new byte[AesGcmCipher.WrappedKeySize];
            AesGcmCipher.WrapKey(kek, keyWrapNonce, vaultKey, prefix, wrapped);
            return new VaultHeader(prefix, kdf, keyWrapNonce.ToArray(), wrapped);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
        }
    }

    /// <summary>
    /// Reads and validates a header from the start of <paramref name="file"/>. Derives nothing,
    /// so a hostile file is rejected before it can cost time or memory.
    /// </summary>
    /// <param name="file">The vault file bytes (at least the header).</param>
    /// <returns>The header.</returns>
    /// <exception cref="VaultFormatException">The header is invalid.</exception>
    public static VaultHeader Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < MagicLength || !file[..MagicLength].SequenceEqual(Magic))
        {
            throw new VaultFormatException(VaultFormatError.NotAVault);
        }

        Require(file, KdfParametersOffset);
        if (BinaryPrimitives.ReadUInt16LittleEndian(file[4..]) != CurrentFormatVersion)
        {
            throw new VaultFormatException(VaultFormatError.UnsupportedVersion);
        }

        if (BinaryPrimitives.ReadUInt16LittleEndian(file[6..]) != 0)
        {
            throw new VaultFormatException(VaultFormatError.UnsupportedFlags);
        }

        if (file[8] != (byte)CipherId.Aes256Gcm)
        {
            throw new VaultFormatException(VaultFormatError.UnknownCipher);
        }

        var kdfId = file[9];
        if (!KeyDerivationFunctions.IsAllowed(kdfId))
        {
            throw new VaultFormatException(VaultFormatError.KdfNotAllowed);
        }

        int parametersLength = BinaryPrimitives.ReadUInt16LittleEndian(file[10..]);
        var saltLengthOffset = KdfParametersOffset + parametersLength;
        Require(file, saltLengthOffset + 1);

        IKeyDerivationFunction kdf;
        try
        {
            kdf = KeyDerivationFunctions.ReadFromHeader(kdfId, file.Slice(KdfParametersOffset, parametersLength));
        }
        catch (InvalidDataException ex)
        {
            throw new VaultFormatException(VaultFormatError.InvalidKdfParameters, ex);
        }

        if (file[saltLengthOffset] != CryptoSizes.SaltSize)
        {
            throw new VaultFormatException(VaultFormatError.InvalidSaltLength);
        }

        var h = saltLengthOffset + 1 + CryptoSizes.SaltSize;
        Require(file, h + AesGcmCipher.NonceSize + AesGcmCipher.WrappedKeySize);

        return new VaultHeader(
            file[..h].ToArray(),
            kdf,
            file.Slice(h, AesGcmCipher.NonceSize).ToArray(),
            file.Slice(h + AesGcmCipher.NonceSize, AesGcmCipher.WrappedKeySize).ToArray());
    }

    /// <summary>
    /// Derives the KEK from the master password and unwraps the vault key.
    /// </summary>
    /// <param name="password">The master password bytes, from <see cref="PasswordEncoding.GetBytes"/>.</param>
    /// <param name="vaultKey">Receives the 32-byte vault key. Zeroed on failure.</param>
    /// <returns>
    /// <see langword="false"/> if the password is wrong or the header was modified; the two
    /// cannot be told apart.
    /// </returns>
    public bool TryUnwrapVaultKey(ReadOnlySpan<byte> password, Span<byte> vaultKey)
    {
        var kek = CryptoSizes.AllocateKeyBuffer();
        try
        {
            Kdf.DeriveKey(password, Salt, kek);
            return AesGcmCipher.TryUnwrapKey(kek, _keyWrapNonce, _wrappedVaultKey, _prefix, vaultKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
        }
    }

    /// <summary>Copies the header bytes into <paramref name="destination"/>.</summary>
    internal void WriteTo(Span<byte> destination)
    {
        _prefix.CopyTo(destination);
        _keyWrapNonce.CopyTo(destination[_prefix.Length..]);
        _wrappedVaultKey.CopyTo(destination[(_prefix.Length + AesGcmCipher.NonceSize)..]);
    }

    private static void Require(ReadOnlySpan<byte> file, int length)
    {
        if (file.Length < length)
        {
            throw new VaultFormatException(VaultFormatError.Truncated);
        }
    }
}
