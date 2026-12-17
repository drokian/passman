using Passman.Core.Model;
using Passman.Core.Storage;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// The page texts depend on the UI language, which other tests change: run with them, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class VaultClipboardTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private readonly TempFolder _folder = new();
    private readonly FakeNavigator _navigator = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly ManualDelay _delay = new();
    private readonly ClipboardGuard _guard;
    private readonly UnlockedVault _vault;

    public VaultClipboardTests()
    {
        UiLanguage.Apply(UiLanguage.English);
        _guard = new ClipboardGuard(_clipboard, _delay.Wait);
        _vault = VaultService.Create(_folder.File("vault.passman"), Password);
        var now = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
        _vault.Content.Projects.Add(new Project
        {
            Id = Guid.NewGuid(),
            Name = "my-web-app",
            Entries =
            [
                new Entry
                {
                    Id = Guid.NewGuid(),
                    Kind = EntryKind.Login,
                    Title = "Database",
                    Username = "app_user",
                    Secret = "s3cr3t",
                    Url = "db.example.test",
                    CreatedUtc = now,
                    ModifiedUtc = now,
                },
            ],
        });
    }

    public void Dispose()
    {
        _vault.Dispose();
        _navigator.Dispose();
        _folder.Dispose();
    }

    // The page with the only entry selected.
    private VaultViewModel Page()
    {
        var page = new VaultViewModel(_navigator, new FakeFileDialogs(), _guard, _vault);
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];
        return page;
    }

    [Fact]
    public async Task CopySecret_CopiesTheValueEvenWhileItIsHidden()
    {
        var page = Page();
        Assert.False(page.SelectedEntry!.IsSecretRevealed);

        await page.CopySecretCommand.ExecuteAsync(null);

        Assert.Equal("s3cr3t", _clipboard.Text);
        Assert.Equal("Copied. Passman clears the clipboard in 30 seconds.", page.ClipboardMessage);
        Assert.True(page.ShowClipboardNote);
    }

    [Fact]
    public async Task CopyUsernameAndUrl_CopyTheirValues()
    {
        var page = Page();

        await page.CopyUsernameCommand.ExecuteAsync(null);
        Assert.Equal("app_user", _clipboard.Text);

        await page.CopyUrlCommand.ExecuteAsync(null);
        Assert.Equal("db.example.test", _clipboard.Text);
    }

    [Fact]
    public async Task Copy_ClearsAfterTheTimeSetInTheVault()
    {
        _vault.Content.Settings.ClipboardClearSeconds = 12;
        var page = Page();

        await page.CopySecretCommand.ExecuteAsync(null);

        Assert.Equal([TimeSpan.FromSeconds(12)], _delay.Requested);
        Assert.Equal("Copied. Passman clears the clipboard in 12 seconds.", page.ClipboardMessage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Copy_WithAnInvalidStoredTime_UsesTheDefault(int seconds)
    {
        _vault.Content.Settings.ClipboardClearSeconds = seconds;
        var page = Page();

        await page.CopySecretCommand.ExecuteAsync(null);

        Assert.Equal([TimeSpan.FromSeconds(VaultSettings.DefaultClipboardClearSeconds)], _delay.Requested);
    }

    [Fact]
    public async Task Copy_WhenTheClipboardIsBusy_SaysSo()
    {
        var page = Page();
        _clipboard.Fail = true;

        await page.CopySecretCommand.ExecuteAsync(null);

        Assert.StartsWith("Could not copy", page.ClipboardMessage, StringComparison.Ordinal);
        Assert.False(page.ShowClipboardNote);
    }

    [Fact]
    public async Task Timer_ClearsTheClipboard_AndThePageSaysSo()
    {
        var page = Page();
        await page.CopySecretCommand.ExecuteAsync(null);
        var cleared = new TaskCompletionSource();
        _guard.Cleared += (_, _) => cleared.TrySetResult();

        _delay.Elapse();
        await cleared.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Null(_clipboard.Text);
        Assert.Equal("Clipboard cleared.", page.ClipboardMessage);
        Assert.False(page.ShowClipboardNote);
    }

    [Fact]
    public async Task Lock_ClearsTheClipboard()
    {
        var page = Page();
        await page.CopySecretCommand.ExecuteAsync(null);

        page.LockCommand.Execute(null);
        page.Dispose(); // the main window disposes the page it leaves

        Assert.Null(_clipboard.Text);
        Assert.False(_guard.HoldsCopy);
        Assert.True(_vault.IsLocked);
    }

    [Fact]
    public async Task Lock_LeavesSomethingElseTheUserCopied()
    {
        var page = Page();
        await page.CopySecretCommand.ExecuteAsync(null);
        _clipboard.CopyFromAnotherProgram("shopping list");

        page.Dispose();

        Assert.Equal("shopping list", _clipboard.Text);
    }

    [Fact]
    public async Task MainWindow_ClearsTheClipboardBeforeClosing()
    {
        using var window = new MainWindowViewModel(new FakeFileDialogs(), _guard);
        window.ShowVault(_vault);
        var page = Assert.IsType<VaultViewModel>(window.CurrentPage);
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];
        await page.CopySecretCommand.ExecuteAsync(null);
        Assert.True(window.HoldsClipboardCopy);

        await window.ClearClipboardAsync();

        Assert.False(window.HoldsClipboardCopy);
        Assert.Null(_clipboard.Text);
    }
}
