using System.Buffers;

namespace AxiomSharp.Streaming;

/// <summary>
/// Bytes of one block in an array from a pool. Whoever holds the block owns it and disposes it once when done, or passes
/// it on and then no longer touches it. Only the first <see cref="Dispose"/> returns the array.
/// </summary>
public sealed class PooledBlock : IMemoryOwner<byte>
{
    private readonly ArrayPool<byte> _pool;
    private byte[]? _array;

    private PooledBlock(ArrayPool<byte> pool, int length)
    {
        _pool = pool;
        _array = pool.Rent(length);
        Length = length;
    }

    /// <summary>The number of bytes of the block.</summary>
    public int Length { get; }

    /// <summary>The bytes, exactly <see cref="Length"/> of them; their content is undefined after <see cref="Rent"/>.</summary>
    /// <exception cref="ObjectDisposedException">The block has been returned.</exception>
    public Memory<byte> Memory => _array is { } array
        ? array.AsMemory(0, Length)
        : throw new ObjectDisposedException(nameof(PooledBlock));

    /// <summary>A block of the given length from <paramref name="pool"/>, by default the shared pool.</summary>
    public static PooledBlock Rent(int length, ArrayPool<byte>? pool = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return new PooledBlock(pool ?? ArrayPool<byte>.Shared, length);
    }

    /// <summary>Returns the array to the pool.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _array, null) is { } array)
        {
            _pool.Return(array);
        }
    }
}
