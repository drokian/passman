using System.Xml.Linq;
using Passman.Core.Model;
using Passman.Desktop.ViewModels;

namespace Passman.Desktop.Tests;

/// <summary>
/// Screen readers read the automation name of a control. A text box or list has none of its own,
/// and a list row falls back to the item's <c>ToString()</c>, which is a class name by default.
/// </summary>
public sealed class AccessibilityTests
{
    private static readonly string[] NeedAName = ["TextBox", "ComboBox", "ListBox", "ProgressBar"];

    [Fact]
    public void EveryInputAndList_HasAnAutomationName()
    {
        var views = Directory.GetFiles(Path.Combine(RepositoryFiles.Root, "src", "Passman.Desktop", "Views"), "*.axaml");
        var controls = views
            .SelectMany(file => XDocument.Load(file).Descendants().Select(element => (File: Path.GetFileName(file), Element: element)))
            .Where(c => NeedAName.Contains(c.Element.Name.LocalName))
            .ToList();

        Assert.NotEmpty(controls);
        Assert.All(controls, c => Assert.False(
            string.IsNullOrWhiteSpace((string?)c.Element.Attribute("AutomationProperties.Name")),
            $"{c.File}: {c.Element}"));
    }

    [Fact]
    public void ListRows_AreNamedByTheirText()
    {
        var project = new Project { Id = Guid.NewGuid(), Name = "web-app" };
        var entry = new Entry
        {
            Id = Guid.NewGuid(),
            Kind = EntryKind.Login,
            Title = "Database",
            Secret = "not-for-reading-aloud",
            CreatedUtc = DateTime.UtcNow,
            ModifiedUtc = DateTime.UtcNow,
        };

        Assert.Equal("web-app", new ProjectItemViewModel(project).ToString());
        Assert.Equal("Database", new EntryItemViewModel(entry, project, showProjectName: true).ToString());
        Assert.Equal("Login", new KindOption(EntryKind.Login, "Login").ToString());
        Assert.Equal("Space", new SeparatorOption(" ", "Space").ToString());
        Assert.All(LanguageOption.All(), language => Assert.Equal(language.Name, language.ToString()));
    }
}
