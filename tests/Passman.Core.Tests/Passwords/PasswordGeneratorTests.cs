using System.Globalization;
using Passman.Core.Passwords;

namespace Passman.Core.Tests.Passwords;

public class PasswordGeneratorTests
{
    private const string AllCharacters =
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

    /// <summary>A fake random source that returns the given indexes in order.</summary>
    private static Func<int, int> Sequence(params int[] indexes)
    {
        var position = 0;
        return max =>
        {
            var value = indexes[position++];
            Assert.InRange(value, 0, max - 1);
            return value;
        };
    }

    [Fact]
    public void Generate_Defaults_Are16CharactersFromAll94()
    {
        var password = PasswordGenerator.Generate();

        Assert.Equal(16, password.Value.Length);
        Assert.Equal(16, password.Count);
        Assert.Equal(94, password.PoolSize);
        Assert.All(password.Value, c => Assert.Contains(c, AllCharacters));
    }

    [Fact]
    public void Generate_UsesTheAlphabetInTheDocumentedOrder()
    {
        // Index 0 = 'a', 26 = 'A', 52 = '0', 62 = '!', 93 = '~'.
        var options = new PasswordOptions { Length = 5, RequireEachSet = false };

        var password = PasswordGenerator.Generate(options, Sequence(0, 26, 52, 62, 93));

        Assert.Equal("aA0!~", password.Value);
    }

    [Fact]
    public void Generate_RequireEachSet_DrawsAgainUntilEverySetIsPresent()
    {
        // First draw "aaaa" misses three sets and is thrown away; the second draw has all four.
        var options = new PasswordOptions { Length = 4 };

        var password = PasswordGenerator.Generate(options, Sequence(0, 0, 0, 0, 1, 27, 53, 63));

        Assert.Equal("bB1\"", password.Value);
    }

    [Fact]
    public void Generate_RequireEachSet_AlwaysContainsEverySet()
    {
        var options = new PasswordOptions { Length = 4 };
        for (var i = 0; i < 200; i++)
        {
            var value = PasswordGenerator.Generate(options).Value;
            Assert.Contains(value, char.IsLower);
            Assert.Contains(value, char.IsUpper);
            Assert.Contains(value, char.IsDigit);
            Assert.Contains(value, c => !char.IsLetterOrDigit(c));
        }
    }

    [Theory]
    [InlineData(CharacterSets.Lowercase, 26)]
    [InlineData(CharacterSets.Uppercase, 26)]
    [InlineData(CharacterSets.Digits, 10)]
    [InlineData(CharacterSets.Symbols, 32)]
    [InlineData(CharacterSets.Lowercase | CharacterSets.Digits, 36)]
    [InlineData(CharacterSets.All, 94)]
    public void Generate_UsesOnlyTheSelectedSets(CharacterSets sets, int expectedPoolSize)
    {
        var password = PasswordGenerator.Generate(new PasswordOptions { Length = 64, Sets = sets });

        Assert.Equal(expectedPoolSize, password.PoolSize);
        Assert.All(password.Value, c =>
        {
            var inSelectedSet =
                (sets.HasFlag(CharacterSets.Lowercase) && c is >= 'a' and <= 'z')
                || (sets.HasFlag(CharacterSets.Uppercase) && c is >= 'A' and <= 'Z')
                || (sets.HasFlag(CharacterSets.Digits) && c is >= '0' and <= '9')
                || (sets.HasFlag(CharacterSets.Symbols) && char.IsAscii(c) && !char.IsLetterOrDigit(c) && c != ' ');
            Assert.True(inSelectedSet, $"'{c}' is not in {sets}");
        });
    }

    [Fact]
    public void Generate_ExcludeLookAlikes_RemovesExactlyTheFiveCharacters()
    {
        var options = new PasswordOptions { Length = 256, ExcludeLookAlikes = true, RequireEachSet = false };
        var seen = new HashSet<char>();
        for (var i = 0; i < 100; i++)
        {
            seen.UnionWith(PasswordGenerator.Generate(options).Value);
        }

        // 94 − 5 = 89 characters remain. 25,600 draws miss one with probability about 89 × e^−288.
        Assert.Equal(89, PasswordGenerator.Generate(options).PoolSize);
        Assert.Equal(AllCharacters.Except("l1IO0").Order(), seen.Order());
    }

    [Fact]
    public void Generate_EveryCharacterCanAppear()
    {
        // Near-certain property instead of a statistical threshold, so the test never flakes:
        // 25,600 draws from 94 characters miss one with probability about 94 × e^−272.
        var seen = new HashSet<char>();
        var options = new PasswordOptions { Length = 256, RequireEachSet = false };
        for (var i = 0; i < 100; i++)
        {
            seen.UnionWith(PasswordGenerator.Generate(options).Value);
        }

        Assert.Equal(AllCharacters.Order(), seen.Order());
    }

    [Fact]
    public void Generate_TwoPasswordsDiffer() =>
        Assert.NotEqual(PasswordGenerator.Generate().Value, PasswordGenerator.Generate().Value);

    [Theory]
    [InlineData(PasswordOptions.MinimumLength - 1)]
    [InlineData(PasswordOptions.MaximumLength + 1)]
    public void Generate_RefusesLengthsOutOfRange(int length) =>
        Assert.ThrowsAny<ArgumentException>(() => PasswordGenerator.Generate(new PasswordOptions { Length = length }));

