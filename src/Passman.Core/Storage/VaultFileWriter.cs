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
    /// <param name="expectedFileHash">
    /// <see langword="null"/> to create a new file and fail if one exists. Otherwise the
    /// SHA-256 of the file as this session last read or wrote it: the existing file is replaced
    /// and kept as <c>.bak</c>, but only if it still has this hash.
    /// </param>
    /// <returns>The SHA-256 of the bytes written, to pass as <paramref name="expectedFileHash"/> next time.</returns>
    /// <exception cref="VaultChangedOnDiskException">The file on disk no longer has <paramref name="expectedFileHash"/>, or is gone. Nothing was written.</exception>
    public static byte[] Write(string path, VaultHeader header, ReadOnlySpan<byte> vaultKey, Vault content, byte[]? expectedFileHash)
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

            if (expectedFileHash is not null)
            {
                // Checked as late as possible, right before the replace, to keep the window in
                // which another writer could slip in as short as possible (milliseconds).
                EnsureUnchanged(path, expectedFileHash);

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

        // Make the rename itself durable on Linux and macOS; see DirectoryFlush. Best effort.
        _ = DirectoryFlush.TryFlush(Path.GetDirectoryName(path) ?? string.Empty);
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

        return SHA256.HashData(file);
    }

    /// <summary>The SHA-256 that identifies one version of a vault file.</summary>
    /// <remarks>
    /// A hash of the whole file, not its modification time: timestamps can be coarse (2 seconds
    /// on FAT) or copied by sync tools, while every save writes a new random nonce, so two saves
    /// never produce the same bytes.
    /// </remarks>
    public static byte[] HashFile(ReadOnlySpan<byte> file) => SHA256.HashData(file);

    /// <summary>
    /// Reads a whole vault file, refusing one larger than <see cref="VaultFile.MaximumFileSize"/>
    /// before allocating memory for it.
    /// </summary>
    /// <exception cref="VaultFormatException">The file is larger than the limit (<see cref="VaultFormatError.FileTooLarge"/>).</exception>
    public static byte[] ReadVaultBytes(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > VaultFile.MaximumFileSize)
        {
            throw new VaultFormatException(VaultFormatError.FileTooLarge);
        }

        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static void EnsureUnchanged(string path, byte[] expectedFileHash)
    {
        byte[] current;
        try
        {
            current = ReadVaultBytes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or VaultFormatException)
        {
            // Removed, moved away or replaced with something that is not this vault.
            throw new VaultChangedOnDiskException("The vault file was removed or replaced since it was opened. Nothing was saved.", ex);
        }

        if (!CryptographicOperations.FixedTimeEquals(HashFile(current), expectedFileHash))
        {
            throw new VaultChangedOnDiskException();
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
