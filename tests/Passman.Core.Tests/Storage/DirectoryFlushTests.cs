using Passman.Core.Storage;

namespace Passman.Core.Tests.Storage;

public sealed class DirectoryFlushTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void TryFlush_ExistingFolder_FlushesOnUnixOnly()
    {
        // On Linux and macOS this proves the C library was found and fsync succeeded;
        // on Windows the call is skipped by design.
        Assert.Equal(!OperatingSystem.IsWindows(), DirectoryFlush.TryFlush(_dir.Path));
    }

    [Fact]
    public void TryFlush_FolderWithNonAsciiName_FlushesOnUnixOnly()
    {
        var folder = _dir.File("Kasa klasörü ğüşıöç");
        Directory.CreateDirectory(folder);

        Assert.Equal(!OperatingSystem.IsWindows(), DirectoryFlush.TryFlush(folder));
    }

    [Theory]
    [InlineData("")]
    [InlineData("does-not-exist")]
    public void TryFlush_MissingFolder_ReturnsFalseWithoutThrowing(string name)
    {
        var path = name.Length == 0 ? name : _dir.File(name);

        Assert.False(DirectoryFlush.TryFlush(path));
    }
}
