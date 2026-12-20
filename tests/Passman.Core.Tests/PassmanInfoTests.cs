using System.Reflection;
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

    [Theory]
    [InlineData("Passman.Core")]
    [InlineData("Konscious.Security.Cryptography.Argon2")]
    [InlineData("Konscious.Security.Cryptography.Blake2")]
    public void Assembly_DoesNotReferenceNetworkingAssemblies(string assemblyName)
    {
        // Passman makes no network connections. Every assembly the core ships with, including
        // third-party dependencies, is checked for references to the networking stack.
        var references = Assembly.Load(assemblyName).GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty);

        Assert.DoesNotContain(references, n => n.StartsWith("System.Net", StringComparison.Ordinal));
    }

    [Fact]
    public void Core_DependsOnlyOnKnownAssemblies()
    {
        // A new dependency must be added to the network guard above; this test fails until it is.
        var thirdParty = typeof(PassmanInfo).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => !n.StartsWith("System", StringComparison.Ordinal) && n != "netstandard" && n != "mscorlib")
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Konscious.Security.Cryptography.Argon2"], thirdParty);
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
