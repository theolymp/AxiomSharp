#nullable enable

using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace AxiomSharp.Algorithms;

/// <summary>
/// Sorts numbers with a vectorised sorting network: <c>NetworkSort.Sort(values)</c>. The comparisons do not depend on the values, only on the length, so
/// the running time is the same for sorted, random and adversarial input.
/// </summary>
/// <remarks>
/// <para>Element types: <c>sbyte</c>, <c>byte</c>, <c>short</c>, <c>ushort</c>, <c>char</c>, <c>int</c>, <c>uint</c>, <c>long</c>, <c>ulong</c>,
/// <c>Half</c>, <c>float</c>, <c>double</c> (the network), <c>Int128</c> and <c>UInt128</c> (two stable network passes over the 64-bit halves), and
/// <c>decimal</c> (no vector instructions: the values are sorted with the scalar <see cref="MemoryExtensions.Sort{T}(Span{T})"/>). Floating-point numbers follow the
/// IEEE 754 total order: negative NaN (this is <c>double.NaN</c> in .NET), $-\infty$, ..., $-0$, $+0$, ..., $+\infty$, positive NaN.</para>
/// <para>The network needs $O(n\log^2 n)$ comparisons, but 4 to 16 of them run in one instruction. The instruction set (AVX-512, AVX2 or 128-bit vectors) is
/// chosen at run time.</para>
/// <para>Any other type, for example <c>Rational</c>, is sorted by a comparer: the overloads with <c>IComparer&lt;T&gt;</c> run a scalar network
/// (<see cref="SortAlgorithm.Bitonic"/>), so they make $O(n\log^2 n)$ calls of the comparer and use no vector instructions.</para>
/// </remarks>
public static class NetworkSort
{
    private static readonly int Widest = Vector512.IsHardwareAccelerated && Avx512F.IsSupported ? 512 : Avx2.IsSupported ? 256 : 128;

    /// <summary><c>true</c> if <typeparamref name="T"/> is one of the supported element types.</summary>
    public static bool IsSupported<T>() => Narrow<T>() || Four<T>() || Eight<T>() || Wide<T>() || typeof(T) == typeof(decimal);

