using System.Security.Cryptography;
using Passman.Core.Cryptography;
using Passman.Core.FileFormat;
using Passman.Core.Model;
using Passman.Core.Passwords;

namespace Passman.Core.Storage;

/// <summary>
/// Creates and opens vault files (docs/security-design.md, section 7). Both return an
/// <see cref="UnlockedVault"/>, which saves, changes the master password and locks.
/// </summary>
public static class VaultService
{
    /// <summary>
    /// Creates a new vault file with a random vault key and an empty <see cref="Vault"/>.
    /// </summary>
    /// <param name="path">Where to create the file. It must not exist yet: an existing vault is never overwritten.</param>
    /// <param name="masterPassword">The master password. It is normalized to NFC and encoded as UTF-8 (<see cref="PasswordEncoding"/>).</param>
    /// <param name="kdf">The key derivation function, or <see langword="null"/> for <see cref="KeyDerivationFunctions.Default"/>.</param>
    /// <returns>The new vault, unlocked.</returns>
    /// <exception cref="IOException">The file already exists or cannot be written.</exception>
    /// <exception cref="ArgumentException">
    /// The master password is weaker than <see cref="MasterPasswordPolicy.MinimumScore"/>, the KDF
    /// parameters are below the minimum for a new vault, or the password is not valid Unicode.
    /// </exception>
    public static UnlockedVault Create(string path, string masterPassword, IKeyDerivationFunction? kdf = null) =>
        CreateCore(path, masterPassword, kdf ?? KeyDerivationFunctions.Default, enforceMinimum: true);

    /// <summary>Creates a vault without the new-vault KDF minimum. Only for tests, which need fast KDFs.</summary>
    internal static UnlockedVault CreateCore(string path, string masterPassword, IKeyDerivationFunction kdf, bool enforceMinimum)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(masterPassword);
        ArgumentNullException.ThrowIfNull(kdf);
        if (enforceMinimum)
        {
            EnsureAcceptableMasterPassword(masterPassword, nameof(masterPassword));
        }

        var fullPath = Path.GetFullPath(path);
        if (File.Exists(fullPath))
        {
            throw new IOException($"A file already exists at '{fullPath}'.");
        }

        var vaultKey = CryptoSizes.AllocateKeyBuffer();
        RandomNumberGenerator.Fill(vaultKey);
        var password = PasswordEncoding.GetBytes(masterPassword);
        try
        {
            var header = enforceMinimum
                ? VaultHeader.Create(kdf, password, vaultKey)
                : VaultHeader.CreateWithoutMinimum(kdf, password, vaultKey);
            var content = new Vault { CreatedUtc = TruncateToSeconds(DateTime.UtcNow) };

            var fileHash = VaultFileWriter.Write(fullPath, header, vaultKey, content, expectedFileHash: null);

            // The UnlockedVault now owns vaultKey; it is zeroed on Lock.
            return new UnlockedVault(fullPath, header, vaultKey, content, fileHash, enforceMinimum);
        }
        catch
        {
            CryptographicOperations.ZeroMemory(vaultKey);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
        }
    }

    /// <summary>
    /// Opens a vault file: validates the structure, derives the KEK, unwraps the vault key and
    /// decrypts the payload.
    /// </summary>
    /// <param name="path">The vault file.</param>
    /// <param name="masterPassword">The master password.</param>
    /// <param name="vault">The unlocked vault, or <see langword="null"/> when this method returns <see langword="false"/>.</param>
    /// <returns>
    /// <see langword="false"/> if the password is wrong <em>or</em> an encrypted part of the file
    /// was modified. Passman cannot tell the two apart and shows one message for both
    /// ("Wrong master password or damaged file"), so they share one result.
    /// </returns>
    /// <exception cref="VaultFormatException">
    /// The file is not a valid vault (checked before any key is derived), or its decrypted
    /// payload does not match the schema.
    /// </exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="ArgumentException">The password is not valid Unicode.</exception>
    public static bool TryOpen(string path, string masterPassword, out UnlockedVault? vault)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(masterPassword);

        var fullPath = Path.GetFullPath(path);
        var bytes = VaultFileWriter.ReadVaultBytes(fullPath);
        var file = VaultFile.Parse(bytes);

        var vaultKey = CryptoSizes.AllocateKeyBuffer();
        var password = PasswordEncoding.GetBytes(masterPassword);
        byte[]? json = null;
        try
        {
            if (!file.Header.TryUnwrapVaultKey(password, vaultKey) || !file.TryDecryptPayload(vaultKey, out json))
            {
                CryptographicOperations.ZeroMemory(vaultKey);
                vault = null;
                return false;
            }

            var content = VaultPayload.Deserialize(json!);
            vault = new UnlockedVault(fullPath, file.Header, vaultKey, content, VaultFileWriter.HashFile(bytes), enforceMinimum: true);
            return true;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(vaultKey);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
            if (json is not null)
            {
                CryptographicOperations.ZeroMemory(json);
            }
        }
    }

    /// <summary>Refuses a master password below <see cref="MasterPasswordPolicy.MinimumScore"/>.</summary>
    /// <exception cref="ArgumentException">The password is too weak.</exception>
    internal static void EnsureAcceptableMasterPassword(string masterPassword, string parameterName)
    {
        if (!MasterPasswordPolicy.IsAcceptable(masterPassword))
        {
            throw new ArgumentException("The master password is too weak for a vault.", parameterName);
        }
    }

    /// <summary>The payload stores dates to the second (ISO 8601 with <c>Z</c>).</summary>
    internal static DateTime TruncateToSeconds(DateTime utc) =>
        new(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
}
