using System.Text;

namespace Passman.Core.Passwords;

/// <summary>
/// The EFF large word list for passphrases: 7,776 words, one for every roll of five dice.
/// </summary>
/// <remarks>
/// <para>
/// Source: Electronic Frontier Foundation, <c>eff_large_wordlist.txt</c>
/// (https://www.eff.org/dice), under Creative Commons Attribution (CC BY) per EFF's copyright
/// policy (https://www.eff.org/copyright).
/// The file is embedded unchanged; see THIRD-PARTY-NOTICES.md.
/// </para>
/// <para>
/// The words are common English words of 3 to 9 letters, chosen by the EFF to be easy to
/// type and remember. Each word adds log₂(7,776) ≈ 12.9 bits.
/// </para>
/// <para>
/// The list is checked when it is loaded: exactly 7,776 lines, dice keys from 11111 to 66666 in
/// order, unique words. A damaged list throws instead of silently producing weaker phrases.
/// A test also pins the SHA-256 of the embedded file.
/// </para>
/// </remarks>
internal static class EffWordList
{
    /// <summary>The number of words: 6⁵.</summary>
    public const int Count = 7776;

    /// <summary>The manifest name of the embedded file.</summary>
    internal const string ResourceName = "Passman.Core.Passwords.eff_large_wordlist.txt";

    private static readonly Lazy<string[]> LazyWords = new(Load);
    private static readonly Lazy<HashSet<string>> LazyWordSet = new(() => new HashSet<string>(LazyWords.Value, StringComparer.Ordinal));

    /// <summary>The words in list order.</summary>
    public static IReadOnlyList<string> Words => LazyWords.Value;

    /// <summary>The words as a set, for the strength estimator's dictionary lookups.</summary>
    public static HashSet<string> WordSet => LazyWordSet.Value;

    /// <summary>The embedded file exactly as stored, for the integrity test.</summary>
    internal static byte[] ReadResourceBytes()
    {
        using var stream = typeof(EffWordList).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"The embedded resource {ResourceName} is missing.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>Parses and checks the list. Internal so tests can feed damaged input.</summary>
    internal static string[] Parse(string text)
    {
        var lines = text.Split('\n');
        if (lines.Length > 0 && lines[^1].Length == 0)
        {
            lines = lines[..^1];
        }

        if (lines.Length != Count)
        {
            throw new InvalidDataException($"The word list has {lines.Length} lines instead of {Count}.");
        }

        var words = new string[Count];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < Count; i++)
        {
            var parts = lines[i].Split('\t');
            if (parts.Length != 2 || parts[0] != DiceKey(i) || parts[1].Length == 0 || !IsWord(parts[1]))
            {
                throw new InvalidDataException($"Line {i + 1} of the word list is not '{DiceKey(i)}<tab>word'.");
            }

            if (!seen.Add(parts[1]))
            {
                throw new InvalidDataException($"The word on line {i + 1} of the word list appears twice.");
            }

            words[i] = parts[1];
        }

        return words;
    }

    /// <summary>The dice roll for list position <paramref name="index"/>: 0 → "11111", 7775 → "66666".</summary>
    internal static string DiceKey(int index)
    {
        Span<char> key = stackalloc char[5];
        for (var digit = 4; digit >= 0; digit--)
        {
            key[digit] = (char)('1' + (index % 6));
            index /= 6;
        }

        return new string(key);
    }

    private static bool IsWord(string word)
    {
        foreach (var c in word)
        {
            if (c is not (>= 'a' and <= 'z' or '-'))
            {
                return false;
            }
        }

        return true;
    }

    private static string[] Load() => Parse(Encoding.ASCII.GetString(ReadResourceBytes()));
}
