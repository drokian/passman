namespace Passman.Core.Tests.Storage;

/// <summary>A fresh directory under the system temp folder, deleted on dispose.</summary>
/// <remarks>
/// The system temp folder is on the native file system, also under WSL, where a repository on
/// <c>/mnt/c</c> or <c>/mnt/d</c> does not keep Unix file modes.
/// </remarks>
internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = Directory.CreateTempSubdirectory("passman-tests-").FullName;
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Leftovers in the temp folder are harmless.
        }
    }
}
