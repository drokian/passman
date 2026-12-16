using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace Passman.Core.Cryptography;

/// <summary>
/// PBKDF2 with HMAC-SHA256 (RFC 8018), the built-in alternative to Argon2id.
/// </summary>
/// <remarks>
/// <para>
/// PBKDF2 simply repeats HMAC-SHA256 <see cref="Iterations"/> times. It is <em>not</em>
/// memory-hard, so GPUs compute it cheaply and it needs a very high iteration count to stay
/// useful. Passman offers it because it is built into .NET and makes a good contrast with
/// Argon2id (docs/security-design.md, section 3).
/// </para>
/// <para>Parameter block in the header (4 bytes, little-endian): iterations (u32).</para>
/// </remarks>
public sealed class Pbkdf2Sha256Kdf : IKeyDerivationFunction
{
    /// <summary>Default iterations: the OWASP recommendation for PBKDF2-HMAC-SHA256.</summary>
    public const int DefaultIterations = 600_000;

    /// <summary>Minimum iterations for a new vault (the OWASP recommendation).</summary>
    public const int MinimumIterations = 600_000;

    /// <summary>
    /// Hostile-file limit: at most 10,000,000 iterations, about 17 times the default.
    /// A crafted file can then force only a few seconds of work before the password is checked.
    /// </summary>
    public const int MaximumIterations = 10_000_000;

    /// <summary>Length of the parameter block in the vault header.</summary>
    public const int ParameterBlockLength = 4;

    /// <summary>Creates a PBKDF2 instance after checking the hostile-file limits.</summary>
    /// <param name="iterations">1 to <see cref="MaximumIterations"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the limits.</exception>
    public Pbkdf2Sha256Kdf(int iterations)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(iterations, MaximumIterations);
        Iterations = iterations;
    }

    /// <summary>An instance with the default parameters (600,000 iterations).</summary>
    public static Pbkdf2Sha256Kdf Default { get; } = new(DefaultIterations);

    /// <summary>Number of HMAC-SHA256 iterations.</summary>
    public int Iterations { get; }

    /// <inheritdoc />
    public KdfId Id => KdfId.Pbkdf2Sha256;

    /// <inheritdoc />
    public int ParametersLength => ParameterBlockLength;

    /// <inheritdoc />
    public bool MeetsMinimumForNewVault => Iterations >= MinimumIterations;

    /// <summary>Reads the parameter block of a vault header.</summary>
    /// <param name="parameters">The parameter block.</param>
    /// <returns>The instance described by the block.</returns>
    /// <exception cref="InvalidDataException">The block has the wrong length or the value is outside the limits.</exception>
    public static Pbkdf2Sha256Kdf ReadParameters(ReadOnlySpan<byte> parameters)
    {
        if (parameters.Length != ParameterBlockLength)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"PBKDF2 parameters must be {ParameterBlockLength} bytes, not {parameters.Length}."));
        }

        var iterations = BinaryPrimitives.ReadUInt32LittleEndian(parameters);
        if (iterations is < 1 or > MaximumIterations)
        {
            throw new InvalidDataException("PBKDF2 iterations are outside the allowed limits.");
        }

        return new Pbkdf2Sha256Kdf((int)iterations);
    }

    /// <inheritdoc />
    public void WriteParameters(Span<byte> destination)
    {
        if (destination.Length != ParameterBlockLength)
        {
            throw new ArgumentException($"The destination must be {ParameterBlockLength} bytes.", nameof(destination));
        }

        BinaryPrimitives.WriteUInt32LittleEndian(destination, (uint)Iterations);
    }

    /// <inheritdoc />
    public void DeriveKey(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, Span<byte> key)
    {
        if (salt.Length != CryptoSizes.SaltSize)
        {
            throw new ArgumentException($"The salt must be {CryptoSizes.SaltSize} bytes.", nameof(salt));
        }

        if (key.Length != CryptoSizes.KeySize)
        {
            throw new ArgumentException($"The key must be {CryptoSizes.KeySize} bytes.", nameof(key));
        }

        DeriveRaw(password, salt, Iterations, key);
    }

    /// <summary>
    /// Runs PBKDF2-HMAC-SHA256 without Passman's limits. Only for known-answer tests, whose
    /// published vectors use low iteration counts and 64-byte outputs.
    /// </summary>
    internal static void DeriveRaw(ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, int iterations, Span<byte> output) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, output, iterations, HashAlgorithmName.SHA256);
}
