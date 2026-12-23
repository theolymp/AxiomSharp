#nullable enable

using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Algorithms;

public abstract partial class SortAlgorithm
{
    private const int Small = 24;

    private static T[] Rent<T>(int size) => ArrayPool<T>.Shared.Rent(size);

    private static void Return<T>(T[] buffer) => ArrayPool<T>.Shared.Return(buffer, RuntimeHelpers.IsReferenceOrContainsReferences<T>());

    // Merges the sorted parts before and after mid; the shorter one goes to the buffer. Equal elements: the left one first
    private static void MergeRuns<T, C>(Span<T> x, int mid, Span<T> buffer, C c) where C : struct, IOrder<T>
    {
        if (mid == 0 || mid == x.Length || !c.Less(x[mid], x[mid - 1]))
        {
            return;
        }
        // what is already in place at both ends
        int skip = Upper<T, C>(x[..mid], x[mid], c);
        int end = mid + Lower<T, C>(x[mid..], x[mid - 1], c);
        x = x[skip..end];
        mid -= skip;
        if (mid <= x.Length - mid)
        {
            var left = buffer[..mid];
            x[..mid].CopyTo(left);
            int i = 0, j = mid, k = 0, streak = 0;
            while (i < left.Length && j < x.Length)
            {
                if (c.Less(x[j], left[i]))
                {
                    x[k++] = x[j++];
                    streak = streak > 0 ? streak + 1 : 1;
                    if (streak < 8 || j == x.Length)
                    {
                        continue;
                    }

                    int count = Gallop(x[j..], left[i], c, false);
                    x.Slice(j, count).CopyTo(x[k..]);
                    (j, k, streak) = (j + count, k + count, 0);
                }
                else
                {
                    x[k++] = left[i++];
                    streak = streak < 0 ? streak - 1 : -1;
                    if (streak > -8 || i == left.Length)
                    {
                        continue;
                    }

                    int count = Gallop(left[i..], x[j], c, true);
                    left.Slice(i, count).CopyTo(x[k..]);
                    (i, k, streak) = (i + count, k + count, 0);
                }
            }
            left[i..].CopyTo(x[k..]);
        }
        else
        {
            var right = buffer[..(x.Length - mid)];
            x[mid..].CopyTo(right);
            int i = mid - 1, j = right.Length - 1, k = x.Length - 1;
            while (i >= 0 && j >= 0)
            {
                x[k--] = c.Less(right[j], x[i]) ? x[i--] : right[j--];
            }

            right[..(j + 1)].CopyTo(x);
        }
    }

    // the number of leading elements less than v (or equal, if wanted): doubling steps, then bisection
    private static int Gallop<T, C>(ReadOnlySpan<T> x, T v, C c, bool orEqual) where C : struct, IOrder<T>
    {
        int lo = 0, step = 1;
        while (lo + step <= x.Length && (orEqual ? !c.Less(v, x[lo + step - 1]) : c.Less(x[lo + step - 1], v))) { lo += step; step *= 2; }
        var rest = x[lo..Math.Min(x.Length, lo + step)];
        return lo + (orEqual ? Upper(rest, v, c) : Lower(rest, v, c));
    }

    // the length of the run at the start; a strictly descending one is reversed, which keeps the order of equal elements
    private static int RunLength<T, C>(Span<T> x, C c) where C : struct, IOrder<T>
    {
        if (x.Length < 2)
        {
            return x.Length;
        }

        int i = 2;
        if (c.Less(x[1], x[0]))
        {
            while (i < x.Length && c.Less(x[i], x[i - 1]))
            {
                i++;
            }

            x[..i].Reverse();
        }
        else
        {
            while (i < x.Length && !c.Less(x[i], x[i - 1]))
            {
                i++;
            }
        }
        return i;
    }

    private static void MergeSorted<T, C>(Span<T> x, Span<T> buffer, C c) where C : struct, IOrder<T>
    {
        if (x.Length <= Small) { Insert(x, c); return; }
        int mid = x.Length / 2;
        MergeSorted(x[..mid], buffer, c);
        MergeSorted(x[mid..], buffer, c);
        MergeRuns(x, mid, buffer, c);
    }

