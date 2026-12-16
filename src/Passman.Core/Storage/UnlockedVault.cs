using System.Security.Cryptography;
using Passman.Core.Cryptography;
using Passman.Core.FileFormat;
using Passman.Core.Model;
using Passman.Core.Passwords;

namespace Passman.Core.Storage;

/// <summary>
/// A vault that is open: its decrypted <see cref="Content"/> and the vault key that encrypts it.
/// Create one with <see cref="VaultService.Create"/> or <see cref="VaultService.TryOpen"/>.
/// </summary>
/// <remarks>
/// <para>
/// The vault key stays in a pinned buffer only while the vault is unlocked. <see cref="Lock"/>
/// (or <see cref="Dispose"/>) zeroes it and releases the content; after that every member
/// except <see cref="IsLocked"/>, <see cref="Path"/> and <see cref="Lock"/> throws
/// <see cref="ObjectDisposedException"/>.
/// </para>
/// <para>This class is not thread-safe.</para>
/// </remarks>
public sealed class UnlockedVault : IDisposable
{
    private readonly bool _enforceMinimum;
    private VaultHeader _header;
    private byte[] _vaultKey;
    private Vault? _content;

    // SHA-256 of the file as this session last read or wrote it. A save is refused if the file
    // on disk no longer matches, so another program's changes are never silently overwritten.
    private byte[] _fileHash;

    internal UnlockedVault(string path, VaultHeader header, byte[] vaultKey, Vault content, byte[] fileHash, bool enforceMinimum)
    {
        Path = path;
        _header = header;
        _vaultKey = vaultKey;
        _content = content;
        _fileHash = fileHash;
        _enforceMinimum = enforceMinimum;
    }

    /// <summary>The full path of the vault file.</summary>
    public string Path { get; }

    /// <summary>Whether <see cref="Lock"/> has been called.</summary>
    public bool IsLocked => _content is null;

    /// <summary>The decrypted vault content. Change it, then call <see cref="Save"/>.</summary>
    public Vault Content => _content ?? throw Locked();

    /// <summary>The key derivation function and parameters that protect the vault.</summary>
    public IKeyDerivationFunction Kdf => IsLocked ? throw Locked() : _header.Kdf;

    /// <summary>
    /// Encrypts <see cref="Content"/> with the vault key and a new nonce and replaces the file
    /// atomically. The previous version is kept as <c>.bak</c> next to the vault.
    /// </summary>
    /// <remarks>
    /// <para>Saving does not run the KDF: the header and its wrapped vault key do not change.</para>
    /// <para>
    /// Before replacing the file, Passman checks that it is still the version this session
    /// opened or last saved. If another program (a second copy of Passman, a sync tool) changed
    /// it in the meantime, the save is refused instead of silently discarding those changes.
    /// </para>
    /// </remarks>
    /// <exception cref="VaultChangedOnDiskException">The file was changed or removed by someone else. Nothing was written; this session is unchanged.</exception>
    /// <exception cref="IOException">The file cannot be written. The vault on disk is unchanged.</exception>
    /// <exception cref="UnauthorizedAccessException">The file or folder is not writable. The vault on disk is unchanged.</exception>
    public void Save()
    {
        var content = Content;
        _fileHash = VaultFileWriter.Write(Path, _header, _vaultKey, content, _fileHash);
    }

