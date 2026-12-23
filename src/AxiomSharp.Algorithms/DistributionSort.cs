#nullable enable

using System.Numerics;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Algorithms;

/// <summary>
/// Sorting of numbers without comparisons: the digits or the size of a number tell where it belongs. For $n$ numbers of $p$ bits the radix sorts take
/// $O(n \cdot p)$ steps, so the bound $n\log_2 n$ for comparison sorts does not apply.
/// </summary>
/// <remarks>Element types and order are those of <see cref="NetworkSort"/>: all integer types up to 64 bits, <c>char</c>, <c>float</c> and <c>double</c>, the
/// latter in the IEEE 754 total order. Only the range between the smallest and the largest value counts, not the width of the type.
/// <c>Int128</c> and <c>UInt128</c> are sorted too: if the values span at most $2^{64}$, every method works on their offsets from the smallest one;
/// for a wider range all methods except <see cref="Counting{T}"/> fall back to the radix sort over both 64-bit halves. Digits are the
/// only keys here: a type without them (for example <c>Rational</c>) is sorted with <see cref="NetworkSort.Sort{T}(Span{T}, IComparer{T})"/>.</remarks>
public static class DistributionSort
{
    private const int Small = 24;

    /// <summary>Counts how often each value occurs (Seward 1954). For integers in a small range; pigeonhole sort is the same for numbers without items.</summary>
    /// <exception cref="ArgumentException">The values span more than $2^{28}$ different integers.</exception>
    public static void Counting<T>(Span<T> values) where T : unmanaged, IBinaryInteger<T>
    {
        if (NetworkSort.Wide<T>())
        {
            if (!Narrowed(values, static v => Counting<ulong>(v)))
            {
                throw new ArgumentException("Counting sort needs a counter for every value between the smallest and the largest one; use Radix.", nameof(values));
            }
            return;
        }
        if (!Range<T>(values, out ulong min, out int bits))
        {
            return;
        }

        if (bits > 28)
        {
            throw new ArgumentException("Counting sort needs a counter for every value between the smallest and the largest one; use Radix.", nameof(values));
        }

        var count = new int[1 << bits];
        foreach (T v in values)
        {
            count[Key(v) - min]++;
        }

        int k = 0;
        for (int i = 0; i < count.Length; i++)
        {
            if (count[i] == 0)
            {
                continue;
            }

            values.Slice(k, count[i]).Fill(Value<T>(min + (ulong)i));
            k += count[i];
        }
    }

    /// <summary>
    /// Radix sort from the lowest to the highest byte (LSD) with a second array; digits that are the same everywhere are skipped. For <c>Int128</c> and
    /// <c>UInt128</c> it makes one stable pass per 64-bit half.
    /// </summary>
    public static void Radix<T>(Span<T> values) where T : unmanaged, INumberBase<T>
    {
        if (NetworkSort.Wide<T>())
        {
            RadixWide(values);
            return;
        }
        Lsd(values, default(Span<byte>), false);
    }

    /// <summary>Sorts the items by their keys with <see cref="Radix{T}(Span{T})"/>. Items with equal keys keep their order.</summary>
    /// <exception cref="ArgumentException">The spans have different lengths.</exception>
    /// <exception cref="NotSupportedException">The key type is not a number type of this module.</exception>
    public static void Radix<TKey, TItem>(Span<TKey> keys, Span<TItem> items) where TKey : unmanaged, INumberBase<TKey>
    {
        if (keys.Length != items.Length)
        {
            throw new ArgumentException("Keys and items must have the same length.", nameof(items));
        }

        if (NetworkSort.Wide<TKey>())
        {
            int[] index = WideOrder<TKey>(keys);
            var oldKeys = keys.ToArray();
            var oldItems = items.ToArray();
            for (int i = 0; i < index.Length; i++)
            {
                keys[i] = oldKeys[index[i]];
                items[i] = oldItems[index[i]];
            }
            return;
        }
        Lsd(keys, items, true);
    }

