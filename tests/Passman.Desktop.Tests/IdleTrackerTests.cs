using Passman.Desktop.Services;

namespace Passman.Desktop.Tests;

public sealed class IdleTrackerTests
{
    private static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);

    private readonly FakeTime _time = new();
    private readonly IdleTracker _tracker;

    public IdleTrackerTests() => _tracker = new IdleTracker(_time);

    [Fact]
    public void IsIdle_OnlyAfterThePeriod()
    {
        _time.Advance(FiveMinutes - TimeSpan.FromSeconds(1));
        Assert.False(_tracker.IsIdleFor(FiveMinutes));

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(_tracker.IsIdleFor(FiveMinutes));
    }

    [Fact]
    public void Activity_StartsThePeriodAgain()
    {
        _time.Advance(TimeSpan.FromMinutes(4));
        _tracker.RecordActivity();
        _time.Advance(TimeSpan.FromMinutes(4));

        Assert.False(_tracker.IsIdleFor(FiveMinutes));
    }

    [Fact]
    public void Sleep_CountsAsIdleTime_EvenIfTheMonotonicClockStopped()
    {
        _time.Sleep(TimeSpan.FromHours(1));

        Assert.True(_tracker.IsIdleFor(FiveMinutes));
    }

    [Fact]
    public void SettingTheClockBack_DoesNotKeepTheVaultOpen()
    {
        _time.SetWallClock(TimeSpan.FromHours(-1));
        _time.Advance(FiveMinutes);

        Assert.True(_tracker.IsIdleFor(FiveMinutes));
    }
}
