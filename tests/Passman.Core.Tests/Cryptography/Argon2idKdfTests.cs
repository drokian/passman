using System.Buffers.Binary;
using Passman.Core.Cryptography;

namespace Passman.Core.Tests.Cryptography;

public class Argon2idKdfTests
{
    [Fact]
    public void DeriveRaw_MatchesRfc9106Section5_3Vector()
    {
        // RFC 9106, section 5.3 (Argon2id, version 0x13): m = 32 KiB, t = 3, p = 4, 32-byte tag.
        var password = Enumerable.Repeat((byte)0x01, 32).ToArray();
        var salt = Enumerable.Repeat((byte)0x02, 16).ToArray();
        var secret = Enumerable.Repeat((byte)0x03, 8).ToArray();
        var associatedData = Enumerable.Repeat((byte)0x04, 12).ToArray();
        var expected = Convert.FromHexString("0d640df58d78766c08c037a34a8b53c9d01ef0452d75b65eb52520e96b01e659");

        var output = new byte[32];
        Argon2idKdf.DeriveRaw(password, salt, secret, associatedData, memoryKiB: 32, iterations: 3, parallelism: 4, output);

        Assert.Equal(expected, output);
    }

    [Fact]
    public void Default_UsesRfc9106SecondRecommendedOption()
    {
        var kdf = Argon2idKdf.Default;

        Assert.Equal(KdfId.Argon2id, kdf.Id);
        Assert.Equal(65_536, kdf.MemoryKiB);
        Assert.Equal(3, kdf.Iterations);
        Assert.Equal(4, kdf.Parallelism);
        Assert.True(kdf.MeetsMinimumForNewVault);
    }

    [Fact]
    public void DeriveKey_EqualsRawDerivationWithoutSecretOrAssociatedData()
    {
        var kdf = new Argon2idKdf(memoryKiB: 64, iterations: 1, parallelism: 1);
        var password = "correct horse battery staple"u8;
        var salt = new byte[16];

        var key = new byte[32];
        kdf.DeriveKey(password, salt, key);
        var raw = new byte[32];
        Argon2idKdf.DeriveRaw(password, salt, [], [], 64, 1, 1, raw);

        Assert.Equal(raw, key);
        Assert.NotEqual(new byte[32], key);
    }

    [Fact]
    public void DeriveKey_IsDeterministicAndDependsOnPasswordAndSalt()
    {
        var kdf = new Argon2idKdf(memoryKiB: 64, iterations: 1, parallelism: 1);
        var salt = new byte[16];
        var otherSalt = new byte[16];
        otherSalt[0] = 1;

        byte[] Derive(ReadOnlySpan<byte> password, byte[] s)
        {
            var key = new byte[32];
            kdf.DeriveKey(password, s, key);
            return key;
        }

        Assert.Equal(Derive("password"u8, salt), Derive("password"u8, salt));
        Assert.NotEqual(Derive("password"u8, salt), Derive("Password"u8, salt));
        Assert.NotEqual(Derive("password"u8, salt), Derive("password"u8, otherSalt));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(17)]
    public void DeriveKey_RejectsWrongSaltLength(int saltLength)
    {
        var kdf = new Argon2idKdf(64, 1, 1);

        Assert.Throws<ArgumentException>(() => kdf.DeriveKey("x"u8, new byte[saltLength], new byte[32]));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(64)]
    public void DeriveKey_RejectsWrongKeyLength(int keyLength)
    {
        var kdf = new Argon2idKdf(64, 1, 1);

        Assert.Throws<ArgumentException>(() => kdf.DeriveKey("x"u8, new byte[16], new byte[keyLength]));
    }

    [Theory]
    [InlineData(65_536, 3, 0)] // no lanes
    [InlineData(65_536, 3, 17)] // above 16 lanes
    [InlineData(65_536, 0, 4)] // no passes
    [InlineData(65_536, 11, 4)] // above 10 passes
    [InlineData(31, 3, 4)] // below 8 × parallelism (RFC 9106)
    [InlineData(1024 * 1024 + 1, 3, 4)] // above 1 GiB
    public void Constructor_RejectsValuesOutsideHostileFileLimits(int memoryKiB, int iterations, int parallelism) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Argon2idKdf(memoryKiB, iterations, parallelism));

    [Fact]
    public void Constructor_AcceptsTheUpperLimits()
    {
        var kdf = new Argon2idKdf(Argon2idKdf.MaximumMemoryKiB, Argon2idKdf.MaximumIterations, Argon2idKdf.MaximumParallelism);

        Assert.Equal((1024 * 1024, 10, 16), (kdf.MemoryKiB, kdf.Iterations, kdf.Parallelism));
    }

    [Theory]
    [InlineData(19_456, 2, 1, true)] // the OWASP minimum
    [InlineData(19_455, 2, 1, false)]
    [InlineData(19_456, 1, 1, false)]
    [InlineData(65_536, 3, 4, true)]
    public void MeetsMinimumForNewVault_FollowsOwaspMinimum(int memoryKiB, int iterations, int parallelism, bool expected) =>
        Assert.Equal(expected, new Argon2idKdf(memoryKiB, iterations, parallelism).MeetsMinimumForNewVault);

    [Fact]
    public void Parameters_RoundTripInLittleEndian()
    {
        var kdf = new Argon2idKdf(65_536, 3, 4);
        var block = new byte[kdf.ParametersLength];

        kdf.WriteParameters(block);
        var read = Argon2idKdf.ReadParameters(block);

        Assert.Equal(Convert.FromHexString("00000100" + "03000000" + "04000000"), block);
        Assert.Equal((kdf.MemoryKiB, kdf.Iterations, kdf.Parallelism), (read.MemoryKiB, read.Iterations, read.Parallelism));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(13)]
    public void ReadParameters_RejectsWrongLength(int length) =>
        Assert.Throws<InvalidDataException>(() => Argon2idKdf.ReadParameters(new byte[length]));

    [Theory]
    [InlineData(uint.MaxValue, 3u, 4u)] // 4 GiB × 1024: a hostile file trying to exhaust memory
    [InlineData(1_048_577u, 3u, 4u)] // 1 GiB + 1 KiB
    [InlineData(65_536u, 11u, 4u)]
    [InlineData(65_536u, 3u, 17u)]
    [InlineData(0x8000_0000u, 3u, 4u)] // would be negative as int
    [InlineData(65_536u, 1_000u, 4u)]
    [InlineData(65_536u, 3u, 1_000u)]
    [InlineData(65_536u, 0u, 4u)]
    [InlineData(65_536u, 3u, 0u)]
    [InlineData(0u, 3u, 4u)]
    public void ReadParameters_RejectsHostileValues(uint memoryKiB, uint iterations, uint parallelism)
    {
        var block = new byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(block, memoryKiB);
        BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(4), iterations);
        BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(8), parallelism);

        Assert.Throws<InvalidDataException>(() => Argon2idKdf.ReadParameters(block));
    }
}