    private static void Lsd<T, TItem>(Span<T> x, Span<TItem> items, bool withItems) where T : unmanaged, INumberBase<T>
    {
        if (!Range<T>(x, out ulong min, out int bits))
        {
            return;
        }

        int n = x.Length, digits = (bits + 7) / 8;
        var count = new int[digits * 256];
        foreach (T v in x)
        {
            ulong key = Key(v) - min;
            for (int d = 0; d < digits; d++, key >>= 8)
            {
                count[d * 256 + (int)(key & 255)]++;
            }
        }
        Span<T> from = x, to = new T[n];
        Span<TItem> itemsFrom = items, itemsTo = withItems ? new TItem[n] : default;
        bool moved = false;
        for (int d = 0; d < digits; d++)
        {
            var next = count.AsSpan(d * 256, 256);
            if (next.Contains(n))
            {
                continue;
            }

            int sum = 0;
            foreach (ref int c in next)
            {
                (c, sum) = (sum, sum + c);
            }

            int shift = 8 * d;
            for (int i = 0; i < from.Length; i++)
            {
                int place = next[(int)((Key(from[i]) - min) >> shift) & 255]++;
                to[place] = from[i];
                if (withItems)
                {
                    itemsTo[place] = itemsFrom[i];
                }
            }
            var last = from;
            from = to;
            to = last;
            var lastItems = itemsFrom;
            itemsFrom = itemsTo;
            itemsTo = lastItems;
            moved = !moved;
        }
        if (!moved)
        {
            return;
        }

        from.CopyTo(x);
        itemsFrom.CopyTo(items);
    }

    /// <summary>Radix sort from the highest byte (MSD) in place: every exchange brings a number into its part ("American flag sort", McIlroy et al. 1993).</summary>
    public static void AmericanFlag<T>(Span<T> values) where T : unmanaged, INumberBase<T>
    {
        if (NetworkSort.Wide<T>())
        {
            if (!Narrowed(values, static v => AmericanFlag<ulong>(v)))
            {
                RadixWide(values);
            }
            return;
        }
        Check<T>();
        Rest(values);
    }

    /// <summary>One bucket per element over the range of the values, then every bucket is sorted: linear for evenly spread numbers.</summary>
    public static void Bucket<T>(Span<T> values) where T : unmanaged, INumberBase<T>
    {
        if (NetworkSort.Wide<T>())
        {
            if (!Narrowed(values, static v => Bucket<ulong>(v)))
            {
                RadixWide(values);
            }
            return;
        }
        if (!Range<T>(values, out ulong min, out int bits))
        {
            return;
        }

        var place = new int[values.Length];
        double scale = Scale(values.Length, bits);
        for (int i = 0; i < place.Length; i++)
        {
            place[i] = (int)((Key(values[i]) - min) * scale);
        }

        Scatter(values, place, values.Length);
    }

    /// <summary>Bucket sort in place: the numbers move along the cycles of the permutation into their classes (Neubert 1998).</summary>
    public static void Flash<T>(Span<T> values) where T : unmanaged, INumberBase<T>
    {
        if (NetworkSort.Wide<T>())
        {
            if (!Narrowed(values, static v => Flash<ulong>(v)))
            {
                RadixWide(values);
            }
            return;
        }
        if (!Range<T>(values, out ulong min, out int bits))
        {
            return;
        }

        int classes = Math.Max(2, (int)(0.43 * values.Length));
        double scale = Scale(classes, bits);
        var end = new int[classes];
        foreach (T v in values)
        {
            end[Class(v)]++;
        }

        for (int k = 1; k < classes; k++)
        {
            end[k] += end[k - 1];
        }

        var next = new int[classes];
        end.AsSpan(0, classes - 1).CopyTo(next.AsSpan(1));
        for (int k = 0, start = 0; k < classes; start = end[k++])
        {
            while (next[k] < end[k])
            {
                T v = values[next[k]];
                for (int c; (c = Class(v)) != k;)
                {
                    (values[next[c]], v) = (v, values[next[c]++]);
                }

                values[next[k]++] = v;
            }
            Rest(values[start..end[k]]);
        }

        int Class(T v) => (int)((Key(v) - min) * scale);
    }

