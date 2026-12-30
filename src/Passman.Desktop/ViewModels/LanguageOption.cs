using System.Globalization;

namespace Passman.Desktop.ViewModels;

/// <summary>A language the user can choose, with its name in that language.</summary>
/// <param name="Culture">The language.</param>
/// <param name="Name">The language's own name ("English", "Türkçe").</param>
/// <param name="IsCurrent">Whether the user interface uses it now.</param>
public sealed record LanguageOption(CultureInfo Culture, string Name, bool IsCurrent)
{
    /// <summary>All supported languages, default first, as the user interface shows them now.</summary>
    /// <returns>One option per supported language.</returns>
    public static IReadOnlyList<LanguageOption> All() =>
        [.. UiLanguage.Supported.Select(c => new LanguageOption(c, UiLanguage.NativeName(c), Equals(c, UiLanguage.Current)))];

    /// <summary>Whether this language can be chosen now; the current one cannot.</summary>
    public bool CanChoose => !IsCurrent;

    /// <summary>What a screen reader calls the list row: Avalonia uses the item's text.</summary>
    /// <returns>The language's own name.</returns>
    public override string ToString() => Name;
}
