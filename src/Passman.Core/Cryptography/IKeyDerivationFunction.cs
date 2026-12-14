namespace Passman.Core.Cryptography;

/// <summary>
/// Turns a master password into the 32-byte key-encryption key (KEK).
/// </summary>
/// <remarks>
/// <para>
/// An instance carries its own parameters (for example Argon2id memory, iterations and
/// parallelism). It writes them into the vault header and is recreated from the header with
/// <see cref="KeyDerivationFunctions.ReadFromHeader"/>, so old vaults keep opening when
/// defaults change or new algorithms are added (docs/security-design.md, section 8).
/// </para>
/// <para>
/// Every instance that can be constructed is within the hostile-file limits, so it is safe to
/// run. That alone does not make it strong enough for a <em>new</em> vault: check
/// <see cref="MeetsMinimumForNewVault"/> before creating one.
/// </para>
/// </remarks>
public interface IKeyDerivationFunction
{
    /// <summary>The id stored in the vault header.</summary>
    KdfId Id { get; }

    /// <summary>The length in bytes of the parameter block written by <see cref="WriteParameters"/>.</summary>
    int ParametersLength { get; }

    /// <summary>
    /// Whether the parameters reach the minimum Passman accepts when creating a vault or
    /// changing the master password (the OWASP recommendations).
    /// </summary>
    /// <remarks>
    /// Opening an existing vault does not require this: if the minimum is raised in a later
    /// version, older vaults must still open so that they can be upgraded.
    /// </remarks>
    bool MeetsMinimumForNewVault { get; }

    /// <summary>Writes the parameter block (little-endian) for the vault header.</summary>
    /// <param name="destination">Exactly <see cref="ParametersLength"/> bytes.</param>
    void WriteParameters(Span<byte> destination);

    /// <summary>Derives the key-encryption key.</summary>
    /// <param name="password">The master password as bytes.</param>
    /// <param name="salt">Exactly <see cref="CryptoSizes.SaltSize"/> random bytes from the vault header.</param>
    /// <param name="key">
    /// Receives exactly <see cref="CryptoSizes.KeySize"/> bytes. Allocate it with
    /// <see cref="CryptoSizes.AllocateKeyBuffer"/> and zero it as soon as it is no longer needed.
    /// </param>
    void DeriveKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, Span<byte> key);
}
