using System.Buffers;

namespace Passman.Core.Passwords;

/// <summary>
/// Estimates how many guesses an attacker needs to find a password, and explains what makes
/// it weak (docs/security-design.md, section 11).
/// </summary>
/// <remarks>
/// <para>
/// Length alone says little: <c>P@ssw0rd2026!</c> has 13 characters but falls in seconds,
/// because attackers do not try random strings. They try common passwords, words, keyboard
/// patterns, dates and the usual tricks (<c>@</c> for <c>a</c>) first. This estimator thinks like
/// them. It follows the idea of zxcvbn (Wheeler, USENIX Security 2016) in a smaller form:
/// </para>
/// <list type="number">
/// <item>Find every part of the password that matches something an attacker would try, and
/// give each match a cost: log₂ of the guesses needed to hit it. The word on line 50 of the
/// common password list costs log₂ 50 ≈ 5.6 bits; a year from 1900 to 2099 costs log₂ 200 ≈ 7.6 bits.</item>
/// <item>Any character not covered by a match costs log₂ of the alphabet size, as if guessed at random.</item>
/// <item>Pick the cheapest way to cover the whole password with matches and single characters
/// (a small dynamic program). The total is the estimate: an attacker would take the easiest path.</item>
/// </list>
/// <para>
/// Because the cheapest cover is chosen, a harmless accident (a random password that happens
/// to contain <c>abc</c>) lowers the estimate only by the few bits that the accident saves.
/// </para>
/// <para>
/// Simplifications, compared with zxcvbn: one cost per match type, no penalty for combining
/// many matches, US keyboard rows only, and one English word list (the EFF list used for
/// passphrases). The estimate is a guide for people, not a guarantee.
/// </para>
/// <para>
/// Only the first <see cref="MaximumAnalyzedLength"/> characters are searched for patterns; the
/// rest count as random characters. The estimator runs on every keystroke, so a huge paste
/// must not freeze the app. No part of the password is copied into a new string: lookups use
/// spans, and the lowercase copy lives on the stack and is zeroed afterwards.
/// </para>
/// </remarks>
public static class PasswordStrengthEstimator
{
    /// <summary>The number of characters searched for patterns.</summary>
    public const int MaximumAnalyzedLength = 100;

    /// <summary>Passwords shorter than this get a <see cref="StrengthReason.TooShort"/> finding when they are not strong.</summary>
    public const int RecommendedMinimumLength = 12;

    // Word matches shorter than this are ignored: almost every random string contains two-letter words.
    private const int MinimumWordLength = 3;

    // A guessed year is one of 200 (1900–2099); a date is one of about 31 × 12 × 200.
    private const int YearCount = 200;
    private static readonly double YearBits = Math.Log2(YearCount);
    private static readonly double DateBits = Math.Log2(31 * 12 * YearCount);

    // Characters on the US keyboard rows, and how many keys a keyboard walk can start from.
    private static readonly string[] KeyboardRows = ["1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm"];
    private static readonly double KeyboardStartBits = Math.Log2(KeyboardRows.Sum(r => r.Length));

    // Look-alike symbols attackers try in place of letters. '1' and '|' can stand for 'i' or 'l'.
    private const string SubstitutionSymbols = "4@31!|0$57+";
    private static readonly string[] SubstitutionLetters = ["a", "a", "e", "il", "i", "il", "o", "s", "s", "t", "t"];
    private static readonly SearchValues<char> SubstitutionSearch = SearchValues.Create(SubstitutionSymbols);
    private static readonly SearchValues<char> DateSeparators = SearchValues.Create("./-_ ");

    // Characters people put between words. A space costs about one bit (it is the obvious
    // choice), the others log₂ 5: the attacker only has to guess which of the five was used.
    private const string Separators = " -_.,";
    private static readonly double SeparatorBits = Math.Log2(Separators.Length);
    private const double SpaceBits = 1;

    // The longest word to look up: computed once, because the estimator runs on every keystroke.
    private static readonly Lazy<int> MaximumWordLength =
        new(() => Math.Max(CommonPasswordList.MaximumLength, EffWordList.Words.Max(w => w.Length)));

    // At most this many readings of an ambiguous substitution are tried, to bound the work.
    private const int MaximumSubstitutionVariants = 16;

    /// <summary>Estimates the strength of <paramref name="password"/>.</summary>
    /// <param name="password">The password. It is not stored or copied into new strings.</param>
    /// <returns>The estimate, a score and the reasons behind it.</returns>
    public static PasswordStrength Estimate(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length == 0)
        {
            return new PasswordStrength(0, StrengthScore.VeryWeak, [new StrengthFinding(StrengthReason.TooShort, 0, 0)]);
        }

