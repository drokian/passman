using System.Diagnostics;
using System.Globalization;
using Passman.Core.Passwords;

namespace Passman.Core.Tests.Passwords;

public class PasswordStrengthEstimatorTests
{
    private static List<StrengthReason> Reasons(string password) =>
        PasswordStrengthEstimator.Estimate(password).Findings.Select(f => f.Reason).ToList();

    [Fact]
    public void SpecificationExample_IsVeryWeakWithItsReasons()
    {
        // docs/security-design.md, section 11: 13 characters, but in every attacker's dictionary.
        var result = PasswordStrengthEstimator.Estimate("P@ssw0rd2026!");

        Assert.Equal(StrengthScore.VeryWeak, result.Score);
        Assert.Contains(new StrengthFinding(StrengthReason.ContainsCommonPassword, 0, 8), result.Findings);
        Assert.Contains(new StrengthFinding(StrengthReason.PredictableSubstitution, 0, 8), result.Findings);
        Assert.Contains(new StrengthFinding(StrengthReason.Year, 8, 4), result.Findings);
    }

    [Theory]
    [InlineData("123456")]
    [InlineData("password")]
    [InlineData("qwerty")]
    [InlineData("iloveyou")]
    public void WholeCommonPassword_IsVeryWeak(string password)
    {
        var result = PasswordStrengthEstimator.Estimate(password);

        Assert.Equal(StrengthScore.VeryWeak, result.Score);
        Assert.Equal(new StrengthFinding(StrengthReason.CommonPassword, 0, password.Length), result.Findings[0]);
    }

    [Fact]
    public void CommonPassword_CostsLog2OfItsRank()
    {
        // "password" is on line 2 of the list: one bit.
        Assert.Equal(1.0, PasswordStrengthEstimator.Estimate("password").Log2Guesses, 10);
        Assert.Equal(0.0, PasswordStrengthEstimator.Estimate("123456").Log2Guesses, 10);
    }