    /// <summary>
    /// Bucket sort with a learned distribution: a sorted sample gives a piecewise linear model of the distribution function, which predicts the place of
    /// every number (idea: Kristo et al. 2020). Uneven distributions do not hurt, unlike in <see cref="Bucket"/>.
    /// </summary>
    public static void Learned<T>(Span<T> values) where T : unmanaged, INumberBase<T>
    {
        if (NetworkSort.Wide<T>())
        {
            if (!Narrowed(values, static v => Learned<ulong>(v)))
            {
                RadixWide(values);
            }
            return;
        }
        int n = values.Length;
        if (n < 4096) { AmericanFlag(values); return; }
        if (!Range<T>(values, out _, out _))
        {
            return;
        }

        var random = new Random(n);
        var sample = new ulong[Math.Min(n / 4, 1 << 14)];
        for (int i = 0; i < sample.Length; i++)
        {
            sample[i] = Key(values[random.Next(n)]);
        }

        NetworkSort.Sort(sample.AsSpan());
        var knots = new List<ulong>();
        for (int i = 0; i < sample.Length; i += 32)
        {
            if (knots.Count == 0 || sample[i] > knots[^1])
            {
                knots.Add(sample[i]);
            }
        }

        var knot = knots.ToArray();
        int part = Math.Max(1, n / 8 / knot.Length);        // buckets between two knots
        var place = new int[n];
        for (int i = 0; i < n; i++)
        {
            ulong key = Key(values[i]);
            int lo = 0, hi = knot.Length;
            while (lo < hi)
            {
                int m = (lo + hi) >>> 1;
                if (knot[m] <= key)
                {
                    lo = m + 1;
                }
                else
                {
                    hi = m;
                }
            }
            // below the first knot: bucket 0; above the last one: the last bucket
            place[i] = lo == 0 ? 0 : lo == knot.Length ? 1 + (lo - 1) * part
                : 1 + (lo - 1) * part + Math.Min(part - 1, (int)((double)(key - knot[lo - 1]) / (knot[lo] - knot[lo - 1]) * part));
        }
        Scatter(values, place, 2 + (knot.Length - 1) * part);
    }

    /// <summary>
    /// Radix sort with a compressed histogram, after the idea of FractalSort (Dang'ana 2026): the histogram is the level $l \approx \log_2 n$ of a binary
    /// tree over the leading bits. The number of a bin already tells these bits, so only the remaining ones are stored, in the smallest integer
    /// type that holds them; they are sorted within the bin, and the numbers are put together again.
    /// </summary>
    /// <remarks>If the range has at most $\log_2 n$ bits, nothing remains and the histogram alone gives the result. The bins are sorted with
    /// <see cref="NetworkSort"/>.</remarks>
    public static void Fractal<T>(Span<T> values) where T : unmanaged, INumberBase<T>
    {
        if (NetworkSort.Wide<T>())
        {
            if (!Narrowed(values, static v => Fractal<ulong>(v)))
            {
                RadixWide(values);
            }
            return;
        }
        if (!Range<T>(values, out ulong min, out int bits))
        {
            return;
        }

        int level = Math.Min(BitOperations.Log2((uint)values.Length) + 1, 22);
        if (bits <= level)
        {
            Bins<T, byte>(values, min, bits, 0);
        }
        else if (bits <= level + 8)
        {
            Bins<T, byte>(values, min, bits, 8);
        }
        else if (bits <= level + 16)
        {
            Bins<T, ushort>(values, min, bits, 16);
        }
        else if (bits <= level + 32)
        {
            Bins<T, uint>(values, min, bits, 32);
        }
        else
        {
            Bins<T, ulong>(values, min, bits, bits - level);
        }
    }