    /// <summary>
    /// Changes the master password. A new vault key, salt and nonces are generated and the
    /// content is re-encrypted and saved (docs/security-design.md, section 4).
    /// </summary>
    /// <param name="currentPassword">
    /// The current master password. It is checked again even though the vault is unlocked, so
    /// someone at an unlocked computer cannot change it.
    /// </param>
    /// <param name="newPassword">The new master password.</param>
    /// <param name="kdf">
    /// The KDF for the new password, or <see langword="null"/> to keep the current algorithm
    /// and parameters. Must meet <see cref="IKeyDerivationFunction.MeetsMinimumForNewVault"/>.
    /// </param>
    /// <returns><see langword="false"/> if <paramref name="currentPassword"/> is wrong; nothing is changed.</returns>
    /// <remarks>
    /// <para>
    /// The change is committed last: if writing the file fails, the exception propagates and
    /// this object keeps the old key and header, matching the file on disk.
    /// </para>
    /// <para>
    /// After a successful change the <c>.bak</c> file is deleted: it holds the previous version,
    /// which the <em>old</em> password still opens. If the password was changed because it
    /// leaked, that backup would expose everything. Deleting a file does not erase its bytes
    /// from the disk, so copies made earlier (and the disk's free space) are outside this
    /// protection.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// The new password is weaker than <see cref="MasterPasswordPolicy.MinimumScore"/>, the KDF
    /// parameters are below the minimum for a new vault, or a password is not valid Unicode.
    /// </exception>
    /// <exception cref="VaultChangedOnDiskException">The file was changed or removed by someone else. Nothing was written; the old password and key stay in use.</exception>
    /// <exception cref="IOException">The file cannot be written. The vault on disk is unchanged.</exception>
    /// <exception cref="UnauthorizedAccessException">The file or folder is not writable. The vault on disk is unchanged.</exception>
    public bool ChangeMasterPassword(string currentPassword, string newPassword, IKeyDerivationFunction? kdf = null)
    {
        ArgumentNullException.ThrowIfNull(currentPassword);
        ArgumentNullException.ThrowIfNull(newPassword);
        var content = Content;
        kdf ??= _header.Kdf;
        if (_enforceMinimum && !kdf.MeetsMinimumForNewVault)
        {
            throw new ArgumentException("The KDF parameters are below the minimum for a new vault.", nameof(kdf));
        }

        if (_enforceMinimum)
        {
            VaultService.EnsureAcceptableMasterPassword(newPassword, nameof(newPassword));
        }

        if (!VerifyPassword(currentPassword))
        {
            return false;
        }

        var newKey = CryptoSizes.AllocateKeyBuffer();
        RandomNumberGenerator.Fill(newKey);
        var password = PasswordEncoding.GetBytes(newPassword);
        try
        {
            var newHeader = _enforceMinimum
                ? VaultHeader.Create(kdf, password, newKey)
                : VaultHeader.CreateWithoutMinimum(kdf, password, newKey);
            var fileHash = VaultFileWriter.Write(Path, newHeader, newKey, content, _fileHash);

            // Committed: the file on disk now uses the new key.
            CryptographicOperations.ZeroMemory(_vaultKey);
            _vaultKey = newKey;
            _header = newHeader;
            _fileHash = fileHash;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(newKey);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
        }

        // Best effort: the change is already committed, so a failure here must not report it as failed.
        VaultFileWriter.TryDelete(Path + VaultFileWriter.BackupExtension);
        return true;
    }

    /// <summary>Zeroes the vault key and releases the decrypted content. Safe to call more than once.</summary>
    public void Lock()
    {
        CryptographicOperations.ZeroMemory(_vaultKey);
        _content = null;
    }

    /// <summary>Same as <see cref="Lock"/>.</summary>
    public void Dispose() => Lock();

    /// <summary>The vault key, for tests that check key rotation and zeroing.</summary>
    internal ReadOnlySpan<byte> VaultKeyForTests => _vaultKey;

    private bool VerifyPassword(string candidate)
    {
        // Unwrapping with the stored header runs the KDF and checks the GCM tag: the same check
        // as opening, so it cannot be bypassed with timing or partial matches.
        var password = PasswordEncoding.GetBytes(candidate);
        var key = CryptoSizes.AllocateKeyBuffer();
        try
        {
            return _header.TryUnwrapVaultKey(password, key);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(password);
        }
    }

    private static ObjectDisposedException Locked() =>
        new(nameof(UnlockedVault), "The vault is locked. Open it again with VaultService.TryOpen.");
}
