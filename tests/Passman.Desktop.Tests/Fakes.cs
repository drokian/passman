using System.Globalization;
using Passman.Core.Storage;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

/// <summary>File dialogs that return preset answers.</summary>
internal sealed class FakeFileDialogs(string? newVaultPath = null, string? existingVaultPath = null, string? saveAsPath = null) : IFileDialogService
{
    public Task<string?> PickNewVaultPathAsync() => Task.FromResult(newVaultPath);

    public Task<string?> PickExistingVaultPathAsync() => Task.FromResult(existingVaultPath);

    public Task<string?> PickSaveAsPathAsync() => Task.FromResult(saveAsPath);
}

/// <summary>Records where a page asked to go.</summary>
internal sealed class FakeNavigator : INavigator, IDisposable
{
    public string? Last { get; private set; }

    public string? Path { get; private set; }

    public UnlockedVault? Vault { get; private set; }

    public void ShowWelcome() => Last = "welcome";

    public void ShowSecurityTips() => Last = "tips";

    public void ShowCreateVault(string path) => (Last, Path) = ("create", path);

    public void ShowUnlockVault(string path) => (Last, Path) = ("unlock", path);

    public void ShowVault(UnlockedVault vault) => (Last, Vault) = ("vault", vault);

    public void CloseWindow() => Last = "close";

    /// <summary>The language a page switched to; the real UI language is left alone.</summary>
    public CultureInfo? Language { get; private set; }

    /// <summary>What <see cref="ChangeLanguage"/> answers: whether the choice was remembered.</summary>
    public bool CanRememberLanguage { get; set; } = true;

    public bool ChangeLanguage(CultureInfo language)
    {
        Language = language;
        return CanRememberLanguage;
    }

    public void Dispose() => Vault?.Dispose();
}

/// <summary>A temporary folder, deleted afterwards.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("passman-desktop-tests-").FullName;

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Leftovers in the temp folder are harmless.
        }
    }
}

/// <summary>
/// A clipboard in memory. It remembers whether its text came from Passman, like the exact-item
/// check of the real clipboard, and can be told to fail like a clipboard another program holds open.
/// </summary>
internal sealed class FakeClipboard : IClipboardService
{
    private bool _holdsLastCopy;

    public string? Text { get; private set; }

    /// <summary>Whether every call throws, as when another program holds the clipboard open.</summary>
    public bool Fail { get; set; }

    /// <summary>Whether the platform cannot tell who put the data there.</summary>
    public bool CannotTellOwner { get; set; }

    public int ClearCount { get; private set; }

    public Task SetConfidentialTextAsync(string text)
    {
        ThrowIfFailing();
        (Text, _holdsLastCopy) = (text, true);
        return Task.CompletedTask;
    }

    /// <summary>When set, the ownership check waits for it, like a clipboard that is slow to open.</summary>
    public TaskCompletionSource? OwnerCheckGate { get; set; }

    public async Task<bool> HoldsLastCopyAsync()
    {
        ThrowIfFailing();
        if (OwnerCheckGate is { } gate)
        {
            await gate.Task;
        }

        return _holdsLastCopy && !CannotTellOwner;
    }

    public Task<string?> TryGetTextAsync()
    {
        ThrowIfFailing();
        return Task.FromResult(Text);
    }

    public Task ClearAsync()
    {
        ThrowIfFailing();
        (Text, _holdsLastCopy) = (null, false);
        ClearCount++;
        return Task.CompletedTask;
    }

    /// <summary>The user copies something in another program.</summary>
    public void CopyFromAnotherProgram(string text) => (Text, _holdsLastCopy) = (text, false);

    private void ThrowIfFailing()
    {
        if (Fail)
        {
            throw new TimeoutException("Timeout opening clipboard.");
        }
    }
}

/// <summary>A delay that ends only when the test says so.</summary>
internal sealed class ManualDelay
{
    private readonly List<(TimeSpan After, TaskCompletionSource Done)> _waits = [];

    /// <summary>The delays asked for, in order.</summary>
    public IReadOnlyList<TimeSpan> Requested => [.. _waits.Select(w => w.After)];

    public Task Wait(TimeSpan after, CancellationToken cancellation)
    {
        var done = new TaskCompletionSource();
        cancellation.Register(() => done.TrySetCanceled(cancellation));
        _waits.Add((after, done));
        return done.Task;
    }

    /// <summary>Ends every delay that has not been cancelled.</summary>
    public void Elapse()
    {
        foreach (var wait in _waits)
        {
            wait.Done.TrySetResult();
        }
    }
}

/// <summary>Clocks that move only when the test says so; the two clocks can move separately.</summary>
internal sealed class FakeTime : TimeProvider
{
    private DateTimeOffset _utcNow = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);
    private long _timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public override long GetTimestamp() => _timestamp;

    /// <summary>Time passes normally: both clocks move.</summary>
    public void Advance(TimeSpan by)
    {
        _utcNow += by;
        _timestamp += by.Ticks;
    }

    /// <summary>The computer sleeps: on some systems only the wall clock moves.</summary>
    public void Sleep(TimeSpan by) => _utcNow += by;

    /// <summary>Someone sets the computer's clock; the monotonic clock is not affected.</summary>
    public void SetWallClock(TimeSpan by) => _utcNow += by;
}
