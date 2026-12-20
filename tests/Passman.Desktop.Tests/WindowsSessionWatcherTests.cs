using Passman.Desktop.Services;

namespace Passman.Desktop.Tests;

public class WindowsSessionWatcherTests
{
#pragma warning disable CA1416 // MeansLock only compares numbers, so it runs on every system.
    [Theory]
    [InlineData(0x02B1, 0x7, true)] // session locked
    [InlineData(0x02B1, 0x2, true)] // switched to another user
    [InlineData(0x02B1, 0x4, true)] // remote desktop closed
    [InlineData(0x0218, 0x4, true)] // going to sleep
    [InlineData(0x0218, 0x12, true)] // woke up
    [InlineData(0x02B1, 0x8, false)] // session unlocked
    [InlineData(0x02B1, 0x1, false)] // session connected
    [InlineData(0x0218, 0xA, false)] // power status changed, for example unplugged
    [InlineData(0x0100, 0x7, false)] // another message with the same parameter
    public void MeansLock_OnlyWhenTheUserLeavesOrTheComputerSleeps(uint message, int wParam, bool expected) =>
        Assert.Equal(expected, WindowsSessionWatcher.MeansLock(message, wParam));
#pragma warning restore CA1416
}
