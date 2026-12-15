using System.Security.Cryptography;
using Passman.Core.FileFormat;
using Passman.Core.Model;

namespace Passman.Core.Storage;

/// <summary>
/// Writes a vault file so that a crash or power failure leaves either the old file or the new
/// one, never a half-written file (docs/security-design.md, section 7).
/// </summary>
internal static class VaultFileWriter
{
    /// <summary>Extension of the temporary file written next to the vault.</summary>
    public const string TemporaryExtension = ".tmp";

    /// <summary>Extension of the previous version kept next to the vault.</summary>
    public const string BackupExtension = ".bak";

    // Owner read and write only (0600). Other accounts on the machine cannot read the vault.
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    /// <summary>
    /// Encrypts <paramref name="content"/> and writes it to <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The full path of the vault.</param>
    /// <param name="header">The header with the wrapped vault key.</param>
    /// <param name="vaultKey">The vault key that <paramref name="header"/> wraps.</param>
    /// <param name="content">The vault content.</param>
    /// <param name="replaceExisting">
    /// <see langword="true"/> to replace the existing file and keep it as <c>.bak</c>;
    /// <see langword="false"/> to create a new file and fail if one exists.
    /// </param>
    public static void Write(string path, VaultHeader header, ReadOnlySpan<byte> vaultKey, Vault content, bool replaceExisting)
    {
        var json = VaultPayload.Serialize(content);
        byte[] file;
        try
        {
            file = VaultFile.Write(header, vaultKey, json);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(json);
        }

        var temporaryPath = path + TemporaryExtension;
        try
        {
            WriteTemporaryFile(temporaryPath, file);

            if (replaceExisting)
            {
                // One step: the old file becomes .bak and the new one takes its name.
                File.Replace(temporaryPath, path, path + BackupExtension);
            }
            else
            {
                File.Move(temporaryPath, path, overwrite: false);
            }
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }

        // The new file is in place: from here on nothing may throw, or a caller (such as a
        // master password change) would think the write failed when it did not.
        if (!OperatingSystem.IsWindows())
        {
            // Already 0600 from creation; set again in case something changed it. Some file
            // systems (for example FAT on a USB stick) do not support Unix modes at all.
            try
            {
                File.SetUnixFileMode(path, OwnerOnly);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best effort only; the save has already succeeded.
            }
        }
    }

    /// <summary>Deletes a file if it can; failures are ignored.</summary>
    public static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort only; see the callers.
        }
    }

    private static void WriteTemporaryFile(string temporaryPath, byte[] file)
    {
        // A .tmp left behind by a crash is stale: the vault itself was never touched.
        // Deleting it first makes CreateNew apply the 0600 mode below; an existing file would keep its old mode.
        if (File.Exists(temporaryPath))
        {
            File.Delete(temporaryPath);
        }

        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
        };
        if (!OperatingSystem.IsWindows())
        {
            // Set the mode when the file is created, so it is never readable by others, not even briefly.
            options.UnixCreateMode = OwnerOnly;
        }

        using var stream = new FileStream(temporaryPath, options);
        stream.Write(file);

        // Make sure the bytes are on the disk, not only in the OS cache, before the rename.
        stream.Flush(flushToDisk: true);
    }
}
