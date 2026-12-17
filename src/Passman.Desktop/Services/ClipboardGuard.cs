using System.Security.Cryptography;
using System.Text;

namespace Passman.Desktop.Services;

/// <summary>
/// Copies values from the vault to the clipboard and removes them again: after a delay, when
/// the vault locks, and when the app closes (security design, section 9).
/// </summary>
/// <remarks>
/// <para>
/// The clipboard is cleared only if it still holds Passman's copy, so a value the user copied
/// from another program in the meantime is never deleted. "Still Passman's copy" means either the
/// exact clipboard item Passman put there, or text that is the same as the copied value. The
/// second test also covers platforms that cannot tell who owns the clipboard; clearing an equal
/// value copied elsewhere does no harm, because it is the same secret.
/// </para>
/// <para>
/// To compare text, the guard keeps a SHA-256 hash of the copied value instead of the value
/// itself, and compares hashes with <see cref="CryptographicOperations.FixedTimeEquals"/>.
/// The secret is already in memory while the vault is open; the guard adds no copy of its own.
/// </para>
/// <para>
/// One guard serves the whole app, because the clipboard outlives any single page. Its methods
/// are called on the UI thread, which is where Avalonia's clipboard must be used.
/// </para>
/// </remarks>
public sealed class ClipboardGuard
{
    private readonly IClipboardService _clipboard;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    // Hash of the value last copied, while it may still be on the clipboard.
    private byte[]? _copiedHash;
    private CancellationTokenSource? _pendingClear;

    // Counts copies. A clear that waits for the clipboard while the user copies again must not
    // remove the new copy, so it gives up when the count has changed in the meantime.
    private int _generation;

    /// <summary>Creates the guard.</summary>
    /// <param name="clipboard">The clipboard.</param>
    /// <param name="delay">Waits before the automatic clear; tests replace it. Default: <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.</param>
    public ClipboardGuard(IClipboardService clipboard, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _clipboard = clipboard;
        _delay = delay ?? Task.Delay;
    }

    /// <summary>
    /// Raised after the guard stopped looking after a copy. The argument says whether the
    /// copy was still on the clipboard and was removed.
    /// </summary>
    public event EventHandler<bool>? Cleared;

    /// <summary>Whether a copied value may still be on the clipboard.</summary>
    public bool HoldsCopy => _copiedHash is not null;

    /// <summary>
    /// Copies <paramref name="value"/> and clears it again after <paramref name="clearAfter"/>,
    /// replacing any earlier copy and its timer.
    /// </summary>
    /// <param name="value">The value to copy.</param>
    /// <param name="clearAfter">How long the value may stay on the clipboard.</param>
    /// <returns>Whether the value was copied. On failure the clipboard could not be used.</returns>
    public async Task<bool> CopyAsync(string value, TimeSpan clearAfter)
    {
        try
        {
            await _clipboard.SetConfidentialTextAsync(value);
        }
        catch (Exception ex) when (IsClipboardFailure(ex))
        {
            return false; // An earlier copy, if any, keeps its timer.
        }

        CancelPendingClear();
        Forget();
        _generation++;
        _copiedHash = Hash(value);
        var pending = new CancellationTokenSource();
        _pendingClear = pending;
        _ = ClearLaterAsync(clearAfter, pending.Token);
        return true;
    }

    /// <summary>
    /// Clears the clipboard now if it still holds the copied value. Never throws; if the
    /// clipboard cannot be used, there is nothing more Passman can do.
    /// </summary>
    /// <returns>A task that completes when the clipboard has been checked.</returns>
    public async Task ClearAsync()
    {
        CancelPendingClear();
        var hash = _copiedHash;
        if (hash is null)
        {
            return;
        }

        _copiedHash = null;
        var generation = _generation;
        var removed = false;
        try
        {
            if (await IsStillOursAsync(hash) && generation == _generation)
            {
                await _clipboard.ClearAsync();
                removed = true;
            }
        }
        catch (Exception ex) when (IsClipboardFailure(ex))
        {
            // Another program holds the clipboard; the copy may stay there.
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
        }

        if (generation == _generation)
        {
            Cleared?.Invoke(this, removed);
        }
    }

    private async Task ClearLaterAsync(TimeSpan after, CancellationToken cancellation)
    {
        try
        {
            await _delay(after, cancellation);
        }
        catch (OperationCanceledException)
        {
            return; // A newer copy, or a clear that already happened, replaced this timer.
        }

        if (!cancellation.IsCancellationRequested)
        {
            await ClearAsync();
        }
    }

    private async Task<bool> IsStillOursAsync(byte[] hash)
    {
        if (await _clipboard.HoldsLastCopyAsync())
        {
            return true;
        }

        var text = await _clipboard.TryGetTextAsync();
        return text is not null && CryptographicOperations.FixedTimeEquals(Hash(text), hash);
    }

    private void CancelPendingClear()
    {
        _pendingClear?.Cancel();
        _pendingClear?.Dispose();
        _pendingClear = null;
    }

    private void Forget()
    {
        if (_copiedHash is { } old)
        {
            CryptographicOperations.ZeroMemory(old);
        }

        _copiedHash = null;
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    // The clipboard belongs to the whole desktop: another program may hold it open (Windows
    // gives up after a few retries) or the platform may refuse a request. Such failures must
    // not crash the app or lose the open vault, so they are caught here; programming errors
    // and out-of-memory conditions are not.
    private static bool IsClipboardFailure(Exception ex) =>
        ex is not (OutOfMemoryException or NullReferenceException or ArgumentException);
}
