#nullable enable

using System.Numerics;

namespace AxiomSharp.Algorithms;

public abstract partial class SortAlgorithm
{
    private static int Depth(int n) => 2 * BitOperations.Log2((uint)n) + 2;

    private static int Median<T, C>(Span<T> x, int i, int j, int k, C c) where C : struct, IOrder<T>
        => c.Less(x[i], x[j])
            ? c.Less(x[j], x[k]) ? j : c.Less(x[i], x[k]) ? k : i
            : c.Less(x[i], x[k]) ? i : c.Less(x[j], x[k]) ? k : j;

    // the median of three elements, for long ranges the median of three such medians
    private static int PivotIndex<T, C>(Span<T> x, C c) where C : struct, IOrder<T>
    {
        int n = x.Length, mid = n / 2;
        if (n < 128)
        {
            return Median(x, 0, mid, n - 1, c);
        }

        int s = n / 8;
        return Median(x, Median(x, 0, s, 2 * s, c), Median(x, mid - s, mid, mid + s, c), Median(x, n - 1 - 2 * s, n - 1 - s, n - 1, c), c);
    }

    // Hoare: pivot at the front; returns its final place. Equal elements stop both scans, which keeps the parts balanced
    private static int Partition<T, C>(Span<T> x, C c, out bool untouched) where C : struct, IOrder<T>
    {
        T pivot = x[0];
        int i = 1, j = x.Length - 1;
        untouched = true;
        while (true)
        {
            while (i <= j && c.Less(x[i], pivot))
            {
                i++;
            }

            while (i <= j && c.Less(pivot, x[j]))
            {
                j--;
            }

            if (i >= j)
            {
                break;
            }

            untouched = false;
            Swap(x, i++, j--);
        }
        Swap(x, 0, j);
        return j;
    }

    private static void SiftDown<T, C>(Span<T> x, int i, C c) where C : struct, IOrder<T>
    {
        T v = x[i];
        for (int child; (child = 2 * i + 1) < x.Length; i = child)
        {
            if (child + 1 < x.Length && c.Less(x[child], x[child + 1]))
            {
                child++;
            }

            if (!c.Less(v, x[child]))
            {
                break;
            }

            x[i] = x[child];
        }
        x[i] = v;
    }

    private static void HeapSorted<T, C>(Span<T> x, C c) where C : struct, IOrder<T>
    {
        for (int i = x.Length / 2 - 1; i >= 0; i--)
        {
            SiftDown(x, i, c);
        }

        for (int end = x.Length - 1; end > 0; end--)
        {
            Swap(x, 0, end);
            SiftDown(x[..end], 0, c);
        }
    }

    private static void IntroSorted<T, C>(Span<T> x, C c, int depth) where C : struct, IOrder<T>
    {
        while (x.Length > Small)
        {
            if (depth-- == 0) { HeapSorted(x, c); return; }
            Swap(x, 0, PivotIndex(x, c));
            int p = Partition(x, c, out _);
            if (p < x.Length - p) { IntroSorted(x[..p], c, depth); x = x[(p + 1)..]; }
            else { IntroSorted(x[(p + 1)..], c, depth); x = x[..p]; }
        }
        Insert(x, c);
    }

