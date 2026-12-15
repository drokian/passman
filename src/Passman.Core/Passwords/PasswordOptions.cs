namespace Passman.Core.Passwords;

/// <summary>Options for <see cref="PasswordGenerator.Generate(PasswordOptions)"/>.</summary>
public sealed record PasswordOptions
{
    /// <summary>The shortest password the generator makes.</summary>
    public const int MinimumLength = 4;

    /// <summary>The longest password the generator makes.</summary>
    public const int MaximumLength = 256;

    /// <summary>The default length: 16 characters, about 104 bits with all character sets.</summary>
    public const int DefaultLength = 16;

    /// <summary>Number of characters.</summary>
    public int Length { get; init; } = DefaultLength;

    /// <summary>Which character sets to use.</summary>
    public CharacterSets Sets { get; init; } = CharacterSets.All;

    /// <summary>
    /// Leave out characters that are easy to confuse when read or typed: <c>l</c>, <c>1</c>,
    /// <c>I</c>, <c>O</c> and <c>0</c>. This makes the alphabet smaller, so each character
    /// carries slightly less entropy.
    /// </summary>
    public bool ExcludeLookAlikes { get; init; }

    /// <summary>
    /// Make sure the password contains at least one character from every selected set, which
    /// many websites require. Passwords that miss a set are thrown away and drawn again, so
    /// every allowed password stays equally likely.
    /// </summary>
    public bool RequireEachSet { get; init; } = true;
}