        var original = password.AsSpan(0, Math.Min(password.Length, MaximumAnalyzedLength));
        var randomCharacterBits = Math.Log2(AlphabetSize(password));

        Span<char> lower = stackalloc char[original.Length];
        try
        {
            // Invariant culture: under Turkish rules "ADMIN" would become "admın" and not match the list.
            original.ToLowerInvariant(lower);

            var matches = new List<Match>();
            AddWordMatches(original, lower, matches);
            AddSequenceMatches(lower, matches);
            AddRepetitionMatches(lower, randomCharacterBits, matches);
            AddKeyboardMatches(lower, matches);
            AddYearAndDateMatches(lower, matches);
            AddSeparatorMatches(lower, matches);

            var (bits, used) = CheapestCover(original.Length, randomCharacterBits, matches);
            bits += (password.Length - original.Length) * randomCharacterBits;

            var score = ScoreFor(bits);
            return new PasswordStrength(bits, score, score >= StrengthScore.Strong ? [] : Findings(password.Length, used));
        }
        finally
        {
            lower.Clear();
        }
    }

    /// <summary>The score for an estimate of <paramref name="log2Guesses"/>.</summary>
    /// <param name="log2Guesses">log₂ of the estimated guesses.</param>
    /// <returns>The score; see <see cref="StrengthScore"/> for the thresholds.</returns>
    public static StrengthScore ScoreFor(double log2Guesses) => log2Guesses switch
    {
        < 20 => StrengthScore.VeryWeak,
        < 40 => StrengthScore.Weak,
        < 60 => StrengthScore.Fair,
        < 80 => StrengthScore.Strong,
        _ => StrengthScore.VeryStrong,
    };

    /// <summary>
    /// The size of the alphabet a brute-force attacker would need for this password: the
    /// character classes it uses.
    /// </summary>
    internal static int AlphabetSize(ReadOnlySpan<char> password)
    {
        bool lowercase = false, uppercase = false, digits = false, symbols = false, other = false;
        foreach (var c in password)
        {
            switch (c)
            {
                case >= 'a' and <= 'z': lowercase = true; break;
                case >= 'A' and <= 'Z': uppercase = true; break;
                case >= '0' and <= '9': digits = true; break;
                case >= ' ' and <= '~': symbols = true; break;
                default: other = true; break;
            }
        }

        // 33 = the 32 ASCII punctuation characters plus space. Non-ASCII letters (ç, ğ, ü …)
        // add a rough 100: the attacker must consider them, but not all of Unicode.
        return (lowercase ? 26 : 0) + (uppercase ? 26 : 0) + (digits ? 10 : 0) + (symbols ? 33 : 0) + (other ? 100 : 0);
    }

    /// <summary>
    /// The cheapest way to cover positions 0 … <paramref name="length"/> with matches and
    /// single random characters. <c>best[j]</c> is the cheapest cost of the first j characters.
    /// </summary>
    private static (double Bits, List<Match> Used) CheapestCover(int length, double randomCharacterBits, List<Match> matches)
    {
        var best = new double[length + 1];
        var choice = new int[length + 1]; // index into matches, or -1 for one random character
        var byEnd = matches.ToLookup(m => m.End);

        for (var j = 1; j <= length; j++)
        {
            best[j] = best[j - 1] + randomCharacterBits;
            choice[j] = -1;
            foreach (var match in byEnd[j])
            {
                var cost = best[match.Start] + match.Bits;
                if (cost < best[j])
                {
                    best[j] = cost;
                    choice[j] = matches.IndexOf(match);
                }
            }
        }

        var used = new List<Match>();
        for (var j = length; j > 0;)
        {
            if (choice[j] < 0)
            {
                j--;
            }
            else
            {
                var match = matches[choice[j]];
                used.Add(match);
                j = match.Start;
            }
        }

        used.Reverse();
        return (best[length], used);
    }

    private static List<StrengthFinding> Findings(int passwordLength, List<Match> used)
    {
        var findings = new List<StrengthFinding>();
        foreach (var match in used)
        {
            if (match.Reason is not { } matchReason)
            {
                continue; // separators are cheap but not a weakness worth a warning
            }

            var reason = match.Reason == StrengthReason.ContainsCommonPassword && match.Start == 0 && match.End == passwordLength
                ? StrengthReason.CommonPassword
                : matchReason;
            findings.Add(new StrengthFinding(reason, match.Start, match.End - match.Start));
            if (match.Substituted)
            {
                findings.Add(new StrengthFinding(StrengthReason.PredictableSubstitution, match.Start, match.End - match.Start));
            }
        }

        if (passwordLength < RecommendedMinimumLength)
        {
            findings.Add(new StrengthFinding(StrengthReason.TooShort, 0, passwordLength));
        }

        return findings;
    }

    // ---- Common passwords and dictionary words -------------------------------------------

    private static void AddWordMatches(ReadOnlySpan<char> original, ReadOnlySpan<char> lower, List<Match> matches)
    {
        var common = CommonPasswordList.Ranks.GetAlternateLookup<ReadOnlySpan<char>>();
        var words = EffWordList.WordSet.GetAlternateLookup<ReadOnlySpan<char>>();
        var maximumLength = MaximumWordLength.Value;

        Span<char> variant = stackalloc char[Math.Min(lower.Length, maximumLength)];
        try
        {
            for (var start = 0; start < lower.Length; start++)
            {
                for (var end = start + MinimumWordLength; end <= Math.Min(lower.Length, start + maximumLength); end++)
                {
                    var segment = lower[start..end];
                    var found = TryWordBits(segment, common, words, out var bits, out var reason);
                    var substituted = false;

                    if (segment.ContainsAny(SubstitutionSearch))
                    {
                        var target = variant[..segment.Length];
                        var tried = 0;
                        if (TryWithSubstitutions(segment, target, 0, 0, common, words, ref tried, out var subBits, out var subReason)
                            && (!found || subBits < bits))
                        {
                            found = true;
                            bits = subBits;
                            reason = subReason;
                            substituted = true;
                        }
                    }

                    if (found)
                    {
                        matches.Add(new Match(start, end, bits + CapitalizationBits(original[start..end]), reason, substituted));
                    }
                }
            }
        }
        finally
        {
            variant.Clear();
        }
    }

    private static bool TryWordBits(
        ReadOnlySpan<char> candidate,
        Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> common,
        HashSet<string>.AlternateLookup<ReadOnlySpan<char>> words,
        out double bits,
        out StrengthReason reason)
    {
        bits = double.PositiveInfinity;
        reason = default;
        if (common.TryGetValue(candidate, out var rank))
        {
            bits = Math.Log2(rank);
            reason = StrengthReason.ContainsCommonPassword;
        }

        var wordBits = Math.Log2(EffWordList.Count);
        if (wordBits < bits && words.Contains(candidate))
        {
            bits = wordBits;
            reason = StrengthReason.ContainsDictionaryWord;
        }

        return !double.IsPositiveInfinity(bits);
    }

    /// <summary>
    /// Tries the readings of <paramref name="segment"/> with look-alike symbols turned back into
    /// letters. Each substituted character adds one bit: the attacker must guess whether it was
    /// substituted.
    /// </summary>
    private static bool TryWithSubstitutions(
        ReadOnlySpan<char> segment,
        Span<char> target,
        int position,
        int substitutions,
        Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> common,
        HashSet<string>.AlternateLookup<ReadOnlySpan<char>> words,
        ref int tried,
        out double bits,
        out StrengthReason reason)
    {
        bits = double.PositiveInfinity;
        reason = default;
        if (position == segment.Length)
        {
            tried++;
            if (substitutions > 0 && TryWordBits(target, common, words, out var found, out reason))
            {
                bits = found + substitutions;
                return true;
            }

            return false;
        }

        var symbol = SubstitutionSymbols.IndexOf(segment[position], StringComparison.Ordinal);
        var readings = symbol < 0 ? null : SubstitutionLetters[symbol];
        var any = false;

        if (readings is null)
        {
            target[position] = segment[position];
            return TryWithSubstitutions(segment, target, position + 1, substitutions, common, words, ref tried, out bits, out reason);
        }

        foreach (var letter in readings)
        {
            if (tried >= MaximumSubstitutionVariants)
            {
                break;
            }

            target[position] = letter;
            if (TryWithSubstitutions(segment, target, position + 1, substitutions + 1, common, words, ref tried, out var b, out var r) && b < bits)
            {
                bits = b;
                reason = r;
                any = true;
            }
        }

        return any;
    }

    /// <summary>
    /// Extra guesses for capital letters in a word. None if all lowercase; one bit for the
    /// usual patterns (first letter, last letter, all capitals); otherwise the number of ways
    /// to place the capitals, as zxcvbn does.
    /// </summary>
    internal static double CapitalizationBits(ReadOnlySpan<char> word)
    {
        int upper = 0, lower = 0;
        foreach (var c in word)
        {
            if (char.IsUpper(c))
            {
                upper++;
            }
            else if (char.IsLower(c))
            {
                lower++;
            }
        }

        if (upper == 0)
        {
            return 0;
        }

        if (lower == 0 || (upper == 1 && (char.IsUpper(word[0]) || char.IsUpper(word[^1]))))
        {
            return 1;
        }

        double ways = 0;
        for (var i = 1; i <= Math.Min(upper, lower); i++)
        {
            ways += Binomial(upper + lower, i);
        }

        return Math.Log2(ways);
    }

    private static double Binomial(int n, int k)
    {
        double result = 1;
        for (var i = 1; i <= k; i++)
        {
            result = result * (n - k + i) / i;
        }

        return result;
    }

    // ---- Sequences: abcd, 9876 -------------------------------------------------------------

    private static void AddSequenceMatches(ReadOnlySpan<char> lower, List<Match> matches)
    {
        var start = 0;
        while (start < lower.Length - 2)
        {
            var step = lower[start + 1] - lower[start];
            var end = start + 1;
            if (step is 1 or -1 && SameClass(lower[start], lower[start + 1]))
            {
                while (end + 1 < lower.Length && lower[end + 1] - lower[end] == step && SameClass(lower[end], lower[end + 1]))
                {
                    end++;
                }
            }

            var length = end - start + 1;
            if (length >= 3)
            {
                // Guess the first character (26 letters or 10 digits), the length, and the direction.
                var bits = Math.Log2(char.IsAsciiDigit(lower[start]) ? 10 : 26) + Math.Log2(length) + (step < 0 ? 1 : 0);
                matches.Add(new Match(start, end + 1, bits, StrengthReason.Sequence, false));
                start = end;
            }
            else
            {
                start++;
            }
        }

        static bool SameClass(char a, char b) =>
            (char.IsAsciiLetterLower(a) && char.IsAsciiLetterLower(b)) || (char.IsAsciiDigit(a) && char.IsAsciiDigit(b));
    }

    // ---- Repetition: aaa, abcabc -----------------------------------------------------------

    private static void AddRepetitionMatches(ReadOnlySpan<char> lower, double randomCharacterBits, List<Match> matches)
    {
        for (var start = 0; start < lower.Length; start++)
        {
            for (var unit = 1; start + (2 * unit) <= lower.Length; unit++)
            {
                var pattern = lower.Slice(start, unit);
                var count = 1;
                while (start + ((count + 1) * unit) <= lower.Length && lower.Slice(start + (count * unit), unit).SequenceEqual(pattern))
                {
                    count++;
                }

                if ((unit == 1 && count >= 3) || (unit > 1 && count >= 2))
                {
                    // Guess the repeated part as random characters, then how many times it repeats.
                    var bits = (unit * randomCharacterBits) + Math.Log2(count);
                    matches.Add(new Match(start, start + (unit * count), bits, StrengthReason.Repetition, false));
                }
            }
        }
    }

    // ---- Keyboard walks: qwerty, asdf, 0987 ------------------------------------------------

    private static void AddKeyboardMatches(ReadOnlySpan<char> lower, List<Match> matches)
    {
        foreach (var row in KeyboardRows)
        {
            var start = 0;
            while (start < lower.Length - 1)
            {
                var first = row.IndexOf(lower[start], StringComparison.Ordinal);
                var second = row.IndexOf(lower[start + 1], StringComparison.Ordinal);
                var step = second - first;
                var end = start + 1;
                if (first >= 0 && second >= 0 && step is 1 or -1)
                {
                    while (end + 1 < lower.Length && row.IndexOf(lower[end + 1], StringComparison.Ordinal) - row.IndexOf(lower[end], StringComparison.Ordinal) == step
                        && row.Contains(lower[end + 1], StringComparison.Ordinal))
                    {
                        end++;
                    }
                }

                var length = end - start + 1;
                if (length >= 4)
                {
                    // Guess the starting key, the length, and the direction.
                    var bits = KeyboardStartBits + Math.Log2(length) + (step < 0 ? 1 : 0);
                    matches.Add(new Match(start, end + 1, bits, StrengthReason.KeyboardPattern, false));
                    start = end;
                }
                else
                {
                    start++;
                }
            }
        }
    }

    // ---- Separators between words: "correct horse", "correct-horse" ---------------------

    /// <summary>
    /// Typing spaces between words changes almost nothing for an attacker, so a separator must
    /// not count as a random character (which would cost about 6 bits each).
    /// </summary>
    private static void AddSeparatorMatches(ReadOnlySpan<char> lower, List<Match> matches)
    {
        for (var i = 0; i < lower.Length; i++)
        {
            if (Separators.Contains(lower[i], StringComparison.Ordinal))
            {
                matches.Add(new Match(i, i + 1, lower[i] == ' ' ? SpaceBits : SeparatorBits, null, false));
            }
        }
    }

    // ---- Years and dates: 1979, 15081979, 15.08.79 -----------------------------------------

    private static void AddYearAndDateMatches(ReadOnlySpan<char> lower, List<Match> matches)
    {
        for (var start = 0; start < lower.Length; start++)
        {
            if (start + 4 <= lower.Length && TryNumber(lower.Slice(start, 4), out var year) && IsYear(year))
            {
                matches.Add(new Match(start, start + 4, YearBits, StrengthReason.Year, false));
            }

            // Dates are 6 to 10 characters long: 150879, 15081979, 15.08.79, 15.08.1979.
            for (var length = 6; length <= 10 && start + length <= lower.Length; length++)
            {
                if (IsDate(lower.Slice(start, length), out var separated))
                {
                    // A separator adds a little: the attacker must guess which one (. / - _ or space).
                    var bits = DateBits + (separated ? Math.Log2(5) : 0);
                    matches.Add(new Match(start, start + length, bits, StrengthReason.Date, false));
                }
            }
        }
    }

    private static bool IsYear(int year) => year is >= 1900 and < 1900 + YearCount;

    /// <summary>Day-month-year, month-day-year or year-month-day, with or without one kind of separator.</summary>
    internal static bool IsDate(ReadOnlySpan<char> text, out bool separated)
    {
        separated = false;
        if (TryNumber(text, out _))
        {
            return text.Length switch
            {
                // ddmmyy, mmddyy, yymmdd
                6 => IsDayMonthYear(text[..2], text[2..4], text[4..]) || IsDayMonthYear(text[2..4], text[..2], text[4..])
                     || IsDayMonthYear(text[4..], text[2..4], text[..2]),

                // ddmmyyyy, mmddyyyy, yyyymmdd
                8 => IsDayMonthYear(text[..2], text[2..4], text[4..]) || IsDayMonthYear(text[2..4], text[..2], text[4..])
                     || IsDayMonthYear(text[6..], text[4..6], text[..4]),
                _ => false,
            };
        }

        var separator = text.IndexOfAny(DateSeparators);
        if (separator < 0)
        {
            return false;
        }

        var sep = text[separator];
        var second = text[(separator + 1)..].IndexOf(sep);
        if (second < 0)
        {
            return false;
        }

        second += separator + 1;
        var a = text[..separator];
        var b = text[(separator + 1)..second];
        var c = text[(second + 1)..];
        separated = true;
        return (a.Length <= 2 && b.Length <= 2 && c.Length is 2 or 4 && (IsDayMonthYear(a, b, c) || IsDayMonthYear(b, a, c)))
            || (a.Length == 4 && b.Length <= 2 && c.Length <= 2 && IsDayMonthYear(c, b, a));
    }

    private static bool IsDayMonthYear(ReadOnlySpan<char> day, ReadOnlySpan<char> month, ReadOnlySpan<char> year) =>
        day.Length is 1 or 2 && month.Length is 1 or 2 && year.Length is 2 or 4
        && TryNumber(day, out var d) && d is >= 1 and <= 31
        && TryNumber(month, out var m) && m is >= 1 and <= 12
        && TryNumber(year, out var y) && (year.Length == 2 || IsYear(y));

    /// <summary>Parses ASCII digits only (no signs, spaces or other numerals).</summary>
    private static bool TryNumber(ReadOnlySpan<char> digits, out int value)
    {
        value = 0;
        if (digits.IsEmpty)
        {
            return false;
        }

        foreach (var c in digits)
        {
            if (!char.IsAsciiDigit(c))
            {
                return false;
            }

            value = (value * 10) + (c - '0');
        }

        return true;
    }

    /// <summary>A part of the password that an attacker would guess as a unit.</summary>
    /// <remarks>A <see langword="null"/> reason marks a match that lowers the estimate without being reported, such as a separator.</remarks>
    private readonly record struct Match(int Start, int End, double Bits, StrengthReason? Reason, bool Substituted);
}
