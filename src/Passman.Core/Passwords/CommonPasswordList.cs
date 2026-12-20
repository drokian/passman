using System.Text;

namespace Passman.Core.Passwords;

/// <summary>
/// The 10,000 most common passwords, most common first, used by the strength estimator.
/// </summary>
/// <remarks>
/// <para>
/// Source: the first 10,000 lines of <c>data/passwords.txt</c> in Dropbox's zxcvbn project
/// (https://github.com/dropbox/zxcvbn, commit 67c4ece9efc40c9d0a1d7d995b2b22a91be500c2), MIT
/// license. zxcvbn credits Mark Burnett's 2015 password corpus as the origin of the data. The
/// lines are embedded byte for byte; the only change is the truncation. See THIRD-PARTY-NOTICES.md.
/// </para>
/// <para>
/// Each line is <c>password</c>, spaces, and how often it appeared. The estimator uses the
/// <em>rank</em> (line number): an attacker tries the list in order, so the password on line
/// <em>r</em> falls after about <em>r</em> guesses.
/// </para>
/// </remarks>
internal static class CommonPasswordList
{
    /// <summary>The number of passwords in the list.</summary>
    public const int Count = 10_000;

    /// <summary>The manifest name of the embedded file.</summary>
    internal const string ResourceName = "Passman.Core.Passwords.zxcvbn_passwords_top10000.txt";

    private static readonly Lazy<Dictionary<string, int>> LazyRanks = new(Load);
    private static readonly Lazy<int> LazyMaximumLength = new(() => Ranks.Keys.Max(p => p.Length));

    /// <summary>Password → rank (1 = most common). All passwords are lowercase.</summary>
    public static Dictionary<string, int> Ranks => LazyRanks.Value;

    /// <summary>The length of the longest password in the list.</summary>
    public static int MaximumLength => LazyMaximumLength.Value;

    /// <summary>The embedded file exactly as stored, for the integrity test.</summary>
    internal static byte[] ReadResourceBytes()
    {
        using var stream = typeof(CommonPasswordList).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"The embedded resource {ResourceName} is missing.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>Parses and checks the list. Internal so tests can feed damaged input.</summary>
    internal static Dictionary<string, int> Parse(string text)
    {
        var lines = text.Split('\n');
        if (lines.Length > 0 && lines[^1].Length == 0)
        {
            lines = lines[..^1];
        }

        if (lines.Length != Count)
        {
            throw new InvalidDataException($"The common password list has {lines.Length} lines instead of {Count}.");
        }

        var ranks = new Dictionary<string, int>(Count, StringComparer.Ordinal);
        for (var i = 0; i < lines.Length; i++)
        {
            var parts = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || !int.TryParse(parts[1], out _) || parts[0].Any(char.IsUpper))
            {
                throw new InvalidDataException($"Line {i + 1} of the common password list is not 'password count' in lowercase.");
            }

            if (!ranks.TryAdd(parts[0], i + 1))
            {
                throw new InvalidDataException($"The password on line {i + 1} of the common password list appears twice.");
            }
        }

        return ranks;
    }

    private static Dictionary<string, int> Load() => Parse(Encoding.ASCII.GetString(ReadResourceBytes()));
}
