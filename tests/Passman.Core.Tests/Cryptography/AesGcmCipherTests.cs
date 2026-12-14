using Passman.Core.Cryptography;

namespace Passman.Core.Tests.Cryptography;

public class AesGcmCipherTests
{
    private const string GcmKey = "feffe9928665731c6d6a8f9467308308feffe9928665731c6d6a8f9467308308";
    private const string GcmNonce = "cafebabefacedbaddecaf888";
    private const string GcmPlaintext =
        "d9313225f88406e5a55909c5aff5269a86a7a9531534f7da2e4c303d8a318a72" +
        "1c3c0c95956809532fcf0e2449a6b525b16aedf5aa0de657ba637b391aafd255";
    private const string GcmCiphertext =
        "522dc1f099567d07f47f37a32a84427d643a8cdcbfe5c0c97598a2bd2555d1aa" +
        "8cb08e48590dbb3da7b08b1056828838c5f61e6393ba7a0abcc9f662898015ad";

    public static TheoryData<string, string, string, string, string, string> KnownAnswerVectors => new()
    {
        // NIST CAVP, gcmEncryptExtIV256.rsp, [Keylen = 256] [IVlen = 96] [PTlen = 0] [AADlen = 0] [Taglen = 128], Count = 0.
        { "b52c505a37d78eda5dd34f20c22540ea1b58963cf8e5bf8ffa85f9f2492505b4", "516c33929df5a3284ff463d7", "", "", "", "bdc1ac884d332457a1d2664f168c76f0" },
        // McGrew & Viega, "The Galois/Counter Mode of Operation (GCM)", the specification submitted to NIST: test cases 13–16 (AES-256).
        { new string('0', 64), new string('0', 24), "", "", "", "530f8afbc74536b9a963b4f1c4cb738b" },
        { new string('0', 64), new string('0', 24), new string('0', 32), "", "cea7403d4d606b6e074ec5d3baf39d18", "d0d1c8a799996bf0265b98b5d48ab919" },
        { GcmKey, GcmNonce, GcmPlaintext, "", GcmCiphertext, "b094dac5d93471bdec1a502270e3cc6c" },
        { GcmKey, GcmNonce, GcmPlaintext[..120], "feedfacedeadbeeffeedfacedeadbeefabaddad2", GcmCiphertext[..120], "76fc6ece0f4e1768cddf8853bb2d551b" },
    };

    [Theory]
    [MemberData(nameof(KnownAnswerVectors))]
    public void Encrypt_MatchesKnownAnswerVectors(string key, string nonce, string plaintext, string aad, string ciphertext, string tag)
    {
        var p = Convert.FromHexString(plaintext);
        var c = new byte[p.Length];
        var t = new byte[16];

        AesGcmCipher.Encrypt(Convert.FromHexString(key), Convert.FromHexString(nonce), p, Convert.FromHexString(aad), c, t);

        Assert.Equal(Convert.FromHexString(ciphertext), c);
        Assert.Equal(Convert.FromHexString(tag), t);
    }

    [Theory]
    [MemberData(nameof(KnownAnswerVectors))]
    public void TryDecrypt_MatchesKnownAnswerVectors(string key, string nonce, string plaintext, string aad, string ciphertext, string tag)
    {
        var c = Convert.FromHexString(ciphertext);
        var p = new byte[c.Length];

        var ok = AesGcmCipher.TryDecrypt(
            Convert.FromHexString(key), Convert.FromHexString(nonce), c, Convert.FromHexString(tag), Convert.FromHexString(aad), p);

        Assert.True(ok);
        Assert.Equal(Convert.FromHexString(plaintext), p);
    }

    [Fact]
    public void TryDecrypt_FailsAndZeroesOutputWhenAnyByteChanges()
    {
        var key = Convert.FromHexString(GcmKey);
        var nonce = Convert.FromHexString(GcmNonce);
        var aad = Convert.FromHexString("feedfacedeadbeef");
        var plaintext = Convert.FromHexString(GcmPlaintext);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        AesGcmCipher.Encrypt(key, nonce, plaintext, aad, ciphertext, tag);

        // Flip one bit in every byte of every input, one at a time: each change must be detected.
        foreach (var buffer in new[] { key, nonce, aad, ciphertext, tag })
        {
            for (var i = 0; i < buffer.Length; i++)
            {
                buffer[i] ^= 0x01;
                var output = Enumerable.Repeat((byte)0xAA, plaintext.Length).ToArray();

                Assert.False(AesGcmCipher.TryDecrypt(key, nonce, ciphertext, tag, aad, output));
                Assert.All(output, b => Assert.Equal(0, b));

                buffer[i] ^= 0x01;
            }
        }

        Assert.True(AesGcmCipher.TryDecrypt(key, nonce, ciphertext, tag, aad, new byte[plaintext.Length]));
    }

