using System.Runtime.InteropServices;
using System.Text;

namespace Passman.Core.Storage;

/// <summary>
/// Asks a Unix operating system to write a folder's entries to the disk (docs/security-design.md, section 7).
/// </summary>
/// <remarks>
/// <para>
/// Why: on Linux and macOS, renaming a file changes the <em>folder</em>, not the file. Flushing
/// the new file makes its bytes durable, but the rename itself can still sit in the OS cache.
/// After a power failure the folder may then still point at the old vault: nothing is corrupted,
/// but the last save is lost. Flushing the folder after the rename closes that gap.
/// </para>
/// <para>
/// .NET has no API for this (it refuses to open a folder as a file), so this is the only place
/// in Passman that calls the C library directly. It only uses <c>open</c>, <c>fsync</c> and
/// <c>close</c>, which every Unix has, and the path is passed as plain UTF-8 bytes, so no unsafe
/// code or string marshalling is needed.
/// </para>
/// <para>
/// Windows is skipped: NTFS journals its metadata, and there is no equivalent call for folders.
/// </para>
/// </remarks>
internal static class DirectoryFlush
{
    /// <summary>
    /// Flushes <paramref name="directory"/> on Linux and macOS. Never throws.
    /// </summary>
    /// <param name="directory">The folder whose entries changed.</param>
    /// <returns>
    /// <see langword="true"/> if the folder was flushed; <see langword="false"/> on Windows, or
    /// if the folder could not be opened or flushed (for example on a file system that does not
    /// support it). Callers use this as best effort only.
    /// </returns>
    public static bool TryFlush(string directory)
    {
        if (OperatingSystem.IsWindows() || string.IsNullOrEmpty(directory))
        {
            return false;
        }

        try
        {
            // Null-terminated UTF-8, as the C library expects.
            var path = Encoding.UTF8.GetBytes(directory + "\0");

            // O_RDONLY is 0 on both Linux and macOS; a folder can be opened read-only and fsync'ed.
            var fd = NativeMethods.open(path, 0);
            if (fd < 0)
            {
                return false;
            }

            try
            {
                return NativeMethods.fsync(fd) == 0;
            }
            finally
            {
                _ = NativeMethods.close(fd);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // An unusual system without a usable C library: the save has already succeeded.
            return false;
        }
    }

    private static class NativeMethods
    {
        private const string LibC = "libc";

        // DllImport rather than LibraryImport: the runtime passes a byte array (pinned) and
        // ints as they are, while the LibraryImport source generator would need unsafe code
        // to be allowed in this assembly. errno is not read, so SetLastError is not needed.
        [DllImport(LibC)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
        internal static extern int open(byte[] path, int flags);

        [DllImport(LibC)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
        internal static extern int fsync(int fd);

        [DllImport(LibC)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
        internal static extern int close(int fd);
    }
}