    private static void Bins<T, TTail>(Span<T> x, ulong min, int bits, int tailBits)
        where T : unmanaged, INumberBase<T> where TTail : unmanaged, IBinaryInteger<TTail>
    {
        var end = new int[1 << Math.Max(0, bits - tailBits)];
        foreach (T v in x)
        {
            end[(Key(v) - min) >> tailBits]++;
        }

        TTail[] tails = [];
        if (tailBits > 0)
        {
            int sum = 0;
            foreach (ref int e in end.AsSpan())
            {
                (e, sum) = (sum, sum + e);
            }

            tails = new TTail[x.Length];
            foreach (T v in x)
            {
                ulong key = Key(v) - min;
                tails[end[key >> tailBits]++] = TTail.CreateTruncating(key);
            }
        }
        ulong mask = (1UL << tailBits) - 1;
        int start = 0;
        for (int bin = 0; bin < end.Length; bin++)
        {
            ulong head = min + ((ulong)bin << tailBits);
            if (tailBits == 0)
            {
                x.Slice(start, end[bin]).Fill(Value<T>(head));
                start += end[bin];
                continue;
            }
            var tail = tails.AsSpan(start..end[bin]);
            // the ulong tails still hold the leading bits, which are the same in the whole bin
            if (tail.Length > 16)
            {
                NetworkSort.Sort(tail);
            }
            else
            {
                for (int i = 1; i < tail.Length; i++)
                {
                    TTail v = tail[i];
                    int j = i;
                    for (; j > 0 && v < tail[j - 1]; j--)
                    {
                        tail[j] = tail[j - 1];
                    }

                    tail[j] = v;
                }
            }
            foreach (TTail t in tail)
            {
                x[start++] = Value<T>(head + (ulong.CreateTruncating(t) & mask));
            }
        }
    }

    // a factor that maps the range 0 ... 2^bits - 1 to 0 ... classes - 1 without rounding up to the end
    private static double Scale(int classes, int bits) => Math.BitDecrement(classes * Math.ScaleB(1.0, -bits)) * (1 - 1e-15);

    // moves the elements to their buckets and sorts each bucket
    private static void Scatter<T>(Span<T> x, int[] place, int buckets) where T : unmanaged, INumberBase<T>
    {
        var end = new int[buckets];
        foreach (int p in place)
        {
            end[p]++;
        }

        int sum = 0;
        foreach (ref int e in end.AsSpan())
        {
            (e, sum) = (sum, sum + e);
        }

        var copy = x.ToArray();
        for (int i = 0; i < copy.Length; i++)
        {
            x[end[place[i]]++] = copy[i];
        }

        for (int b = 0, start = 0; b < buckets; start = end[b++])
        {
            Rest(x[start..end[b]]);
        }
    }

    private static void Rest<T>(Span<T> x) where T : unmanaged, INumberBase<T>
    {
        if (x.Length <= Small) { Insert(x); return; }
        if (Range<T>(x, out ulong min, out int bits))
        {
            Flag(x, min, Math.Max(0, bits - 8));
        }
    }

    private static void Flag<T>(Span<T> x, ulong min, int shift) where T : unmanaged, INumberBase<T>
    {
        if (x.Length <= Small) { Insert(x); return; }
        Span<int> next = stackalloc int[256], end = stackalloc int[256];
        end.Clear();
        foreach (T v in x)
        {
            end[(int)((Key(v) - min) >> shift) & 255]++;
        }

        int sum = 0;
        for (int d = 0; d < 256; d++) { next[d] = sum; end[d] = sum += end[d]; }
        for (int d = 0; d < 256; d++)
        {
            while (next[d] < end[d])
            {
                T v = x[next[d]];
                for (int c; (c = (int)((Key(v) - min) >> shift) & 255) != d;)
                {
                    (x[next[c]], v) = (v, x[next[c]++]);
                }

                x[next[d]++] = v;
            }
        }
        if (shift == 0)
        {
            return;
        }

        for (int d = 0, start = 0; d < 256; start = end[d++])
        {
            Flag(x[start..end[d]], min, Math.Max(0, shift - 8));
        }
    }

    private static void Insert<T>(Span<T> x) where T : unmanaged, INumberBase<T>
    {
        for (int i = 1; i < x.Length; i++)
        {
            T v = x[i];
            ulong key = Key(v);
            int j = i;
            for (; j > 0 && key < Key(x[j - 1]); j--)
            {
                x[j] = x[j - 1];
            }

            x[j] = v;
        }
    }

    private static void Check<T>() where T : unmanaged, INumberBase<T>
    {
        if (!NetworkSort.IsSupported<T>() || NetworkSort.Wide<T>())
        {
            throw new NotSupportedException($"Elements of type {typeof(T).Name} are not supported by this method; use Radix or SortAlgorithm.");
        }
    }

    // 128-bit numbers: the indices follow a stable pass on the low halves, then a stable pass on the high halves, which keeps the order of ties
    private static void RadixWide<T>(Span<T> x) where T : unmanaged, INumberBase<T>
    {
        int[] index = WideOrder<T>(x);
        var copy = x.ToArray();
        for (int i = 0; i < index.Length; i++)
        {
            x[i] = copy[index[i]];
        }
    }

