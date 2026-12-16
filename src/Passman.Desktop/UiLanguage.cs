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
        Strings.Culture = language;
        CultureInfo.CurrentUICulture = language;
        CultureInfo.DefaultThreadCurrentUICulture = language;
    }
}
