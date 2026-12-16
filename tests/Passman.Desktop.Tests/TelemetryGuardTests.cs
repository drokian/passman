namespace Passman.Desktop.Tests;

public class TelemetryGuardTests
{
    [Fact]
    public void NoProject_ImportsAvaloniaBuildTelemetry()
    {
        // Avalonia.BuildServices sends usage data to Avalonia during every build. Each project
        // that gets Avalonia excludes its build targets (ExcludeAssets="all"). NuGet lists the
        // targets a project imports from packages in obj/*.nuget.g.targets, so the telemetry
        // targets must not appear in any of them.
        var importing = Directory.EnumerateFiles(RepositoryFiles.Root, "*.nuget.g.targets", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("Avalonia.BuildServices", StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(RepositoryFiles.Root, path));

        Assert.Empty(importing);
    }

    [Fact]
    public void DesktopProject_HasNuGetTargetsToCheck()
    {
        // Makes sure the test above actually looked at the desktop project.
        var targets = Path.Combine(RepositoryFiles.Root, "src", "Passman.Desktop", "obj", "Passman.Desktop.csproj.nuget.g.targets");

        Assert.True(File.Exists(targets), $"{targets} not found; restore the solution first.");
        Assert.Contains("Avalonia", File.ReadAllText(targets), StringComparison.Ordinal);
    }
}
