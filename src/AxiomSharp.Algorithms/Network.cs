#nullable enable

using System.Runtime.CompilerServices;

namespace AxiomSharp.Algorithms;

/// <summary>The vector operations that the sorting network needs, for one element type and one vector width.</summary>
internal interface ILanes<T, V> where T : unmanaged
{
    static abstract int Count { get; }
    static abstract T Largest { get; }
    static abstract V Load(ref T x, nint i);
    static abstract void Store(V v, ref T x, nint i);
    static abstract V Min(V a, V b);
    static abstract V Max(V a, V b);
    static abstract V Reverse(V v);

    /// <summary>Interleaves: a = a0 b0 a1 b1 ..., b = the rest.</summary>
    static abstract void Zip(ref V a, ref V b);

    /// <summary>Sorts two vectors, each of which holds a bitonic sequence.</summary>
    static abstract void Clean(ref V a, ref V b);
}

/// <summary>
/// Bitonic merge sort on vectors. All comparators put the smaller element at the lower index, so an input of any length behaves like one that is
/// filled up with the largest value to a power of two: comparators beyond the end do nothing and are left out.
/// </summary>
internal static class Network<T, V, L> where T : unmanaged where L : struct, ILanes<T, V>
{
    /// <summary>Elements in a basic block: a square of vectors.</summary>
    public static int Block => L.Count * L.Count;

    /// <summary>Sorts <paramref name="vectors"/> vectors; the number is a multiple of the vectors in a block.</summary>
    public static void Sort(ref T x, int vectors)
    {
        int run = L.Count;
        while (run < vectors)
        {
            run *= 2;
        }

        Sort(ref x, 0, run, vectors);
    }

    /// <summary>Merges two sorted halves of <paramref name="vectors"/> (a power of two) vectors.</summary>
    public static void Merge(ref T x, int vectors) => Merge(ref x, 0, vectors, vectors);

    // depth first, so that small runs stay in the cache
    private static void Sort(ref T x, int start, int length, int end)
    {
        if (start >= end)
        {
            return;
        }

        if (length == L.Count)
        {
            ref T block = ref Unsafe.Add(ref x, start * L.Count);
            switch (L.Count)
            {
                case 16: SortColumns16(ref block); break;
                case 8: SortColumns8(ref block); break;
                case 4: SortColumns4(ref block); break;
                default: SortColumns2(ref block); break;
            }
            for (int run = 2; run <= length; run *= 2)
            {
                for (int s = 0; s < length; s += run)
                {
                    Merge(ref block, s, run, length);
                }
            }

            return;
        }
        Sort(ref x, start, length / 2, end);
        Sort(ref x, start + length / 2, length / 2, end);
        if (start + length / 2 < end)
        {
            Merge(ref x, start, length, end);
        }
    }

    // both halves are ascending: the first step compares i with length - 1 - i, then both halves are bitonic
    private static void Merge(ref T x, int start, int length, int end)
    {
        int w = L.Count, half = length / 2, last = start + length - 1;
        for (int i = Math.Max(0, start + length - end); i < half; i++)
        {
            var a = L.Load(ref x, (nint)(start + i) * w);
            var b = L.Reverse(L.Load(ref x, (nint)(last - i) * w));
            L.Store(L.Min(a, b), ref x, (nint)(start + i) * w);
            L.Store(L.Reverse(L.Max(a, b)), ref x, (nint)(last - i) * w);
        }
        if (half == 1)
        {
            ref T p = ref Unsafe.Add(ref x, (nint)start * w);
            var a = L.Load(ref p, 0); var b = L.Load(ref p, w);
            L.Clean(ref a, ref b);
            L.Store(a, ref p, 0); L.Store(b, ref p, w);
            return;
        }
        Clean(ref x, start, half, end);
        Clean(ref x, start + half, half, end);
    }