    private sealed class MergeSort() : SortAlgorithm("Merge sort", true, false, LogLinear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            var buffer = Rent<T>(x.Length / 2 + 1);
            MergeSorted(x, buffer, c);
            Return(buffer);
        }
    }

    private sealed class BottomUpMergeSort() : SortAlgorithm("Bottom-up merge sort", true, false, LogLinear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            var buffer = Rent<T>(x.Length);
            for (long width = 1; width < x.Length; width *= 2)
            {
                for (long i = 0; i + width < x.Length; i += 2 * width)
                {
                    MergeRuns(x[(int)i..(int)Math.Min(i + 2 * width, x.Length)], (int)width, buffer, c);
                }
            }

            Return(buffer);
        }
    }

    private sealed class NaturalMergeSort() : SortAlgorithm("Natural merge sort", true, false, Linear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            var ends = new List<int>();
            for (int i = 0; i < x.Length;)
            {
                ends.Add(i += RunLength(x[i..], c));
            }

            if (ends.Count == 1)
            {
                return;
            }

            var buffer = Rent<T>(x.Length);
            while (ends.Count > 1)
            {
                var next = new List<int>();
                int start = 0;
                for (int k = 0; k < ends.Count; k += 2)
                {
                    int end = ends[Math.Min(k + 1, ends.Count - 1)];
                    if (k + 1 < ends.Count)
                    {
                        MergeRuns(x[start..end], ends[k] - start, buffer, c);
                    }

                    next.Add(start = end);
                }
                ends = next;
            }
            Return(buffer);
        }
    }

    private sealed class InPlaceMergeSort() : SortAlgorithm("In-place merge sort", true, true, LogLinear, @"n \log^2 n", @"n \log^2 n")
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            if (x.Length <= Small) { Insert(x, c); return; }
            int mid = x.Length / 2;
            Run(x[..mid], c);
            Run(x[mid..], c);
            SymMerge(x, mid, c);
        }

        // SymMerge: exchange the larger elements of the left part with the smaller ones of the right part by a rotation, then both halves
        private static void SymMerge<T, C>(Span<T> x, int mid, C c) where C : struct, IOrder<T>
        {
            if (mid == 0 || mid == x.Length || !c.Less(x[mid], x[mid - 1]))
            {
                return;
            }

            if (x.Length == 2) { Swap(x, 0, 1); return; }
            int left, right;
            if (mid >= x.Length - mid)
            {
                left = mid / 2;
                right = mid + Lower<T, C>(x[mid..], x[left], c);
            }
            else
            {
                right = mid + (x.Length - mid) / 2;
                left = Upper<T, C>(x[..mid], x[right], c);
                right++;
            }
            Rotate(x[left..right], mid - left);
            int cut = left + right - mid;
            if (mid >= x.Length - mid)
            {
                // x[cut] is the pivot: everything before it is less, everything after it is not
                SymMerge(x[..cut], left, c);
                SymMerge(x[(cut + 1)..], mid - left - 1, c);
            }
            else
            {
                SymMerge(x[..(cut - 1)], left, c);
                SymMerge(x[cut..], mid - left, c);
            }
        }

        private static void Rotate<T>(Span<T> x, int left)
        {
            x[..left].Reverse();
            x[left..].Reverse();
            x.Reverse();
        }
    }

    private sealed class TimSort() : SortAlgorithm("Timsort", true, false, Linear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int n = x.Length, min = n, odd = 0;
            while (min >= 32) { odd |= min & 1; min >>= 1; }
            min += odd;                                     // n / min is a power of two or a little less
            var buffer = Rent<T>(n / 2 + 1);
            var runs = new List<(int Start, int Length)>();
            for (int start = 0; start < n;)
            {
                int length = RunLength(x[start..], c);
                if (length < min)
                {
                    int forced = Math.Min(min, n - start);
                    InsertBinary(x.Slice(start, forced), c, length);
                    length = forced;
                }
                runs.Add((start, length));
                start += length;
                // lengths on the stack: A > B + C and B > C, also one level deeper
                while (runs.Count > 1)
                {
                    int k = runs.Count - 2;
                    if (k > 0 && runs[k - 1].Length <= runs[k].Length + runs[k + 1].Length
                        || k > 1 && runs[k - 2].Length <= runs[k - 1].Length + runs[k].Length)
                    {
                        Join(x, runs[k - 1].Length < runs[k + 1].Length ? k - 1 : k);
                    }
                    else if (runs[k].Length <= runs[k + 1].Length)
                    {
                        Join(x, k);
                    }
                    else
                    {
                        break;
                    }
                }
            }
            while (runs.Count > 1)
            {
                int k = runs.Count - 2;
                Join(x, k > 0 && runs[k - 1].Length < runs[k + 1].Length ? k - 1 : k);
            }
            Return(buffer);

            void Join(Span<T> y, int k)
            {
                var (start, length) = runs[k];
                int total = length + runs[k + 1].Length;
                MergeRuns(y.Slice(start, total), length, buffer, c);
                runs[k] = (start, total);
                runs.RemoveAt(k + 1);
            }
        }
    }

    // The boundary of two neighbouring runs as a node of a binary tree over the array: the depth of the first binary digit in which their midpoints differ
    private static int PowerOf(int start, int length, int next, int n)
    {
        ulong a = (2UL * (uint)start + (uint)length << 30) / (uint)n, b = (2UL * (uint)(start + length) + (uint)next << 30) / (uint)n;
        return BitOperations.LeadingZeroCount(a ^ b);
    }

    private sealed class PowerSort() : SortAlgorithm("Powersort", true, false, Linear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int n = x.Length;
            var buffer = Rent<T>(n / 2 + 1);
            var stack = new Stack<(int Start, int Length, int Power)>();
            int start = 0, length = Next(x);
            while (start + length < n)
            {
                int next = Next(x[(start + length)..]), power = PowerOf(start, length, next, n), after = start + length;
                while (stack.Count > 0 && stack.Peek().Power > power)
                {
                    var left = stack.Pop();
                    MergeRuns(x.Slice(left.Start, left.Length + length), left.Length, buffer, c);
                    (start, length) = (left.Start, left.Length + length);
                }
                stack.Push((start, length, power));
                (start, length) = (after, next);
            }
            while (stack.TryPop(out var left))
            {
                MergeRuns(x[left.Start..], left.Length, buffer, c);
            }
            Return(buffer);

            int Next(Span<T> y)
            {
                int run = RunLength(y, c);
                if (run >= Small)
                {
                    return run;
                }

                int forced = Math.Min(Small, y.Length);
                InsertBinary(y[..forced], c, run);
                return forced;
            }
        }
    }

    private sealed class DriftSort() : SortAlgorithm("Driftsort", true, false, Linear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int n = x.Length;
            if (n <= Small) { Insert(x, c); return; }
            int good = n <= 4096 ? Math.Min(n - n / 2, 64) : (int)Math.Sqrt(n);       // shorter runs are not worth a merge
            var buffer = Rent<T>(n);
            var stack = new Stack<(int Start, int Length, bool Sorted, int Power)>();
            int start = 0;
            var (length, sorted) = Next(x);
            while (start + length < n)
            {
                var (next, nextSorted) = Next(x[(start + length)..]);
                int power = PowerOf(start, length, next, n), after = start + length;
                while (stack.Count > 0 && stack.Peek().Power > power)
                {
                    Join(x, stack.Pop());
                }

                stack.Push((start, length, sorted, power));
                (start, length, sorted) = (after, next, nextSorted);
            }
            while (stack.TryPop(out var left))
            {
                Join(x, left);
            }

            if (!sorted)
            {
                StableQuick(x, buffer, c, Depth(n));
            }

            Return(buffer);

            (int, bool) Next(Span<T> y)
            {
                int run = RunLength(y, c);
                return run >= good || run == y.Length ? (run, true) : (Math.Min(good, y.Length), false);
            }

            // two parts without order stay without order: quicksort will handle them together
            void Join(Span<T> y, (int Start, int Length, bool Sorted, int) left)
            {
                var both = y.Slice(left.Start, left.Length + length);
                if (left.Sorted || sorted)
                {
                    if (!left.Sorted)
                    {
                        StableQuick(both[..left.Length], buffer, c, Depth(left.Length));
                    }

                    if (!sorted)
                    {
                        StableQuick(both[left.Length..], buffer, c, Depth(length));
                    }

                    MergeRuns(both, left.Length, buffer, c);
                    sorted = true;
                }
                (start, length) = (left.Start, both.Length);
            }
        }

        private static void StableQuick<T, C>(Span<T> x, Span<T> buffer, C c, int depth) where C : struct, IOrder<T>
        {
            while (x.Length > Small)
            {
                if (depth-- == 0) { MergeSorted(x, buffer, c); return; }
                T pivot = x[PivotIndex(x, c)];
                int less = Split(x, buffer, pivot, c, false);
                if (less == 0)
                {
                    // the pivot is the smallest: all elements equal to it are finished
                    x = x[Split(x, buffer, pivot, c, true)..];
                    continue;
                }
                StableQuick(x[less..], buffer, c, depth);
                x = x[..less];
            }
            Insert(x, c);
        }

        // elements less than the pivot (or not greater) to the front, both parts in their order
        private static int Split<T, C>(Span<T> x, Span<T> buffer, T pivot, C c, bool orEqual) where C : struct, IOrder<T>
        {
            int front = 0, back = 0;
            for (int i = 0; i < x.Length; i++)
            {
                T v = x[i];
                bool left = orEqual ? !c.Less(pivot, v) : c.Less(v, pivot);
                x[front] = v;                   // without a branch: one of the two copies is overwritten later
                buffer[back] = v;
                front += left ? 1 : 0;
                back += left ? 0 : 1;
            }
            buffer[..back].CopyTo(x[front..]);
            return front;
        }
    }

    private sealed class StrandSort() : SortAlgorithm("Strand sort", true, false, Linear, Square, Square)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int n = x.Length, done = 0;         // sorted part at the front, the rest in its order behind
            var strand = new List<T>();
            var buffer = Rent<T>(n);
            while (done < n)
            {
                strand.Clear();
                strand.Add(x[done]);
                int rest = 0;
                for (int i = done + 1; i < n; i++)
                {
                    if (c.Less(x[i], strand[^1]))
                    {
                        buffer[rest++] = x[i];
                    }
                    else
                    {
                        strand.Add(x[i]);
                    }
                }
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(strand).CopyTo(x[done..]);
                buffer.AsSpan(0, rest).CopyTo(x[(done + strand.Count)..]);
                MergeRuns(x[..(done + strand.Count)], done, buffer, c);
                done += strand.Count;
            }
            Return(buffer);
        }
    }

    private sealed class PatienceSort() : SortAlgorithm("Patience sort", false, false, Linear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            // each card goes on the leftmost pile whose top card is not smaller; the top cards stay in ascending order
            var piles = new List<List<T>>();
            foreach (T v in x)
            {
                int lo = 0, hi = piles.Count;
                if (hi > 0 && c.Less(piles[^1][^1], v))
                {
                    lo = hi;
                }

                while (lo < hi)
                {
                    int m = (lo + hi) >>> 1;
                    if (c.Less(piles[m][^1], v))
                    {
                        lo = m + 1;
                    }
                    else
                    {
                        hi = m;
                    }
                }
                if (lo == piles.Count)
                {
                    piles.Add([]);
                }

                piles[lo].Add(v);
            }
            // the piles in a heap by their top card; in the beginning they are sorted, which is a heap
            int count = piles.Count;
            for (int k = 0; k < x.Length; k++)
            {
                var first = piles[0];
                x[k] = first[^1];
                first.RemoveAt(first.Count - 1);
                if (first.Count == 0)
                {
                    first = piles[--count]; if (count == 0)
                    {
                        break;
                    }
                }
                int i = 0;
                for (int child; (child = 2 * i + 1) < count; i = child)
                {
                    if (child + 1 < count && c.Less(piles[child + 1][^1], piles[child][^1]))
                    {
                        child++;
                    }

                    if (!c.Less(piles[child][^1], first[^1]))
                    {
                        break;
                    }

                    piles[i] = piles[child];
                }
                piles[i] = first;
            }
        }
    }

    private sealed class ParallelMergeSort() : SortAlgorithm("Parallel merge sort", true, false, LogLinear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            var (a, b) = (x.ToArray(), new T[x.Length]);
            Sort(0, a.Length);
            a.CopyTo(x);

            void Sort(int from, int to)
            {
                if (to - from <= 8192) { MergeSorted(a.AsSpan(from, to - from), b.AsSpan(from, to - from), c); return; }
                int mid = from + (to - from) / 2;
                Parallel.Invoke(() => Sort(from, mid), () => Sort(mid, to));
                Merge(from, mid, mid, to, from);
                Copy(from, to);
            }

            // a[i0..i1] and a[j0..j1] to b: the middle of the longer part divides both
            void Merge(int i0, int i1, int j0, int j1, int k)
            {
                int n = i1 - i0, m = j1 - j0;
                if (n + m <= 8192)
                {
                    while (i0 < i1 && j0 < j1)
                    {
                        b[k++] = c.Less(a[j0], a[i0]) ? a[j0++] : a[i0++];
                    }

                    Array.Copy(a, i0, b, k, i1 - i0);
                    Array.Copy(a, j0, b, k + i1 - i0, j1 - j0);
                    return;
                }
                int i, j;
                if (n >= m) { i = i0 + n / 2; j = j0 + Lower<T, C>(a.AsSpan(j0, m), a[i], c); }
                else { j = j0 + m / 2; i = i0 + Upper<T, C>(a.AsSpan(i0, n), a[j], c); }
                Parallel.Invoke(() => Merge(i0, i, j0, j, k), () => Merge(i, i1, j, j1, k + i - i0 + j - j0));
            }

            void Copy(int from, int to) => Array.Copy(b, from, a, from, to - from);
        }
    }
}
