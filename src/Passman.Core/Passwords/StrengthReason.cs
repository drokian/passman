namespace Passman.Core.Passwords;

/// <summary>
/// Why a password is easier to guess than its length suggests. These are codes, not sentences,
/// so the app can explain each one in the user's language.
/// </summary>
public enum StrengthReason
{
    /// <summary>The whole password is one of the 10,000 most common passwords.</summary>
    CommonPassword = 1,

    /// <summary>Part of the password is a common password.</summary>
    ContainsCommonPassword,

    /// <summary>Part of the password is a dictionary word.</summary>
    ContainsDictionaryWord,

    /// <summary>Letters were replaced by look-alike symbols (<c>@</c> for <c>a</c>, <c>0</c> for <c>o</c>); attackers try these first.</summary>
    PredictableSubstitution,

    /// <summary>Neighboring keys on the keyboard, such as <c>qwerty</c> or <c>asdf</c>.</summary>
    KeyboardPattern,

    /// <summary>A run of consecutive characters, such as <c>abcd</c> or <c>9876</c>.</summary>
    Sequence,

    /// <summary>A character or group of characters repeated, such as <c>aaa</c> or <c>abcabc</c>.</summary>
    Repetition,

    /// <summary>A year, such as <c>1979</c> or <c>2026</c>.</summary>
    Year,

    /// <summary>A date, such as <c>15081979</c> or <c>15.08.79</c>; birthdays are easy to find out.</summary>
    Date,

    /// <summary>The password is short. Every extra character multiplies the work of an attacker.</summary>
    TooShort,
}
