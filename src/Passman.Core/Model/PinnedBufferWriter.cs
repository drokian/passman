using System.Buffers;
using System.Security.Cryptography;

namespace Passman.Core.Model;

/// <summary>
/// An <see cref="IBufferWriter{T}"/> that keeps everything written to it in pinned arrays and
/// zeroes every array it lets go of.
/// </summary>
/// <remarks>
/// The serialized payload contains every secret in plain text. The default serializer helpers
/// grow their buffers by copying into larger, pooled arrays and leave the old ones behind.
/// Writing into this class instead means each discarded copy is erased, and the GC never moves
/// the data (docs/security-design.md, section 9). This narrows the problem rather than solving
/// it: the serializer may still use short-lived internal buffers for long strings, and the
/// source strings themselves cannot be erased.
/// </remarks>
internal sealed class PinnedBufferWriter : IBufferWriter<byte>, IDisposable
{
    private byte[] _buffer;
    private int _written;

    public PinnedBufferWriter(int initialCapacity = 4096)
    {
        _buffer = GC.AllocateArray<byte>(Math.Max(initialCapacity, 1), pinned: true);
    }

    /// <summary>The bytes written so far.</summary>
    public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _written);

    /// <summary>The current backing array. Only for tests that check old arrays are zeroed.</summary>
    internal byte[] Buffer => _buffer;

    public void Advance(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _buffer.Length - _written);
        _written += count;
    }

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        EnsureCapacity(sizeHint);
        return _buffer.AsMemory(_written);
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        EnsureCapacity(sizeHint);
        return _buffer.AsSpan(_written);
    }

    /// <summary>Copies the written bytes into a new pinned array of exactly the right size.</summary>
    public byte[] ToPinnedArray()
    {
        var result = GC.AllocateArray<byte>(_written, pinned: true);
        WrittenSpan.CopyTo(result);
        return result;
    }

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_buffer);
        _written = 0;
    }

    private void EnsureCapacity(int sizeHint)
    {
        var needed = Math.Max(sizeHint, 1);
        if (_buffer.Length - _written >= needed)
        {
            return;
        }

        var newSize = Math.Max(_buffer.Length * 2, checked(_written + needed));
        var larger = GC.AllocateArray<byte>(newSize, pinned: true);
        WrittenSpan.CopyTo(larger);
        CryptographicOperations.ZeroMemory(_buffer);
        _buffer = larger;
    }
}