    private static void Clean(ref T x, int start, int length, int end)
    {
        if (start >= end)
        {
            return;
        }

        int w = L.Count;
        if (start + length > end)
        {
            int half = length / 2;
            for (int i = start; i < end - half; i++)
            {
                var a = L.Load(ref x, (nint)i * w);
                var b = L.Load(ref x, (nint)(i + half) * w);
                Exchange(ref a, ref b);
                L.Store(a, ref x, (nint)i * w);
                L.Store(b, ref x, (nint)(i + half) * w);
            }
            Clean(ref x, start, half, end);      // the end is a multiple of the block, so half is at least 2
            Clean(ref x, start + half, half, end);
            return;
        }
        while (length > 8)
        {
            // two levels in one pass over the block
            int q = length / 4;
            for (int i = start; i < start + q; i++)
            {
                var a = L.Load(ref x, (nint)i * w);
                var b = L.Load(ref x, (nint)(i + q) * w);
                var c = L.Load(ref x, (nint)(i + 2 * q) * w);
                var d = L.Load(ref x, (nint)(i + 3 * q) * w);
                Exchange(ref a, ref c); Exchange(ref b, ref d);
                Exchange(ref a, ref b); Exchange(ref c, ref d);
                L.Store(a, ref x, (nint)i * w);
                L.Store(b, ref x, (nint)(i + q) * w);
                L.Store(c, ref x, (nint)(i + 2 * q) * w);
                L.Store(d, ref x, (nint)(i + 3 * q) * w);
            }
            Clean(ref x, start, q, end);
            Clean(ref x, start + q, q, end);
            Clean(ref x, start + 2 * q, q, end);
            start += 3 * q;
            length = q;
        }
        if (length == 8)
        {
            Clean8(ref x, start);
        }
        else if (length == 4)
        {
            Clean4(ref x, start);
        }
        else
        {
            Clean2(ref x, start);
        }
    }

    private static void Clean8(ref T x, int start)
    {
        ref T p = ref Unsafe.Add(ref x, (nint)start * L.Count);
        int w = L.Count;
        var a = L.Load(ref p, 0); var b = L.Load(ref p, w); var c = L.Load(ref p, 2 * w); var d = L.Load(ref p, 3 * w);
        var e = L.Load(ref p, 4 * w); var f = L.Load(ref p, 5 * w); var g = L.Load(ref p, 6 * w); var h = L.Load(ref p, 7 * w);
        Exchange(ref a, ref e); Exchange(ref b, ref f); Exchange(ref c, ref g); Exchange(ref d, ref h);
        Exchange(ref a, ref c); Exchange(ref b, ref d); Exchange(ref e, ref g); Exchange(ref f, ref h);
        Exchange(ref a, ref b); Exchange(ref c, ref d); Exchange(ref e, ref f); Exchange(ref g, ref h);
        L.Clean(ref a, ref b); L.Clean(ref c, ref d); L.Clean(ref e, ref f); L.Clean(ref g, ref h);
        L.Store(a, ref p, 0); L.Store(b, ref p, w); L.Store(c, ref p, 2 * w); L.Store(d, ref p, 3 * w);
        L.Store(e, ref p, 4 * w); L.Store(f, ref p, 5 * w); L.Store(g, ref p, 6 * w); L.Store(h, ref p, 7 * w);
    }

    private static void Clean4(ref T x, int start)
    {
        ref T p = ref Unsafe.Add(ref x, (nint)start * L.Count);
        int w = L.Count;
        var a = L.Load(ref p, 0); var b = L.Load(ref p, w); var c = L.Load(ref p, 2 * w); var d = L.Load(ref p, 3 * w);
        Exchange(ref a, ref c); Exchange(ref b, ref d);
        Exchange(ref a, ref b); Exchange(ref c, ref d);
        L.Clean(ref a, ref b); L.Clean(ref c, ref d);
        L.Store(a, ref p, 0); L.Store(b, ref p, w); L.Store(c, ref p, 2 * w); L.Store(d, ref p, 3 * w);
    }

