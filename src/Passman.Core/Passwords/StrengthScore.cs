namespace Passman.Core.Passwords;

/// <summary>
/// A five-step rating of <see cref="PasswordStrength.Log2Guesses"/>. The thresholds assume an
/// <em>offline</em> attack on a stolen file, where guessing is fast if the file is protected by
/// a fast hash (docs/security-design.md, section 11).
/// </summary>
public enum StrengthScore
{
    /// <summary>Fewer than 2²⁰ (about a million) guesses: found almost instantly.</summary>
    VeryWeak = 0,

    /// <summary>Fewer than 2⁴⁰ (about a trillion) guesses: found within hours by fast offline guessing.</summary>
    Weak = 1,

    /// <summary>Fewer than 2⁶⁰ guesses: resists casual attacks, not a determined one with a fast hash.</summary>
    Fair = 2,

    /// <summary>Fewer than 2⁸⁰ guesses: strong for almost every use.</summary>
    Strong = 3,

    /// <summary>At least 2⁸⁰ guesses: out of reach even for well-funded offline attacks.</summary>
    VeryStrong = 4,
}
