using System.Globalization;
using System.Xml.Linq;
using Passman.Desktop.Views;

namespace Passman.Desktop.Tests;

public sealed class SecretMaskTests
{
    [Theory]
    [InlineData(true, SecretMask.Visible)]
    [InlineData(false, SecretMask.Hidden)]
    public void FromIsVisible_ShowsTextOnlyWhenVisible(bool isVisible, char expected) =>
        Assert.Equal(expected, SecretMask.FromIsVisible.Convert(isVisible, typeof(char), null, CultureInfo.InvariantCulture));

    [Fact]
    public void NoView_UsesRevealPassword()
    {
        // Avalonia resets it when the field loses the focus, so a shown value would hide itself.
        var views = Directory.GetFiles(Path.Combine(RepositoryFiles.Root, "src", "Passman.Desktop", "Views"), "*.axaml");

        Assert.NotEmpty(views);
        Assert.All(views, file => Assert.DoesNotContain(
            XDocument.Load(file).Descendants().Attributes(), a => a.Name.LocalName == "RevealPassword"));
    }
}
