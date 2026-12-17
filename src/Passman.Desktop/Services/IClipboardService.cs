namespace Passman.Desktop.Services;

/// <summary>
/// The operating system's clipboard, as Passman uses it: put a value there, check whether it is
/// still there, and remove it.
/// </summary>
/// <remarks>
/// An interface, so view models and <see cref="ClipboardGuard"/> can be tested without a window.
/// Every method may throw: the clipboard is shared with every other program, and another one may
/// be holding it open. <see cref="ClipboardGuard"/> handles those failures.
/// </remarks>
public interface IClipboardService
{
    /// <summary>
    /// Puts <paramref name="text"/> on the clipboard, marked so that clipboard history and
    /// clipboard managers leave it out where the platform supports such a mark.
    /// </summary>
    /// <param name="text">The value to copy.</param>
    Task SetConfidentialTextAsync(string text);

    /// <summary>
    /// Whether the clipboard still holds exactly what the last <see cref="SetConfidentialTextAsync"/>
    /// put there, and nothing another program copied since.
    /// </summary>
    Task<bool> HoldsLastCopyAsync();

    /// <summary>Returns the text on the clipboard, or <see langword="null"/> if there is none.</summary>
    Task<string?> TryGetTextAsync();

    /// <summary>Empties the clipboard.</summary>
    Task ClearAsync();
}
