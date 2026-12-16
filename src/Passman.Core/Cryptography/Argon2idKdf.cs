using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using Konscious.Security.Cryptography;

namespace Passman.Core.Cryptography;

/// <summary>
/// Argon2id (RFC 9106), the default key derivation function.
/// </summary>
/// <remarks>
/// <para>
/// Argon2id is <em>memory-hard</em>: every derivation fills a large block of memory. Attackers
/// who guess passwords on GPUs or custom chips can run many guesses in parallel, but each guess
/// still needs its own <see cref="MemoryKiB"/> of fast memory, which is what makes guessing
/// expensive (docs/security-design.md, section 3).
/// </para>
/// <para>
/// .NET has no built-in Argon2, so the computation is done by the pure C#
/// <c>Konscious.Security.Cryptography.Argon2</c> package. Its output is checked against the
/// RFC 9106 test vector in the test suite.
/// </para>
/// <para>Parameter block in the header (12 bytes, little-endian): memory KiB (u32), iterations (u32), parallelism (u32).</para>
/// </remarks>
public sealed class Argon2idKdf : IKeyDerivationFunction
{
    /// <summary>Default memory: 64 MiB (the second recommended option of RFC 9106).</summary>
    public const int DefaultMemoryKiB = 64 * 1024;

    /// <summary>Default number of passes over the memory.</summary>
    public const int DefaultIterations = 3;

    /// <summary>Default number of lanes.</summary>
    public const int DefaultParallelism = 4;

    /// <summary>OWASP minimum memory for a new vault: 19 MiB.</summary>
    public const int MinimumMemoryKiB = 19 * 1024;

    /// <summary>OWASP minimum iterations for a new vault (together with <see cref="MinimumMemoryKiB"/>).</summary>
    public const int MinimumIterations = 2;

    /// <summary>Minimum parallelism for a new vault.</summary>
    public const int MinimumParallelism = 1;

    // The hostile-file limits below decide how much work a crafted vault file can force
    // before the password is checked. The worst case (1 GiB, 10 passes, 1 lane) takes about
    // 10 seconds on a modern desktop and under a minute on a slow laptop, and it fits in the
    // RAM of an ordinary computer. They still leave room for settings 16 times stronger than the default.

    /// <summary>Hostile-file limit: at most 1 GiB of memory.</summary>
    public const int MaximumMemoryKiB = 1024 * 1024;

    /// <summary>Hostile-file limit: at most 10 iterations.</summary>
    public const int MaximumIterations = 10;

    /// <summary>Hostile-file limit: at most 16 lanes.</summary>
    public const int MaximumParallelism = 16;

    /// <summary>Length of the parameter block in the vault header.</summary>
    public const int ParameterBlockLength = 12;

    /// <summary>
    /// Creates an Argon2id instance after checking the hostile-file limits.
    /// </summary>
    /// <param name="memoryKiB">Memory in KiB: at least 8 × <paramref name="parallelism"/> (RFC 9106), at most <see cref="MaximumMemoryKiB"/>.</param>
    /// <param name="iterations">Passes: 1 to <see cref="MaximumIterations"/>.</param>
    /// <param name="parallelism">Lanes: 1 to <see cref="MaximumParallelism"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is outside the limits.</exception>
    public Argon2idKdf(int memoryKiB, int iterations, int parallelism)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(parallelism, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(parallelism, MaximumParallelism);
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(iterations, MaximumIterations);
        ArgumentOutOfRangeException.ThrowIfLessThan(memoryKiB, 8 * parallelism);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(memoryKiB, MaximumMemoryKiB);

        MemoryKiB = memoryKiB;
        Iterations = iterations;
        Parallelism = parallelism;
    }

    /// <summary>An instance with the default parameters (64 MiB, 3 iterations, 4 lanes).</summary>
    public static Argon2idKdf Default { get; } = new(DefaultMemoryKiB, DefaultIterations, DefaultParallelism);

    /// <summary>Memory per derivation, in KiB.</summary>
    public int MemoryKiB { get; }

