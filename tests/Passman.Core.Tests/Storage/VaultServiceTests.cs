using System.Buffers.Binary;
using Passman.Core.Cryptography;
using Passman.Core.FileFormat;
using Passman.Core.Model;
using Passman.Core.Storage;

namespace Passman.Core.Tests.Storage;

public sealed class VaultServiceTests : IDisposable
{
    private const string Password = "correct horse battery staple";
    private const string NewPassword = "new master password";

    // PBKDF2 with 1 iteration keeps tests fast. Only the internal CreateCore allows parameters this weak.
    private static readonly Pbkdf2Sha256Kdf FastKdf = new(1);

    private readonly TempDirectory _dir = new();

    // H for PBKDF2: 13 + P (4) + S (16). The payload nonce starts at H + 60.
    private const int PayloadNonceOffset = 33 + 60;

    public void Dispose() => _dir.Dispose();

    private string VaultPath => _dir.File("vault.passman");

    private static UnlockedVault CreateFast(string path) => VaultService.CreateCore(path, Password, FastKdf, enforceMinimum: false);

    private UnlockedVault OpenOrFail(string password = Password)
    {
        Assert.True(VaultService.TryOpen(VaultPath, password, out var vault));
        return vault!;
    }

    // Linux reports a directory in the way as IOException, Windows as UnauthorizedAccessException.
    private static void AssertWriteFailed(Action action)
    {
        var ex = Record.Exception(action);
        Assert.True(ex is IOException or UnauthorizedAccessException, $"Unexpected: {ex}");
    }

