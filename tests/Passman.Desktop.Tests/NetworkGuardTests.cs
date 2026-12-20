using System.Reflection;

namespace Passman.Desktop.Tests;

public class NetworkGuardTests
{
    [Fact]
    public void DesktopApp_DoesNotReferenceNetworkingAssemblies()
    {
        var references = typeof(App).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty);

        Assert.DoesNotContain(references, n => n.StartsWith("System.Net", StringComparison.Ordinal));
    }

    [Fact]
    public void DesktopApp_DependsOnlyOnKnownAssemblies()
    {
        // A new dependency must be reviewed (and the list below updated) before it ships.
        var thirdParty = typeof(App).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => !n.StartsWith("System", StringComparison.Ordinal) && n != "netstandard" && n != "mscorlib")
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Avalonia.Base", "Avalonia.Controls", "Avalonia.Desktop", "Avalonia.Markup.Xaml", "Avalonia.Themes.Fluent", "CommunityToolkit.Mvvm", "Passman.Core"], thirdParty);
    }

    [Fact]
    public void ShippedAssemblies_UseTheNetworkStackOnlyWhereReviewed()
    {
        // Every assembly that ships with the app is checked. A few Avalonia parts reference
        // System.Net for local purposes only; each one is listed here with the reason. Anything
        // new that references the networking stack fails this test until it is reviewed.
        var reviewed = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // The IDE's XAML previewer: only when an IDE starts the app with --transport/--html-url
            // arguments, it talks to the IDE over 127.0.0.1. A normal start never loads it.
            ["Avalonia.DesignerSupport"] = "XAML previewer, 127.0.0.1 only, IDE-started",
            ["Avalonia.Remote.Protocol"] = "XAML previewer transport, 127.0.0.1 only, IDE-started",

            // Linux accessibility (screen readers) and desktop integration use D-Bus, the local
            // message bus of the desktop session, reached through a Unix domain socket whose
            // address the session provides (DBUS_SESSION_BUS_ADDRESS).
            ["Avalonia.FreeDesktop.AtSpi"] = "Linux accessibility over the D-Bus Unix socket",
            ["Tmds.DBus.Protocol"] = "D-Bus client for the desktop session's local bus",
        };

        var folder = DesktopOutputFolder();
        var offenders = Directory.EnumerateFiles(folder, "*.dll")
            .Select(path => (Name: Path.GetFileNameWithoutExtension(path), References: TryGetReferences(path)))
            .Where(a => a.References.Any(r => r.StartsWith("System.Net", StringComparison.Ordinal)))
            .Select(a => a.Name)
            .Where(name => !reviewed.ContainsKey(name))
            .Order(StringComparer.Ordinal);

        Assert.Empty(offenders);
    }

    // The app's own build output (src/Passman.Desktop/bin/<configuration>/<framework>), not this
    // test folder, which also holds the test framework's assemblies.
    private static string DesktopOutputFolder()
    {
        var framework = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var folder = Path.Combine(RepositoryFiles.Root, "src", "Passman.Desktop", "bin", framework.Parent!.Name, framework.Name);
        Assert.True(File.Exists(Path.Combine(folder, "Passman.dll")), $"Build output not found in {folder}.");
        return folder;
    }

    private static string[] TryGetReferences(string path)
    {
        try
        {
            return AssemblyName.GetAssemblyName(path) is { } name
                ? Assembly.LoadFrom(path).GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray()
                : [];
        }
        catch (BadImageFormatException)
        {
            return []; // A native library, not a .NET assembly.
        }
    }
}
