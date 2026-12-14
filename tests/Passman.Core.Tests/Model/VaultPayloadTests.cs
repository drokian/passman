using System.Runtime.InteropServices;
using System.Text;
using Passman.Core.Cryptography;
using Passman.Core.FileFormat;
using Passman.Core.Model;

namespace Passman.Core.Tests.Model;

public class VaultPayloadTests
{
    private static readonly DateTime Created = new(2026, 12, 13, 16, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Modified = new(2026, 12, 14, 9, 30, 15, DateTimeKind.Utc);
    private static readonly Guid ProjectId = Guid.Parse("0b8e5a2c-1f3d-4e6a-9b7c-2d4f6a8b0c1e");
    private static readonly Guid EntryId = Guid.Parse("51f2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d");

    // The shape of the example in docs/security-design.md, section 6, with concrete values.
    // Written with single quotes for readability; they become double quotes below.
    private static readonly string SampleJson = (
        "{'schemaVersion':1,'createdUtc':'2026-12-13T16:00:00Z','settings':{'autoLockMinutes':5,'clipboardClearSeconds':30}," +
        "'projects':[{'id':'0b8e5a2c-1f3d-4e6a-9b7c-2d4f6a8b0c1e','name':'my-web-app','description':'Production and staging secrets'," +
        "'entries':[{'id':'51f2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d','kind':'login','title':'Database (production)','username':'app_user'," +
        "'secret':'s3cr3t','url':'postgres://db.example.internal','notes':'','fields':[{'name':'Port','value':'5432','isSecret':false}]," +
        "'createdUtc':'2026-12-13T16:00:00Z','modifiedUtc':'2026-12-14T09:30:15Z'}]}]}").Replace('\'', '"');

    [Fact]
    public void Serialize_ProducesTheJsonShapeOfSection6()
    {
        var json = VaultPayload.Serialize(SampleVault());

        Assert.Equal(SampleJson, Encoding.UTF8.GetString(json));
    }

    [Fact]
    public void Deserialize_ReadsTheJsonShapeOfSection6()
    {
        var vault = VaultPayload.Deserialize(Encoding.UTF8.GetBytes(SampleJson));

        Assert.Equal(1, vault.SchemaVersion);
        Assert.Equal(Created, vault.CreatedUtc);
        Assert.Equal(DateTimeKind.Utc, vault.CreatedUtc.Kind);
        Assert.Equal(5, vault.Settings.AutoLockMinutes);
        Assert.Equal(30, vault.Settings.ClipboardClearSeconds);
        var project = Assert.Single(vault.Projects);
        Assert.Equal(ProjectId, project.Id);
        Assert.Equal("my-web-app", project.Name);
        var entry = Assert.Single(project.Entries);
        Assert.Equal(EntryId, entry.Id);
        Assert.Equal(EntryKind.Login, entry.Kind);
        Assert.Equal("s3cr3t", entry.Secret);
        Assert.Equal(Modified, entry.ModifiedUtc);
        var field = Assert.Single(entry.Fields);
        Assert.Equal(("Port", "5432", false), (field.Name, field.Value, field.IsSecret));
    }

    [Theory]
    [InlineData(EntryKind.Login, "login")]
    [InlineData(EntryKind.ApiKey, "apiKey")]
    [InlineData(EntryKind.Note, "note")]
    public void EntryKinds_AreWrittenAsTheNamesOfSection6(EntryKind kind, string expected)
    {
        var vault = SampleVault();
        vault.Projects[0].Entries[0].Kind = kind;

        var json = Encoding.UTF8.GetString(VaultPayload.Serialize(vault));

        Assert.Contains($"\"kind\":\"{expected}\"", json, StringComparison.Ordinal);
        Assert.Equal(kind, VaultPayload.Deserialize(Encoding.UTF8.GetBytes(json)).Projects[0].Entries[0].Kind);
    }

    [Fact]
    public void RoundTrip_PreservesUnicodeAndEmptyCollections()
    {
        var vault = SampleVault();
        vault.Projects[0].Entries[0].Secret = "Güneş-şifre-ğüıöç-İ-😀-\"quoted\"\\";
        vault.Projects.Add(new Project { Id = Guid.NewGuid(), Name = "empty" });

        var read = VaultPayload.Deserialize(VaultPayload.Serialize(vault));

        Assert.Equal("Güneş-şifre-ğüıöç-İ-😀-\"quoted\"\\", read.Projects[0].Entries[0].Secret);
        Assert.Empty(read.Projects[1].Entries);
        Assert.Equal(VaultPayload.Serialize(vault), VaultPayload.Serialize(read));
    }

    [Fact]
    public void Serialize_NeverEndsWithAZeroByte()
    {
        // VaultFile removes padding by dropping trailing zero bytes; JSON must never end with one.
        var json = VaultPayload.Serialize(new Vault { CreatedUtc = Created });

        Assert.Equal((byte)'}', json[^1]);
    }

    [Fact]
    public void Serialize_RefusesOtherSchemaVersions() =>
        Assert.Throws<ArgumentException>(() => VaultPayload.Serialize(new Vault { CreatedUtc = Created, SchemaVersion = 2 }));

    [Fact]
    public void Deserialize_RejectsANewerSchemaVersion()
    {
        var json = SampleJson.Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal);

        Assert.Equal(VaultFormatError.UnsupportedSchemaVersion, Reject(json));
    }