    private sealed class QuickSort() : SortAlgorithm("Quicksort", false, true, LogLinear, LogLinear, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            while (x.Length > 1)
            {
                Swap(x, 0, Median(x, 0, x.Length / 2, x.Length - 1, c));
                int p = Partition(x, c, out _);
                // recursion only for the shorter part: at most log n levels
                if (p < x.Length - p) { Run(x[..p], c); x = x[(p + 1)..]; }
                else { Run(x[(p + 1)..], c); x = x[..p]; }
            }
        }
    }

    private sealed class ThreeWayQuickSort() : SortAlgorithm("Three-way quicksort", false, true, Linear, LogLinear, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            while (x.Length > 1)
            {
                T pivot = x[PivotIndex(x, c)];
                int less = 0, i = 0, greater = x.Length;
                while (i < greater)
                {
                    if (c.Less(x[i], pivot))
                    {
                        Swap(x, less++, i++);
                    }
                    else if (c.Less(pivot, x[i]))
                    {
                        Swap(x, i, --greater);
                    }
                    else
                    {
                        i++;
                    }
                }
                if (less < x.Length - greater) { Run(x[..less], c); x = x[greater..]; }
                else { Run(x[greater..], c); x = x[..less]; }
            }
        }
    }

    private sealed class DualPivotQuickSort() : SortAlgorithm("Dual-pivot quicksort", false, false, Linear, LogLinear, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            while (x.Length > Small)
            {
                int n = x.Length, third = n / 3;
                Swap(x, 0, third);
                Swap(x, n - 1, n - 1 - third);
                Order(x, 0, n - 1, c);
                T p = x[0], q = x[^1];
                int less = 1, i = 1, greater = n - 2;
                while (i <= greater)
                {
                    if (c.Less(x[i], p))
                    {
                        Swap(x, less++, i++);
                    }
                    else if (c.Less(q, x[i]))
                    {
                        Swap(x, i, greater--);
                    }
                    else
                    {
                        i++;
                    }
                }
                Swap(x, 0, --less);
                Swap(x, n - 1, ++greater);
                Run(x[..less], c);
                Run(x[(greater + 1)..], c);
                if (!c.Less(p, q))
                {
                    return;          // the middle part is equal to both
                }

                x = x[(less + 1)..greater];
            }
            Insert(x, c);
        }
    }

    private sealed class IntroSort() : SortAlgorithm("Introsort", false, true, LogLinear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c) => IntroSorted(x, c, Depth(x.Length));
    }

    private sealed class PatternDefeatingQuickSort() : SortAlgorithm("Pattern-defeating quicksort", false, true, Linear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c) => Sort(x, c, BitOperations.Log2((uint)x.Length) + 1, 0);

        // start: where the range begins in the array; the element before it is a former pivot and not greater than any in the range
        private static void Sort<T, C>(Span<T> all, C c, int bad, int start) where C : struct, IOrder<T>
        {
            var x = all[start..];
            while (x.Length > Small)
            {
                int n = x.Length;
                Swap(x, 0, PivotIndex(x, c));
                if (start > 0 && !c.Less(all[start - 1], x[0]))
                {
                    // the pivot is the smallest element: everything equal to it is finished
                    int equal = 1;
                    for (int i = 1; i < n; i++)
                    {
                        if (!c.Less(x[0], x[i]))
                        {
                            Swap(x, i, equal++);
                        }
                    }

                    start += equal;
                    x = all[start..];
                    continue;
                }
                int p = Partition(x, c, out bool untouched);
                int left = p, right = n - p - 1;
                if (Math.Min(left, right) < n / 8)
                {
                    if (--bad == 0) { HeapSorted(x, c); return; }
                    Break(x[..p]);
                    Break(x[(p + 1)..]);
                }
                else if (untouched && Nearly(x[..p], c) && Nearly(x[(p + 1)..], c))
                {
                    return;
                }

                Sort(all[..(start + p)], c, bad, start);
                start += p + 1;
                x = all[start..];
            }
            Insert(x, c);
        }

        // a few exchanges destroy the pattern that led to a bad pivot
        private static void Break<T>(Span<T> x)
        {
            int n = x.Length;
            if (n <= Small)
            {
                return;
            }

            int q = n / 4;
            Swap(x, 0, q);
            Swap(x, n / 2, n / 2 - q / 2);
            Swap(x, n - 1, n - 1 - q);
        }

        // insertion sort that gives up after 8 moves
        private static bool Nearly<T, C>(Span<T> x, C c) where C : struct, IOrder<T>
        {
            int moves = 0;
            for (int i = 1; i < x.Length; i++)
            {
                T v = x[i];
                int j = i;
                for (; j > 0 && c.Less(v, x[j - 1]); j--)
                {
                    x[j] = x[j - 1];
                }

                x[j] = v;
                if ((moves += i - j) > 8)
                {
                    return false;
                }
            }
            return true;
        }
    }

    private sealed class SampleSort() : SortAlgorithm("Parallel sample sort", false, false, LogLinear, LogLinear, LogLinear)
    {
        private const int Buckets = 256;

        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int n = x.Length;
            if (n < 1 << 15) { IntroSorted(x, c, Depth(n)); return; }
            // splitters from a sorted sample; equal splitters are dropped, elements equal to a splitter get a bucket of their own
            var random = new Random(n);
            var sample = new T[Buckets * 8];
            for (int i = 0; i < sample.Length; i++)
            {
                sample[i] = x[random.Next(n)];
            }

            IntroSorted(sample.AsSpan(), c, Depth(sample.Length));
            var splitters = new List<T>();
            for (int i = 8; i < sample.Length; i += 8)
            {
                if (splitters.Count == 0 || c.Less(splitters[^1], sample[i]))
                {
                    splitters.Add(sample[i]);
                }
            }

            var split = splitters.ToArray();
            int buckets = 2 * split.Length + 1, parts = Math.Max(1, Math.Min(Environment.ProcessorCount, n >> 13));

            var (source, target, bucket) = (x.ToArray(), new T[n], new ushort[n]);
            var counts = new int[parts][];
            Parallel.For(0, parts, p =>
            {
                var count = new int[buckets];
                for (int i = From(p); i < From(p + 1); i++)
                {
                    int k = Lower<T, C>(split, source[i], c);
                    int b = 2 * k + (k < split.Length && !c.Less(source[i], split[k]) ? 1 : 0);
                    bucket[i] = (ushort)b;
                    count[b]++;
                }
                counts[p] = count;
            });
            var start = new int[buckets + 1];
            int sum = 0;
            for (int b = 0; b < buckets; b++)
            {
                start[b] = sum;
                for (int p = 0; p < parts; p++)
                {
                    (counts[p][b], sum) = (sum, sum + counts[p][b]);
                }
            }
            start[buckets] = n;
            Parallel.For(0, parts, p =>
            {
                var next = counts[p];
                for (int i = From(p); i < From(p + 1); i++)
                {
                    target[next[bucket[i]]++] = source[i];
                }
            });
            Parallel.For(0, split.Length + 1, k =>
            {
                var part = target.AsSpan(start[2 * k]..start[2 * k + 1]);
                if (part.Length > 1)
                {
                    IntroSorted(part, c, Depth(part.Length));
                }
            });
            target.CopyTo(x);

            int From(int p) => (int)((long)n * p / parts);
        }
    }
}
