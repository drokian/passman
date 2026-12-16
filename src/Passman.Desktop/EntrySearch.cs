using System.Globalization;
using Passman.Core.Model;

namespace Passman.Desktop;

/// <summary>Decides which entries match the text typed in the search box.</summary>
/// <remarks>
/// <para>
/// Searched: the project name, and the entry's title, user name, URL, notes, custom field names
/// and the values of custom fields that are not secret. <b>Not searched: the secret (password, API key,
/// or the text of a Note entry) and secret field values.</b> Otherwise typing guesses into the search box would reveal, one
/// match at a time, what a hidden password contains, to anyone at the screen.
/// </para>
/// <para>
/// Matching ignores case and accents, so "sifre" finds "Şifre" and "cafe" finds "Café". The
/// Turkish dotless ı and dotted İ are treated as i, because no culture's rules make "I" and "ı"
/// and "i" all equal, and users type them interchangeably.
/// </para>
/// </remarks>
internal static class EntrySearch
{
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    /// <summary>Whether <paramref name="entry"/> in <paramref name="project"/> matches <paramref name="query"/>.</summary>
    /// <param name="project">The project that holds the entry.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="query">The search text. Blank text matches nothing.</param>
    public static bool Matches(Project project, Entry entry, string query)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(entry);
        var needle = Fold(query?.Trim() ?? string.Empty);
        if (needle.Length == 0)
        {
            return false;
        }

        return Contains(project.Name, needle)
            || Contains(entry.Title, needle)
            || Contains(entry.Username, needle)
            || Contains(entry.Url, needle)
            || Contains(entry.Notes, needle)
            || entry.Fields.Any(f => Contains(f.Name, needle) || (!f.IsSecret && Contains(f.Value, needle)));
    }

    private static bool Contains(string text, string needle) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(Fold(text), needle, Options) >= 0;

    private static string Fold(string text) => text.Replace('ı', 'i').Replace('İ', 'I');
}