    [Theory]
    [InlineData(CharacterSets.None)]
    [InlineData((CharacterSets)16)]
    public void Generate_RefusesUnknownOrEmptySets(CharacterSets sets) =>
        Assert.Throws<ArgumentException>(() => PasswordGenerator.Generate(new PasswordOptions { Sets = sets }));

    [Fact]
    public void Generate_AcceptsTheLengthLimits()
    {
        Assert.Equal(PasswordOptions.MinimumLength, PasswordGenerator.Generate(new PasswordOptions { Length = PasswordOptions.MinimumLength }).Value.Length);
        Assert.Equal(PasswordOptions.MaximumLength, PasswordGenerator.Generate(new PasswordOptions { Length = PasswordOptions.MaximumLength }).Value.Length);
    }

    [Fact]
    public void ToString_DoesNotRevealThePassword()
    {
        var password = PasswordGenerator.Generate();

        Assert.DoesNotContain(password.Value, password.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("GeneratedPassword { 16 × 94, ", password.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void EntropyBits_WithoutRequirement_IsLengthTimesLog2OfAlphabet()
    {
        // The example of docs/security-design.md, section 11: 16 × log₂(94) ≈ 104.9.
        var bits = PasswordGenerator.EntropyBits(new PasswordOptions { RequireEachSet = false });

        Assert.Equal(16 * Math.Log2(94), bits, 10);
        Assert.Equal(104.87, bits, 2);
    }

    [Fact]
    public void EntropyBits_WithRequirement_CountsExactlyThePasswordsThatHaveEverySet()
    {
        // Small enough to count by hand: length 4 over {a-z} ∪ {0-9}, at least one of each.
        // All 36⁴, minus those with only letters (26⁴), minus those with only digits (10⁴).
        var options = new PasswordOptions { Length = 4, Sets = CharacterSets.Lowercase | CharacterSets.Digits };
        var expected = Math.Pow(36, 4) - Math.Pow(26, 4) - Math.Pow(10, 4);

        Assert.Equal(Math.Log2(expected), PasswordGenerator.EntropyBits(options), 10);
    }

    [Fact]
    public void EntropyBits_RequirementCostsLittleForTheDefaults()
    {
        var bits = PasswordGenerator.EntropyBits(new PasswordOptions());

        Assert.InRange(bits, 104.5, 104.87);
    }

    [Fact]
    public void EntropyBits_LookAlikeExclusionUsesTheSmallerAlphabet() =>
        Assert.Equal(
            16 * Math.Log2(89),
            PasswordGenerator.EntropyBits(new PasswordOptions { ExcludeLookAlikes = true, RequireEachSet = false }),
            10);

    [Fact]
    public void GeneratePassphrase_Defaults_AreSixWordsSeparatedBySpaces()
    {
        var phrase = PasswordGenerator.GeneratePassphrase();
        var words = phrase.Value.Split(' ');

        Assert.Equal(6, words.Length);
        Assert.All(words, w => Assert.Contains(w, EffWordList.Words));
        Assert.Equal(7776, phrase.PoolSize);
        Assert.Equal(6, phrase.Count);

        // The example of docs/security-design.md, section 11: 6 × log₂(7776) ≈ 77.5.
        Assert.Equal(77.55, phrase.EntropyBits, 2);
    }

    [Fact]
    public void GeneratePassphrase_PicksWordsByIndex()
    {
        var options = new PassphraseOptions { WordCount = 3, Separator = "-" };

        var phrase = PasswordGenerator.GeneratePassphrase(options, Sequence(0, 1, 7775));

        Assert.Equal("abacus-abdomen-zoom", phrase.Value);
    }

    [Fact]
    public void GeneratePassphrase_Capitalize_UsesInvariantCulture()
    {
        // "ice" must become "Ice", never "İce" as the Turkish culture would do.
        var iceIndex = EffWordList.Words.ToList().IndexOf("ice");
        var options = new PassphraseOptions { WordCount = 3, Capitalize = true, Separator = "." };
        var previous = CultureInfo.CurrentCulture;
        GeneratedPassword phrase;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            phrase = PasswordGenerator.GeneratePassphrase(options, Sequence(iceIndex, 0, 7775));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Equal("Ice.Abacus.Zoom", phrase.Value);
        Assert.Equal(3 * Math.Log2(7776), phrase.EntropyBits, 10);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("1a")]
    [InlineData("\t")]
    [InlineData("12345678901")]
    public void GeneratePassphrase_RefusesSeparatorsThatCouldMergeWords(string separator) =>
        Assert.Throws<ArgumentException>(() => PasswordGenerator.GeneratePassphrase(new PassphraseOptions { Separator = separator }));

    [Theory]
    [InlineData(PassphraseOptions.MinimumWordCount - 1)]
    [InlineData(PassphraseOptions.MaximumWordCount + 1)]
    public void GeneratePassphrase_RefusesWordCountsOutOfRange(int count) =>
        Assert.ThrowsAny<ArgumentException>(() => PasswordGenerator.GeneratePassphrase(new PassphraseOptions { WordCount = count }));
}