    /// <summary>Sorts in ascending order by <paramref name="comparer"/>, in place. Any element type is allowed.</summary>
    /// <remarks>Scalar network with $O(n\log^2 n)$ calls of the comparer; not stable (equal elements may swap).</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is <c>null</c>.</exception>
    public static void Sort<T>(Span<T> values, IComparer<T> comparer)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        SortAlgorithm.Bitonic.Sort(values, comparer);
    }

    /// <summary>Sorts in descending order by <paramref name="comparer"/>, in place.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is <c>null</c>.</exception>
    public static void SortDescending<T>(Span<T> values, IComparer<T> comparer)
    {
        Sort(values, comparer);
        values.Reverse();
    }

    /// <summary>Sorts in ascending order, in place.</summary>
    /// <exception cref="NotSupportedException">The element type is not supported.</exception>
    public static void Sort<T>(Span<T> values) where T : unmanaged, INumberBase<T> => Sort(values, Widest);

    internal static void Sort<T>(Span<T> values, int width) where T : unmanaged, INumberBase<T>
    {
        Check<T>();
        if (values.Length < 2)
        {
            return;
        }

        if (typeof(T) == typeof(decimal))
        {
            MemoryMarshal.Cast<T, decimal>(values).Sort();
            return;
        }
        if (Wide<T>())
        {
            var order = ArgSortWide(values);
            var copy = values.ToArray();
            for (int i = 0; i < order.Length; i++)
            {
                values[i] = copy[order[i]];
            }
            return;
        }
        if (Four<T>())
        {
            var keys = MemoryMarshal.Cast<T, int>(values);
            Flip<T>(keys);
            Core(keys, width);
            Flip<T>(keys);
        }
        else if (Eight<T>())
        {
            var keys = MemoryMarshal.Cast<T, long>(values);
            Flip<T>(keys);
            Core(keys, width);
            Flip<T>(keys);
        }
        else
        {
            var buffer = ArrayPool<int>.Shared.Rent(values.Length);
            var keys = buffer.AsSpan(0, values.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = ToKey(values[i]);
            }

            Core(keys, width);
            for (int i = 0; i < keys.Length; i++)
            {
                values[i] = FromKey<T>(keys[i]);
            }

            ArrayPool<int>.Shared.Return(buffer, clearArray: true);
        }
    }

    /// <summary>Sorts in descending order, in place.</summary>
    /// <exception cref="NotSupportedException">The element type is not supported.</exception>
    public static void SortDescending<T>(Span<T> values) where T : unmanaged, INumberBase<T>
    {
        Sort(values);
        values.Reverse();
    }

    /// <summary>Sorts the keys in ascending order and moves the items along. Items with equal keys keep their order.</summary>
    /// <exception cref="ArgumentException">The spans have different lengths.</exception>
    /// <exception cref="NotSupportedException">The key type is not supported.</exception>
    public static void Sort<TKey, TItem>(Span<TKey> keys, Span<TItem> items) where TKey : unmanaged, INumberBase<TKey>
    {
        if (keys.Length != items.Length)
        {
            throw new ArgumentException("Keys and items must have the same length.", nameof(items));
        }

        var order = ArgSort<TKey>(keys);
        var copy = items.ToArray();
        for (int i = 0; i < order.Length; i++)
        {
            items[i] = copy[order[i]];
        }

        Sort(keys);
    }

    /// <summary>
    /// The permutation $p$ that sorts the values: $x_{p_0} \le x_{p_1} \le \dots$. Equal values keep their order (stable).
    /// </summary>
    /// <remarks>Keys of up to 32 bits are sorted together with their index in one 64-bit number. Keys of 64 bits take two such passes, first by the lower and
    /// then by the upper half; the second pass reads the keys in the order of the first one, so here the memory accesses depend on the values.</remarks>
    /// <exception cref="NotSupportedException">The element type is not supported.</exception>
    public static int[] ArgSort<T>(ReadOnlySpan<T> values) where T : unmanaged, INumberBase<T>
    {
        Check<T>();
        if (Wide<T>())
        {
            return ArgSortWide(values);
        }
        int n = values.Length;
        var order = new int[n];
        if (typeof(T) == typeof(decimal))
        {
            // stable: ties are broken by the position
            var d = MemoryMarshal.Cast<T, decimal>(values);
            for (int i = 0; i < n; i++)
            {
                order[i] = i;
            }

            var keyed = d.ToArray();
            Array.Sort(order, (p, q) => keyed[p].CompareTo(keyed[q]) is var c and not 0 ? c : p.CompareTo(q));
            return order;
        }
        var pool = ArrayPool<long>.Shared;
        var buffer = pool.Rent(n);
        var packed = buffer.AsSpan(0, n);
        if (Eight<T>())
        {
            var keyBuffer = pool.Rent(n);
            var keys = keyBuffer.AsSpan(0, n);
            MemoryMarshal.Cast<T, long>(values).CopyTo(keys);
            Flip<T>(keys);
            for (int i = 0; i < n; i++)
            {
                packed[i] = (long)((int)keys[i] ^ int.MinValue) << 32 | (uint)i;
            }

            Core(packed, Widest);
            for (int i = 0; i < n; i++)
            {
                order[i] = (int)packed[i];
            }

            for (int i = 0; i < n; i++)
            {
                packed[i] = keys[order[i]] & ~0xFFFFFFFFL | (uint)i;
            }

            Core(packed, Widest);
            for (int i = 0; i < n; i++)
            {
                packed[i] = order[(int)packed[i]];
            }

            for (int i = 0; i < n; i++)
            {
                order[i] = (int)packed[i];
            }

            pool.Return(keyBuffer, clearArray: true);
        }
        else
        {
            var keys = order.AsSpan();      // the result array serves as key buffer
            if (Four<T>())
            {
                MemoryMarshal.Cast<T, int>(values).CopyTo(keys);
                Flip<T>(keys);
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    keys[i] = ToKey(values[i]);
                }
            }
            for (int i = 0; i < n; i++)
            {
                packed[i] = (long)keys[i] << 32 | (uint)i;
            }

            Core(packed, Widest);
            for (int i = 0; i < n; i++)
            {
                order[i] = (int)packed[i];
            }
        }
        pool.Return(buffer, clearArray: true);
        return order;
    }

    /// <summary>
    /// The permutation $p$ that sorts the values by <paramref name="comparer"/>: $x_{p_0} \le x_{p_1} \le \dots$. Equal values keep their order (stable).
    /// </summary>
    /// <remarks>Scalar network on the indices, the tie is broken by the position; $O(n\log^2 n)$ calls of the comparer.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is <c>null</c>.</exception>
    public static int[] ArgSort<T>(ReadOnlySpan<T> values, IComparer<T> comparer)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        var keys = values.ToArray();
        var order = new int[keys.Length];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }
        SortAlgorithm.Bitonic.Sort(order.AsSpan(), Comparer<int>.Create((p, q) => comparer.Compare(keys[p], keys[q]) is var c and not 0 ? c : p.CompareTo(q)));
        return order;
    }

    /// <summary>The <paramref name="count"/> smallest values in ascending order, by <paramref name="comparer"/>. The input is not changed.</summary>
    /// <remarks>The whole input is sorted, $O(n\log^2 n)$ comparer calls.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative or larger than the number of values.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is <c>null</c>.</exception>
    public static T[] Smallest<T>(ReadOnlySpan<T> values, int count, IComparer<T> comparer) => TopBy(values, count, comparer, largest: false);

    /// <summary>The <paramref name="count"/> largest values in descending order, by <paramref name="comparer"/>. The input is not changed.</summary>
    /// <remarks>The whole input is sorted, $O(n\log^2 n)$ comparer calls.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative or larger than the number of values.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is <c>null</c>.</exception>
    public static T[] Largest<T>(ReadOnlySpan<T> values, int count, IComparer<T> comparer) => TopBy(values, count, comparer, largest: true);

    /// <summary>The <paramref name="count"/> smallest values in ascending order. The input is not changed.</summary>
    /// <remarks>The input is read in blocks; every block is sorted and merged with the best values so far, $O(n\log^2 k)$ comparisons.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative or larger than the number of values.</exception>
    /// <exception cref="NotSupportedException">The element type is not supported.</exception>
    public static T[] Smallest<T>(ReadOnlySpan<T> values, int count) where T : unmanaged, INumberBase<T> => Top(values, count, largest: false);

    /// <summary>The <paramref name="count"/> largest values in descending order. The input is not changed.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative or larger than the number of values.</exception>
    /// <exception cref="NotSupportedException">The element type is not supported.</exception>
    public static T[] Largest<T>(ReadOnlySpan<T> values, int count) where T : unmanaged, INumberBase<T> => Top(values, count, largest: true);

    private static T[] TopBy<T>(ReadOnlySpan<T> values, int count, IComparer<T> comparer, bool largest)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, values.Length);
        var all = values.ToArray();
        Sort(all.AsSpan(), comparer);
        if (largest)
        {
            Array.Reverse(all);
        }
        return all[..count];
    }

    private static T[] Top<T>(ReadOnlySpan<T> values, int count, bool largest) where T : unmanaged, INumberBase<T>
    {
        Check<T>();
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, values.Length);
        var result = new T[count];
        if (count == 0)
        {
            return result;
        }

        // the best values so far in the first half, the next block in the second; a power of two of at least 256 elements fits every vector width
        int block = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(count, 256));
        if (block > values.Length / 4 || typeof(T) == typeof(decimal) || Wide<T>())
        {
            var copy = ArrayPool<T>.Shared.Rent(values.Length);
            var all = copy.AsSpan(0, values.Length);
            values.CopyTo(all);
            Sort(all);
            if (largest)
            {
                all.Reverse();
            }

            all[..count].CopyTo(result);
            ArrayPool<T>.Shared.Return(copy, clearArray: true);
            return result;
        }
        if (Eight<T>())
        {
            var buffer = new long[2 * block];
            for (int start = 0; start < values.Length; start += block)
            {
                var part = values.Slice(start, Math.Min(block, values.Length - start));
                var keys = buffer.AsSpan(start == 0 ? 0 : block, block);
                MemoryMarshal.Cast<T, long>(part).CopyTo(keys);
                Flip<T>(keys[..part.Length]);
                if (largest)
                {
                    Complement(keys[..part.Length]);
                }

                keys[part.Length..].Fill(long.MaxValue);
                Core(keys, Widest);
                if (start > 0)
                {
                    Merge(buffer);
                }
            }
            var best = buffer.AsSpan(0, count);
            if (largest)
            {
                Complement(best);
            }

            Flip<T>(best);
            MemoryMarshal.Cast<long, T>(best).CopyTo(result);
        }
        else
        {
            var buffer = new int[2 * block];
            for (int start = 0; start < values.Length; start += block)
            {
                var part = values.Slice(start, Math.Min(block, values.Length - start));
                var keys = buffer.AsSpan(start == 0 ? 0 : block, block);
                if (Four<T>())
                {
                    MemoryMarshal.Cast<T, int>(part).CopyTo(keys);
                    Flip<T>(keys[..part.Length]);
                }
                else
                {
                    for (int i = 0; i < part.Length; i++)
                    {
                        keys[i] = ToKey(part[i]);
                    }
                }
                if (largest)
                {
                    Complement(MemoryMarshal.Cast<int, long>(keys));      // the filling below is not touched by it
                }

                keys[part.Length..].Fill(int.MaxValue);
                Core(keys, Widest);
                if (start > 0)
                {
                    Merge(buffer);
                }
            }
            var best = buffer.AsSpan(0, count);
            if (largest)
            {
                for (int i = 0; i < best.Length; i++)
                {
                    best[i] = ~best[i];
                }
            }

            if (Four<T>())
            {
                Flip<T>(best);
                MemoryMarshal.Cast<int, T>(best).CopyTo(result);
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    result[i] = FromKey<T>(best[i]);
                }
            }
        }
        return result;
    }

    // 16-bit keys as ints; Half gets the total-order key of float (negative numbers: all bits but the sign flipped), which is its own inverse
    private static int ToKey<T>(T value) where T : unmanaged, INumberBase<T>
    {
        if (typeof(T) != typeof(Half))
        {
            return int.CreateTruncating(value);
        }

        short bits = BitConverter.HalfToInt16Bits((Half)(object)value);
        return bits ^ (bits >> 15 & 0x7FFF);
    }

    private static T FromKey<T>(int key) where T : unmanaged, INumberBase<T>
    {
        if (typeof(T) != typeof(Half))
        {
            return T.CreateTruncating(key);
        }

        short bits = (short)(key ^ (key >> 15 & 0x7FFF));
        return (T)(object)BitConverter.Int16BitsToHalf(bits);
    }

    private static void Complement(Span<long> keys)
    {
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = ~keys[i];
        }
    }

    /// <summary><c>true</c> for <see cref="Int128"/> and <see cref="UInt128"/>.</summary>
    internal static bool Wide<T>() => typeof(T) == typeof(Int128) || typeof(T) == typeof(UInt128);

    // the low and high 64-bit halves as unsigned keys in the order of T: for Int128 the sign of the high half is flipped
    internal static void WideKeys<T>(ReadOnlySpan<T> values, ulong[] low, ulong[] high) where T : unmanaged, INumberBase<T>
    {
        bool signed = typeof(T) == typeof(Int128);
        for (int i = 0; i < values.Length; i++)
        {
            UInt128 bits = UInt128.CreateTruncating(values[i]);
            low[i] = ulong.CreateTruncating(bits);
            high[i] = ulong.CreateTruncating(bits >> 64) ^ (signed ? 1UL << 63 : 0);
        }
    }

    // stable: the order of the low halves, then a stable sort by the high halves, so ties in both keep their positions
    private static int[] ArgSortWide<T>(ReadOnlySpan<T> values) where T : unmanaged, INumberBase<T>
    {
        int n = values.Length;
        var low = new ulong[n];
        var high = new ulong[n];
        WideKeys(values, low, high);
        int[] first = ArgSort<ulong>(low);
        var byHigh = new ulong[n];
        for (int i = 0; i < n; i++)
        {
            byHigh[i] = high[first[i]];
        }
        int[] second = ArgSort<ulong>(byHigh);
        for (int i = 0; i < n; i++)
        {
            second[i] = first[second[i]];
        }
        return second;
    }

    private static bool Narrow<T>() => typeof(T) == typeof(sbyte) || typeof(T) == typeof(byte) || typeof(T) == typeof(short) || typeof(T) == typeof(ushort) || typeof(T) == typeof(char) || typeof(T) == typeof(Half);
    private static bool Four<T>() => typeof(T) == typeof(int) || typeof(T) == typeof(uint) || typeof(T) == typeof(float);
    private static bool Eight<T>() => typeof(T) == typeof(long) || typeof(T) == typeof(ulong) || typeof(T) == typeof(double);

    private static void Check<T>()
    {
        if (!IsSupported<T>())
        {
            throw new NotSupportedException($"NetworkSort does not support {typeof(T).Name}; see NetworkSort.IsSupported.");
        }
    }

    // the order of T becomes the order of signed integers; applied twice it changes nothing
    private static void Flip<T>(Span<int> keys)
    {
        if (typeof(T) == typeof(int))
        {
            return;
        }

        var sign = new Vector<int>(int.MinValue);
        int i = 0;
        for (; i <= keys.Length - Vector<int>.Count; i += Vector<int>.Count)
        {
            var v = new Vector<int>(keys[i..]);
            (v ^ (typeof(T) == typeof(uint) ? sign : Vector.AndNot(v >> 31, sign))).CopyTo(keys[i..]);
        }
        for (; i < keys.Length; i++)
        {
            keys[i] ^= typeof(T) == typeof(uint) ? int.MinValue : keys[i] >> 31 & int.MaxValue;
        }
    }

    private static void Flip<T>(Span<long> keys)
    {
        if (typeof(T) == typeof(long))
        {
            return;
        }

        var sign = new Vector<long>(long.MinValue);
        int i = 0;
        for (; i <= keys.Length - Vector<long>.Count; i += Vector<long>.Count)
        {
            var v = new Vector<long>(keys[i..]);
            (v ^ (typeof(T) == typeof(ulong) ? sign : Vector.AndNot(v >> 63, sign))).CopyTo(keys[i..]);
        }
        for (; i < keys.Length; i++)
        {
            keys[i] ^= typeof(T) == typeof(ulong) ? long.MinValue : keys[i] >> 63 & long.MaxValue;
        }
    }

    // short inputs use shorter vectors, because the smallest block is a square of vectors
    private static void Core(Span<int> keys, int width)
    {
        if (keys.Length < 2)
        {
            return;
        }

        if (keys.Length <= 16 || width == 128)
        {
            Run<int, Vector128<int>, Int32x4>(keys);
        }
        else if (keys.Length <= 128 || width == 256)
        {
            Run<int, Vector256<int>, Int32x8>(keys);
        }
        else
        {
            Run<int, Vector512<int>, Int32x16>(keys);
        }
    }

    private static void Core(Span<long> keys, int width)
    {
        if (keys.Length < 2)
        {
            return;
        }

        if (keys.Length <= 4 || width == 128)
        {
            Run<long, Vector128<long>, Int64x2>(keys);
        }
        else if (keys.Length <= 128 || width == 256)
        {
            Run<long, Vector256<long>, Int64x4>(keys);
        }
        else
        {
            Run<long, Vector512<long>, Int64x8>(keys);
        }
    }

    private static void Merge(Span<int> halves)
    {
        ref int x = ref MemoryMarshal.GetReference(halves);
        if (Widest == 512)
        {
            Network<int, Vector512<int>, Int32x16>.Merge(ref x, halves.Length / 16);
        }
        else if (Widest == 256)
        {
            Network<int, Vector256<int>, Int32x8>.Merge(ref x, halves.Length / 8);
        }
        else
        {
            Network<int, Vector128<int>, Int32x4>.Merge(ref x, halves.Length / 4);
        }
    }

    private static void Merge(Span<long> halves)
    {
        ref long x = ref MemoryMarshal.GetReference(halves);
        if (Widest == 512)
        {
            Network<long, Vector512<long>, Int64x8>.Merge(ref x, halves.Length / 8);
        }
        else if (Widest == 256)
        {
            Network<long, Vector256<long>, Int64x4>.Merge(ref x, halves.Length / 4);
        }
        else
        {
            Network<long, Vector128<long>, Int64x2>.Merge(ref x, halves.Length / 2);
        }
    }

    // whole blocks are sorted in place, other lengths in a buffer that is filled up with the largest value
    private static void Run<T, V, L>(Span<T> x) where T : unmanaged where L : struct, ILanes<T, V>
    {
        int block = Network<T, V, L>.Block, size = checked((int)(((long)x.Length + block - 1) / block * block));
        if (size == x.Length)
        {
            Network<T, V, L>.Sort(ref MemoryMarshal.GetReference(x), size / L.Count);
            return;
        }
        T[]? rented = null;
        Span<T> padded = size <= 256 ? stackalloc T[size] : (rented = ArrayPool<T>.Shared.Rent(size)).AsSpan(0, size);
        x.CopyTo(padded);
        padded[x.Length..].Fill(L.Largest);
        Network<T, V, L>.Sort(ref MemoryMarshal.GetReference(padded), size / L.Count);
        padded[..x.Length].CopyTo(x);
        if (rented is not null)
        {
            ArrayPool<T>.Shared.Return(rented, clearArray: true);
        }
    }
}
