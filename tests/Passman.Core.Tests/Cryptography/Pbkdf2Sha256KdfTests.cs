using System.Buffers.Binary;
using System.Text;
using Passman.Core.Cryptography;

namespace Passman.Core.Tests.Cryptography;

public class Pbkdf2Sha256KdfTests
{
    [Theory]
    // RFC 7914, section 11: PBKDF2-HMAC-SHA256 test vectors, 64-byte output.
    [InlineData("passwd", "salt", 1,
        "55ac046e56e3089fec1691c22544b605f94185216dde0465e68b9d57c20dacbc49ca9cccf179b645991664b39d77ef317c71b845b1e30bd509112041d3a19783")]
    [InlineData("Password", "NaCl", 80_000,
        "4ddcd8f60b98be21830cee5ef22701f9641a4418d04c0414aeff08876b34ab56a1d425a1225833549adb841b51c9b3176a272bdebba1d078478f62b397f33c8d")]
    public void DeriveRaw_MatchesRfc7914Section11Vectors(string password, string salt, int iterations, string expectedHex)
    {
        var output = new byte[64];

        Pbkdf2Sha256Kdf.DeriveRaw(Encoding.ASCII.GetBytes(password), Encoding.ASCII.GetBytes(salt), iterations, output);

        Assert.Equal(Convert.FromHexString(expectedHex), output);
    }

    [Fact]
    public void Default_Uses600000Iterations()
    {
        var kdf = Pbkdf2Sha256Kdf.Default;

        Assert.Equal(KdfId.Pbkdf2Sha256, kdf.Id);
        Assert.Equal(600_000, kdf.Iterations);
        Assert.True(kdf.MeetsMinimumForNewVault);
    }

    [Fact]
    public void DeriveKey_EqualsRawDerivationAndIsFirst32BytesOfLongerOutput()
    {
        // PBKDF2 output blocks are computed independently, so the 32-byte key is a prefix of a longer output.
        var kdf = new Pbkdf2Sha256Kdf(1_000);
        var salt = new byte[16];

        var key = new byte[32];
        kdf.DeriveKey("password"u8, salt, key);
        var longer = new byte[64];
        Pbkdf2Sha256Kdf.DeriveRaw("password"u8, salt, 1_000, longer);

        Assert.Equal(longer[..32], key);
    }

    [Fact]
    public void DeriveKey_RejectsWrongSaltOrKeyLength()
    {
        var kdf = new Pbkdf2Sha256Kdf(1);

        Assert.Throws<ArgumentException>(() => kdf.DeriveKey("x"u8, new byte[8], new byte[32]));
        Assert.Throws<ArgumentException>(() => kdf.DeriveKey("x"u8, new byte[16], new byte[64]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100_000_001)]
    public void Constructor_RejectsValuesOutsideHostileFileLimits(int iterations) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Pbkdf2Sha256Kdf(iterations));

    [Theory]
    [InlineData(599_999, false)]
    [InlineData(600_000, true)]
    [InlineData(100_000_000, true)]
    public void MeetsMinimumForNewVault_FollowsOwaspRecommendation(int iterations, bool expected) =>
        Assert.Equal(expected, new Pbkdf2Sha256Kdf(iterations).MeetsMinimumForNewVault);

    [Fact]
    public void Parameters_RoundTripInLittleEndian()
    {
        var block = new byte[4];

        new Pbkdf2Sha256Kdf(600_000).WriteParameters(block);

        Assert.Equal(Convert.FromHexString("c0270900"), block);
        Assert.Equal(600_000, Pbkdf2Sha256Kdf.ReadParameters(block).Iterations);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(100_000_001u)]
    [InlineData(uint.MaxValue)]
    public void ReadParameters_RejectsHostileValues(uint iterations)
    {
        var block = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(block, iterations);

        Assert.Throws<InvalidDataException>(() => Pbkdf2Sha256Kdf.ReadParameters(block));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(12)]
    public void ReadParameters_RejectsWrongLength(int length) =>
        Assert.Throws<InvalidDataException>(() => Pbkdf2Sha256Kdf.ReadParameters(new byte[length]));
}
