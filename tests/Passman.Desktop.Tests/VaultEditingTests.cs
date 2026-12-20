using Passman.Core.Model;
using Passman.Core.Storage;
using Passman.Desktop.Services;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

// The page texts depend on the UI language, which other tests change: run with them, one at a time.
[Collection(UiLanguageTests.Name)]
public sealed class VaultEditingTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private readonly TempFolder _folder = new();
    private readonly FakeNavigator _navigator = new();
    private readonly List<UnlockedVault> _open = [];

    public VaultEditingTests() => UiLanguage.Apply(UiLanguage.English);

    public void Dispose()
    {
        foreach (var vault in _open)
        {
            vault.Dispose();
        }

        _navigator.Dispose();
        _folder.Dispose();
    }

    private string VaultPath => _folder.File("vault.passman");

    private UnlockedVault CreateVault()
    {
        var vault = VaultService.Create(VaultPath, Password);
        _open.Add(vault);
        return vault;
    }

    private UnlockedVault Open(string? path = null)
    {
        Assert.True(VaultService.TryOpen(path ?? VaultPath, Password, out var vault));
        _open.Add(vault!);
        return vault!;
    }

    private VaultViewModel Page(UnlockedVault vault, string? saveAsPath = null) =>
        new(_navigator, new FakeFileDialogs(saveAsPath: saveAsPath), new ClipboardGuard(new FakeClipboard()), vault);

    private static void AddProject(VaultViewModel page, string name)
    {
        page.NewProjectCommand.Execute(null);
        page.ProjectEditor!.Name = name;
        page.ProjectEditor.SaveCommand.Execute(null);
    }

    private static void AddEntry(VaultViewModel page, string title, string secret = "s3cr3t")
    {
        page.NewEntryCommand.Execute(null);
        page.EntryEditor!.Title = title;
        page.EntryEditor.Secret = secret;
        page.EntryEditor.SaveCommand.Execute(null);
    }

    // A vault with one project holding one login that has a secret custom field.
    private UnlockedVault CreateVaultWithEntry()
    {
        var vault = CreateVault();
        var now = new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);
        vault.Content.Projects.Add(new Project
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
                    Fields = [new CustomField { Name = "Port", Value = "5432" }, new CustomField { Name = "PIN", Value = "1234", IsSecret = true }],
                    CreatedUtc = now,
                    ModifiedUtc = now,
                },
            ],
        });
        vault.Save();
        return vault;
    }

    // ----- Projects -----

    [Fact]
    public void NewProject_IsSavedToTheFileAndSelected()
    {
        var page = Page(CreateVault());

        AddProject(page, "  my-web-app  ");

        Assert.Null(page.ProjectEditor);
        Assert.True(page.IsIdle);
        Assert.Equal("my-web-app", page.SelectedProject!.Name);
        Assert.False(page.HasUnsavedChanges);
        Assert.Equal("my-web-app", Assert.Single(Open().Content.Projects).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ProjectEditor_WithoutAName_CannotSave(string name)
    {
        var page = Page(CreateVault());
        page.NewProjectCommand.Execute(null);

        page.ProjectEditor!.Name = name;

        Assert.True(page.ProjectEditor.NameMissing);
        Assert.False(page.ProjectEditor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void Projects_AreSortedByName()
    {
        var page = Page(CreateVault());

        AddProject(page, "beta");
        AddProject(page, "Alpha");
        AddProject(page, "gamma");

        Assert.Equal(["Alpha", "beta", "gamma"], page.Projects.Select(p => p.Name));
    }

    [Fact]
    public void EditProject_Cancel_ChangesNothing()
    {
        var page = Page(CreateVaultWithEntry());
        var before = File.ReadAllBytes(VaultPath);
        page.SelectedProject = page.Projects[0];

        page.EditProjectCommand.Execute(null);
        page.ProjectEditor!.Name = "renamed";
        page.ProjectEditor.CancelCommand.Execute(null);

        Assert.Null(page.ProjectEditor);
        Assert.Equal("my-web-app", page.Projects[0].Name);
        Assert.Equal(before, File.ReadAllBytes(VaultPath));
    }

    [Fact]
    public void EditProject_Save_RenamesItInTheFile()
    {
        var page = Page(CreateVaultWithEntry());
        page.SelectedProject = page.Projects[0];

        page.EditProjectCommand.Execute(null);
        page.ProjectEditor!.Name = "renamed";
        page.ProjectEditor.Description = "Production secrets";
        page.ProjectEditor.SaveCommand.Execute(null);

        var project = Assert.Single(Open().Content.Projects);
        Assert.Equal(("renamed", "Production secrets"), (project.Name, project.Description));
        Assert.Single(project.Entries);
    }

    [Fact]
    public void DeleteProject_AsksFirst_ThenRemovesItAndItsEntries()
    {
        var page = Page(CreateVaultWithEntry());
        page.SelectedProject = page.Projects[0];

        page.DeleteProjectCommand.Execute(null);
        Assert.True(page.IsConfirmingProjectDelete);
        Assert.Equal("Delete the project “my-web-app”? Its entries (1) will be deleted too. This cannot be undone.", page.ProjectDeleteQuestion);
        Assert.Single(page.Projects);

        page.CancelDeleteCommand.Execute(null);
        Assert.Single(page.Projects);

        page.DeleteProjectCommand.Execute(null);
        page.ConfirmDeleteProjectCommand.Execute(null);

        Assert.Empty(page.Projects);
        Assert.Null(page.SelectedProject);
        Assert.True(page.IsIdle);
        Assert.Empty(Open().Content.Projects);
    }

    // ----- Entries -----

    [Fact]
    public void NewEntry_NeedsAProject()
    {
        var page = Page(CreateVault());
        Assert.False(page.NewEntryCommand.CanExecute(null));

        AddProject(page, "my-web-app");

        Assert.True(page.NewEntryCommand.CanExecute(null));
    }

    [Fact]
    public void NewEntry_IsSavedWithANewIdAndUtcTimesToTheSecond()
    {
        var page = Page(CreateVault());
        AddProject(page, "my-web-app");

        page.NewEntryCommand.Execute(null);
        var editor = page.EntryEditor!;
        editor.SelectedKind = editor.Kinds.Single(k => k.Kind == EntryKind.ApiKey);
        editor.Title = "Payments API";
        editor.Username = "svc";
        editor.Secret = " key with spaces ";
        editor.Url = " https://api.example.com ";
        editor.Notes = "Rotate yearly";
        editor.SaveCommand.Execute(null);

        Assert.Equal("Payments API", page.SelectedEntry!.Title);
        var entry = Assert.Single(Assert.Single(Open().Content.Projects).Entries);
        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Equal(EntryKind.ApiKey, entry.Kind);
        Assert.Equal(("svc", " key with spaces ", "https://api.example.com", "Rotate yearly"), (entry.Username, entry.Secret, entry.Url, entry.Notes));
        Assert.Equal(DateTimeKind.Utc, entry.ModifiedUtc.Kind);
        Assert.Equal(0, entry.ModifiedUtc.Ticks % TimeSpan.TicksPerSecond);
        Assert.Equal(entry.CreatedUtc, entry.ModifiedUtc);
    }

    [Fact]
    public void Entries_AreSortedByTitle()
    {
        var page = Page(CreateVault());
        AddProject(page, "my-web-app");

        AddEntry(page, "SMTP");
        AddEntry(page, "api token");
        AddEntry(page, "Database");

        Assert.Equal(["api token", "Database", "SMTP"], page.Entries.Select(e => e.Title));
    }

    [Fact]
    public void EntryEditor_WithoutATitle_CannotSave()
    {
        var page = Page(CreateVault());
        AddProject(page, "my-web-app");
        page.NewEntryCommand.Execute(null);

        page.EntryEditor!.Title = " ";

        Assert.True(page.EntryEditor.TitleMissing);
        Assert.False(page.EntryEditor.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void EntryEditor_SecretLabelFollowsTheKind()
    {
        var editor = new EntryEditorViewModel(null, _ => { }, () => { });
        Assert.Equal(("Password", false), (editor.SecretLabel, editor.IsNote));

        editor.SelectedKind = editor.Kinds.Single(k => k.Kind == EntryKind.Note);

        Assert.Equal(("Note", true), (editor.SecretLabel, editor.IsNote));
    }

    [Fact]
    public void EditEntry_KeepsUntouchedCustomFieldsAndTheCreationTime()
    {
        var page = Page(CreateVaultWithEntry());
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];

        page.EditEntryCommand.Execute(null);
        page.EntryEditor!.Title = "Database (production)";
        page.EntryEditor.SaveCommand.Execute(null);

        var entry = Assert.Single(Assert.Single(Open().Content.Projects).Entries);
        Assert.Equal("Database (production)", entry.Title);
        Assert.Equal([("Port", "5432", false), ("PIN", "1234", true)], entry.Fields.Select(f => (f.Name, f.Value, f.IsSecret)));
        Assert.Equal(new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc), entry.CreatedUtc);
        Assert.True(entry.ModifiedUtc > entry.CreatedUtc);
    }

    [Fact]
    public void EditEntry_Cancel_LeavesTheEntryAndTheFileUnchanged()
    {
        var page = Page(CreateVaultWithEntry());
        var before = File.ReadAllBytes(VaultPath);
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];

        page.EditEntryCommand.Execute(null);
        page.EntryEditor!.Title = "changed";
        page.EntryEditor.Secret = "changed";
        page.EntryEditor.CancelCommand.Execute(null);

        Assert.Null(page.EntryEditor);
        Assert.Equal(("Database", "s3cr3t"), (page.Entries[0].Model.Title, page.Entries[0].Model.Secret));
        Assert.Equal(before, File.ReadAllBytes(VaultPath));
    }

    [Fact]
    public void DeleteEntry_AsksFirst_ThenRemovesIt()
    {
        var page = Page(CreateVaultWithEntry());
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];

        page.DeleteEntryCommand.Execute(null);
        Assert.Equal("Delete the entry “Database”? This cannot be undone.", page.EntryDeleteQuestion);
        page.CancelDeleteCommand.Execute(null);
        Assert.Single(page.Entries);

        page.DeleteEntryCommand.Execute(null);
        page.ConfirmDeleteEntryCommand.Execute(null);

        Assert.Empty(page.Entries);
        Assert.True(page.ShowNoEntries);
        Assert.Equal("Entries: 0", page.Projects[0].EntryCountText);
        Assert.Empty(Assert.Single(Open().Content.Projects).Entries);
    }

    [Fact]
    public void WhileAFormIsOpen_TheOtherActionsWait()
    {
        var page = Page(CreateVaultWithEntry());
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];

        page.EditEntryCommand.Execute(null);

        Assert.False(page.IsIdle);
        Assert.False(page.NewProjectCommand.CanExecute(null));
        Assert.False(page.EditProjectCommand.CanExecute(null));
        Assert.False(page.DeleteEntryCommand.CanExecute(null));
        Assert.False(page.ShowEntryDetails);
        Assert.True(page.LockCommand.CanExecute(null));
    }

    [Fact]
    public void Details_HideSecretsUntilAskedToShowThem()
    {
        var page = Page(CreateVaultWithEntry());
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];
        var entry = page.SelectedEntry;

        Assert.Equal(EntryItemViewModel.Mask, entry.SecretDisplay);
        Assert.Equal([("Port", "5432"), ("PIN", EntryItemViewModel.Mask)], entry.Fields.Select(f => (f.Name, f.Value)));

        entry.IsSecretRevealed = true;

        Assert.Equal("s3cr3t", entry.SecretDisplay);
        Assert.Equal("1234", entry.Fields[1].Value);

        // Selecting the entry again starts hidden.
        page.SelectedProject = null;
        page.SelectedProject = page.Projects[0];
        page.SelectedEntry = page.Entries[0];
        Assert.Equal(EntryItemViewModel.Mask, page.SelectedEntry.SecretDisplay);
    }

    // ----- Search -----

    // Two projects with two entries each; one title appears in both.
    private VaultViewModel PageWithTwoProjects()
    {
        var page = Page(CreateVault());
        AddProject(page, "web");
        AddEntry(page, "Database");
        AddEntry(page, "SMTP");
        AddProject(page, "api");
        AddEntry(page, "Database");
        AddEntry(page, "Stripe key", secret: "smtp-looking-secret");
        return page;
    }

    [Fact]
    public void Search_ListsMatchesFromAllProjectsWithTheirProjectNames()
    {
        var page = PageWithTwoProjects();

        page.SearchText = "data";

        Assert.True(page.IsSearching);
        Assert.Equal("Search results", page.EntriesHeading);
        Assert.Equal([("Database", "api"), ("Database", "web")], page.Entries.Select(e => (e.Title, e.ProjectName)));
        Assert.All(page.Entries, e => Assert.True(e.ShowProjectName));
        Assert.False(page.NewEntryCommand.CanExecute(null));
    }

    [Fact]
    public void Search_DoesNotLookAtSecrets()
    {
        var page = PageWithTwoProjects();

        page.SearchText = "smtp";

        Assert.Equal(["SMTP"], page.Entries.Select(e => e.Title));

        page.SearchText = "looking";

        Assert.Empty(page.Entries);
        Assert.True(page.ShowNoMatches);
        Assert.False(page.ShowNoEntries);
    }

    [Fact]
    public void Search_Cleared_ShowsTheSelectedProjectAgain()
    {
        var page = PageWithTwoProjects();
        Assert.Equal("api", page.SelectedProject!.Name);

        page.SearchText = "smtp";
        page.SearchText = string.Empty;

        Assert.False(page.IsSearching);
        Assert.Equal("Entries", page.EntriesHeading);
        Assert.Equal(["Database", "Stripe key"], page.Entries.Select(e => e.Title));
        Assert.All(page.Entries, e => Assert.False(e.ShowProjectName));
    }

    [Fact]
    public void Search_SelectsNoProjectSoTheProjectButtonsWait()
    {
        var page = PageWithTwoProjects();

        page.SearchText = "data";

        Assert.Null(page.SelectedProject);
        Assert.False(page.EditProjectCommand.CanExecute(null));
        Assert.False(page.DeleteProjectCommand.CanExecute(null));
        Assert.False(page.ShowSelectProject);
        Assert.Equal(2, page.Entries.Count);
    }

    [Fact]
    public void Search_NewProjectWhileSearching_IsShownWhenTheSearchEnds()
    {
        var page = PageWithTwoProjects();
        page.SearchText = "data";

        AddProject(page, "new one");

        Assert.True(page.IsSearching);
        Assert.Null(page.SelectedProject);
        page.SearchText = string.Empty;
        Assert.Equal("new one", page.SelectedProject!.Name);
    }

    [Fact]
    public void Search_ChoosingAProjectEndsIt()
    {
        var page = PageWithTwoProjects();
        page.SearchText = "smtp";

        page.SelectedProject = page.Projects.Single(p => p.Name == "web");

        Assert.Equal(string.Empty, page.SearchText);
        Assert.Equal(["Database", "SMTP"], page.Entries.Select(e => e.Title));
    }

    [Fact]
    public void Search_EditingAResult_ChangesItInItsOwnProject()
    {
        var page = PageWithTwoProjects();
        page.SearchText = "smtp";
        page.SelectedEntry = page.Entries.Single();

        page.EditEntryCommand.Execute(null);
        page.EntryEditor!.Title = "SMTP relay";
        page.EntryEditor.SaveCommand.Execute(null);

        Assert.Equal("SMTP relay", page.SelectedEntry!.Title);
        var web = Open().Content.Projects.Single(p => p.Name == "web");
        Assert.Contains(web.Entries, e => e.Title == "SMTP relay");
        Assert.Equal(2, web.Entries.Count);
    }

    [Fact]
    public void Search_DeletingAResult_RemovesItFromItsOwnProject()
    {
        var page = PageWithTwoProjects();
        page.SearchText = "smtp";
        page.SelectedEntry = page.Entries.Single();

        page.DeleteEntryCommand.Execute(null);
        page.ConfirmDeleteEntryCommand.Execute(null);

        Assert.Empty(page.Entries);
        Assert.Equal("Entries: 1", page.Projects.Single(p => p.Name == "web").EntryCountText);
        Assert.Single(Open().Content.Projects.Single(p => p.Name == "web").Entries);
    }

    // ----- Refused and failed saves -----

    // Another session saves first, so this page's next save is refused.
    private VaultViewModel PageWhoseFileChangedOnDisk(string? saveAsPath = null)
    {
        var page = Page(CreateVault(), saveAsPath);
        var other = Open();
        other.Content.Projects.Add(new Project { Id = Guid.NewGuid(), Name = "from another session" });
        other.Save();
        return page;
    }

    [Fact]
    public void ChangedOnDisk_KeepsTheChangeInMemoryAndOffersSaveAsAndReload()
    {
        var page = PageWhoseFileChangedOnDisk();

        AddProject(page, "mine");

        Assert.True(page.HasUnsavedChanges);
        Assert.Equal(VaultViewModel.SaveProblem.ChangedOnDisk, page.LastSaveProblem);
        Assert.StartsWith("Your last change is not saved: another program changed", page.SaveProblemText, StringComparison.Ordinal);
        Assert.Equal("mine", page.SelectedProject!.Name);
        Assert.True(page.SaveAsCommand.CanExecute(null));
        Assert.True(page.ReloadCommand.CanExecute(null));
        Assert.False(page.RetrySaveCommand.CanExecute(null));
        Assert.Equal("from another session", Assert.Single(Open().Content.Projects).Name);
    }

    [Fact]
    public async Task SaveAs_AfterChangedOnDisk_KeepsBothVersions()
    {
        var copyPath = _folder.File("mine.passman");
        var page = PageWhoseFileChangedOnDisk(copyPath);
        AddProject(page, "mine");

        await page.SaveAsCommand.ExecuteAsync(null);

        Assert.False(page.HasUnsavedChanges);
        Assert.Equal(copyPath, page.Path);
        Assert.Equal("mine.passman", page.FileName);
        Assert.Equal("from another session", Assert.Single(Open().Content.Projects).Name);
        Assert.Equal("mine", Assert.Single(Open(copyPath).Content.Projects).Name);

        // Later changes go to the new file.
        AddProject(page, "later");
        Assert.False(page.HasUnsavedChanges);
        Assert.Equal(2, Open(copyPath).Content.Projects.Count);
    }

    [Fact]
    public async Task SaveAs_ToAnExistingFile_IsRefused()
    {
        var copyPath = _folder.File("taken.passman");
        await File.WriteAllTextAsync(copyPath, "not mine");
        var page = PageWhoseFileChangedOnDisk(copyPath);
        AddProject(page, "mine");

        await page.SaveAsCommand.ExecuteAsync(null);

        Assert.True(page.HasUnsavedChanges);
        Assert.StartsWith("A file with this name already exists.", page.SaveAsError, StringComparison.Ordinal);
        Assert.Equal("not mine", await File.ReadAllTextAsync(copyPath));
        Assert.Equal(VaultPath, page.Path);
    }

    [Fact]
    public async Task SaveAs_CancelledDialog_ChangesNothing()
    {
        var page = PageWhoseFileChangedOnDisk(saveAsPath: null);
        AddProject(page, "mine");

        await page.SaveAsCommand.ExecuteAsync(null);

        Assert.True(page.HasUnsavedChanges);
        Assert.Null(page.SaveAsError);
    }

    [Fact]
    public void Reload_AsksFirst_ThenLocksAndAsksForThePassword()
    {
        var page = PageWhoseFileChangedOnDisk();
        AddProject(page, "mine");

        page.ReloadCommand.Execute(null);
        Assert.True(page.IsConfirmingDiscard);
        Assert.False(page.IsIdle);
        Assert.Null(_navigator.Last);

        page.CancelDiscardCommand.Execute(null);
        Assert.False(page.IsConfirmingDiscard);
        Assert.False(page.IsLocked);

        page.ReloadCommand.Execute(null);
        page.ConfirmDiscardCommand.Execute(null);

        Assert.True(page.IsLocked);
        Assert.Equal(("unlock", VaultPath), (_navigator.Last, _navigator.Path));
    }

    [Fact]
    public void Lock_WithUnsavedChanges_AsksFirst()
    {
        var page = PageWhoseFileChangedOnDisk();
        AddProject(page, "mine");

        page.LockCommand.Execute(null);

        Assert.True(page.IsConfirmingDiscard);
        Assert.False(page.IsLocked);

        page.ConfirmDiscardCommand.Execute(null);

        Assert.True(page.IsLocked);
        Assert.Equal("unlock", _navigator.Last);
    }

    [Fact]
    public void Lock_WithAnOpenForm_LocksAtOnce()
    {
        var page = Page(CreateVault());
        page.NewProjectCommand.Execute(null);
        page.ProjectEditor!.Name = "not confirmed";

        page.LockCommand.Execute(null);

        Assert.True(page.IsLocked);
        Assert.Equal("unlock", _navigator.Last);
    }

    [Fact]
    public void TryClose_WithoutUnsavedChanges_Allows()
    {
        var page = Page(CreateVault());
        AddProject(page, "saved");

        Assert.True(page.TryClose());
        Assert.False(page.IsConfirmingDiscard);
    }

    [Fact]
    public void TryClose_WithUnsavedChanges_AsksAndClosesOnlyWhenConfirmed()
    {
        var page = PageWhoseFileChangedOnDisk();
        AddProject(page, "mine");

        Assert.False(page.TryClose());
        Assert.True(page.IsConfirmingDiscard);

        page.ConfirmDiscardCommand.Execute(null);

        Assert.Equal("close", _navigator.Last);
    }

    [Fact]
    public void MainWindow_TryClose_AsksTheVaultPageUntilTheUserConfirms()
    {
        using var window = new MainWindowViewModel(new FakeFileDialogs(), new ClipboardGuard(new FakeClipboard()));
        var closeRequests = 0;
        window.CloseRequested += (_, _) => closeRequests++;
        var vault = CreateVault();
        Open().Save(); // another session saves, so the page's next save is refused
        window.ShowVault(vault);
        var page = Assert.IsType<VaultViewModel>(window.CurrentPage);
        AddProject(page, "mine");

        Assert.False(window.TryClose());
        page.ConfirmDiscardCommand.Execute(null);

        Assert.Equal(1, closeRequests);
        Assert.True(window.TryClose());
    }

    [Fact]
    public void WriteFailed_OffersTryAgain_WhichSavesOnceTheProblemIsGone()
    {
        var page = Page(CreateVault());

        // A folder where the temporary file should go makes the write fail.
        Directory.CreateDirectory(VaultPath + ".tmp");
        AddProject(page, "mine");

        Assert.Equal(VaultViewModel.SaveProblem.WriteFailed, page.LastSaveProblem);
        Assert.True(page.RetrySaveCommand.CanExecute(null));
        Assert.True(page.SaveAsCommand.CanExecute(null));

        Directory.Delete(VaultPath + ".tmp");
        page.RetrySaveCommand.Execute(null);

        Assert.False(page.HasUnsavedChanges);
        Assert.Equal("mine", Assert.Single(Open().Content.Projects).Name);
    }
}