    private static void Clean2(ref T x, int start)
    {
        ref T p = ref Unsafe.Add(ref x, (nint)start * L.Count);
        var a = L.Load(ref p, 0); var b = L.Load(ref p, L.Count);
        Exchange(ref a, ref b);
        L.Clean(ref a, ref b);
        L.Store(a, ref p, 0); L.Store(b, ref p, L.Count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Exchange(ref V a, ref V b)
    {
        var low = L.Min(a, b);
        b = L.Max(a, b);
        a = low;
    }

    // 16 vectors: the columns are sorted by a network of 60 comparators, then the block is transposed, so that every vector is sorted
    private static void SortColumns16(ref T x)
    {
        var v0 = L.Load(ref x, 0 * L.Count);
        var v1 = L.Load(ref x, 1 * L.Count);
        var v2 = L.Load(ref x, 2 * L.Count);
        var v3 = L.Load(ref x, 3 * L.Count);
        var v4 = L.Load(ref x, 4 * L.Count);
        var v5 = L.Load(ref x, 5 * L.Count);
        var v6 = L.Load(ref x, 6 * L.Count);
        var v7 = L.Load(ref x, 7 * L.Count);
        var v8 = L.Load(ref x, 8 * L.Count);
        var v9 = L.Load(ref x, 9 * L.Count);
        var v10 = L.Load(ref x, 10 * L.Count);
        var v11 = L.Load(ref x, 11 * L.Count);
        var v12 = L.Load(ref x, 12 * L.Count);
        var v13 = L.Load(ref x, 13 * L.Count);
        var v14 = L.Load(ref x, 14 * L.Count);
        var v15 = L.Load(ref x, 15 * L.Count);
        Exchange(ref v0, ref v13); Exchange(ref v1, ref v12); Exchange(ref v2, ref v15); Exchange(ref v3, ref v14); Exchange(ref v4, ref v8); Exchange(ref v5, ref v6); Exchange(ref v7, ref v11); Exchange(ref v9, ref v10);
        Exchange(ref v0, ref v5); Exchange(ref v1, ref v7); Exchange(ref v2, ref v9); Exchange(ref v3, ref v4); Exchange(ref v6, ref v13); Exchange(ref v8, ref v14); Exchange(ref v10, ref v15); Exchange(ref v11, ref v12);
        Exchange(ref v0, ref v1); Exchange(ref v2, ref v3); Exchange(ref v4, ref v5); Exchange(ref v6, ref v8); Exchange(ref v7, ref v9); Exchange(ref v10, ref v11); Exchange(ref v12, ref v13); Exchange(ref v14, ref v15);
        Exchange(ref v0, ref v2); Exchange(ref v1, ref v3); Exchange(ref v4, ref v10); Exchange(ref v5, ref v11); Exchange(ref v6, ref v7); Exchange(ref v8, ref v9); Exchange(ref v12, ref v14); Exchange(ref v13, ref v15);
        Exchange(ref v1, ref v2); Exchange(ref v3, ref v12); Exchange(ref v4, ref v6); Exchange(ref v5, ref v7); Exchange(ref v8, ref v10); Exchange(ref v9, ref v11); Exchange(ref v13, ref v14);
        Exchange(ref v1, ref v4); Exchange(ref v2, ref v6); Exchange(ref v5, ref v8); Exchange(ref v7, ref v10); Exchange(ref v9, ref v13); Exchange(ref v11, ref v14);
        Exchange(ref v2, ref v4); Exchange(ref v3, ref v6); Exchange(ref v9, ref v12); Exchange(ref v11, ref v13);
        Exchange(ref v3, ref v5); Exchange(ref v6, ref v8); Exchange(ref v7, ref v9); Exchange(ref v10, ref v12);
        Exchange(ref v3, ref v4); Exchange(ref v5, ref v6); Exchange(ref v7, ref v8); Exchange(ref v9, ref v10); Exchange(ref v11, ref v12);
        Exchange(ref v6, ref v7); Exchange(ref v8, ref v9);
        L.Zip(ref v0, ref v8); L.Zip(ref v1, ref v9); L.Zip(ref v2, ref v10); L.Zip(ref v3, ref v11); L.Zip(ref v4, ref v12); L.Zip(ref v5, ref v13); L.Zip(ref v6, ref v14); L.Zip(ref v7, ref v15);
        L.Zip(ref v0, ref v4); L.Zip(ref v8, ref v12); L.Zip(ref v1, ref v5); L.Zip(ref v9, ref v13); L.Zip(ref v2, ref v6); L.Zip(ref v10, ref v14); L.Zip(ref v3, ref v7); L.Zip(ref v11, ref v15);
        L.Zip(ref v0, ref v2); L.Zip(ref v4, ref v6); L.Zip(ref v8, ref v10); L.Zip(ref v12, ref v14); L.Zip(ref v1, ref v3); L.Zip(ref v5, ref v7); L.Zip(ref v9, ref v11); L.Zip(ref v13, ref v15);
        L.Zip(ref v0, ref v1); L.Zip(ref v2, ref v3); L.Zip(ref v4, ref v5); L.Zip(ref v6, ref v7); L.Zip(ref v8, ref v9); L.Zip(ref v10, ref v11); L.Zip(ref v12, ref v13); L.Zip(ref v14, ref v15);
        L.Store(v0, ref x, 0 * L.Count);
        L.Store(v1, ref x, 1 * L.Count);
        L.Store(v2, ref x, 2 * L.Count);
        L.Store(v3, ref x, 3 * L.Count);
        L.Store(v4, ref x, 4 * L.Count);
        L.Store(v5, ref x, 5 * L.Count);
        L.Store(v6, ref x, 6 * L.Count);
        L.Store(v7, ref x, 7 * L.Count);
        L.Store(v8, ref x, 8 * L.Count);
        L.Store(v9, ref x, 9 * L.Count);
        L.Store(v10, ref x, 10 * L.Count);
        L.Store(v11, ref x, 11 * L.Count);
        L.Store(v12, ref x, 12 * L.Count);
        L.Store(v13, ref x, 13 * L.Count);
        L.Store(v14, ref x, 14 * L.Count);
        L.Store(v15, ref x, 15 * L.Count);
    }

    // 8 vectors: the columns are sorted by a network of 19 comparators, then the block is transposed, so that every vector is sorted
    private static void SortColumns8(ref T x)
    {
        var v0 = L.Load(ref x, 0 * L.Count);
        var v1 = L.Load(ref x, 1 * L.Count);
        var v2 = L.Load(ref x, 2 * L.Count);
        var v3 = L.Load(ref x, 3 * L.Count);
        var v4 = L.Load(ref x, 4 * L.Count);
        var v5 = L.Load(ref x, 5 * L.Count);
        var v6 = L.Load(ref x, 6 * L.Count);
        var v7 = L.Load(ref x, 7 * L.Count);
        Exchange(ref v0, ref v2); Exchange(ref v1, ref v3); Exchange(ref v4, ref v6); Exchange(ref v5, ref v7);
        Exchange(ref v0, ref v4); Exchange(ref v1, ref v5); Exchange(ref v2, ref v6); Exchange(ref v3, ref v7);
        Exchange(ref v0, ref v1); Exchange(ref v2, ref v3); Exchange(ref v4, ref v5); Exchange(ref v6, ref v7);
        Exchange(ref v2, ref v4); Exchange(ref v3, ref v5);
        Exchange(ref v1, ref v4); Exchange(ref v3, ref v6);
        Exchange(ref v1, ref v2); Exchange(ref v3, ref v4); Exchange(ref v5, ref v6);
        L.Zip(ref v0, ref v4); L.Zip(ref v1, ref v5); L.Zip(ref v2, ref v6); L.Zip(ref v3, ref v7);
        L.Zip(ref v0, ref v2); L.Zip(ref v4, ref v6); L.Zip(ref v1, ref v3); L.Zip(ref v5, ref v7);
        L.Zip(ref v0, ref v1); L.Zip(ref v2, ref v3); L.Zip(ref v4, ref v5); L.Zip(ref v6, ref v7);
        L.Store(v0, ref x, 0 * L.Count);
        L.Store(v1, ref x, 1 * L.Count);
        L.Store(v2, ref x, 2 * L.Count);
        L.Store(v3, ref x, 3 * L.Count);
        L.Store(v4, ref x, 4 * L.Count);
        L.Store(v5, ref x, 5 * L.Count);
        L.Store(v6, ref x, 6 * L.Count);
        L.Store(v7, ref x, 7 * L.Count);
    }

    // 4 vectors: the columns are sorted by a network of 5 comparators, then the block is transposed, so that every vector is sorted
    private static void SortColumns4(ref T x)
    {
        var v0 = L.Load(ref x, 0 * L.Count);
        var v1 = L.Load(ref x, 1 * L.Count);
        var v2 = L.Load(ref x, 2 * L.Count);
        var v3 = L.Load(ref x, 3 * L.Count);
        Exchange(ref v0, ref v2); Exchange(ref v1, ref v3);
        Exchange(ref v0, ref v1); Exchange(ref v2, ref v3);
        Exchange(ref v1, ref v2);
        L.Zip(ref v0, ref v2); L.Zip(ref v1, ref v3);
        L.Zip(ref v0, ref v1); L.Zip(ref v2, ref v3);
        L.Store(v0, ref x, 0 * L.Count);
        L.Store(v1, ref x, 1 * L.Count);
        L.Store(v2, ref x, 2 * L.Count);
        L.Store(v3, ref x, 3 * L.Count);
    }

    // 2 vectors: the columns are sorted by a network of 1 comparators, then the block is transposed, so that every vector is sorted
    private static void SortColumns2(ref T x)
    {
        var v0 = L.Load(ref x, 0 * L.Count);
        var v1 = L.Load(ref x, 1 * L.Count);
        Exchange(ref v0, ref v1);
        L.Zip(ref v0, ref v1);
        L.Store(v0, ref x, 0 * L.Count);
        L.Store(v1, ref x, 1 * L.Count);
    }
}
