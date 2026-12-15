using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace Passman.Core.Passwords;

/// <summary>
/// Generates random passwords and passphrases (docs/security-design.md, section 11).
/// </summary>
/// <remarks>
/// <para>
/// Every pick comes from <see cref="RandomNumberGenerator.GetInt32(int)"/>, the operating
/// system's cryptographically secure generator. <see cref="Random"/> is never used: it is
/// predictable, and an analyzer rule (CA5394) refuses it in Passman's code.
/// </para>
/// <para>
/// <c>GetInt32(n)</c> returns each of 0 … n−1 with exactly the same probability. The tempting
/// shortcut <c>randomByte % n</c> does not: with n = 94, the values 0–67 would come up more
/// often than 68–93 (this is called <em>modulo bias</em>).
/// </para>
/// </remarks>
public static class PasswordGenerator
{
    private const string LowercaseLetters = "abcdefghijklmnopqrstuvwxyz";
    private const string UppercaseLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string DigitCharacters = "0123456789";
    private const string SymbolCharacters = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

    /// <summary>Characters that are easy to confuse: <c>l 1 I O 0</c>.</summary>
    public const string LookAlikeCharacters = "l1IO0";

    /// <summary>Generates a password.</summary>
    /// <param name="options">The options, or <see langword="null"/> for the defaults (16 characters, all sets, at least one of each).</param>
    /// <returns>The password and its entropy.</returns>
    /// <exception cref="ArgumentException">The options are invalid, for example no character set or a length out of range.</exception>
    public static GeneratedPassword Generate(PasswordOptions? options = null) =>
        Generate(options ?? new PasswordOptions(), RandomNumberGenerator.GetInt32);

    /// <summary>Generates a password with a given source of random indexes. Only for tests.</summary>
    internal static GeneratedPassword Generate(PasswordOptions options, Func<int, int> nextIndex)
    {
        var sets = GetAlphabets(options);
        var alphabet = string.Concat(sets);

        Span<char> buffer = stackalloc char[options.Length];
        try
        {
            do
            {
                for (var i = 0; i < buffer.Length; i++)
                {
                    buffer[i] = alphabet[nextIndex(alphabet.Length)];
                }
            }
            while (options.RequireEachSet && !ContainsEverySet(buffer, sets));

            return new GeneratedPassword(new string(buffer), alphabet.Length, options.Length, EntropyBits(options));
        }
        finally
        {
            buffer.Clear();
        }
    }

    /// <summary>Generates a passphrase from the EFF large word list.</summary>
    /// <param name="options">The options, or <see langword="null"/> for the defaults (6 words separated by spaces).</param>
    /// <returns>The passphrase and its entropy.</returns>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    public static GeneratedPassword GeneratePassphrase(PassphraseOptions? options = null) =>
        GeneratePassphrase(options ?? new PassphraseOptions(), RandomNumberGenerator.GetInt32);

    /// <summary>Generates a passphrase with a given source of random indexes. Only for tests.</summary>
    internal static GeneratedPassword GeneratePassphrase(PassphraseOptions options, Func<int, int> nextIndex)
    {
        Validate(options);
        var words = EffWordList.Words;

        var builder = new StringBuilder();
        for (var i = 0; i < options.WordCount; i++)
        {
            if (i > 0)
            {
                builder.Append(options.Separator);
            }

            var word = words[nextIndex(words.Count)];
            if (options.Capitalize)
            {
                // Invariant culture: in Turkish culture "i" would become "İ", which a user typing
                // the passphrase on another system might not reproduce.
                builder.Append(char.ToUpperInvariant(word[0])).Append(word, 1, word.Length - 1);
            }
            else
            {
                builder.Append(word);
            }
        }

        // Note: StringBuilder.Clear only resets the length; it does not erase the characters.
        // Like every string, the passphrase cannot be wiped from memory (security design, section 9).
        var value = builder.ToString();
        return new GeneratedPassword(value, words.Count, options.WordCount, options.WordCount * Math.Log2(words.Count));
    }

