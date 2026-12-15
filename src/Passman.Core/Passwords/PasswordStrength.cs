using System.Globalization;

namespace Passman.Core.Passwords;

/// <summary>One weakness found in a password, and where it is.</summary>
/// <param name="Reason">What was found.</param>
/// <param name="Start">The index of the first character of the match.</param>
/// <param name="Length">The number of characters in the match.</param>
/// <remarks>Only positions are stored, never the matched text, so a finding cannot leak part of the password.</remarks>
public readonly record struct StrengthFinding(StrengthReason Reason, int Start, int Length);

/// <summary>The result of <see cref="PasswordStrengthEstimator.Estimate"/>.</summary>
/// <remarks>
/// This is a class rather than a record so that <see cref="ToString"/> can never print the
/// password; it does not store the password at all.
/// </remarks>
public sealed class PasswordStrength
{
    internal PasswordStrength(double log2Guesses, StrengthScore score, IReadOnlyList<StrengthFinding> findings)
    {
        Log2Guesses = log2Guesses;
        Score = score;
        Findings = findings;
    }

    /// <summary>
    /// log₂ of the estimated number of guesses an attacker who knows common passwords, words and
    /// patterns needs to find the password. This is an estimate, not entropy: entropy only
    /// describes randomly generated passwords.
    /// </summary>
    public double Log2Guesses { get; }

    /// <summary>A rating of <see cref="Log2Guesses"/>.</summary>
    public StrengthScore Score { get; }

    /// <summary>
    /// The weaknesses that made the estimate lower, in order of position. Empty when the score is
    /// <see cref="StrengthScore.Strong"/> or better, so a strong password is not shown warnings
    /// about harmless details.
    /// </summary>
    public IReadOnlyList<StrengthFinding> Findings { get; }

    /// <summary>Describes the result without revealing the password.</summary>
    /// <returns>For example <c>PasswordStrength { Weak, 31.2 bits, 2 findings }</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"PasswordStrength {{ {Score}, {Log2Guesses:F1} bits, {Findings.Count} findings }}");
}
