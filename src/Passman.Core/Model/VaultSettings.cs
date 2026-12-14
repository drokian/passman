namespace Passman.Core.Model;

/// <summary>
/// Settings stored inside the encrypted vault, so they travel with it and cannot be weakened
/// by editing a plain configuration file.
/// </summary>
public sealed class VaultSettings
{
    /// <summary>Default idle time before the vault locks itself.</summary>
    public const int DefaultAutoLockMinutes = 5;

    /// <summary>Default time before a copied secret is removed from the clipboard.</summary>
    public const int DefaultClipboardClearSeconds = 30;

    /// <summary>Minutes of inactivity before the vault locks itself.</summary>
    public int AutoLockMinutes { get; set; } = DefaultAutoLockMinutes;

    /// <summary>Seconds before a copied secret is cleared from the clipboard.</summary>
    public int ClipboardClearSeconds { get; set; } = DefaultClipboardClearSeconds;
}
