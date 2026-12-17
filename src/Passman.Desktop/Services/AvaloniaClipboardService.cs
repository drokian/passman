using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;

namespace Passman.Desktop.Services;

/// <summary>The clipboard through Avalonia, attached to a window.</summary>
/// <param name="owner">The window whose clipboard is used.</param>
/// <remarks>
/// <para>
/// Copied values carry extra clipboard formats that ask clipboard history and clipboard managers
/// to skip them. These are conventions, not guarantees: a program that ignores them can still
/// keep a copy, which is why the app tells users so.
/// </para>
/// <list type="bullet">
/// <item><description>
/// Windows: <c>ExcludeClipboardContentFromMonitorProcessing</c> (any data),
/// <c>CanIncludeInClipboardHistory</c> and <c>CanUploadToCloudClipboard</c> (a DWORD 0) keep
/// the value out of clipboard history (Win+V) and the cloud clipboard
/// (learn.microsoft.com, "Clipboard Formats", section "Cloud Clipboard and Clipboard History Formats").
/// </description></item>
/// <item><description>
/// macOS: <c>org.nspasteboard.ConcealedType</c> marks the value as confidential for
/// clipboard managers that follow nspasteboard.org. Its presence is the signal; the content does not matter.
/// </description></item>
/// <item><description>
/// Linux: <c>x-kde-passwordManagerHint</c> with the value <c>secret</c> keeps it out of
/// KDE's clipboard history (Klipper compares the value to exactly <c>secret</c>).
/// </description></item>
/// </list>
/// <para>
/// Each mark is added only on its own platform: the names mean nothing elsewhere, and macOS
/// expects type identifiers in a different form.
/// </para>
/// <para>
/// The copy is never "flushed" to the clipboard (<see cref="IClipboard.FlushAsync"/>), so on
/// Windows it does not outlive the app by design.
/// </para>
/// </remarks>
internal sealed class AvaloniaClipboardService(TopLevel owner) : IClipboardService
{
    private static readonly byte[] WindowsMarker = new byte[4]; // a DWORD with the value 0

    // "secret": the value Klipper expects; on macOS any content will do, so the same bytes are used.
    private static readonly byte[] SecretMarker = Encoding.ASCII.GetBytes("secret");

    // The exact object last put on the clipboard. Avalonia returns this same instance from
    // TryGetInProcessDataAsync only while it is still on the clipboard.
    private IAsyncDataTransfer? _lastCopy;

    private IClipboard Clipboard =>
        owner.Clipboard ?? throw new InvalidOperationException("The window has no clipboard.");

    /// <inheritdoc />
    public async Task SetConfidentialTextAsync(string text)
    {
        var item = DataTransferItem.CreateText(text);
        if (OperatingSystem.IsWindows())
        {
            item.Set(DataFormat.CreateBytesPlatformFormat("ExcludeClipboardContentFromMonitorProcessing"), WindowsMarker);
            item.Set(DataFormat.CreateBytesPlatformFormat("CanIncludeInClipboardHistory"), WindowsMarker);
            item.Set(DataFormat.CreateBytesPlatformFormat("CanUploadToCloudClipboard"), WindowsMarker);
        }
        else if (OperatingSystem.IsMacOS())
        {
            item.Set(DataFormat.CreateBytesPlatformFormat("org.nspasteboard.ConcealedType"), SecretMarker);
        }
        else if (OperatingSystem.IsLinux())
        {
            item.Set(DataFormat.CreateBytesPlatformFormat("x-kde-passwordManagerHint"), SecretMarker);
        }

        var transfer = new DataTransfer();
        transfer.Add(item);
        await Clipboard.SetDataAsync(transfer);
        _lastCopy = transfer;
    }

    /// <inheritdoc />
    public async Task<bool> HoldsLastCopyAsync()
    {
        if (_lastCopy is null)
        {
            return false;
        }

        // Supported on Windows, macOS and X11; returns null once another program has copied something.
        var current = await Clipboard.TryGetInProcessDataAsync();
        return ReferenceEquals(current, _lastCopy);
    }

    /// <inheritdoc />
    public Task<string?> TryGetTextAsync() => Clipboard.TryGetTextAsync();

    /// <inheritdoc />
    public async Task ClearAsync()
    {
        await Clipboard.ClearAsync();
        _lastCopy = null;
    }
}
