namespace Passman.Core.Model;

/// <summary>
/// Settings stored inside the encrypted vault, so they travel with it and cannot be weakened
/// by editing a plain configuration file.
/// </summary>
/// <remarks>
/// A stored value outside its allowed range does not stop the vault from opening: the app uses
/// the default instead (<see cref="AutoLockMinutesOrDefault"/>, <see cref="ClipboardClearSecondsOrDefault"/>).
/// Refusing the whole vault over one setting would lock the user out of their secrets, while
/// the default is always safe. The app only writes values inside the ranges.
/// </remarks>
public sealed class VaultSettings
{
    /// <summary>Default idle time before the vault locks itself.</summary>
    public const int DefaultAutoLockMinutes = 5;

    /// <summary>The shortest allowed idle time, in minutes.</summary>
    public const int MinAutoLockMinutes = 1;

    /// <summary>
    /// The longest allowed idle time, in minutes. Longer would leave an unattended vault open
    /// for most of a working day.
    /// </summary>
    public const int MaxAutoLockMinutes = 60;

    /// <summary>Default time before a copied secret is removed from the clipboard.</summary>
    public const int DefaultClipboardClearSeconds = 30;

    /// <summary>The shortest allowed clipboard time, in seconds: enough to switch windows and paste.</summary>
    public const int MinClipboardClearSeconds = 5;

    /// <summary>The longest allowed clipboard time, in seconds (5 minutes).</summary>
    public const int MaxClipboardClearSeconds = 300;

    /// <summary>Minutes of inactivity before the vault locks itself.</summary>
    public int AutoLockMinutes { get; set; } = DefaultAutoLockMinutes;

    /// <summary>Seconds before a copied secret is cleared from the clipboard.</summary>
    public int ClipboardClearSeconds { get; set; } = DefaultClipboardClearSeconds;

    /// <summary>Whether <paramref name="minutes"/> is an allowed idle time.</summary>
    /// <param name="minutes">The idle time in minutes.</param>
    /// <returns>Whether it is between <see cref="MinAutoLockMinutes"/> and <see cref="MaxAutoLockMinutes"/>.</returns>
    public static bool IsValidAutoLockMinutes(int minutes) => minutes is >= MinAutoLockMinutes and <= MaxAutoLockMinutes;

    /// <summary>Whether <paramref name="seconds"/> is an allowed clipboard time.</summary>
    /// <param name="seconds">The clipboard time in seconds.</param>
    /// <returns>Whether it is between <see cref="MinClipboardClearSeconds"/> and <see cref="MaxClipboardClearSeconds"/>.</returns>
    public static bool IsValidClipboardClearSeconds(int seconds) =>
        seconds is >= MinClipboardClearSeconds and <= MaxClipboardClearSeconds;

    /// <summary>The idle time to use: the stored one if it is allowed, otherwise the default.</summary>
    /// <returns>Minutes of inactivity before the vault locks itself.</returns>
    public int AutoLockMinutesOrDefault() =>
        IsValidAutoLockMinutes(AutoLockMinutes) ? AutoLockMinutes : DefaultAutoLockMinutes;

    /// <summary>The clipboard time to use: the stored one if it is allowed, otherwise the default.</summary>
    /// <returns>Seconds before a copied value is cleared.</returns>
    public int ClipboardClearSecondsOrDefault() =>
        IsValidClipboardClearSeconds(ClipboardClearSeconds) ? ClipboardClearSeconds : DefaultClipboardClearSeconds;
}
