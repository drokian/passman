using System.Buffers.Binary;
using System.Text;

namespace Passman.Desktop.Tests;

public class AppIconTests
{
    private static string Asset(string name) => Path.Combine(RepositoryFiles.Root, "src", "Passman.Desktop", "Assets", name);

    [Fact]
    public void WindowsIcon_HasEverySizeWindowsAsksFor()
    {
        // Windows picks the size it needs (taskbar, Explorer, Alt+Tab, high DPI) and blurs a
        // scaled one, so the .ico must contain them all.
        var ico = File.ReadAllBytes(Asset("passman.ico"));
        var count = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4));
        var sizes = Enumerable.Range(0, count).Select(i => ico[6 + (16 * i)] is 0 ? 256 : ico[6 + (16 * i)]);

        Assert.Equal([16, 20, 24, 32, 40, 48, 64, 128, 256], sizes);
    }

    [Fact]
    public void MacIcon_HasEveryRetinaSize()
    {
        var icns = File.ReadAllBytes(Asset("passman.icns"));
        Assert.Equal("icns", Encoding.ASCII.GetString(icns, 0, 4));
        Assert.Equal((uint)icns.Length, BinaryPrimitives.ReadUInt32BigEndian(icns.AsSpan(4)));

        var types = new List<string>();
        for (var offset = 8; offset < icns.Length; offset += (int)BinaryPrimitives.ReadUInt32BigEndian(icns.AsSpan(offset + 4)))
        {
            types.Add(Encoding.ASCII.GetString(icns, offset, 4));
        }

        Assert.Equal(["icp4", "icp5", "icp6", "ic07", "ic08", "ic09", "ic10", "ic11", "ic12", "ic13", "ic14"], types);
    }

    [Fact]
    public void WindowIcon_IsSet()
    {
        var window = File.ReadAllText(Path.Combine(RepositoryFiles.Root, "src", "Passman.Desktop", "Views", "MainWindow.axaml"));

        Assert.Contains("Icon=\"/Assets/passman.png\"", window, StringComparison.Ordinal);
        Assert.True(File.Exists(Asset("passman.png")));
    }
}
