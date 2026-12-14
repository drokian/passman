using Passman.Core.Cryptography;

namespace Passman.Core.Tests.Cryptography;

public class KeyDerivationFunctionsTests
{
    [Fact]
    public void Default_IsArgon2idWithDefaultParameters() =>
        Assert.Same(Argon2idKdf.Default, KeyDerivationFunctions.Default);

    [Fact]
    public void ReadFromHeader_RoundTripsEveryAllowedKdf()
    {
        IKeyDerivationFunction[] kdfs = [Argon2idKdf.Default, Pbkdf2Sha256Kdf.Default];

        foreach (var kdf in kdfs)
        {
            var block = new byte[kdf.ParametersLength];
            kdf.WriteParameters(block);

            var read = KeyDerivationFunctions.ReadFromHeader((byte)kdf.Id, block);

            Assert.Equal(kdf.Id, read.Id);
            Assert.True(KeyDerivationFunctions.IsAllowed((byte)kdf.Id));
        }
    }

    [Theory]
    [InlineData(128)]
    [InlineData(129)]
    [InlineData(200)]
    [InlineData(255)]
    public void ReadFromHeader_RefusesLabIds(int id)
    {
        var ex = Assert.Throws<InvalidDataException>(() => KeyDerivationFunctions.ReadFromHeader((byte)id, new byte[12]));

        Assert.Contains("Lab", ex.Message, StringComparison.Ordinal);
        Assert.False(KeyDerivationFunctions.IsAllowed((byte)id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(127)]
    public void ReadFromHeader_RefusesUnknownIds(int id)
    {
        Assert.Throws<InvalidDataException>(() => KeyDerivationFunctions.ReadFromHeader((byte)id, new byte[12]));
        Assert.False(KeyDerivationFunctions.IsAllowed((byte)id));
    }

    [Fact]
    public void ReadFromHeader_RefusesParameterBlockOfAnotherKdf() =>
        Assert.Throws<InvalidDataException>(() => KeyDerivationFunctions.ReadFromHeader((byte)KdfId.Pbkdf2Sha256, new byte[12]));
}