    private static Project SampleProject() => new()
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
                Secret = "s3cr3t",
                CreatedUtc = DateTime.UtcNow,
                ModifiedUtc = DateTime.UtcNow,
            },
        ],
    };

    [Fact]
    public void Create_WritesAVaultThatOpensWithThePassword()
    {
        using (var created = CreateFast(VaultPath))
        {
            Assert.Equal(VaultPath, created.Path);
            Assert.Empty(created.Content.Projects);
        }

        using var opened = OpenOrFail();
        Assert.Empty(opened.Content.Projects);
        Assert.Equal(KdfId.Pbkdf2Sha256, opened.Kdf.Id);
        Assert.Equal(DateTimeKind.Utc, opened.Content.CreatedUtc.Kind);
    }

    [Fact]
    public void Create_WithDefaultKdf_UsesArgon2idDefaults()
    {
        using var vault = VaultService.Create(VaultPath, Password);

        var kdf = Assert.IsType<Argon2idKdf>(vault.Kdf);
        Assert.Equal(Argon2idKdf.DefaultMemoryKiB, kdf.MemoryKiB);
        Assert.Equal(KdfId.Argon2id, VaultFile.Parse(File.ReadAllBytes(VaultPath)).Header.Kdf.Id);
    }

    [Fact]
    public void Create_RefusesKdfBelowTheMinimumForNewVaults()
    {
        Assert.Throws<ArgumentException>(() => VaultService.Create(VaultPath, Password, FastKdf));
        Assert.False(File.Exists(VaultPath));
    }

    [Fact]
    public void Create_RefusesAWeakMasterPassword()
    {
        var ex = Assert.Throws<ArgumentException>(() => VaultService.Create(VaultPath, "new master password"));

        Assert.Equal("masterPassword", ex.ParamName);
        Assert.False(File.Exists(VaultPath));
    }

    [Fact]
    public void Create_NeverOverwritesAnExistingFile()
    {
        File.WriteAllText(VaultPath, "precious");

        Assert.Throws<IOException>(() => CreateFast(VaultPath));
        Assert.Equal("precious", File.ReadAllText(VaultPath));
    }

    [Fact]
    public void SaveAndOpen_RoundTripsTheContent()
    {
        var project = SampleProject();
        using (var vault = CreateFast(VaultPath))
        {
            vault.Content.Projects.Add(project);
            vault.Content.Settings.AutoLockMinutes = 15;
            vault.Save();
        }

        using var opened = OpenOrFail();
        var p = Assert.Single(opened.Content.Projects);
        Assert.Equal(project.Id, p.Id);
        Assert.Equal("s3cr3t", Assert.Single(p.Entries).Secret);
        Assert.Equal(15, opened.Content.Settings.AutoLockMinutes);
    }

    [Fact]
    public void TryOpen_WrongPassword_ReturnsFalse()
    {
        CreateFast(VaultPath).Dispose();

        Assert.False(VaultService.TryOpen(VaultPath, "wrong", out var vault));
        Assert.Null(vault);
    }

    [Fact]
    public void TryOpen_NormalizesThePassword()
    {
        // "ü" typed as U+00FC on one system and as u + U+0308 on another must open the same vault.
        VaultService.CreateCore(VaultPath, "müll", FastKdf, enforceMinimum: false).Dispose();

        Assert.True(VaultService.TryOpen(VaultPath, "müll", out var vault));
        vault!.Dispose();
    }

    [Fact]
    public void TryOpen_ModifiedCiphertext_ReturnsFalse()
    {
        CreateFast(VaultPath).Dispose();
        var bytes = File.ReadAllBytes(VaultPath);
        bytes[^20] ^= 1; // inside the payload ciphertext
        File.WriteAllBytes(VaultPath, bytes);

        Assert.False(VaultService.TryOpen(VaultPath, Password, out _));
    }

    [Fact]
    public void TryOpen_InvalidStructure_ThrowsBeforeDerivingAnything()
    {
        File.WriteAllBytes(VaultPath, "not a vault"u8.ToArray());

        var ex = Assert.Throws<VaultFormatException>(() => VaultService.TryOpen(VaultPath, Password, out _));
        Assert.Equal(VaultFormatError.NotAVault, ex.Error);
    }

    [Fact]
    public void TryOpen_FileLargerThanTheLimit_IsRefusedBeforeReading()
    {
        using (var stream = File.Create(VaultPath))
        {
            // A sparse file: the length is set without writing 256 MiB of data.
            stream.SetLength(VaultFile.MaximumFileSize + 1L);
        }

        var ex = Assert.Throws<VaultFormatException>(() => VaultService.TryOpen(VaultPath, Password, out _));
        Assert.Equal(VaultFormatError.FileTooLarge, ex.Error);
    }

    [Fact]
    public void TryOpen_MissingFile_Throws() =>
        Assert.Throws<FileNotFoundException>(() => VaultService.TryOpen(VaultPath, Password, out _));

    [Fact]
    public void Save_UsesANewNonceAndCiphertextEachTime()
    {
        using var vault = CreateFast(VaultPath);
        vault.Save();
        var first = File.ReadAllBytes(VaultPath);
        vault.Save();
        var second = File.ReadAllBytes(VaultPath);

        Assert.Equal(first.Length, second.Length);
        Assert.NotEqual(first.AsSpan(PayloadNonceOffset, 12).ToArray(), second.AsSpan(PayloadNonceOffset, 12).ToArray());
        Assert.NotEqual(first[(PayloadNonceOffset + 16)..], second[(PayloadNonceOffset + 16)..]);

        // The header, including the wrapped vault key, does not change: saving never runs the KDF.
        Assert.Equal(first[..PayloadNonceOffset], second[..PayloadNonceOffset]);
    }

    [Fact]
    public void Save_KeepsThePreviousVersionAsBak()
    {
        using var vault = CreateFast(VaultPath);
        var beforeSave = File.ReadAllBytes(VaultPath);

        vault.Content.Projects.Add(SampleProject());
        vault.Save();

        Assert.Equal(beforeSave, File.ReadAllBytes(VaultPath + ".bak"));
        Assert.False(File.Exists(VaultPath + ".tmp"));
    }

    [Fact]
    public void Save_Interrupted_LeavesThePreviousVaultIntact()
    {
        using var vault = CreateFast(VaultPath);
        var before = File.ReadAllBytes(VaultPath);

        // A directory with the temporary file's name makes the write fail before the vault is touched.
        Directory.CreateDirectory(VaultPath + ".tmp");
        vault.Content.Projects.Add(SampleProject());

        AssertWriteFailed(vault.Save);
        Assert.Equal(before, File.ReadAllBytes(VaultPath));

        Directory.Delete(VaultPath + ".tmp");
        using var reopened = OpenOrFail();
        Assert.Empty(reopened.Content.Projects);
    }

    [Fact]
    public void Save_ReplacesAStaleTemporaryFile()
    {
        using var vault = CreateFast(VaultPath);
        File.WriteAllText(VaultPath + ".tmp", "left behind by a crash");

        vault.Save();

        Assert.False(File.Exists(VaultPath + ".tmp"));
        OpenOrFail().Dispose();
    }

    [Fact]
    public void Lock_ZeroesTheKeyAndBlocksFurtherUse()
    {
        var vault = CreateFast(VaultPath);
        Assert.Contains(vault.VaultKeyForTests.ToArray(), b => b != 0);

        vault.Lock();

        Assert.True(vault.IsLocked);
        Assert.All(vault.VaultKeyForTests.ToArray(), b => Assert.Equal(0, b));
        Assert.Throws<ObjectDisposedException>(() => vault.Content);
        Assert.Throws<ObjectDisposedException>(() => vault.Kdf);
        Assert.Throws<ObjectDisposedException>(vault.Save);
        Assert.Throws<ObjectDisposedException>(() => vault.ChangeMasterPassword(Password, NewPassword));
        vault.Dispose(); // a second lock is harmless
    }

    [Fact]
    public void ChangeMasterPassword_RotatesTheVaultKeyAndKeepsTheContent()
    {
        var project = SampleProject();
        using var vault = CreateFast(VaultPath);
        vault.Content.Projects.Add(project);
        vault.Save();
        var oldKey = vault.VaultKeyForTests.ToArray();
        var oldSalt = VaultFile.Parse(File.ReadAllBytes(VaultPath)).Header.Salt.ToArray();

        Assert.True(vault.ChangeMasterPassword(Password, NewPassword));

        Assert.NotEqual(oldKey, vault.VaultKeyForTests.ToArray());
        Assert.NotEqual(oldSalt, VaultFile.Parse(File.ReadAllBytes(VaultPath)).Header.Salt.ToArray());
        Assert.False(VaultService.TryOpen(VaultPath, Password, out _));
        using var reopened = OpenOrFail(NewPassword);
        Assert.Equal(project.Id, Assert.Single(reopened.Content.Projects).Id);
        Assert.Equal(vault.VaultKeyForTests.ToArray(), reopened.VaultKeyForTests.ToArray());
    }

    [Fact]
    public void ChangeMasterPassword_DeletesTheBackupThatTheOldPasswordOpens()
    {
        using var vault = CreateFast(VaultPath);
        vault.Save();
        Assert.True(File.Exists(VaultPath + ".bak"));

        Assert.True(vault.ChangeMasterPassword(Password, NewPassword));

        Assert.False(File.Exists(VaultPath + ".bak"));

        // The next save creates a backup again, protected by the new password.
        vault.Save();
        Assert.True(VaultService.TryOpen(VaultPath + ".bak", NewPassword, out var backup));
        backup!.Dispose();
    }

    [Fact]
    public void ChangeMasterPassword_WrongCurrentPassword_ChangesNothing()
    {
        using var vault = CreateFast(VaultPath);
        var before = File.ReadAllBytes(VaultPath);
        var key = vault.VaultKeyForTests.ToArray();

        Assert.False(vault.ChangeMasterPassword("wrong", NewPassword));

        Assert.Equal(before, File.ReadAllBytes(VaultPath));
        Assert.Equal(key, vault.VaultKeyForTests.ToArray());
    }

    [Fact]
    public void ChangeMasterPassword_CanUpgradeTheKdf()
    {
        using var vault = CreateFast(VaultPath);
        var stronger = new Pbkdf2Sha256Kdf(2);

        Assert.True(vault.ChangeMasterPassword(Password, NewPassword, stronger));

        var header = VaultFile.Parse(File.ReadAllBytes(VaultPath)).Header;
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(File.ReadAllBytes(VaultPath).AsSpan(VaultHeader.KdfParametersOffset)));
        Assert.Equal(KdfId.Pbkdf2Sha256, header.Kdf.Id);
    }

    [Fact]
    public void ChangeMasterPassword_OnAVaultOpenedNormally_RefusesKdfBelowTheMinimum()
    {
        CreateFast(VaultPath).Dispose();
        using var vault = OpenOrFail();
        var before = File.ReadAllBytes(VaultPath);

        Assert.Throws<ArgumentException>(() => vault.ChangeMasterPassword(Password, NewPassword, FastKdf));
        Assert.Equal(before, File.ReadAllBytes(VaultPath));
    }

    [Fact]
    public void ChangeMasterPassword_OnAVaultOpenedNormally_RefusesAWeakNewPassword()
    {
        CreateFast(VaultPath).Dispose();
        using var vault = OpenOrFail();
        var before = File.ReadAllBytes(VaultPath);

        // Refused before the KDF runs: even the current password is not checked.
        var ex = Assert.Throws<ArgumentException>(() => vault.ChangeMasterPassword(Password, "password", Pbkdf2Sha256Kdf.Default));

        Assert.Equal("newPassword", ex.ParamName);
        Assert.Equal(before, File.ReadAllBytes(VaultPath));
        OpenOrFail(Password).Dispose();
    }

    [Fact]
    public void ChangeMasterPassword_FailedWrite_KeepsTheOldKeyAndFile()
    {
        using var vault = CreateFast(VaultPath);
        var before = File.ReadAllBytes(VaultPath);
        var key = vault.VaultKeyForTests.ToArray();
        Directory.CreateDirectory(VaultPath + ".tmp");

        AssertWriteFailed(() => vault.ChangeMasterPassword(Password, NewPassword));

        Assert.Equal(before, File.ReadAllBytes(VaultPath));
        Assert.Equal(key, vault.VaultKeyForTests.ToArray());

        // The session still matches the file: saving with the old key works and the old password opens it.
        Directory.Delete(VaultPath + ".tmp");
        vault.Save();
        OpenOrFail(Password).Dispose();
    }

    [Fact]
    public void SavedFiles_AreOwnerOnlyOnUnix()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // Windows protects the file through the user's profile folder instead.
        }

        using var vault = CreateFast(VaultPath);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(VaultPath));

        vault.Save();
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(VaultPath));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(VaultPath + ".bak"));
    }

    [Fact]
    public void Save_AfterAnotherSessionSaved_IsRefusedAndChangesNothing()
    {
        using var first = CreateFast(VaultPath);
        using var second = OpenOrFail();

        first.Content.Projects.Add(SampleProject());
        first.Save();
        var afterFirst = File.ReadAllBytes(VaultPath);
        var backup = File.ReadAllBytes(VaultPath + ".bak");

        second.Content.Projects.Add(SampleProject());
        second.Content.Projects.Add(SampleProject());
        Assert.Throws<VaultChangedOnDiskException>(second.Save);

        Assert.Equal(afterFirst, File.ReadAllBytes(VaultPath));
        Assert.Equal(backup, File.ReadAllBytes(VaultPath + ".bak"));
        Assert.False(File.Exists(VaultPath + ".tmp"));

        // The refused session is still open with its own changes, and the file holds the first session's.
        Assert.False(second.IsLocked);
        Assert.Equal(2, second.Content.Projects.Count);
        using var reopened = OpenOrFail();
        Assert.Single(reopened.Content.Projects);
    }

    [Fact]
    public void Save_IsRefusedAgainAfterARefusal()
    {
        using var first = CreateFast(VaultPath);
        using var second = OpenOrFail();
        first.Save();

        Assert.Throws<VaultChangedOnDiskException>(second.Save);
        Assert.Throws<VaultChangedOnDiskException>(second.Save);
    }

    [Fact]
    public void Save_SeveralTimesInARow_Succeeds()
    {
        using var vault = OpenAfterCreate();

        vault.Save();
        vault.Content.Projects.Add(SampleProject());
        vault.Save();
        vault.Save();

        using var reopened = OpenOrFail();
        Assert.Single(reopened.Content.Projects);
    }

    [Fact]
    public void Save_AfterTheFileWasDeleted_IsRefused()
    {
        using var vault = CreateFast(VaultPath);
        File.Delete(VaultPath);

        var ex = Assert.Throws<VaultChangedOnDiskException>(vault.Save);

        Assert.IsType<FileNotFoundException>(ex.InnerException);
        Assert.False(File.Exists(VaultPath));
        Assert.False(File.Exists(VaultPath + ".tmp"));
    }

    [Fact]
    public void Save_AfterTheFileWasReplacedWithSomethingTooLarge_IsRefused()
    {
        using var vault = CreateFast(VaultPath);
        using (var stream = new FileStream(VaultPath, FileMode.Truncate))
        {
            stream.SetLength(VaultFile.MaximumFileSize + 1L);
        }

        var ex = Assert.Throws<VaultChangedOnDiskException>(vault.Save);

        Assert.IsType<VaultFormatException>(ex.InnerException);
    }

    [Fact]
    public void Save_FileRewrittenWithTheSameBytes_IsNotAChange()
    {
        using var vault = CreateFast(VaultPath);
        var bytes = File.ReadAllBytes(VaultPath);

        // Same content, new modification time: what a copy or a sync tool might do. The check
        // compares the file's contents, not its timestamp.
        File.Delete(VaultPath);
        File.WriteAllBytes(VaultPath, bytes);
        File.SetLastWriteTimeUtc(VaultPath, DateTime.UtcNow.AddHours(1));

        vault.Save();
        OpenOrFail().Dispose();
    }

    [Fact]
    public void ChangeMasterPassword_AfterAnotherSessionSaved_IsRefusedAndKeepsTheOldPassword()
    {
        // The created session changes the password: only it may keep the fast test KDF.
        using var changer = CreateFast(VaultPath);
        using var other = OpenOrFail();
        other.Content.Projects.Add(SampleProject());
        other.Save();
        var afterOther = File.ReadAllBytes(VaultPath);
        var key = changer.VaultKeyForTests.ToArray();

        Assert.Throws<VaultChangedOnDiskException>(() => changer.ChangeMasterPassword(Password, NewPassword));

        Assert.Equal(afterOther, File.ReadAllBytes(VaultPath));
        Assert.Equal(key, changer.VaultKeyForTests.ToArray());
        Assert.True(File.Exists(VaultPath + ".bak"));
        OpenOrFail(Password).Dispose();
        Assert.False(VaultService.TryOpen(VaultPath, NewPassword, out _));
    }

    [Fact]
    public void ChangeMasterPassword_ThenSave_UsesTheNewFileVersion()
    {
        using var vault = CreateFast(VaultPath);

        Assert.True(vault.ChangeMasterPassword(Password, NewPassword));
        vault.Content.Projects.Add(SampleProject());
        vault.Save();

        using var reopened = OpenOrFail(NewPassword);
        Assert.Single(reopened.Content.Projects);
    }

    [Fact]
    public void SaveAs_AfterARefusedSave_KeepsBothVersions()
    {
        using var first = CreateFast(VaultPath);
        using var second = OpenOrFail();
        first.Content.Projects.Add(SampleProject());
        first.Save();
        var afterFirst = File.ReadAllBytes(VaultPath);

        second.Content.Projects.Add(SampleProject());
        second.Content.Projects.Add(SampleProject());
        Assert.Throws<VaultChangedOnDiskException>(second.Save);
        var copyPath = _dir.File("copy.passman");
        second.SaveAs(copyPath);

        Assert.Equal(copyPath, second.Path);
        Assert.Equal(afterFirst, File.ReadAllBytes(VaultPath));
        Assert.False(File.Exists(copyPath + ".tmp"));
        Assert.False(File.Exists(copyPath + ".bak"));
        Assert.True(VaultService.TryOpen(copyPath, Password, out var copy));
        using (copy)
        {
            Assert.Equal(2, copy!.Content.Projects.Count);
        }
    }

    [Fact]
    public void SaveAs_ThenSave_WritesTheNewFileOnly()
    {
        using var vault = CreateFast(VaultPath);
        var original = File.ReadAllBytes(VaultPath);
        var copyPath = _dir.File("copy.passman");
        vault.SaveAs(copyPath);

        vault.Content.Projects.Add(SampleProject());
        vault.Save();

        Assert.Equal(original, File.ReadAllBytes(VaultPath));
        Assert.True(File.Exists(copyPath + ".bak"));
        Assert.True(VaultService.TryOpen(copyPath, Password, out var copy));
        using (copy)
        {
            Assert.Single(copy!.Content.Projects);
        }
    }

    [Fact]
    public void SaveAs_UsesTheSamePasswordAndANewPayloadNonce()
    {
        using var vault = CreateFast(VaultPath);
        var copyPath = _dir.File("copy.passman");

        vault.SaveAs(copyPath);

        var original = File.ReadAllBytes(VaultPath);
        var copy = File.ReadAllBytes(copyPath);
        Assert.Equal(original.AsSpan(0, PayloadNonceOffset).ToArray(), copy.AsSpan(0, PayloadNonceOffset).ToArray());
        Assert.NotEqual(original.AsSpan(PayloadNonceOffset, 12).ToArray(), copy.AsSpan(PayloadNonceOffset, 12).ToArray());
        Assert.False(VaultService.TryOpen(copyPath, NewPassword, out _));
    }

    [Fact]
    public void SaveAs_ToAnExistingFile_IsRefusedAndChangesNothing()
    {
        using var vault = CreateFast(VaultPath);
        var otherPath = _dir.File("other.passman");
        File.WriteAllText(otherPath, "not mine");

        Assert.Throws<IOException>(() => vault.SaveAs(otherPath));
        Assert.Throws<IOException>(() => vault.SaveAs(VaultPath));

        Assert.Equal("not mine", File.ReadAllText(otherPath));
        Assert.Equal(VaultPath, vault.Path);
        vault.Save();
    }

    [Fact]
    public void SaveAs_IntoAMissingFolder_FailsAndKeepsThePath()
    {
        using var vault = CreateFast(VaultPath);

        AssertWriteFailed(() => vault.SaveAs(_dir.File(Path.Combine("missing", "copy.passman"))));

        Assert.Equal(VaultPath, vault.Path);
        vault.Save();
    }

    [Fact]
    public void SaveAs_WhenLocked_Throws()
    {
        var vault = CreateFast(VaultPath);
        vault.Lock();

        Assert.Throws<ObjectDisposedException>(() => vault.SaveAs(_dir.File("copy.passman")));
    }

    // Opening reads the file and remembers its hash: a different path from Create, which hashes what it wrote.
    private UnlockedVault OpenAfterCreate()
    {
        CreateFast(VaultPath).Dispose();
        return OpenOrFail();
    }
}