    /// <summary>Number of passes over the memory.</summary>
    public int Iterations { get; }

    /// <summary>Number of lanes computed in parallel.</summary>
    public int Parallelism { get; }

    /// <inheritdoc />
    public KdfId Id => KdfId.Argon2id;

    /// <inheritdoc />
    public int ParametersLength => ParameterBlockLength;

    /// <inheritdoc />
    public bool MeetsMinimumForNewVault =>
        MemoryKiB >= MinimumMemoryKiB && Iterations >= MinimumIterations && Parallelism >= MinimumParallelism;

    /// <summary>
    /// Reads the parameter block of a vault header.
    /// </summary>
    /// <param name="parameters">The parameter block.</param>
    /// <returns>The instance described by the block.</returns>
    /// <exception cref="InvalidDataException">The block has the wrong length or a value is outside the limits.</exception>
    public static Argon2idKdf ReadParameters(ReadOnlySpan<byte> parameters)
    {
        if (parameters.Length != ParameterBlockLength)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Argon2id parameters must be {ParameterBlockLength} bytes, not {parameters.Length}."));
        }

        var memory = BinaryPrimitives.ReadUInt32LittleEndian(parameters);
        var iterations = BinaryPrimitives.ReadUInt32LittleEndian(parameters[4..]);
        var parallelism = BinaryPrimitives.ReadUInt32LittleEndian(parameters[8..]);

        // Compare as unsigned first: a huge u32 must not wrap around to a negative int.
        if (memory > MaximumMemoryKiB || iterations > MaximumIterations || parallelism > MaximumParallelism)
        {
            throw new InvalidDataException("Argon2id parameters exceed the allowed limits.");
        }

        try
        {
            return new Argon2idKdf((int)memory, (int)iterations, (int)parallelism);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new InvalidDataException("Argon2id parameters are outside the allowed limits.", ex);
        }
    }

    /// <inheritdoc />
    public void WriteParameters(Span<byte> destination)
    {
        if (destination.Length != ParameterBlockLength)
        {
            throw new ArgumentException($"The destination must be {ParameterBlockLength} bytes.", nameof(destination));
        }

        BinaryPrimitives.WriteUInt32LittleEndian(destination, (uint)MemoryKiB);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[4..], (uint)Iterations);
        BinaryPrimitives.WriteUInt32LittleEndian(destination[8..], (uint)Parallelism);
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

        DeriveRaw(password, salt, secret: [], associatedData: [], MemoryKiB, Iterations, Parallelism, key);
    }

    /// <summary>
    /// Runs Argon2id without any of Passman's limits. Only for known-answer tests, whose
    /// published vectors use tiny parameters, a secret key and associated data.
    /// </summary>
    internal static void DeriveRaw(
        ReadOnlySpan<byte> password,
        ReadOnlySpan<byte> salt,
        ReadOnlySpan<byte> secret,
        ReadOnlySpan<byte> associatedData,
        int memoryKiB,
        int iterations,
        int parallelism,
        Span<byte> output)
    {
        // The library takes byte[] and returns byte[]. Copy the password into a pinned array and
        // zero both arrays afterwards, so no stray copies of secrets stay on the heap.
        var passwordCopy = GC.AllocateArray<byte>(password.Length, pinned: true);
        byte[]? result = null;
        try
        {
            password.CopyTo(passwordCopy);
            using var argon2 = new Argon2id(passwordCopy)
            {
                Salt = salt.ToArray(),
                KnownSecret = secret.IsEmpty ? null : secret.ToArray(),
                AssociatedData = associatedData.IsEmpty ? null : associatedData.ToArray(),
                MemorySize = memoryKiB,
                Iterations = iterations,
                DegreeOfParallelism = parallelism,
            };
            result = argon2.GetBytes(output.Length);
            result.CopyTo(output);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordCopy);
            if (result is not null)
            {
                CryptographicOperations.ZeroMemory(result);
            }
        }
    }
}
