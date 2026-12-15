using System.Globalization;

namespace Passman.Core.Passwords;

/// <summary>A generated password or passphrase and how much entropy it has.</summary>
/// <remarks>
/// <para>
/// The numbers are data, not sentences, so the app can explain them in the user's language:
/// "<see cref="Count"/> picks from <see cref="PoolSize"/> possibilities ≈ <see cref="EntropyBits"/> bits".
/// </para>
/// <para>
/// This is a class rather than a record on purpose: a record's generated <c>ToString</c> would
/// print the password, and a password must never end up in a log by accident.
/// </para>
/// </remarks>
public sealed class GeneratedPassword
{
    internal GeneratedPassword(string value, int poolSize, int count, double entropyBits)
    {
        Value = value;
        PoolSize = poolSize;
        Count = count;
        EntropyBits = entropyBits;
    }

    /// <summary>The password. A <see cref="string"/> cannot be erased; see docs/security-design.md, section 9.</summary>
    public string Value { get; }

    /// <summary>How many possibilities each pick had: the alphabet size, or the number of words in the list.</summary>
    public int PoolSize { get; }

    /// <summary>How many picks were made: characters, or words.</summary>
    public int Count { get; }

    /// <summary>
    /// log₂ of the number of passwords the options could have produced, all equally likely. An
    /// attacker who knows the options needs on average half that many guesses.
    /// </summary>
    public double EntropyBits { get; }

    /// <summary>Describes the password without revealing it.</summary>
    /// <returns>For example <c>GeneratedPassword { 16 × 94, 104.6 bits }</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"GeneratedPassword {{ {Count} × {PoolSize}, {EntropyBits:F1} bits }}");
}
