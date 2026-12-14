using Passman.Core.Cryptography;

namespace Passman.Core.Tests.Cryptography;

public class PasswordEncodingTests
{
    [Fact]
    public void GetBytes_EncodesAsUtf8()
    {
        Assert.Equal("Passw0rd!"u8.ToArray(), PasswordEncoding.GetBytes("Passw0rd!"));
        Assert.Equal(Convert.FromHexString("c39f"), PasswordEncoding.GetBytes("ß")); // ß
    }

    [Fact]
    public void GetBytes_NormalizesToNfc()
    {
        const string composed = "güneş"; // "güneş" as typed on Windows (NFC)
        const string decomposed = "güneş"; // the same text in NFD, as macOS may produce it

        var expected = Convert.FromHexString("67c3bc6e65c59f");

        Assert.Equal(expected, PasswordEncoding.GetBytes(composed));
        Assert.Equal(expected, PasswordEncoding.GetBytes(decomposed));
    }

    [Fact]
    public void GetBytes_DoesNotApplyCompatibilityNormalization()
    {
        // NFC keeps "ﬁ" (U+FB01) as it is; NFKC would turn it into "fi". The rule is NFC only.
        Assert.Equal(Convert.FromHexString("efac81"), PasswordEncoding.GetBytes("ﬁ"));
    }

    [Theory]
    [InlineData("", 0xD800)] // lone high surrogate
    [InlineData("abc", 0xDC00)] // lone low surrogate
    public void GetBytes_RejectsInvalidUnicode(string prefix, int surrogate)
    {
        // Built at run time: attribute arguments are stored as UTF-8, which would turn a lone
        // surrogate into U+FFFD before the test even runs.
        var password = prefix + (char)surrogate;

        Assert.Throws<ArgumentException>(() => PasswordEncoding.GetBytes(password));
    }

    [Fact]
    public void GetBytes_ReturnsEmptyArrayForEmptyPassword() => Assert.Empty(PasswordEncoding.GetBytes(string.Empty));
}
