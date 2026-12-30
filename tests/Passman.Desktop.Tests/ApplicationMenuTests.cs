using System.Xml.Linq;
using Avalonia.Controls;
using Passman.Core;

namespace Passman.Desktop.Tests;

/// <summary>macOS shows the app's name and menu in the menu bar; Avalonia's defaults name Avalonia instead.</summary>
public sealed class ApplicationMenuTests
{
    [Fact]
    public void Application_HasItsOwnName()
    {
        var app = XDocument.Load(Path.Combine(RepositoryFiles.Root, "src", "Passman.Desktop", "App.axaml"));

        Assert.Equal("Passman", (string?)app.Root!.Attribute("Name"));
    }

    [Fact]
    public void ApplicationMenu_ShowsPassmanAndItsVersion()
    {
        var item = Assert.IsType<NativeMenuItem>(Assert.Single(App.CreateApplicationMenu().Items));

        Assert.Equal($"Passman {PassmanInfo.Version}", item.Header);
        Assert.False(item.IsEnabled);
    }
}
