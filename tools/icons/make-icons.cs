// Draws the Passman app icon and writes every file the app needs into src/Passman.Desktop/Assets:
//   passman.svg   the drawing itself (the source of truth for anyone who wants to edit it)
//   passman.png   256 x 256, the window icon on every platform
//   passman.ico   Windows: the icon of Passman.exe
//   passman.icns  macOS: the icon of Passman.app
// The generated files are committed, so this only runs when the icon changes. From the repository root:
//   dotnet run tools/icons/make-icons.cs
// SkiaSharp is the same version the app already ships (Directory.Packages.props); nothing new is needed.

// The repository manages versions centrally, but SkiaSharp is not listed there (it comes with Avalonia),
// so this script names the version itself.
#:property ManagePackageVersionsCentrally=false
#:package SkiaSharp@3.119.4
#:package SkiaSharp.NativeAssets.Linux@3.119.4
#:package SkiaSharp.NativeAssets.Win32@3.119.4
#:package SkiaSharp.NativeAssets.macOS@3.119.4

using System.Buffers.Binary;
using System.Globalization;
using SkiaSharp;

var assets = Path.Combine(FindRoot(), "src", "Passman.Desktop", "Assets");

// The design, on a 64 x 64 grid: a rounded navy square and a light "P" whose stem is the shaft of
// a key (two teeth at the bottom).
const string Navy = "#1F3A5F";
const string Light = "#F2F4F7";
const float Stroke = 5.5f;
const string Bowl = "M31 13a10 10 0 1 1 0 20a10 10 0 1 1 0-20"; // circle, centre (31, 23), radius 10
const string Key = "M21 23v29M21 43h7M21 50h5";

File.WriteAllText(Path.Combine(assets, "passman.svg"), string.Create(CultureInfo.InvariantCulture,
    $"""
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">
      <rect width="64" height="64" rx="14" fill="{Navy}"/>
      <path d="{Bowl}" fill="none" stroke="{Light}" stroke-width="{Stroke}"/>
      <path d="{Key}" fill="none" stroke="{Light}" stroke-width="{Stroke}" stroke-linecap="round"/>
    </svg>

    """));

File.WriteAllBytes(Path.Combine(assets, "passman.png"), Png(256));

// ICO: a directory of PNG images (supported since Windows Vista).
int[] icoSizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
var icoImages = icoSizes.Select(Png).ToArray();
using (var ico = new MemoryStream())
{
    Span<byte> header = stackalloc byte[6];
    BinaryPrimitives.WriteUInt16LittleEndian(header[2..], 1); // type: icon
    BinaryPrimitives.WriteUInt16LittleEndian(header[4..], (ushort)icoSizes.Length);
    ico.Write(header);
    var offset = 6 + (16 * icoSizes.Length);
    Span<byte> entry = stackalloc byte[16];
    for (var i = 0; i < icoSizes.Length; i++)
    {
        entry.Clear();
        entry[0] = (byte)(icoSizes[i] % 256); // 0 means 256
        entry[1] = (byte)(icoSizes[i] % 256);
        BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], 1); // colour planes
        BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], 32); // bits per pixel
        BinaryPrimitives.WriteUInt32LittleEndian(entry[8..], (uint)icoImages[i].Length);
        BinaryPrimitives.WriteUInt32LittleEndian(entry[12..], (uint)offset);
        ico.Write(entry);
        offset += icoImages[i].Length;
    }

    foreach (var image in icoImages)
    {
        ico.Write(image);
    }

    File.WriteAllBytes(Path.Combine(assets, "passman.ico"), ico.ToArray());
}

// ICNS: big-endian chunks of a four-letter type and PNG data; the "@2x" types are for Retina screens.
(string Type, int Size)[] icnsImages =
[
    ("icp4", 16), ("icp5", 32), ("icp6", 64), ("ic07", 128), ("ic08", 256), ("ic09", 512), ("ic10", 1024),
    ("ic11", 32), ("ic12", 64), ("ic13", 256), ("ic14", 512),
];
using (var chunks = new MemoryStream())
{
    Span<byte> length = stackalloc byte[4];
    foreach (var (type, size) in icnsImages)
    {
        var png = Png(size);
        chunks.Write(System.Text.Encoding.ASCII.GetBytes(type));
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)(8 + png.Length));
        chunks.Write(length);
        chunks.Write(png);
    }

    using var icns = new MemoryStream();
    icns.Write("icns"u8);
    Span<byte> total = stackalloc byte[4];
    BinaryPrimitives.WriteUInt32BigEndian(total, (uint)(8 + chunks.Length));
    icns.Write(total);
    chunks.WriteTo(icns);
    File.WriteAllBytes(Path.Combine(assets, "passman.icns"), icns.ToArray());
}

Console.WriteLine($"Icons written to {assets}");

// Renders the 64 x 64 design at any size.
static byte[] Png(int size)
{
    var info = new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
    using var surface = SKSurface.Create(info);
    var canvas = surface.Canvas;
    canvas.Clear(SKColors.Transparent);
    canvas.Scale(size / 64f);

    using var fill = new SKPaint { IsAntialias = true, Color = SKColor.Parse(Navy) };
    canvas.DrawRoundRect(0, 0, 64, 64, 14, 14, fill);

    using var stroke = new SKPaint
    {
        IsAntialias = true,
        Color = SKColor.Parse(Light),
        Style = SKPaintStyle.Stroke,
        StrokeWidth = Stroke,
        StrokeCap = SKStrokeCap.Round,
    };
    using var bowl = SKPath.ParseSvgPathData(Bowl);
    using var key = SKPath.ParseSvgPathData(Key);
    canvas.DrawPath(bowl, stroke);
    canvas.DrawPath(key, stroke);

    using var image = surface.Snapshot();
    using var data = image.Encode(SKEncodedImageFormat.Png, 100);
    return data.ToArray();
}

static string FindRoot()
{
    for (var dir = new DirectoryInfo(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "Passman.slnx")))
        {
            return dir.FullName;
        }
    }

    throw new DirectoryNotFoundException("Run this from inside the Passman repository.");
}