    [Fact]
    public void Lookup_IgnoresCaseWithInvariantRules()
    {
        // Under Turkish rules "ADMIN" would lowercase to "admın" and be missed.
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

            Assert.Contains(StrengthReason.CommonPassword, Reasons("ADMIN"));
            Assert.Contains(StrengthReason.CommonPassword, Reasons("QWERTYUIOP"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("password", 0.0)]
    [InlineData("Password", 1.0)]
    [InlineData("passworD", 1.0)]
    [InlineData("PASSWORD", 1.0)]
    public void CapitalizationBits_CommonPatternsCostOneBit(string word, double expected) =>
        Assert.Equal(expected, PasswordStrengthEstimator.CapitalizationBits(word), 10);

    [Fact]
    public void CapitalizationBits_UnusualCapitalsCountThePlacements() =>
        // 2 capitals among 8 letters: C(8,1) + C(8,2) = 8 + 28 = 36 placements.
        Assert.Equal(Math.Log2(36), PasswordStrengthEstimator.CapitalizationBits("pAssWord"), 10);

    [Theory]
    [InlineData("xkq7abacus", StrengthReason.ContainsDictionaryWord)]
    [InlineData("vqzabcdefg", StrengthReason.Sequence)]
    [InlineData("vqz98765", StrengthReason.Sequence)]
    [InlineData("vqzaaaaaa", StrengthReason.Repetition)]
    [InlineData("vqzxkqxkqxkq", StrengthReason.Repetition)]
    [InlineData("vqzjhgfd", StrengthReason.KeyboardPattern)]
    [InlineData("vqzrtyui", StrengthReason.KeyboardPattern)]
    [InlineData("vqz1979", StrengthReason.Year)]
    [InlineData("vqz15081979", StrengthReason.Date)]
    [InlineData("vqz15.08.79", StrengthReason.Date)]
    [InlineData("vqz1979-08-15", StrengthReason.Date)]
    public void Patterns_AreFound(string password, StrengthReason expected) =>
        Assert.Contains(expected, Reasons(password));

    [Theory]
    [InlineData(" ")]
    [InlineData("-")]
    [InlineData("_")]
    [InlineData(".")]
    public void Separators_BarelyChangeTheEstimate(string separator)
    {
        // An attacker who tries "correcthorsebatterystaple" tries the spaced version almost for free.
        var joined = PasswordStrengthEstimator.Estimate("correcthorsebatterystaple");
        var separated = PasswordStrengthEstimator.Estimate(string.Join(separator, "correct", "horse", "battery", "staple"));

        Assert.InRange(separated.Log2Guesses - joined.Log2Guesses, 0, 3 * Math.Log2(5) + 0.001);
        Assert.Equal(joined.Score, separated.Score);
        Assert.DoesNotContain(separated.Findings, f => f.Length == 1 && f.Reason != StrengthReason.TooShort);
    }

    [Theory]
    [InlineData("15081979", true)]
    [InlineData("08151979", true)]
    [InlineData("19790815", true)]
    [InlineData("150879", true)]
    [InlineData("15.08.1979", true)]
    [InlineData("1979/08/15", true)]
    [InlineData("32081979", false)]
    [InlineData("15131979", false)]
    [InlineData("15.08-1979", false)]
    [InlineData("15081879", false)]
    public void IsDate_AcceptsCommonFormatsOnly(string text, bool expected) =>
        Assert.Equal(expected, PasswordStrengthEstimator.IsDate(text, out _));

    [Fact]
    public void Years_UseAFixedRange()
    {
        // 1900–2099, independent of today's date, so results do not change at New Year.
        Assert.Contains(StrengthReason.Year, Reasons("vqz1900"));
        Assert.Contains(StrengthReason.Year, Reasons("vqz2099"));
        Assert.DoesNotContain(StrengthReason.Year, Reasons("vqz1899"));
        Assert.DoesNotContain(StrengthReason.Year, Reasons("vqz2100"));
    }

    [Fact]
    public void GeneratedPasswords_AreStrongWithoutFindings()
    {
        // The cheapest-cover model means an accidental "abc" inside a random password costs only
        // a few bits. If this test ever fails, the model has become additive somewhere.
        for (var i = 0; i < 200; i++)
        {
            var result = PasswordStrengthEstimator.Estimate(PasswordGenerator.Generate().Value);
            Assert.True(result.Score >= StrengthScore.Strong, result.ToString());
            Assert.Empty(result.Findings);
        }
    }

    [Fact]
    public void GeneratedPassphrases_AreStrongWithoutFindings()
    {
        for (var i = 0; i < 200; i++)
        {
            var result = PasswordStrengthEstimator.Estimate(PasswordGenerator.GeneratePassphrase().Value);
            Assert.True(result.Score >= StrengthScore.Strong, result.ToString());
            Assert.Empty(result.Findings);
        }
    }

    [Fact]
    public void RandomCharacters_CostLog2OfTheAlphabet()
    {
        // No word, pattern or date: every character is guessed from lowercase + digits (36).
        var result = PasswordStrengthEstimator.Estimate("x7q9k2v8m4");

        Assert.Equal(10 * Math.Log2(36), result.Log2Guesses, 10);
    }

    [Theory]
    [InlineData("abc", 26)]
    [InlineData("aB3", 62)]
    [InlineData("a!", 59)]
    [InlineData("ğ", 100)]
    public void AlphabetSize_CountsTheClassesUsed(string password, int expected) =>
        Assert.Equal(expected, PasswordStrengthEstimator.AlphabetSize(password));

    [Fact]
    public void ShortPasswords_GetTooShortWhenNotStrong()
    {
        Assert.Contains(new StrengthFinding(StrengthReason.TooShort, 0, 8), PasswordStrengthEstimator.Estimate("x7q9k2v8").Findings);
        Assert.DoesNotContain(StrengthReason.TooShort, Reasons("x7q9k2v8m4p6w3z5"));
    }

    [Fact]
    public void EmptyPassword_IsVeryWeak()
    {
        var result = PasswordStrengthEstimator.Estimate(string.Empty);

        Assert.Equal(0, result.Log2Guesses);
        Assert.Equal(StrengthScore.VeryWeak, result.Score);
        Assert.Equal([new StrengthFinding(StrengthReason.TooShort, 0, 0)], result.Findings);
    }

    [Theory]
    [InlineData(0, StrengthScore.VeryWeak)]
    [InlineData(19.9, StrengthScore.VeryWeak)]
    [InlineData(20, StrengthScore.Weak)]
    [InlineData(40, StrengthScore.Fair)]
    [InlineData(60, StrengthScore.Strong)]
    [InlineData(80, StrengthScore.VeryStrong)]
    public void ScoreFor_UsesTheDocumentedThresholds(double bits, StrengthScore expected) =>
        Assert.Equal(expected, PasswordStrengthEstimator.ScoreFor(bits));

    [Fact]
    public void LongInput_IsAnalyzedOnlyUpToTheLimitAndStaysFast()
    {
        var password = new string('a', 10_000);
        var watch = Stopwatch.StartNew();

        var result = PasswordStrengthEstimator.Estimate(password);

        // Generous bound: the work is limited to the first 100 characters. Typical time is far below 1 ms.
        Assert.InRange(watch.ElapsedMilliseconds, 0, 2_000);

        // The first 100 characters are one repetition; the other 9,900 count as random characters.
        Assert.True(result.Log2Guesses > 9_900 * Math.Log2(26) - 1);
    }

    [Fact]
    public void ToString_DoesNotRevealThePassword()
    {
        var result = PasswordStrengthEstimator.Estimate("P@ssw0rd2026!");

        Assert.DoesNotContain("@ssw0", result.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("PasswordStrength { VeryWeak, ", result.ToString(), StringComparison.Ordinal);
    }
}
