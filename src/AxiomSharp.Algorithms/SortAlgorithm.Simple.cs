#nullable enable

using System.Runtime.CompilerServices;

namespace AxiomSharp.Algorithms;

public abstract partial class SortAlgorithm
{
    private static void Swap<T>(Span<T> x, int i, int j) => (x[i], x[j]) = (x[j], x[i]);

    // exchanges x[i] and x[j], i < j, if they are in the wrong order
    private static bool Order<T, C>(Span<T> x, int i, int j, C c) where C : struct, IOrder<T>
    {
        if (!c.Less(x[j], x[i]))
        {
            return false;
        }

        Swap(x, i, j);
        return true;
    }

    private static void Insert<T, C>(Span<T> x, C c, int from = 1) where C : struct, IOrder<T>
    {
        for (int i = Math.Max(from, 1); i < x.Length; i++)
        {
            T v = x[i];
            int j = i;
            for (; j > 0 && c.Less(v, x[j - 1]); j--)
            {
                x[j] = x[j - 1];
            }

            x[j] = v;
        }
    }

    private static void InsertBinary<T, C>(Span<T> x, C c, int from = 1) where C : struct, IOrder<T>
    {
        for (int i = Math.Max(from, 1); i < x.Length; i++)
        {
            T v = x[i];
            int p = Upper<T, C>(x[..i], v, c);
            x[p..i].CopyTo(x[(p + 1)..]);
            x[p] = v;
        }
    }

    /// <summary>The number of elements of a sorted range that are not greater than <paramref name="v"/>.</summary>
    private static int Upper<T, C>(ReadOnlySpan<T> x, T v, C c) where C : struct, IOrder<T>
    {
        int lo = 0, hi = x.Length;
        while (lo < hi)
        {
            int m = (lo + hi) >>> 1;
            if (c.Less(v, x[m]))
            {
                hi = m;
            }
            else
            {
                lo = m + 1;
            }
        }
        return lo;
    }

    /// <summary>The number of elements of a sorted range that are less than <paramref name="v"/>.</summary>
    private static int Lower<T, C>(ReadOnlySpan<T> x, T v, C c) where C : struct, IOrder<T>
    {
        int lo = 0, hi = x.Length;
        while (lo < hi)
        {
            int m = (lo + hi) >>> 1;
            if (c.Less(x[m], v))
            {
                lo = m + 1;
            }
            else
            {
                hi = m;
            }
        }
        return lo;
    }

