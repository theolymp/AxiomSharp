#nullable enable

using System.Runtime.InteropServices;

namespace AxiomSharp.Algorithms;

/// <summary>
/// Sorting of strings character by character, in the order of <see cref="StringComparer.Ordinal"/>: common beginnings are read only once, not again in
/// every comparison. <c>null</c> comes first.
/// </summary>
public static class StringSort
{
    private const int Small = 12, Burst = 4096;

    /// <summary>Three-way quicksort on one character at a time (Bentley and Sedgewick 1997), in place.</summary>
    public static void Multikey(Span<string?> values) => Multikey(values, 0);

    /// <inheritdoc cref="Multikey(Span{string})"/>
    public static void Multikey(string?[] values) => Multikey(values, 0);

    private static void Multikey(Span<string?> x, int depth)
    {
        while (x.Length > Small)
        {
            int a = At(x[0], depth), b = At(x[x.Length / 2], depth), c = At(x[^1], depth);
            int pivot = Math.Max(Math.Min(a, b), Math.Min(Math.Max(a, b), c));
            int less = 0, i = 0, greater = x.Length;
            while (i < greater)
            {
                int v = At(x[i], depth);
                if (v < pivot) { (x[less], x[i]) = (x[i], x[less]); less++; i++; }
                else if (v > pivot) { greater--; (x[greater], x[i]) = (x[i], x[greater]); }
                else
                {
                    i++;
                }
            }
            Multikey(x[..less], depth);
            Multikey(x[greater..], depth);
            if (pivot < 0)
            {
                return;          // these strings end here: they are equal
            }

            x = x[less..greater];
            depth++;
        }
        for (int i = 1; i < x.Length; i++)
        {
            string? v = x[i];
            int j = i;
            for (; j > 0 && Less(v, x[j - 1], depth); j--)
            {
                x[j] = x[j - 1];
            }

            x[j] = v;
        }
    }

    /// <summary>
    /// Burstsort (Sinha and Zobel 2004): the strings go into a tree over their first characters; a leaf that gets too full bursts into a new node. The
    /// small leaves are sorted with <see cref="Multikey(Span{string})"/>.
    /// </summary>
    public static void BurstTrie(Span<string?> values)
    {
        var root = new Node();
        foreach (string? s in values)
        {
            root.Add(s, 0);
        }

        int k = 0;
        root.Write(values, ref k, 0);
    }

    /// <inheritdoc cref="BurstTrie(Span{string})"/>
    public static void BurstTrie(string?[] values) => BurstTrie(values.AsSpan());

    private sealed class Node
    {
        private readonly SortedDictionary<int, object> _children = [];      // Node or List<string?>

        public void Add(string? s, int depth)
        {
            var node = this;
            while (true)
            {
                int c = At(s, depth);
                if (!node._children.TryGetValue(c, out object? child))
                {
                    node._children[c] = child = new List<string?>();
                }

                if (child is Node inner) { node = inner; depth++; continue; }
                var leaf = (List<string?>)child;
                leaf.Add(s);
                if (leaf.Count <= Burst || c < 0)
                {
                    return;
                }

                var burst = new Node();
                foreach (string? t in leaf)
                {
                    int next = At(t, depth + 1);
                    if (!burst._children.TryGetValue(next, out object? part))
                    {
                        burst._children[next] = part = new List<string?>();
                    }

                    ((List<string?>)part).Add(t);
                }
                node._children[c] = burst;
                return;
            }
        }

        public void Write(Span<string?> x, ref int k, int depth)
        {
            foreach (var (c, child) in _children)
            {
                if (child is Node inner) { inner.Write(x, ref k, depth + 1); continue; }
                var part = x.Slice(k, ((List<string?>)child).Count);
                CollectionsMarshal.AsSpan((List<string?>)child).CopyTo(part);
                if (c >= 0)
                {
                    Multikey(part, depth + 1);
                }

                k += part.Length;
            }
        }
    }

    // -2: null, -1: the string has ended
    private static int At(string? s, int depth) => s is null ? -2 : depth < s.Length ? s[depth] : -1;

    private static bool Less(string? a, string? b, int depth)
        => b is not null && (a is null || a.AsSpan(depth).SequenceCompareTo(b.AsSpan(depth)) < 0);
}
