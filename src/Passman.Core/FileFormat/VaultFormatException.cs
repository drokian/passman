namespace Passman.Core.FileFormat;

/// <summary>
/// A file was rejected because its structure is invalid. Thrown before any key is derived.
/// </summary>
public sealed class VaultFormatException : Exception
{
    /// <summary>Creates an exception with an unspecified reason.</summary>
    public VaultFormatException()
        : this(VaultFormatError.NotAVault)
    {
    }

    /// <summary>Creates an exception with an unspecified reason and a message.</summary>
    /// <param name="message">A developer-facing message.</param>
    public VaultFormatException(string message)
        : base(message)
    {
        Error = VaultFormatError.NotAVault;
    }

    /// <summary>Creates an exception with an unspecified reason, a message and an inner exception.</summary>
    /// <param name="message">A developer-facing message.</param>
    /// <param name="innerException">The cause.</param>
    public VaultFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
        Error = VaultFormatError.NotAVault;
    }

    /// <summary>Creates an exception for <paramref name="error"/>.</summary>
    /// <param name="error">Why the file was rejected.</param>
    /// <param name="innerException">The cause, if any.</param>
    public VaultFormatException(VaultFormatError error, Exception? innerException = null)
        : base($"Invalid vault file: {error}.", innerException)
    {
        Error = error;
    }

    /// <summary>Why the file was rejected. The app maps this to a localized message.</summary>
    public VaultFormatError Error { get; }
}
