namespace Passman.Core.FileFormat;

/// <summary>
/// Why a file was rejected: its structure (checked before any decryption) or its decrypted payload.
/// </summary>
/// <remarks>
/// These are codes, not sentences, so the app can show a translated message for each.
/// A wrong master password is not one of them: it cannot be told apart from a modified file,
/// and both are reported as a failed unlock (docs/security-design.md, section 7).
/// </remarks>
public enum VaultFormatError
{
    /// <summary>The file does not start with the <c>PSMV</c> magic: it is not a Passman vault.</summary>
    NotAVault = 1,

    /// <summary>The format version is not one this version of Passman can read, for example a vault from a newer version.</summary>
    UnsupportedVersion,

    /// <summary>The reserved flags field is not zero.</summary>
    UnsupportedFlags,

    /// <summary>The cipher id is unknown.</summary>
    UnknownCipher,

    /// <summary>The KDF id is unknown, or is reserved for experimental Lab algorithms.</summary>
    KdfNotAllowed,

    /// <summary>The KDF parameters have the wrong length or are outside the allowed limits.</summary>
    InvalidKdfParameters,

    /// <summary>The salt length is not 16 bytes.</summary>
    InvalidSaltLength,

    /// <summary>The payload length is not a positive multiple of the padding block size.</summary>
    InvalidPayloadLength,

    /// <summary>The file ends before a field that should be there.</summary>
    Truncated,

    /// <summary>The file has extra bytes after the payload tag.</summary>
    TrailingData,

    /// <summary>The decrypted payload is not valid JSON for the vault schema.</summary>
    InvalidPayload,

    /// <summary>The payload uses a schema version this version of Passman cannot read, for example from a newer version.</summary>
    UnsupportedSchemaVersion,

    /// <summary>The file is larger than <see cref="VaultFile.MaximumFileSize"/>; it is refused before it is read.</summary>
    FileTooLarge,
}
