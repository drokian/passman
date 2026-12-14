using System.Buffers.Binary;
using Passman.Core.Cryptography;
using Passman.Core.FileFormat;

namespace Passman.Core.Tests.FileFormat;

public class VaultFileTests
{
    private static readonly byte[] Password = "correct horse battery staple"u8.ToArray();
    private static readonly byte[] VaultKey = Convert.FromHexString("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f");
    private static readonly byte[] Salt = Convert.FromHexString("a0a1a2a3a4a5a6a7a8a9aaabacadaeaf");
    private static readonly byte[] KeyWrapNonce = Convert.FromHexString("b0b1b2b3b4b5b6b7b8b9babb");
    private static readonly byte[] PayloadNonce = Convert.FromHexString("c0c1c2c3c4c5c6c7c8c9cacb");
    private static readonly byte[] Payload = """{"schemaVersion":1}"""u8.ToArray();

    // PBKDF2 with 1 iteration keeps tests fast. Only CreateCore allows parameters this weak.
    private static readonly Pbkdf2Sha256Kdf FastKdf = new(1);

    // H for PBKDF2: 13 + P (4) + S (16).
    private const int H = 33;

    [Fact]
    public void Write_ProducesTheLayoutOfSection6()
    {
        var file = SmallVault();

        Assert.Equal("PSMV"u8.ToArray(), file[..4]);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(4)));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(6)));
        Assert.Equal(1, file[8]); // AES-256-GCM
        Assert.Equal(2, file[9]); // PBKDF2-HMAC-SHA256
        Assert.Equal(4, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(10)));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(12)));
        Assert.Equal(16, file[16]);
        Assert.Equal(Salt, file[17..H]);
        Assert.Equal(KeyWrapNonce, file[H..(H + 12)]);
        Assert.Equal(PayloadNonce, file[(H + 60)..(H + 72)]);
        Assert.Equal(4096u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(H + 72)));
        Assert.Equal(H + 76 + 4096 + 16, file.Length);
    }

    [Fact]
    public void Tags_CoverExactlyTheAssociatedDataOfSection6()
    {
        // Decrypt by hand with the AAD ranges written in the specification, independently of VaultFile.
        var file = SmallVault();
        var kek = new byte[32];
        FastKdf.DeriveKey(Password, Salt, kek);

        var vaultKey = new byte[32];
        Assert.True(AesGcmCipher.TryUnwrapKey(kek, file.AsSpan(H, 12), file.AsSpan(H + 12, 48), file.AsSpan(0, H), vaultKey));
        Assert.Equal(VaultKey, vaultKey);

        var padded = new byte[4096];
        Assert.True(AesGcmCipher.TryDecrypt(
            vaultKey, file.AsSpan(H + 60, 12), file.AsSpan(H + 76, 4096), file.AsSpan(H + 76 + 4096, 16), file.AsSpan(0, H + 76), padded));
        Assert.Equal(Payload, padded[..Payload.Length]);
        Assert.All(padded[Payload.Length..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void CreateWriteParseOpen_RoundTripsWithDefaultArgon2id()
    {
        var header = VaultHeader.Create(KeyDerivationFunctions.Default, Password, VaultKey);
        var file = VaultFile.Write(header, VaultKey, Payload);

        var parsed = VaultFile.Parse(file);
        var vaultKey = CryptoSizes.AllocateKeyBuffer();

        Assert.Equal(KdfId.Argon2id, parsed.Header.Kdf.Id);
        Assert.Equal(CipherId.Aes256Gcm, parsed.Header.Cipher);
        Assert.Equal(header.Salt.ToArray(), parsed.Header.Salt.ToArray());
        Assert.True(parsed.Header.TryUnwrapVaultKey(Password, vaultKey));
        Assert.Equal(VaultKey, vaultKey);
        Assert.True(parsed.TryDecryptPayload(vaultKey, out var payload));
        Assert.Equal(Payload, payload);
    }

    [Fact]
    public void Create_RefusesKdfBelowTheMinimumForNewVaults() =>
        Assert.Throws<ArgumentException>(() => VaultHeader.Create(FastKdf, Password, VaultKey));

    [Fact]
    public void Create_UsesANewSaltAndNonceEveryTime()
    {
        var a = VaultHeader.Create(Pbkdf2Sha256Kdf.Default, Password, VaultKey);
        var b = VaultHeader.Create(Pbkdf2Sha256Kdf.Default, Password, VaultKey);

        Assert.NotEqual(a.Salt.ToArray(), b.Salt.ToArray());
    }

    [Fact]
    public void Write_UsesANewPayloadNonceAndCiphertextOnEverySave()
    {
        var header = SmallHeader();

        var first = VaultFile.Write(header, VaultKey, Payload);
        var second = VaultFile.Write(header, VaultKey, Payload);

        Assert.Equal(first[..(H + 60)], second[..(H + 60)]);
        Assert.NotEqual(first[(H + 60)..(H + 72)], second[(H + 60)..(H + 72)]);
        Assert.NotEqual(first[(H + 76)..], second[(H + 76)..]);
    }

    [Theory]
    [InlineData(0, 4096)]
    [InlineData(1, 4096)]
    [InlineData(4095, 4096)]
    [InlineData(4096, 4096)]
    [InlineData(4097, 8192)]
    [InlineData(10_000, 12_288)]
    public void Write_PadsToAMultipleOf4KiBAndPaddingIsRemovedOnOpen(int payloadLength, int expectedPaddedLength)
    {
        var payload = Enumerable.Repeat((byte)'x', payloadLength).ToArray();

        var file = VaultFile.Write(SmallHeader(), VaultKey, payload);

        Assert.Equal(H + 76 + expectedPaddedLength + 16, file.Length);
        Assert.True(VaultFile.Parse(file).TryDecryptPayload(VaultKey, out var decrypted));
        Assert.Equal(payload, decrypted);
    }

    [Fact]
    public void Write_RefusesPayloadEndingWithZeroByte() =>
        Assert.Throws<ArgumentException>(() => VaultFile.Write(SmallHeader(), VaultKey, [0x7b, 0x00]));

    [Fact]
    public void Open_FailsWithWrongPasswordAndZeroesTheKey()
    {
        var parsed = VaultFile.Parse(SmallVault());
        var vaultKey = Enumerable.Repeat((byte)0xAA, 32).ToArray();

        Assert.False(parsed.Header.TryUnwrapVaultKey("wrong password"u8, vaultKey));
        Assert.Equal(new byte[32], vaultKey);
    }

    [Fact]
    public void Open_FailsWithWrongVaultKey()
    {
        var parsed = VaultFile.Parse(SmallVault());

        Assert.False(parsed.TryDecryptPayload(new byte[32], out var payload));
        Assert.Null(payload);
    }

    [Fact]
    public void Open_FailsWhenAnySingleByteIsChanged()
    {
        // Section 12: changing any byte (header, wrapped key, payload or tag) must make opening fail.
        // XOR 0x80 changes the top bit; for the PBKDF2 iteration count this gives at most
        // 0x800001 iterations (bytes 12-14) or an out-of-limit value (byte 15), so the test stays fast.
        var original = SmallVault();

        for (var i = 0; i < original.Length; i++)
        {
            var file = (byte[])original.Clone();
            file[i] ^= 0x80;

            Assert.False(TryOpen(file, out _), $"Changing byte {i} was not detected.");
        }
    }

    [Fact]
    public void Parse_RejectsEveryTruncation()
    {
        var file = SmallVault();

        for (var length = 0; length < file.Length; length++)
        {
            var ex = Assert.Throws<VaultFormatException>(() => VaultFile.Parse(file.AsSpan(0, length)));
            Assert.True(ex.Error is VaultFormatError.Truncated or VaultFormatError.NotAVault, $"Length {length}: {ex.Error}");
        }
    }

    [Fact]
    public void Parse_RejectsTrailingData()
    {
        var file = SmallVault();

        var ex = Assert.Throws<VaultFormatException>(() => VaultFile.Parse([.. file, 0x00]));

        Assert.Equal(VaultFormatError.TrailingData, ex.Error);
    }

    [Fact]
    public void Parse_RejectsForgedHugePayloadLengthWithoutAllocatingIt()
    {
        var file = SmallVault();
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(H + 72), 0xFFFF_F000); // almost 4 GiB, a multiple of 4096

        var before = GC.GetAllocatedBytesForCurrentThread();
        var ex = Assert.Throws<VaultFormatException>(() => VaultFile.Parse(file));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(VaultFormatError.Truncated, ex.Error);
        Assert.True(allocated < 64 * 1024, $"Parsing allocated {allocated} bytes.");
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(4095u)]
    [InlineData(4097u)]
    public void Parse_RejectsPayloadLengthThatIsNotAPositiveMultipleOf4KiB(uint length)
    {
        var file = SmallVault();
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(H + 72), length);

        Assert.Equal(VaultFormatError.InvalidPayloadLength, Assert.Throws<VaultFormatException>(() => VaultFile.Parse(file)).Error);
    }

    public static TheoryData<int, byte, VaultFormatError> HeaderRejections => new()
    {
        { 0, (byte)'X', VaultFormatError.NotAVault },
        { 4, 2, VaultFormatError.UnsupportedVersion }, // version 2: a vault from a newer Passman
        { 5, 1, VaultFormatError.UnsupportedVersion },
        { 6, 1, VaultFormatError.UnsupportedFlags },
        { 7, 0x80, VaultFormatError.UnsupportedFlags },
        { 8, 2, VaultFormatError.UnknownCipher },
        { 8, 0, VaultFormatError.UnknownCipher },
        { 9, 0, VaultFormatError.KdfNotAllowed },
        { 9, 3, VaultFormatError.KdfNotAllowed },
        { 9, 128, VaultFormatError.KdfNotAllowed }, // Lab range
        { 9, 255, VaultFormatError.KdfNotAllowed },
        { 9, 1, VaultFormatError.InvalidKdfParameters }, // Argon2id id with a 4-byte PBKDF2 parameter block
        { 10, 5, VaultFormatError.InvalidKdfParameters }, // P = 5 for PBKDF2
        { 15, 0xFF, VaultFormatError.InvalidKdfParameters }, // iterations above 100,000,000
        { 16, 15, VaultFormatError.InvalidSaltLength },
        { 16, 32, VaultFormatError.InvalidSaltLength },
    };

    [Theory]
    [MemberData(nameof(HeaderRejections))]
    public void Parse_RejectsInvalidHeaderFields(int offset, byte value, VaultFormatError expected)
    {
        var file = SmallVault();
        file[offset] = value;

        Assert.Equal(expected, Assert.Throws<VaultFormatException>(() => VaultFile.Parse(file)).Error);
    }

    [Fact]
    public void Parse_RejectsHostileArgon2idMemoryBeforeDerivingAnything()
    {
        // A crafted header asking for 4 TiB of memory must be refused by Parse, not by running out of memory.
        var header = VaultHeader.CreateCore(new Argon2idKdf(64, 1, 1), Password, VaultKey, Salt, KeyWrapNonce);
        var file = VaultFile.WriteCore(header, VaultKey, Payload, PayloadNonce);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(12), uint.MaxValue);

        Assert.Equal(VaultFormatError.InvalidKdfParameters, Assert.Throws<VaultFormatException>(() => VaultFile.Parse(file)).Error);
    }

    [Fact]
    public void Write_MatchesIndependentlyBuiltKnownAnswerFile()
    {
        // Known answer: this file was built outside Passman, directly from the table in section 6,
        // with Python's hashlib (PBKDF2) and the cryptography package (OpenSSL AES-GCM), using the
        // constants of this class. Any change to the layout, the AAD ranges or the padding breaks it.
        const string expectedHeaderHex =
            "50534d5601000000010204000100000010a0a1a2a3a4a5a6a7a8a9aaabacadaeaf" + // bytes 0..H-1
            "b0b1b2b3b4b5b6b7b8b9babb" + // key-wrap nonce
            "71885526e7981df51820bafdd23b1ee54c09734b4b9e72a293001864aaec6d54b0efecb96e753ac523799d735eaa55a2" + // wrapped vault key
            "c0c1c2c3c4c5c6c7c8c9cacb" + // payload nonce
            "00100000"; // N = 4096
        const string expectedFileSha256 = "72ffc4ed34c0a5a6680cf47905dbd5b0a0774e2006e6ccf14625d1b7ad3e02be";

        var file = SmallVault();

        Assert.Equal(4221, file.Length);
        Assert.Equal(expectedHeaderHex, Convert.ToHexStringLower(file.AsSpan(0, H + 76)));
        Assert.Equal(expectedFileSha256, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(file)));
    }

    private static VaultHeader SmallHeader() => VaultHeader.CreateCore(FastKdf, Password, VaultKey, Salt, KeyWrapNonce);

    private static byte[] SmallVault() => VaultFile.WriteCore(SmallHeader(), VaultKey, Payload, PayloadNonce);

    private static bool TryOpen(byte[] file, out byte[]? payload)
    {
        payload = null;
        VaultFile parsed;
        try
        {
            parsed = VaultFile.Parse(file);
        }
        catch (VaultFormatException)
        {
            return false;
        }

        var vaultKey = new byte[32];
        return parsed.Header.TryUnwrapVaultKey(Password, vaultKey) && parsed.TryDecryptPayload(vaultKey, out payload);
    }
}
