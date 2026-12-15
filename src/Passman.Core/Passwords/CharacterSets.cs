namespace Passman.Core.Passwords;

/// <summary>The groups of characters a generated password may use. Combine them with <c>|</c>.</summary>
[Flags]
public enum CharacterSets
{
    /// <summary>No characters; not valid for generation.</summary>
    None = 0,

    /// <summary><c>a</c>–<c>z</c> (26 characters).</summary>
    Lowercase = 1,

    /// <summary><c>A</c>–<c>Z</c> (26 characters).</summary>
    Uppercase = 2,

    /// <summary><c>0</c>–<c>9</c> (10 characters).</summary>
    Digits = 4,

    /// <summary>The 32 ASCII punctuation characters <c>!"#$%&amp;'()*+,-./:;&lt;=&gt;?@[\]^_`{|}~</c>.</summary>
    Symbols = 8,

    /// <summary>All four sets: the 94 printable ASCII characters except space.</summary>
    All = Lowercase | Uppercase | Digits | Symbols,
}