    /// <summary>
    /// The entropy in bits of a password generated with <paramref name="options"/>: log₂ of the
    /// number of passwords the options allow, all of which are equally likely.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The entropy in bits.</returns>
    /// <remarks>
    /// <para>
    /// Without <see cref="PasswordOptions.RequireEachSet"/> there are Nᴸ passwords, so the
    /// entropy is L × log₂(N). Example: 16 characters from 94 give 16 × 6.55 ≈ 104.9 bits.
    /// </para>
    /// <para>
    /// Requiring every set removes the passwords that miss a set. They are counted with the
    /// inclusion–exclusion principle: start with all Nᴸ passwords, subtract those that avoid
    /// one set, add back those that avoid two (they were subtracted twice), and so on:
    /// </para>
    /// <code>count = Σ over subsets T of the sets: (−1)^|T| × (N − size of T)ᴸ</code>
    /// <para>
    /// The numbers are far too big for a <see langword="long"/> (94¹⁶ ≈ 3.7 × 10³¹), so
    /// <see cref="BigInteger"/> is used. For 16 characters from all four sets the result is
    /// about 104.6 bits: the requirement costs very little.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The options are invalid.</exception>
    public static double EntropyBits(PasswordOptions options)
    {
        var sets = GetAlphabets(options);
        var n = sets.Sum(s => s.Length);
        if (!options.RequireEachSet)
        {
            return options.Length * Math.Log2(n);
        }

        var count = BigInteger.Zero;
        for (var subset = 0; subset < 1 << sets.Count; subset++)
        {
            var excluded = 0;
            for (var i = 0; i < sets.Count; i++)
            {
                if ((subset & (1 << i)) != 0)
                {
                    excluded += sets[i].Length;
                }
            }

            var term = BigInteger.Pow(n - excluded, options.Length);
            count += BitOperations.PopCount((uint)subset) % 2 == 0 ? term : -term;
        }

        return BigInteger.Log(count, 2);
    }

    /// <summary>The selected character sets, after removing look-alikes, in a fixed order.</summary>
    private static List<string> GetAlphabets(PasswordOptions options)
    {
        Validate(options);

        var sets = new List<string>(4);
        AddIfSelected(CharacterSets.Lowercase, LowercaseLetters);
        AddIfSelected(CharacterSets.Uppercase, UppercaseLetters);
        AddIfSelected(CharacterSets.Digits, DigitCharacters);
        AddIfSelected(CharacterSets.Symbols, SymbolCharacters);
        return sets;

        void AddIfSelected(CharacterSets set, string characters)
        {
            if (options.Sets.HasFlag(set))
            {
                sets.Add(options.ExcludeLookAlikes
                    ? string.Concat(characters.Where(c => !LookAlikeCharacters.Contains(c, StringComparison.Ordinal)))
                    : characters);
            }
        }
    }

    private static bool ContainsEverySet(ReadOnlySpan<char> password, List<string> sets)
    {
        foreach (var set in sets)
        {
            if (password.IndexOfAny(set) < 0)
            {
                return false;
            }
        }

        return true;
    }

    private static void Validate(PasswordOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Length, PasswordOptions.MinimumLength, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.Length, PasswordOptions.MaximumLength, nameof(options));
        if (options.Sets == CharacterSets.None || (options.Sets & ~CharacterSets.All) != 0)
        {
            throw new ArgumentException("Select at least one known character set.", nameof(options));
        }

        if (options.RequireEachSet && options.Length < BitOperations.PopCount((uint)options.Sets))
        {
            throw new ArgumentException("The password is too short to contain a character from every selected set.", nameof(options));
        }
    }

    private static void Validate(PassphraseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.WordCount, PassphraseOptions.MinimumWordCount, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.WordCount, PassphraseOptions.MaximumWordCount, nameof(options));
        ArgumentNullException.ThrowIfNull(options.Separator, nameof(options));
        if (options.Separator.Length is 0 or > PassphraseOptions.MaximumSeparatorLength
            || options.Separator.Any(c => char.IsLetter(c) || char.IsControl(c) || char.IsSurrogate(c)))
        {
            // An empty separator or one with letters could merge words ("cat" + "alog" vs "catalog"),
            // so the passphrase would have fewer possible values than its entropy claims.
            throw new ArgumentException(
                $"The separator must be 1 to {PassphraseOptions.MaximumSeparatorLength} characters without letters.", nameof(options));
        }
    }
}
