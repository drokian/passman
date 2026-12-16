namespace Passman.Core.Passwords;

/// <summary>
/// The minimum strength of a master password (docs/security-design.md, section 11).
/// </summary>
/// <remarks>
/// <para>
/// The master password is the one secret that protects everything else: anyone who gets a copy
/// of the vault file can try passwords offline, as fast as their hardware allows, without
/// Passman ever knowing. A slow KDF makes each guess expensive, but it cannot save a password
/// that is among the first guesses an attacker tries. So Passman refuses to create a vault, or
/// change its master password, when <see cref="PasswordStrengthEstimator"/> rates the new
/// password below <see cref="MinimumScore"/>.
/// </para>
/// <para>
/// The rule is checked in <c>Passman.Core</c> itself, not only in the user interface, so no
/// caller can skip it. Existing vaults with a weaker password still open; the rule applies only
/// when a password is chosen.
/// </para>
/// </remarks>
public static class MasterPasswordPolicy
{
    /// <summary>
    /// The lowest acceptable score: <see cref="StrengthScore.Fair"/>, an estimated 2⁴⁰ guesses
    /// or more. With Argon2id's default cost on top, that is out of reach of an offline attack.
    /// </summary>
    public const StrengthScore MinimumScore = StrengthScore.Fair;

    /// <summary>Whether a password with this estimate may become a master password.</summary>
    /// <param name="strength">The estimate from <see cref="PasswordStrengthEstimator.Estimate"/>.</param>
    /// <returns><see langword="true"/> if the score is at least <see cref="MinimumScore"/>.</returns>
    public static bool IsAcceptable(PasswordStrength strength)
    {
        ArgumentNullException.ThrowIfNull(strength);
        return strength.Score >= MinimumScore;
    }

    /// <summary>Whether <paramref name="password"/> may become a master password.</summary>
    /// <param name="password">The candidate master password.</param>
    /// <returns><see langword="true"/> if its estimated score is at least <see cref="MinimumScore"/>.</returns>
    public static bool IsAcceptable(string password) => IsAcceptable(PasswordStrengthEstimator.Estimate(password));
}
