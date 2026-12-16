using Passman.Core.Model;

namespace Passman.Desktop.Tests;

public sealed class EntrySearchTests
{
    private static readonly Project WebApp = new() { Id = Guid.NewGuid(), Name = "my-web-app" };

    private static Entry Sample() => new()
    {
        Id = Guid.NewGuid(),
        Kind = EntryKind.Login,
        Title = "Veritabanı şifresi",
        Username = "app_user",
        Secret = "hunter2-SECRET",
        Url = "postgres://db.example.internal",
        Notes = "Rotated in March",
        Fields =
        [
            new CustomField { Name = "Port", Value = "5432" },
            new CustomField { Name = "PIN", Value = "9876", IsSecret = true },
        ],
        CreatedUtc = DateTime.UnixEpoch,
        ModifiedUtc = DateTime.UnixEpoch,
    };

    [Theory]
    [InlineData("web-app")] // project name
    [InlineData("veritabanı")] // title, any case
    [InlineData("VERITABANI")] // dotless ı typed as I
    [InlineData("sifresi")] // ş typed without the cedilla
    [InlineData("APP_USER")] // user name
    [InlineData("example.internal")] // URL
    [InlineData("march")] // notes
    [InlineData("port")] // custom field name
    [InlineData("5432")] // value of a field that is not secret
    [InlineData("pin")] // name of a secret field
    [InlineData("  user  ")] // surrounding spaces are ignored
    public void Matches_SearchedFields(string query) => Assert.True(EntrySearch.Matches(WebApp, Sample(), query));

    [Theory]
    [InlineData("hunter2")] // the secret is never searched
    [InlineData("SECRET")]
    [InlineData("9876")] // nor the value of a secret field
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nothing like this")]
    public void DoesNotMatch_SecretsBlankOrMissingText(string query) => Assert.False(EntrySearch.Matches(WebApp, Sample(), query));

    [Fact]
    public void Matches_IsIndependentOfTheCurrentCulture()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            // In Turkish, "i".ToUpper() is "İ", so a culture-based comparison would miss "API".
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            var entry = Sample();
            entry.Title = "Payments API";

            Assert.True(EntrySearch.Matches(WebApp, entry, "api"));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }
}
