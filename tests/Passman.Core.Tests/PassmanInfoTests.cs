using Passman.Core;

namespace Passman.Core.Tests;

public class PassmanInfoTests
{
    [Fact]
    public void Name_IsPassman() => Assert.Equal("Passman", PassmanInfo.Name);

    [Fact]
    public void Version_MatchesVersionFile()
    {
        // The VERSION file is the single source of the version; the build must stamp it into the assembly.
        var expected = File.ReadAllText(FindRepositoryFile("VERSION")).Trim();

        Assert.Equal(expected, PassmanInfo.Version);
    }

    [Fact]
    public void Core_DoesNotReferenceNetworkingAssemblies()
    {
        // Verifies that the core library does not depend on the networking stack.
        var references = typeof(PassmanInfo).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty);

        Assert.DoesNotContain(references, n => n.StartsWith("System.Net", StringComparison.Ordinal));
    }

    private static string FindRepositoryFile(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, name);
            if (File.Exists(path) && File.Exists(Path.Combine(dir.FullName, "Passman.slnx")))
            {
                return path;
            }
        }

        throw new FileNotFoundException($"Could not find {name} in the repository root.");
    }
}
