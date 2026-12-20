using System.Globalization;

namespace Passman.Desktop;

/// <summary>Reads whole numbers typed into a form.</summary>
internal static class WholeNumber
{
    /// <summary>
    /// The typed number, or <see langword="null"/>. Digits only, with surrounding spaces allowed:
    /// no signs, decimals or thousands separators, which read differently in different languages.
    /// </summary>
    /// <param name="text">The text as typed.</param>
    /// <returns>The number, or <see langword="null"/> if the text is anything else.</returns>
    public static int? Parse(string? text) =>
        int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
}
