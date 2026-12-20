using Passman.Desktop.Services;

namespace Passman.Desktop.Tests;

public sealed class ClipboardGuardTests
{
    private static readonly TimeSpan ThirtySeconds = TimeSpan.FromSeconds(30);

    private readonly FakeClipboard _clipboard = new();
    private readonly ManualDelay _delay = new();
    private readonly ClipboardGuard _guard;

    public ClipboardGuardTests() => _guard = new ClipboardGuard(_clipboard, _delay.Wait);

    // Waits for the automatic clear, which runs after the delay without being awaited by anyone.
    private async Task<bool> ElapseAndWaitForClear()
    {
        var cleared = new TaskCompletionSource<bool>();
        _guard.Cleared += (_, removed) => cleared.TrySetResult(removed);
        _delay.Elapse();
        return await cleared.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Copy_PutsTheValueOnTheClipboardAndStartsTheTimer()
    {
        Assert.True(await _guard.CopyAsync("s3cr3t", ThirtySeconds));

        Assert.Equal("s3cr3t", _clipboard.Text);
        Assert.True(_guard.HoldsCopy);
        Assert.Equal([ThirtySeconds], _delay.Requested);
    }

    [Fact]
    public async Task Timer_ClearsTheClipboard_WhenItStillHoldsTheCopy()
    {
        await _guard.CopyAsync("s3cr3t", ThirtySeconds);

        Assert.True(await ElapseAndWaitForClear());

        Assert.Null(_clipboard.Text);
        Assert.False(_guard.HoldsCopy);
    }

    [Fact]
    public async Task Timer_LeavesSomethingElseTheUserCopied()
    {
        await _guard.CopyAsync("s3cr3t", ThirtySeconds);
        _clipboard.CopyFromAnotherProgram("shopping list");

        Assert.False(await ElapseAndWaitForClear());

        Assert.Equal("shopping list", _clipboard.Text);
        Assert.Equal(0, _clipboard.ClearCount);
        Assert.False(_guard.HoldsCopy);
    }

    [Fact]
    public async Task Timer_ClearsTheSameText_WhenThePlatformCannotTellWhoCopiedIt()
    {
        _clipboard.CannotTellOwner = true;
        await _guard.CopyAsync("s3cr3t", ThirtySeconds);

        Assert.True(await ElapseAndWaitForClear());

        Assert.Null(_clipboard.Text);
    }

    [Fact]
    public async Task Timer_LeavesOtherText_WhenThePlatformCannotTellWhoCopiedIt()
    {
        _clipboard.CannotTellOwner = true;
        await _guard.CopyAsync("s3cr3t", ThirtySeconds);
        _clipboard.CopyFromAnotherProgram("s3cr3T");

        Assert.False(await ElapseAndWaitForClear());

        Assert.Equal("s3cr3T", _clipboard.Text);
    }

    [Fact]
    public async Task NewCopy_ReplacesTheEarlierTimer()
    {
        await _guard.CopyAsync("first", ThirtySeconds);
        await _guard.CopyAsync("second", TimeSpan.FromSeconds(10));

        Assert.True(await ElapseAndWaitForClear());

        // Only the second timer cleared; the first was cancelled, so there was one clear in all.
        Assert.Equal(1, _clipboard.ClearCount);
        Assert.Null(_clipboard.Text);
    }

    [Fact]
    public async Task Clear_ThatWaitsForTheClipboard_KeepsACopyMadeMeanwhile()
    {
        await _guard.CopyAsync("first", ThirtySeconds);
        var reported = false;
        _guard.Cleared += (_, _) => reported = true;
        var gate = new TaskCompletionSource();
        _clipboard.OwnerCheckGate = gate;

        var clearing = _guard.ClearAsync(); // waits at the ownership check
        _clipboard.OwnerCheckGate = null;
        await _guard.CopyAsync("second", ThirtySeconds);
        gate.SetResult();
        await clearing.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("second", _clipboard.Text);
        Assert.True(_guard.HoldsCopy);
        Assert.False(reported);
    }

    [Fact]
    public async Task ClearNow_RemovesTheCopyAndStopsTheTimer()
    {
        await _guard.CopyAsync("s3cr3t", ThirtySeconds);

        await _guard.ClearAsync();
        _delay.Elapse();

        Assert.Null(_clipboard.Text);
        Assert.Equal(1, _clipboard.ClearCount);
        Assert.False(_guard.HoldsCopy);
    }

    [Fact]
    public async Task ClearNow_WithNothingCopied_LeavesTheClipboardAlone()
    {
        _clipboard.CopyFromAnotherProgram("shopping list");

        await _guard.ClearAsync();

        Assert.Equal("shopping list", _clipboard.Text);
        Assert.Equal(0, _clipboard.ClearCount);
    }

    [Fact]
    public async Task Copy_ReportsAFailure_AndKeepsNoCopy()
    {
        _clipboard.Fail = true;

        Assert.False(await _guard.CopyAsync("s3cr3t", ThirtySeconds));

        Assert.False(_guard.HoldsCopy);
        Assert.Empty(_delay.Requested);
    }

    [Fact]
    public async Task ClearNow_SwallowsAClipboardFailure()
    {
        await _guard.CopyAsync("s3cr3t", ThirtySeconds);
        _clipboard.Fail = true;

        await _guard.ClearAsync(); // must not throw: it runs when the vault locks and the app closes

        Assert.False(_guard.HoldsCopy);
    }
}
