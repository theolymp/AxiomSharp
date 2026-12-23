#nullable enable

using System.Numerics;

namespace AxiomSharp.Algorithms;

public abstract partial class SortAlgorithm
{
    private sealed class HeapSort() : SortAlgorithm("Heapsort", false, true, LogLinear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c) => HeapSorted(x, c);
    }

    private sealed class BottomUpHeapSort() : SortAlgorithm("Bottom-up heapsort", false, true, LogLinear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            for (int i = x.Length / 2 - 1; i >= 0; i--)
            {
                Sift(x, i, c);
            }

            for (int end = x.Length - 1; end > 0; end--)
            {
                Swap(x, 0, end);
                Sift(x[..end], 0, c);
            }
        }

        private static void Sift<T, C>(Span<T> x, int i, C c) where C : struct, IOrder<T>
        {
            int j = i;
            while (2 * j + 2 < x.Length)
            {
                j = c.Less(x[2 * j + 1], x[2 * j + 2]) ? 2 * j + 2 : 2 * j + 1;
            }

            if (2 * j + 1 < x.Length)
            {
                j = 2 * j + 1;
            }

            T v = x[i];
            while (c.Less(x[j], v))
            {
                j = (j - 1) / 2;
            }
            // everything on the path moves up by one place
            while (true)
            {
                (x[j], v) = (v, x[j]);
                if (j == i)
                {
                    break;
                }

                j = (j - 1) / 2;
            }
        }
    }

    private sealed class SmoothSort() : SortAlgorithm("Smoothsort", false, true, Linear, LogLinear, LogLinear)
    {
        // Leonardo numbers: a heap of order k has a root and heaps of the orders k-1 and k-2 in front of it
        private static readonly int[] Leonardo = Numbers();

        private static int[] Numbers()
        {
            var l = new List<int> { 1, 1 };
            while (int.MaxValue - l[^1] > l[^2] + 1)
            {
                l.Add(l[^1] + l[^2] + 1);
            }

            return [.. l];
        }

        private protected override void Run<T, C>(Span<T> x, C c)
        {
            var orders = new List<int>();       // the heaps from left to right; their roots ascend
            for (int i = 0; i < x.Length; i++)
            {
                if (orders.Count > 1 && orders[^2] == orders[^1] + 1)
                {
                    orders.RemoveAt(orders.Count - 1);
                    orders[^1]++;
                }
                else
                {
                    orders.Add(orders.Count > 0 && orders[^1] == 1 ? 0 : 1);
                }
                // the roots must be in order only when the heap does not become part of a larger one
                Trinkle(x, i, orders, orders.Count - 1, c);
            }
            for (int i = x.Length - 1; i > 0; i--)
            {
                int k = orders[^1];
                orders.RemoveAt(orders.Count - 1);
                if (k < 2)
                {
                    continue;
                }

                orders.Add(k - 1);
                Trinkle(x, i - 1 - Leonardo[k - 2], orders, orders.Count - 1, c);
                orders.Add(k - 2);
                Trinkle(x, i - 1, orders, orders.Count - 1, c);
            }
        }

        // moves the root of heap h to the left along the larger roots, then down into its heap
        private static void Trinkle<T, C>(Span<T> x, int root, List<int> orders, int h, C c) where C : struct, IOrder<T>
        {
            while (h > 0)
            {
                int k = orders[h], before = root - Leonardo[k];
                if (!c.Less(x[root], x[before]))
                {
                    break;
                }
                // only if the neighbour is larger than the children, too; otherwise the heap itself is repaired first
                if (k > 1 && (c.Less(x[before], x[root - 1]) || c.Less(x[before], x[root - 1 - Leonardo[k - 2]])))
                {
                    break;
                }

                Swap(x, root, before);
                (root, h) = (before, h - 1);
            }
            for (int k = orders[h]; k > 1;)
            {
                int right = root - 1, left = right - Leonardo[k - 2];
                var (child, order) = c.Less(x[left], x[right]) ? (right, k - 2) : (left, k - 1);
                if (!c.Less(x[root], x[child]))
                {
                    break;
                }

                Swap(x, root, child);
                (root, k) = (child, order);
            }
        }
    }

    private sealed class TreeSort() : SortAlgorithm("Tree sort (splay tree)", true, false, Linear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            // node 0 is the header of the top-down splay step, node i + 1 holds x[i]
            int n = x.Length;
            var value = x.ToArray();
            int[] left = new int[n + 1], right = new int[n + 1];
            int root = 1;
            for (int node = 2; node <= n; node++)
            {
                T v = value[node - 1];
                // L: all elements not greater than v, R: all greater ones
                int l = 0, r = 0, t = root;
                left[0] = right[0] = 0;
                while (t != 0)
                {
                    if (c.Less(v, value[t - 1]))
                    {
                        int s = left[t];
                        if (s != 0 && c.Less(v, value[s - 1])) { left[t] = right[s]; right[s] = t; t = s; s = left[t]; }
                        // t and its right part belong to R
                        left[r] = t;
                        r = t;
                        t = s;
                    }
                    else
                    {
                        int s = right[t];
                        if (s != 0 && !c.Less(v, value[s - 1])) { right[t] = left[s]; left[s] = t; t = s; s = right[t]; }
                        right[l] = t;
                        l = t;
                        t = s;
                    }
                }
                right[l] = 0;
                left[r] = 0;
                // the header is used from both sides: with an empty L or R the assignments above hit it
                int low = l == 0 ? 0 : right[0], high = r == 0 ? 0 : left[0];
                (left[node], right[node]) = (low, high);
                root = node;
            }
            var stack = new Stack<int>();
            int k = 0;
            for (int t = root; t != 0 || stack.Count > 0;)
            {
                while (t != 0) { stack.Push(t); t = left[t]; }
                t = stack.Pop();
                x[k++] = value[t - 1];
                t = right[t];
            }
        }
    }

    private sealed class TournamentSort() : SortAlgorithm("Tournament sort", true, false, LogLinear, LogLinear, LogLinear)
    {
        private protected override void Run<T, C>(Span<T> x, C c)
        {
            int n = x.Length, size = (int)BitOperations.RoundUpToPowerOf2((uint)n);
            var value = x.ToArray();
            var winner = new int[2 * size];     // -1: no player
            for (int i = 0; i < size; i++)
            {
                winner[size + i] = i < n ? i : -1;
            }

            for (int i = size - 1; i > 0; i--)
            {
                winner[i] = Match(winner[2 * i], winner[2 * i + 1]);
            }

            for (int k = 0; k < n; k++)
            {
                int best = winner[1], i = size + best;
                x[k] = value[best];
                winner[i] = -1;
                while ((i >>= 1) > 0)
                {
                    winner[i] = Match(winner[2 * i], winner[2 * i + 1]);
                }
            }

            int Match(int p, int q) => p < 0 ? q : q < 0 || !c.Less(value[q], value[p]) ? p : q;
        }
    }
}
