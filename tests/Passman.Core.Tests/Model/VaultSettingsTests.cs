using Passman.Core.Model;

namespace Passman.Core.Tests.Model;

public class VaultSettingsTests
{
    [Fact]
    public void Defaults_AreInsideTheirRanges()
    {
        Assert.True(VaultSettings.IsValidAutoLockMinutes(VaultSettings.DefaultAutoLockMinutes));
        Assert.True(VaultSettings.IsValidClipboardClearSeconds(VaultSettings.DefaultClipboardClearSeconds));
    }

    [Theory]
    [InlineData(int.MinValue, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    [InlineData(int.MaxValue, false)]
    public void IsValidAutoLockMinutes_AcceptsOneToSixty(int minutes, bool valid) =>
        Assert.Equal(valid, VaultSettings.IsValidAutoLockMinutes(minutes));

    [Theory]
    [InlineData(int.MinValue, false)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(300, true)]
    [InlineData(301, false)]
    [InlineData(int.MaxValue, false)]
    public void IsValidClipboardClearSeconds_AcceptsFiveToThreeHundred(int seconds, bool valid) =>
        Assert.Equal(valid, VaultSettings.IsValidClipboardClearSeconds(seconds));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(60, 60)]
    [InlineData(0, VaultSettings.DefaultAutoLockMinutes)]
    [InlineData(-5, VaultSettings.DefaultAutoLockMinutes)]
    [InlineData(61, VaultSettings.DefaultAutoLockMinutes)]
    public void AutoLockMinutesOrDefault_FallsBackForValuesOutsideTheRange(int stored, int used) =>
        Assert.Equal(used, new VaultSettings { AutoLockMinutes = stored }.AutoLockMinutesOrDefault());

    [Theory]
    [InlineData(5, 5)]
    [InlineData(300, 300)]
    [InlineData(4, VaultSettings.DefaultClipboardClearSeconds)]
    [InlineData(0, VaultSettings.DefaultClipboardClearSeconds)]
    [InlineData(301, VaultSettings.DefaultClipboardClearSeconds)]
    public void ClipboardClearSecondsOrDefault_FallsBackForValuesOutsideTheRange(int stored, int used) =>
        Assert.Equal(used, new VaultSettings { ClipboardClearSeconds = stored }.ClipboardClearSecondsOrDefault());

    [Fact]
    public void VaultWithSettingsOutsideTheRanges_StillOpens()
    {
        var json = """
            {"schemaVersion":1,"createdUtc":"2026-12-13T16:00:00Z","settings":{"autoLockMinutes":0,"clipboardClearSeconds":100000},"projects":[]}
            """u8.ToArray();

        var vault = VaultPayload.Deserialize(json);

        Assert.Equal(VaultSettings.DefaultAutoLockMinutes, vault.Settings.AutoLockMinutesOrDefault());
        Assert.Equal(VaultSettings.DefaultClipboardClearSeconds, vault.Settings.ClipboardClearSecondsOrDefault());
    }
}