    private sealed class BubbleSort() : SortAlgorithm("Bubble sort", true, true, Linear, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            for (int end = x.Length - 1; end > 0;)
            {
                int last = 0;       // everything behind the last exchange is in place
                for (int i = 0; i < end; i++)
                {
                    if (Order(x, i, i + 1, c))
                    {
                        last = i;
                    }
                }

                end = last;
            }
        }
    }

    private sealed class CocktailSort() : SortAlgorithm("Cocktail shaker sort", true, true, Linear, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int lo = 0, hi = x.Length - 1;
            while (lo < hi)
            {
                int last = lo;
                for (int i = lo; i < hi; i++)
                {
                    if (Order(x, i, i + 1, c))
                    {
                        last = i;
                    }
                }

                hi = last;
                last = hi;
                for (int i = hi; i > lo; i--)
                {
                    if (Order(x, i - 1, i, c))
                    {
                        last = i;
                    }
                }

                lo = last;
            }
        }
    }

    private sealed class OddEvenSort() : SortAlgorithm("Odd-even sort", true, true, Linear, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int start = 0; start < 2; start++)
                {
                    for (int i = start; i + 1 < x.Length; i += 2)
                    {
                        changed |= Order(x, i, i + 1, c);
                    }
                }
            }
        }
    }

    private sealed class CombSort() : SortAlgorithm("Comb sort", false, true, LogLinear, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int gap = x.Length;
            for (bool changed = true; gap > 1 || changed;)
            {
                gap = Math.Max(1, (int)(gap * 10L / 13));
                changed = false;
                for (int i = 0; i + gap < x.Length; i++)
                {
                    changed |= Order(x, i, i + gap, c);
                }
            }
        }
    }

    private sealed class GnomeSort() : SortAlgorithm("Gnome sort", true, true, Linear, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            for (int i = 1, next = 2; i < x.Length;)
            {
                if (i > 0 && Order(x, i - 1, i, c))
                {
                    i--;
                }
                else
                {
                    i = next++;
                }
            }
        }
    }

    private sealed class InsertionSort() : SortAlgorithm("Insertion sort", true, true, Linear, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c) => Insert(x, c);
    }

    private sealed class BinaryInsertionSort() : SortAlgorithm("Binary insertion sort", true, true, LogLinear, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            InsertBinary(x, c);
        }
    }

    private sealed class ShellSort() : SortAlgorithm("Shellsort", false, true, LogLinear, "n^{4/3}", Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            List<int> gaps = [1, 4, 10, 23, 57, 132, 301, 701];
            while (gaps[^1] < x.Length / 3)
            {
                gaps.Add((int)(gaps[^1] * 2.25));
            }

            for (int k = gaps.Count - 1; k >= 0; k--)
            {
                int gap = gaps[k];
                for (int i = gap; i < x.Length; i++)
                {
                    T v = x[i];
                    int j = i;
                    for (; j >= gap && c.Less(v, x[j - gap]); j -= gap)
                    {
                        x[j] = x[j - gap];
                    }

                    x[j] = v;
                }
            }
        }
    }

    private sealed class LibrarySort() : SortAlgorithm("Library sort", true, false, LogLinear, LogLinear, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int n = x.Length;
            var shelf = new T[3 * n + 3];
            var used = new bool[shelf.Length];
            int size = 0, count = 0;            // used part of the shelf, books on it
            foreach (T v in x)
            {
                if (count == size / 3)
                {
                    Spread();
                }
                // the first place after all elements that are not greater
                int lo = 0, hi = size;
                while (lo < hi)
                {
                    int m = (lo + hi) >>> 1, k = m;
                    while (k < hi && !used[k])
                    {
                        k++;
                    }

                    if (k == hi || c.Less(v, shelf[k]))
                    {
                        hi = m;
                    }
                    else
                    {
                        lo = k + 1;
                    }
                }
                // the nearest gap
                int right = lo, left = lo - 1;
                while (true)
                {
                    if (right < size && !used[right])
                    {
                        Array.Copy(shelf, lo, shelf, lo + 1, right - lo);
                        used[right] = true;
                        shelf[lo] = v;
                        break;
                    }
                    if (left >= 0 && !used[left])
                    {
                        Array.Copy(shelf, left + 1, shelf, left, lo - 1 - left);
                        used[left] = true;
                        shelf[lo - 1] = v;
                        break;
                    }
                    right++;
                    left--;
                }
                count++;
            }
            for (int i = 0, k = 0; i < size; i++)
            {
                if (used[i])
                {
                    x[k++] = shelf[i];
                }
            }

            // one book and two gaps each, room for twice as many books
            void Spread()
            {
                int target = Math.Min(shelf.Length, Math.Max(3, 6 * count));
                for (int i = size - 1, k = 0; i >= 0; i--)
                {
                    if (!used[i])
                    {
                        continue;
                    }

                    T book = shelf[i];
                    used[i] = false;
                    k++;
                    shelf[^k] = book;       // first all to the far end, which is free or already read
                }
                if (count > 0)
                {
                    var books = shelf.AsSpan(shelf.Length - count).ToArray();
                    for (int i = 0; i < count; i++)
                    {
                        int place = (int)((long)i * target / count);
                        (shelf[place], used[place]) = (books[i], true);
                    }
                }
                size = target;
            }
        }
    }

    private sealed class SelectionSort() : SortAlgorithm("Selection sort", false, true, Square, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            for (int i = 0; i < x.Length - 1; i++)
            {
                int min = i;
                for (int j = i + 1; j < x.Length; j++)
                {
                    if (c.Less(x[j], x[min]))
                    {
                        min = j;
                    }
                }

                if (min != i)
                {
                    Swap(x, i, min);
                }
            }
        }
    }

    private sealed class CycleSort() : SortAlgorithm("Cycle sort", false, true, Square, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            for (int start = 0; start < x.Length - 1; start++)
            {
                T v = x[start];
                int p = Place(x, start, v);
                if (p == start)
                {
                    continue;
                }

                (x[p], v) = (v, x[p]);
                while (p != start)
                {
                    p = Place(x, start, v);
                    (x[p], v) = (v, x[p]);
                }
            }

            int Place(Span<T> y, int start, T v)
            {
                int p = start;
                for (int i = start + 1; i < y.Length; i++)
                {
                    if (c.Less(y[i], v))
                    {
                        p++;
                    }
                }
                // behind equal elements; at the start the cycle is closed
                while (p != start && !c.Less(y[p], v) && !c.Less(v, y[p]))
                {
                    p++;
                }

                return p;
            }
        }
    }

    private sealed class PancakeSort() : SortAlgorithm("Pancake sort", false, true, Square, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            for (int size = x.Length; size > 1; size--)
            {
                int max = 0;
                for (int i = 1; i < size; i++)
                {
                    if (!c.Less(x[i], x[max]))
                    {
                        max = i;
                    }
                }

                if (max == size - 1)
                {
                    continue;
                }

                x[..(max + 1)].Reverse();
                x[..size].Reverse();
            }
        }
    }

    private sealed class StoogeSort() : SortAlgorithm("Stooge sort", false, true, "n^{2.71}", "n^{2.71}", "n^{2.71}")
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            Order(x, 0, x.Length - 1, c);
            if (x.Length < 3)
            {
                return;
            }

            int third = x.Length / 3;
            Run(x[..^third], c);
            Run(x[third..], c);
            Run(x[..^third], c);
        }
    }

    private sealed class BogoSort() : SortAlgorithm("Bogosort", false, true, Linear, @"n \cdot n!", @"\infty")
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            if (x.Length > 10)
            {
                throw new ArgumentException("Bogosort takes n! attempts on average: at most 10 elements.", nameof(x));
            }

            while (!Sorted(x, c))
            {
                Random.Shared.Shuffle(x);
            }
        }
    }

    private static bool Sorted<T, C>(Span<T> x, C c) where C : struct, IOrder<T>
    {
        for (int i = 1; i < x.Length; i++)
        {
            if (c.Less(x[i], x[i - 1]))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class BitonicSort() : SortAlgorithm("Bitonic sort", false, true, @"n \log^2 n", @"n \log^2 n", @"n \log^2 n")
    {
        private protected override void Run<T, C>(Span<T> x, C c) => Sort(x, true, c);

        private static void Sort<T, C>(Span<T> x, bool up, C c) where C : struct, IOrder<T>
        {
            if (x.Length < 2)
            {
                return;
            }

            int half = x.Length / 2;
            Sort(x[..half], !up, c);
            Sort(x[half..], up, c);
            BitonicMerge(x, up, c);
        }

        // the larger half is a power of two, so every length works
        private static void BitonicMerge<T, C>(Span<T> x, bool up, C c) where C : struct, IOrder<T>
        {
            if (x.Length < 2)
            {
                return;
            }

            int step = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)x.Length) / 2;
            for (int i = 0; i + step < x.Length; i++)
            {
                if (up ? c.Less(x[i + step], x[i]) : c.Less(x[i], x[i + step]))
                {
                    Swap(x, i, i + step);
                }
            }

            BitonicMerge(x[..step], up, c);
            BitonicMerge(x[step..], up, c);
        }
    }

    private sealed class OddEvenMergeSort() : SortAlgorithm("Odd-even merge sort", false, true, @"n \log^2 n", @"n \log^2 n", @"n \log^2 n")
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int n = x.Length, top = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)n) / 2;
            for (int p = top; p > 0; p /= 2)
            {
                int q = top, r = 0;
                for (int d = p; ; d = q - p, q /= 2, r = p)
                {
                    for (int i = 0; i + d < n; i++)
                    {
                        if ((i & p) == r)
                        {
                            Order(x, i, i + d, c);
                        }
                    }

                    if (q == p)
                    {
                        break;
                    }
                }
            }
        }
    }
}
