using System.Text.Json;

namespace Passman.Desktop.Tests;

public class ThirdPartyNoticesTests
{
    // In the lock file but never in a release package.
    private static readonly string[] NotShipped =
    [
        "Avalonia.BuildServices", // Build-time telemetry, excluded (see TelemetryGuardTests).
        "HarfBuzzSharp.NativeAssets.WebAssembly", // For browsers only.
        "SkiaSharp.NativeAssets.WebAssembly",
    ];

    [Theory]
    [InlineData("THIRD-PARTY-NOTICES.md")]
    [InlineData("docs/tr/THIRD-PARTY-NOTICES.md")]
    public void EveryShippedPackage_IsListed(string notices)
    {
        // Their licenses require the notice, so a new dependency must not ship without one.
        var components = File.ReadLines(Path.Combine(RepositoryFiles.Root, notices))
            .Where(line => line.StartsWith("| `", StringComparison.Ordinal))
            .Select(line => line.Split('`')[1])
            .ToList();

        // A row also covers the packages below its name, e.g. SkiaSharp.NativeAssets.Linux.
        var missing = ShippedPackages()
            .Where(id => !components.Any(c => id == c || id.StartsWith(c + ".", StringComparison.Ordinal)));

        Assert.Empty(missing);
    }

    private static List<string> ShippedPackages()
    {
        var path = Path.Combine(RepositoryFiles.Root, "src", "Passman.Desktop", "packages.lock.json");
        using var lockFile = JsonDocument.Parse(File.ReadAllText(path));
        var packages = lockFile.RootElement.GetProperty("dependencies").EnumerateObject()
            .SelectMany(framework => framework.Value.EnumerateObject())
            .Where(package => package.Value.GetProperty("type").GetString() != "Project")
            .Select(package => package.Name)
            .Distinct()
            .Except(NotShipped)
            .ToList();

        Assert.Contains("Avalonia", packages); // Makes sure the lock file was read as expected.
        return packages;
    }
}