    [Fact]
    public void Deserialize_ReportsANewerSchemaVersionEvenWhenTheShapeIsUnknown()
    {
        // A real future vault will contain things version 1 does not know. The user must still
        // be told "made by a newer Passman", not "damaged file".
        var json = SampleJson
            .Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal)
            .Replace("\"notes\":\"\",", "\"notes\":\"\",\"totp\":\"x\",", StringComparison.Ordinal)
            .Replace("\"kind\":\"login\"", "\"kind\":\"creditCard\"", StringComparison.Ordinal);

        Assert.Equal(VaultFormatError.UnsupportedSchemaVersion, Reject(json));
    }

    [Fact]
    public void Deserialize_FindsSchemaVersionAnywhereAtTheTopLevel()
    {
        var withoutVersion = SampleJson.Replace("\"schemaVersion\":1,", "", StringComparison.Ordinal);
        var versionLast = withoutVersion[..^1] + ",\"schemaVersion\":1}";

        Assert.Equal(EntryId, VaultPayload.Deserialize(Encoding.UTF8.GetBytes(versionLast)).Projects[0].Entries[0].Id);
    }

    [Fact]
    public void Serialize_RefusesDatesThatAreNotUtc()
    {
        var local = SampleVault();
        local.Projects[0].Entries[0].ModifiedUtc = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Local);
        var unspecified = SampleVault();
        unspecified.Projects[0].Entries[0].ModifiedUtc = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Unspecified);

        Assert.Throws<ArgumentException>(() => VaultPayload.Serialize(local));
        Assert.Throws<ArgumentException>(() => VaultPayload.Serialize(unspecified));
    }

    [Fact]
    public void Serialize_WritesFractionalSecondsOfUtcDatesWithZ()
    {
        var vault = SampleVault();
        vault.Projects[0].Entries[0].ModifiedUtc = new DateTime(2026, 12, 14, 9, 30, 15, 123, DateTimeKind.Utc);

        var json = Encoding.UTF8.GetString(VaultPayload.Serialize(vault));

        Assert.Contains("\"modifiedUtc\":\"2026-12-14T09:30:15.123Z\"", json, StringComparison.Ordinal);
    }

    public static TheoryData<string, string> InvalidPayloads => new()
    {
        { "schemaVersion as text", SampleJson.Replace("\"schemaVersion\":1", "\"schemaVersion\":\"1\"", StringComparison.Ordinal) },
        { "schemaVersion not an integer", SampleJson.Replace("\"schemaVersion\":1", "\"schemaVersion\":1.5", StringComparison.Ordinal) },
        { "schemaVersion negative", SampleJson.Replace("\"schemaVersion\":1", "\"schemaVersion\":-1", StringComparison.Ordinal) },
        { "duplicate property", SampleJson.Replace("\"secret\":\"s3cr3t\"", "\"secret\":\"s3cr3t\",\"secret\":\"other\"", StringComparison.Ordinal) },
        { "duplicate schemaVersion", SampleJson.Replace("\"schemaVersion\":1,", "\"schemaVersion\":1,\"schemaVersion\":1,", StringComparison.Ordinal) },
        { "date with offset", SampleJson.Replace("\"modifiedUtc\":\"2026-12-14T09:30:15Z\"", "\"modifiedUtc\":\"2026-12-14T12:30:15+03:00\"", StringComparison.Ordinal) },
        { "date without zone", SampleJson.Replace("\"modifiedUtc\":\"2026-12-14T09:30:15Z\"", "\"modifiedUtc\":\"2026-12-14T09:30:15\"", StringComparison.Ordinal) },
        { "date not a date", SampleJson.Replace("\"modifiedUtc\":\"2026-12-14T09:30:15Z\"", "\"modifiedUtc\":\"yesterday\"", StringComparison.Ordinal) },
        { "not JSON", "{" },
        { "JSON null", "null" },
        { "an array", "[]" },
        { "missing schemaVersion", SampleJson.Replace("\"schemaVersion\":1,", "", StringComparison.Ordinal) },
        { "schemaVersion 0", SampleJson.Replace("\"schemaVersion\":1", "\"schemaVersion\":0", StringComparison.Ordinal) },
        { "missing createdUtc", SampleJson.Replace("\"createdUtc\":\"2026-12-13T16:00:00Z\",\"settings\"", "\"settings\"", StringComparison.Ordinal) },
        { "unknown property", SampleJson.Replace("\"schemaVersion\":1,", "\"schemaVersion\":1,\"color\":\"red\",", StringComparison.Ordinal) },
        { "unknown entry property", SampleJson.Replace("\"notes\":\"\",", "\"notes\":\"\",\"totp\":\"x\",", StringComparison.Ordinal) },
        { "unknown kind", SampleJson.Replace("\"kind\":\"login\"", "\"kind\":\"creditCard\"", StringComparison.Ordinal) },
        { "kind as number", SampleJson.Replace("\"kind\":\"login\"", "\"kind\":0", StringComparison.Ordinal) },
        { "null secret", SampleJson.Replace("\"secret\":\"s3cr3t\"", "\"secret\":null", StringComparison.Ordinal) },
        { "null projects", SampleJson[..SampleJson.IndexOf("\"projects\"", StringComparison.Ordinal)] + "\"projects\":null}" },
        { "missing project id", SampleJson.Replace("\"id\":\"0b8e5a2c-1f3d-4e6a-9b7c-2d4f6a8b0c1e\",", "", StringComparison.Ordinal) },
        { "missing entry title", SampleJson.Replace("\"title\":\"Database (production)\",", "", StringComparison.Ordinal) },
        { "invalid id", SampleJson.Replace("0b8e5a2c-1f3d-4e6a-9b7c-2d4f6a8b0c1e", "not-a-guid", StringComparison.Ordinal) },
        { "trailing content", SampleJson + "{}" },
    };

    [Theory]
    [MemberData(nameof(InvalidPayloads))]
    public void Deserialize_RejectsPayloadsThatDoNotMatchSchema1(string description, string json) =>
        Assert.True(Reject(json) == VaultFormatError.InvalidPayload, description);

    [Fact]
    public void Payload_RoundTripsThroughAnEncryptedVaultFile()
    {
        var password = PasswordEncoding.GetBytes("correct horse battery staple");
        var vaultKey = CryptoSizes.AllocateKeyBuffer();
        System.Security.Cryptography.RandomNumberGenerator.Fill(vaultKey);

        var json = VaultPayload.Serialize(SampleVault());
        var file = VaultFile.Write(VaultHeader.Create(Pbkdf2Sha256Kdf.Default, password, vaultKey), vaultKey, json);

        var parsed = VaultFile.Parse(file);
        var unwrapped = CryptoSizes.AllocateKeyBuffer();
        Assert.True(parsed.Header.TryUnwrapVaultKey(password, unwrapped));
        Assert.True(parsed.TryDecryptPayload(unwrapped, out var decrypted));

        Assert.Equal(SampleJson, Encoding.UTF8.GetString(VaultPayload.Serialize(VaultPayload.Deserialize(decrypted))));
    }

    [Fact]
    public void PinnedBufferWriter_ZeroesOldArraysWhenGrowingAndOnDispose()
    {
        var writer = new PinnedBufferWriter(initialCapacity: 4);
        "abcd"u8.CopyTo(writer.GetSpan(4));
        writer.Advance(4);
        var first = writer.Buffer;

        "efgh"u8.CopyTo(writer.GetSpan(4));
        writer.Advance(4);
        var second = writer.Buffer;

        Assert.NotSame(first, second);
        Assert.Equal(new byte[4], first);
        Assert.Equal("abcdefgh"u8.ToArray(), writer.ToPinnedArray());

        writer.Dispose();
        Assert.All(second, b => Assert.Equal(0, b));
    }

    [Fact]
    public void PinnedBufferWriter_GetMemoryPointsIntoThePinnedArray()
    {
        using var writer = new PinnedBufferWriter(16);

        Assert.True(MemoryMarshal.TryGetArray<byte>(writer.GetMemory(), out var segment));
        Assert.Same(writer.Buffer, segment.Array);
    }

    private static VaultFormatError Reject(string json) =>
        Assert.Throws<VaultFormatException>(() => VaultPayload.Deserialize(Encoding.UTF8.GetBytes(json))).Error;

    private static Vault SampleVault() => new()
    {
        CreatedUtc = Created,
        Projects =
        {
            new Project
            {
                Id = ProjectId,
                Name = "my-web-app",
                Description = "Production and staging secrets",
                Entries =
                {
                    new Entry
                    {
                        Id = EntryId,
                        Kind = EntryKind.Login,
                        Title = "Database (production)",
                        Username = "app_user",
                        Secret = "s3cr3t",
                        Url = "postgres://db.example.internal",
                        Fields = { new CustomField { Name = "Port", Value = "5432" } },
                        CreatedUtc = Created,
                        ModifiedUtc = Modified,
                    },
                },
            },
        },
    };
}
