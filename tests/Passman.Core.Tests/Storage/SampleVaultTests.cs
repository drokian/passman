using Passman.Core.Cryptography;
using Passman.Core.Model;
using Passman.Core.Storage;

namespace Passman.Core.Tests.Storage;

/// <summary>
/// The committed sample vaults (TestData/README.md). Every future version of Passman must open
/// them with exactly this content; if one of these tests fails, old vaults are broken.
/// </summary>
public class SampleVaultTests
{
    private const string SamplePassword = "Passman örnek kasa 2026";

    private static readonly DateTime T1 = new(2026, 12, 15, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime T2 = new(2026, 12, 15, 9, 30, 0, DateTimeKind.Utc);

    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "TestData", name);

    [Theory]
    [InlineData("sample-argon2id.passman", KdfId.Argon2id)]
    [InlineData("sample-pbkdf2.passman", KdfId.Pbkdf2Sha256)]
    public void SampleVault_OpensWithThePublishedPasswordAndExactContent(string file, KdfId expectedKdf)
    {
        Assert.True(VaultService.TryOpen(SamplePath(file), SamplePassword, out var vault));
        using (vault)
        {
            Assert.Equal(expectedKdf, vault!.Kdf.Id);

            var content = vault.Content;
            Assert.Equal(1, content.SchemaVersion);
            Assert.Equal(T1, content.CreatedUtc);
            Assert.Equal(10, content.Settings.AutoLockMinutes);
            Assert.Equal(20, content.Settings.ClipboardClearSeconds);
            Assert.Equal(2, content.Projects.Count);

            var web = content.Projects[0];
            Assert.Equal(Guid.Parse("6f1d2c3b-0a49-4e8b-9c1d-2e3f4a5b6c7d"), web.Id);
            Assert.Equal("sample-web-app", web.Name);
            Assert.Equal("Sample project. Every secret here is public test data.", web.Description);
            Assert.Equal(2, web.Entries.Count);

            var login = web.Entries[0];
            Assert.Equal(Guid.Parse("11111111-2222-4333-8444-555555555555"), login.Id);
            Assert.Equal(EntryKind.Login, login.Kind);
            Assert.Equal("Database (production)", login.Title);
            Assert.Equal("app_user", login.Username);
            Assert.Equal("S4mple-Only!Not-A-Real-Password", login.Secret);
            Assert.Equal("postgres://db.example.internal", login.Url);
            Assert.Equal(string.Empty, login.Notes);
            var port = Assert.Single(login.Fields);
            Assert.Equal(("Port", "5432", false), (port.Name, port.Value, port.IsSecret));
            Assert.Equal(T1, login.CreatedUtc);
            Assert.Equal(T2, login.ModifiedUtc);

            var api = web.Entries[1];
            Assert.Equal(Guid.Parse("aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee"), api.Id);
            Assert.Equal(EntryKind.ApiKey, api.Kind);
            Assert.Equal("Payment API", api.Title);
            Assert.Equal("sk_test_0123456789abcdef", api.Secret);
            var webhook = Assert.Single(api.Fields);
            Assert.Equal(("Webhook secret", "whsec_sample", true), (webhook.Name, webhook.Value, webhook.IsSecret));
            Assert.Equal(T1, api.CreatedUtc);
            Assert.Equal(T1, api.ModifiedUtc);

            var tr = content.Projects[1];
            Assert.Equal(Guid.Parse("0b8e4f6a-7c2d-4e1f-a3b5-c7d9e1f3a5b7"), tr.Id);
            Assert.Equal("örnek-proje", tr.Name);
            var note = Assert.Single(tr.Entries);
            Assert.Equal(Guid.Parse("12345678-9abc-4def-8123-456789abcdef"), note.Id);
            Assert.Equal(EntryKind.Note, note.Kind);
            Assert.Equal("Notlar", note.Title);
            Assert.Equal("Çok satırlı not.\nŞifre değil, örnek metin: ğüşıöç ĞÜŞİÖÇ 🔐", note.Notes);
            Assert.Empty(note.Fields);
            Assert.Equal(T2, note.CreatedUtc);
            Assert.Equal(T2, note.ModifiedUtc);
        }
    }

    [Fact]
    public void SampleVault_RefusesAWrongPassword() =>
        Assert.False(VaultService.TryOpen(SamplePath("sample-pbkdf2.passman"), "Passman ornek kasa 2026", out _));
}
