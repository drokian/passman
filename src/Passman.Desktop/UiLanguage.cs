using System.Globalization;
using Passman.Desktop.Resources;

namespace Passman.Desktop;

/// <summary>
/// The languages the user interface is available in, and switching between them.
/// </summary>
/// <remarks>
/// English is the default whatever the operating system's language is; Turkish can be chosen.
/// Every text shown to the user comes from <c>Resources/Strings.resx</c> (English) and
/// <c>Resources/Strings.tr.resx</c> (Turkish), never from code or XAML.
/// </remarks>
internal static class UiLanguage
{
    /// <summary>English, the default.</summary>
    public static CultureInfo English { get; } = CultureInfo.GetCultureInfo("en");

    /// <summary>Turkish.</summary>
    public static CultureInfo Turkish { get; } = CultureInfo.GetCultureInfo("tr");

    /// <summary>The language used until the user picks another one.</summary>
    public static CultureInfo Default => English;

    /// <summary>All supported languages, default first.</summary>
    public static IReadOnlyList<CultureInfo> Supported { get; } = [English, Turkish];

    /// <summary>The language in use.</summary>
    public static CultureInfo Current { get; private set; } = Default;

    /// <summary>Finds a supported language by its name (<c>en</c>, <c>tr</c>).</summary>
    /// <param name="name">The language name, as <see cref="CultureInfo.Name"/> gives it.</param>
    /// <returns>The language, or <see langword="null"/> if it is not supported.</returns>
    public static CultureInfo? Find(string? name) =>
        Supported.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The name of <paramref name="language"/> in that language itself ("English", "Türkçe"),
    /// so people can find their own language whatever language is shown now.
    /// </summary>
    /// <param name="language">One of <see cref="Supported"/>.</param>
    /// <returns>The language's own name.</returns>
    public static string NativeName(CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return language.Name switch
        {
            "en" => Strings.Language_English,
            "tr" => Strings.Language_Turkish,
            _ => throw new ArgumentException($"Unsupported language '{language.Name}'.", nameof(language)),
        };
    }

    /// <summary>Uses <paramref name="language"/> for text looked up from now on.</summary>
    /// <param name="language">One of <see cref="Supported"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="language"/> is not supported.</exception>
    public static void Apply(CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (!Supported.Contains(language))
        {
            throw new ArgumentException($"Unsupported language '{language.Name}'.", nameof(language));
        }

        // Only the UI culture changes: number and date formats keep following the system.
        Current = language;
        Strings.Culture = language;
        CultureInfo.CurrentUICulture = language;
        CultureInfo.DefaultThreadCurrentUICulture = language;
    }
}
