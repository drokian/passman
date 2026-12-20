using Passman.Core.Model;
using Passman.Core.Storage;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// The page texts depend on the UI language, which other tests change: run with them, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class CustomFieldTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private readonly TempFolder _folder = new();
    private readonly FakeNavigator _navigator = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly ManualDelay _delay = new();
    private readonly UnlockedVault _vault;

    public CustomFieldTests()
    {
        UiLanguage.Apply(UiLanguage.English);
        _vault = VaultService.Create(VaultPath, Password);
        _vault.Content.Projects.Add(new Project
        {
            Id = Guid.NewGuid(),
            Name = "my-web-app",
            Entries = [Entry()],
        });
        _vault.Save();
    }

    private string VaultPath => _folder.File("vault.passman");

    public void Dispose()
    {
        _vault.Dispose();
        _navigator.Dispose();
        _folder.Dispose();
    }

    private static Entry Entry(string secret = "s3cr3t") => new()
    {
        Id = Guid.NewGuid(),
        Kind = EntryKind.Login,
        Title = "Database",
        Secret = secret,
        Fields = [new CustomField { Name = "Port", Value = "5432" }, new CustomField { Name = "PIN", Value = "1234", IsSecret = true }],
        CreatedUtc = DateTime.UnixEpoch,
        ModifiedUtc = DateTime.UnixEpoch,
    };

    private static EntryEditorViewModel Form(Entry? entry = null) => new(entry, _ => { }, () => { });

    private static EntryItemViewModel Item(Entry entry) =>
        new(entry, new Project { Id = Guid.NewGuid(), Name = "p" }, showProjectName: false);

    // The page with the only entry selected.
    private VaultViewModel Page()
    {
        var page = new VaultViewModel(_navigator, new FakeFileDialogs(), new ClipboardGuard(_clipboard, _delay.Wait), _vault);
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];
        return page;
    }

    private (string Name, string Value, bool IsSecret)[] StoredFields()
    {
        Assert.True(VaultService.TryOpen(VaultPath, Password, out var vault));
        using var opened = vault;
        return [.. opened!.Content.Projects[0].Entries[0].Fields.Select(f => (f.Name, f.Value, f.IsSecret))];
    }

    // ----- The form -----

    [Fact]
    public void AddChangeAndRemove_AreSavedToTheFile()
    {
        var page = Page();
        page.EditEntryCommand.Execute(null);
        var form = page.EntryEditor!;

        form.Fields[1].RemoveCommand.Execute(null);
        form.Fields[0].Value = "5433";
        form.AddFieldCommand.Execute(null);
        form.Fields[1].Name = "  Token ";
        form.Fields[1].Value = " spaces stay ";
        form.SaveCommand.Execute(null);

        Assert.Equal([("Port", "5433", false), ("Token", " spaces stay ", true)], StoredFields());
        Assert.Equal(["Port", "Token"], page.SelectedEntry!.Fields.Select(f => f.Name));
    }

    [Fact]
    public void Cancel_LeavesTheFieldsAndTheFileUnchanged()
    {
        var page = Page();
        var before = File.ReadAllBytes(VaultPath);
        page.EditEntryCommand.Execute(null);
        var form = page.EntryEditor!;

        form.Fields[0].Value = "changed";
        form.Fields[1].IsSecret = false;
        form.Fields[1].RemoveCommand.Execute(null);
        form.AddFieldCommand.Execute(null);
        form.CancelCommand.Execute(null);

        Assert.Equal(
            [("Port", "5432", false), ("PIN", "1234", true)],
            page.Entries[0].Model.Fields.Select(f => (f.Name, f.Value, f.IsSecret)));
        Assert.Equal(before, File.ReadAllBytes(VaultPath));
    }

    [Fact]
    public void NewEntry_CanHaveFields()
    {
        var form = Form();
        form.Title = "Server";
        form.AddFieldCommand.Execute(null);
        form.Fields[0].Name = "Port";
        form.Fields[0].Value = "22";
        form.Fields[0].IsSecret = false;

        var field = Assert.Single(form.CreateEntry(DateTime.UnixEpoch).Fields);

        Assert.Equal(("Port", "22", false), (field.Name, field.Value, field.IsSecret));
    }

    [Fact]
    public void AValueWithoutAName_CannotBeSaved()
    {
        var form = Form(Entry());
        var notified = 0;
        form.SaveCommand.CanExecuteChanged += (_, _) => notified++;
        form.AddFieldCommand.Execute(null);
        var field = form.Fields[2];
        Assert.False(field.NameMissing);
        Assert.True(form.SaveCommand.CanExecute(null));

        field.Value = "x";
        field.Name = "  ";
        Assert.True(field.NameMissing);
        Assert.False(form.SaveCommand.CanExecute(null));
        Assert.NotEqual(0, notified);

        // Either way out works: a name, or removing the field.
        field.Name = "Token";
        Assert.True(form.SaveCommand.CanExecute(null));
        field.Name = string.Empty;
        notified = 0;
        field.RemoveCommand.Execute(null);
        Assert.True(form.SaveCommand.CanExecute(null));
        Assert.NotEqual(0, notified);
    }

    [Fact]
    public void AnEmptyRow_IsNotSaved_ButANameAloneIs()
    {
        var entry = Entry();
        var form = Form(entry);
        form.AddFieldCommand.Execute(null);
        form.AddFieldCommand.Execute(null);
        form.Fields[3].Name = "Later";

        form.ApplyTo(entry, DateTime.UnixEpoch);

        Assert.Equal(["Port", "PIN", "Later"], entry.Fields.Select(f => f.Name));
    }

    [Fact]
    public void Form_HidesSecretValuesUntilAskedToShowThem()
    {
        var form = Form(Entry());
        form.AddFieldCommand.Execute(null);

        // A normal field is readable; a secret one and a new one are not.
        Assert.Equal([true, false, false], form.Fields.Select(f => f.IsValueVisible));

        var pin = form.Fields[1];
        pin.IsRevealed = true;
        Assert.True(pin.IsValueVisible);

        // Hiding it again does not bring back the earlier "Show".
        pin.IsSecret = false;
        pin.IsSecret = true;
        Assert.False(pin.IsValueVisible);
    }

    // ----- The details -----

    [Fact]
    public async Task CopyField_CopiesTheRealValueWhileItIsHidden_AndClearsItLater()
    {
        var page = Page();
        var pin = page.SelectedEntry!.Fields[1];
        Assert.Equal(EntryItemViewModel.Mask, pin.Value);

        await page.CopyFieldCommand.ExecuteAsync(pin);

        Assert.Equal("1234", _clipboard.Text);
        Assert.Equal([TimeSpan.FromSeconds(VaultSettings.DefaultClipboardClearSeconds)], _delay.Requested);
        Assert.True(page.ShowClipboardNote);
    }

    [Fact]
    public void Details_OfferShow_WhenOnlyAFieldIsHidden()
    {
        Assert.False(Item(Entry()).ShowFieldsReveal); // the secret has its own "Show" box

        var item = Item(Entry(secret: string.Empty));
        Assert.True(item.ShowFieldsReveal);
        item.IsSecretRevealed = true;
        Assert.Equal("1234", item.Fields[1].Value);

        item.Model.Fields.RemoveAt(1);
        Assert.False(item.ShowFieldsReveal);
    }
}
