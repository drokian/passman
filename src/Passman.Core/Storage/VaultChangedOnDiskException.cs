namespace Passman.Core.Storage;

/// <summary>
/// The vault file was changed, replaced or removed by someone else since this session opened
/// or last saved it, so saving was refused (docs/security-design.md, section 7).
/// </summary>
/// <remarks>
/// <para>
/// Without this check, two copies of Passman (or a sync tool) working on the same file would
/// silently overwrite each other: the last save wins and the other changes are lost.
/// </para>
/// <para>
/// When this is thrown, nothing was written: the vault on disk and the open session are both
/// unchanged. It derives from <see cref="IOException"/>, so code that handles failed saves in
/// general still catches it; a user interface can catch it first to show a specific message.
/// </para>
/// </remarks>
public sealed class VaultChangedOnDiskException : IOException
{
    /// <summary>Creates the exception with a default message.</summary>
    public VaultChangedOnDiskException()
        : base("The vault file was changed by someone else since it was opened. Nothing was saved.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">The message.</param>
    public VaultChangedOnDiskException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the error that revealed the change.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The error, for example a missing file.</param>
    public VaultChangedOnDiskException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