    [Fact]
    public void WrapKey_RoundTripsAndBindsAssociatedData()
    {
        var kek = RandomBytes(32);
        var vaultKey = RandomBytes(32);
        var nonce = new byte[AesGcmCipher.NonceSize];
        AesGcmCipher.FillNonce(nonce);
        var header = "PSMV header bytes"u8.ToArray();
        var wrapped = new byte[AesGcmCipher.WrappedKeySize];

        AesGcmCipher.WrapKey(kek, nonce, vaultKey, header, wrapped);

        Assert.Equal(48, wrapped.Length);
        Assert.NotEqual(vaultKey, wrapped[..32]);

        var unwrapped = CryptoSizes.AllocateKeyBuffer();
        Assert.True(AesGcmCipher.TryUnwrapKey(kek, nonce, wrapped, header, unwrapped));
        Assert.Equal(vaultKey, unwrapped);

        header[0] ^= 0x01; // a modified header, for example weakened KDF parameters
        Assert.False(AesGcmCipher.TryUnwrapKey(kek, nonce, wrapped, header, unwrapped));
        Assert.Equal(new byte[32], unwrapped);
    }

    [Fact]
    public void TryUnwrapKey_FailsWithWrongKek()
    {
        var nonce = RandomBytes(12);
        var wrapped = new byte[48];
        AesGcmCipher.WrapKey(RandomBytes(32), nonce, RandomBytes(32), [], wrapped);

        Assert.False(AesGcmCipher.TryUnwrapKey(RandomBytes(32), nonce, wrapped, [], new byte[32]));
    }

    [Fact]
    public void FillNonce_ProducesDifferentNonces()
    {
        var a = new byte[12];
        var b = new byte[12];

        AesGcmCipher.FillNonce(a);
        AesGcmCipher.FillNonce(b);

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void SameDataWithFreshNonces_GivesDifferentCiphertexts()
    {
        var key = RandomBytes(32);
        var plaintext = "same data"u8.ToArray();
        byte[] EncryptOnce()
        {
            var nonce = new byte[12];
            AesGcmCipher.FillNonce(nonce);
            var c = new byte[plaintext.Length];
            AesGcmCipher.Encrypt(key, nonce, plaintext, [], c, new byte[16]);
            return c;
        }

        Assert.NotEqual(EncryptOnce(), EncryptOnce());
    }

    [Theory]
    [InlineData(16)] // AES-128 key: valid for AesGcm, but Passman requires AES-256
    [InlineData(24)]
    [InlineData(31)]
    public void Encrypt_RejectsKeysThatAreNot256Bits(int keyLength) =>
        Assert.Throws<ArgumentException>(() =>
            AesGcmCipher.Encrypt(new byte[keyLength], new byte[12], [], [], [], new byte[16]));

    [Fact]
    public void Encrypt_RejectsWrongNonceTagOrOutputLength()
    {
        var key = new byte[32];

        Assert.Throws<ArgumentException>(() => AesGcmCipher.Encrypt(key, new byte[16], [], [], [], new byte[16]));
        Assert.Throws<ArgumentException>(() => AesGcmCipher.Encrypt(key, new byte[12], [], [], [], new byte[12]));
        Assert.Throws<ArgumentException>(() => AesGcmCipher.Encrypt(key, new byte[12], new byte[4], [], new byte[3], new byte[16]));
        Assert.Throws<ArgumentException>(() => AesGcmCipher.FillNonce(new byte[8]));
    }

    [Fact]
    public void AllocateKeyBuffer_Returns32ZeroBytes()
    {
        var buffer = CryptoSizes.AllocateKeyBuffer();

        Assert.Equal(new byte[32], buffer);
    }

    private static byte[] RandomBytes(int length) => System.Security.Cryptography.RandomNumberGenerator.GetBytes(length);
}
