using Passman.Core.FileFormat;
using Passman.Core.Model;
using Passman.Core.Passwords;
using Passman.Desktop.Resources;

namespace Passman.Desktop;

/// <summary>
/// Turns the codes that <c>Passman.Core</c> returns into text in the current UI language.
/// </summary>
/// <remarks>
/// The core never returns sentences, only codes (scores, reasons, error codes), so it stays
/// independent of the language. Every code must have a text here; a test checks all of them.
/// </remarks>
internal static class UiText
{
    /// <summary>The name of a strength score.</summary>
    public static string For(StrengthScore score) => score switch
    {
        StrengthScore.VeryWeak => Strings.Strength_VeryWeak,
        StrengthScore.Weak => Strings.Strength_Weak,
        StrengthScore.Fair => Strings.Strength_Fair,
        StrengthScore.Strong => Strings.Strength_Strong,
        StrengthScore.VeryStrong => Strings.Strength_VeryStrong,
        _ => throw new ArgumentOutOfRangeException(nameof(score), score, null),
    };

    /// <summary>Why a password is weak, as advice to the user.</summary>
    public static string For(StrengthReason reason) => reason switch
    {
        StrengthReason.CommonPassword => Strings.Reason_CommonPassword,
        StrengthReason.ContainsCommonPassword => Strings.Reason_ContainsCommonPassword,
        StrengthReason.ContainsDictionaryWord => Strings.Reason_ContainsDictionaryWord,
        StrengthReason.PredictableSubstitution => Strings.Reason_PredictableSubstitution,
        StrengthReason.KeyboardPattern => Strings.Reason_KeyboardPattern,
        StrengthReason.Sequence => Strings.Reason_Sequence,
        StrengthReason.Repetition => Strings.Reason_Repetition,
        StrengthReason.Year => Strings.Reason_Year,
        StrengthReason.Date => Strings.Reason_Date,
        StrengthReason.TooShort => Strings.Reason_TooShort,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
    };

    /// <summary>Why a file could not be opened as a vault.</summary>
    /// <remarks>
    /// Most format errors share one message: the user cannot act on the difference between,
    /// say, a bad salt length and a truncated file. Only cases with a different remedy differ.
    /// </remarks>
    public static string For(VaultFormatError error) => error switch
    {
        VaultFormatError.UnsupportedVersion or VaultFormatError.UnsupportedSchemaVersion => Strings.Open_NewerVersion,
        VaultFormatError.FileTooLarge => Strings.Open_TooLarge,
        _ => Strings.Open_NotAVault,
    };

    /// <summary>The name of an entry kind.</summary>
    public static string For(EntryKind kind) => kind switch
    {
        EntryKind.Login => Strings.Kind_Login,
        EntryKind.ApiKey => Strings.Kind_ApiKey,
        EntryKind.Note => Strings.Kind_Note,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>The label of an entry's secret, which depends on its kind.</summary>
    public static string SecretLabel(EntryKind kind) => kind switch
    {
        EntryKind.Login => Strings.Entry_Password,
        EntryKind.ApiKey => Strings.Entry_ApiKey,
        EntryKind.Note => Strings.Entry_NoteText,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