    // the stable sorting permutation of 128-bit numbers
    private static int[] WideOrder<T>(ReadOnlySpan<T> x) where T : unmanaged, INumberBase<T>
    {
        int n = x.Length;
        var low = new ulong[n];
        var high = new ulong[n];
        NetworkSort.WideKeys(x, low, high);
        var index = new int[n];
        for (int i = 0; i < n; i++)
        {
            index[i] = i;
        }
        Radix(low.AsSpan(), index.AsSpan());
        var byHigh = new ulong[n];
        for (int i = 0; i < n; i++)
        {
            byHigh[i] = high[index[i]];
        }
        Radix(byHigh.AsSpan(), index.AsSpan());
        return index;
    }

    // sorts 128-bit numbers through their 64-bit offsets from the smallest one; false (nothing done) if they span more than 2^64
    private static bool Narrowed<T>(Span<T> x, Action<ulong[]> sort) where T : unmanaged, INumberBase<T>
    {
        if (x.Length < 2)
        {
            return true;
        }
        // flipping the sign bit puts Int128 in unsigned order
        UInt128 flip = typeof(T) == typeof(Int128) ? (UInt128)1 << 127 : 0;
        UInt128 min = UInt128.MaxValue, max = 0;
        foreach (T v in x)
        {
            UInt128 key = UInt128.CreateTruncating(v) ^ flip;
            min = UInt128.Min(min, key);
            max = UInt128.Max(max, key);
        }
        if (max - min > ulong.MaxValue)
        {
            return false;
        }
        var offsets = new ulong[x.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            offsets[i] = (ulong)((UInt128.CreateTruncating(x[i]) ^ flip) - min);
        }
        sort(offsets);
        for (int i = 0; i < offsets.Length; i++)
        {
            x[i] = T.CreateTruncating((min + offsets[i]) ^ flip);
        }
        return true;
    }

    // false if there is nothing to sort
    private static bool Range<T>(ReadOnlySpan<T> x, out ulong min, out int bits) where T : unmanaged, INumberBase<T>
    {
        Check<T>();
        min = ulong.MaxValue;
        ulong max = 0;
        foreach (T v in x)
        {
            ulong key = Key(v);
            min = Math.Min(min, key);
            max = Math.Max(max, key);
        }
        bits = x.Length < 2 || min == max ? 0 : BitOperations.Log2(max - min) + 1;
        return bits > 0;
    }

    private static bool IsFloat<T>() => typeof(T) == typeof(double) || typeof(T) == typeof(float);

    private static bool IsSigned<T>() => typeof(T) == typeof(sbyte) || typeof(T) == typeof(short) || typeof(T) == typeof(int) || typeof(T) == typeof(long);

    /// <summary>An unsigned number in the same order as the value.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Key<T>(T v) where T : unmanaged
    {
        ulong raw = Unsafe.SizeOf<T>() switch
        {
            1 => Unsafe.BitCast<T, byte>(v),
            2 => Unsafe.BitCast<T, ushort>(v),
            4 => Unsafe.BitCast<T, uint>(v),
            _ => Unsafe.BitCast<T, ulong>(v),
        };
        ulong sign = 1UL << (8 * Unsafe.SizeOf<T>() - 1);
        if (IsFloat<T>())
        {
            return (raw & sign) != 0 ? ~raw & (sign | (sign - 1)) : raw | sign;
        }

        return IsSigned<T>() ? raw ^ sign : raw;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T Value<T>(ulong key) where T : unmanaged
    {
        ulong sign = 1UL << (8 * Unsafe.SizeOf<T>() - 1);
        ulong raw = IsFloat<T>() ? (key & sign) != 0 ? key ^ sign : ~key : IsSigned<T>() ? key ^ sign : key;
        return Unsafe.SizeOf<T>() switch
        {
            1 => Unsafe.BitCast<byte, T>((byte)raw),
            2 => Unsafe.BitCast<ushort, T>((ushort)raw),
            4 => Unsafe.BitCast<uint, T>((uint)raw),
            _ => Unsafe.BitCast<ulong, T>(raw),
        };
    }
}
