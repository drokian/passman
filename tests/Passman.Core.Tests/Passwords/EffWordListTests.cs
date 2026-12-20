using System.Security.Cryptography;
using Passman.Core.Passwords;

namespace Passman.Core.Tests.Passwords;

public class EffWordListTests
{
    [Fact]
    public void EmbeddedFile_IsTheUnchangedEffList()
    {
        // SHA-256 of eff_large_wordlist.txt as published at https://www.eff.org/dice.
        // If this fails, the file was changed (for example by a line-ending conversion) and
        // passphrases may no longer match the documented list.
        const string expected = "addd35536511597a02fa0a9ff1e5284677b8883b83e986e43f15a3db996b903e";

        var hash = Convert.ToHexStringLower(SHA256.HashData(EffWordList.ReadResourceBytes()));

        Assert.Equal(expected, hash);
    }

    [Fact]
    public void Words_Has7776UniqueEntries()
    {
        Assert.Equal(7776, EffWordList.Words.Count);
        Assert.Equal(7776, EffWordList.Words.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal("abacus", EffWordList.Words[0]);
        Assert.Equal("zoom", EffWordList.Words[^1]);
    }

    [Theory]
    [InlineData(0, "11111")]
    [InlineData(1, "11112")]
    [InlineData(6, "11121")]
    [InlineData(7775, "66666")]
    public void DiceKey_CountsInBase6(int index, string expected) =>
        Assert.Equal(expected, EffWordList.DiceKey(index));

    [Fact]
    public void Parse_RefusesAShortList() =>
        Assert.Throws<InvalidDataException>(() => EffWordList.Parse("11111\tabacus\n"));

    [Fact]
    public void Parse_RefusesDamagedLines()
    {
        var lines = Lines();

        Assert.Throws<InvalidDataException>(() => EffWordList.Parse(Replace(lines, 10, "11115\tbroken")));
        Assert.Throws<InvalidDataException>(() => EffWordList.Parse(Replace(lines, 10, EffWordList.DiceKey(10) + "\tAbc")));
        Assert.Throws<InvalidDataException>(() => EffWordList.Parse(Replace(lines, 10, EffWordList.DiceKey(10) + "\t")));
        Assert.Throws<InvalidDataException>(() => EffWordList.Parse(Replace(lines, 10, EffWordList.DiceKey(10) + "\tabacus")));
    }

    [Fact]
    public void Parse_AcceptsTheGeneratedListWithOrWithoutFinalNewline()
    {
        var lines = Lines();

        Assert.Equal(7776, EffWordList.Parse(string.Join('\n', lines)).Length);
        Assert.Equal(7776, EffWordList.Parse(string.Join('\n', lines) + "\n").Length);
    }

    private static string[] Lines() =>
        Enumerable.Range(0, 7776).Select(i => EffWordList.DiceKey(i) + "\t" + EffWordList.Words[i]).ToArray();

    private static string Replace(string[] lines, int index, string line)
    {
        var copy = (string[])lines.Clone();
        copy[index] = line;
        return string.Join('\n', copy);
    }
}
