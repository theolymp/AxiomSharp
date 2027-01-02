using System.Collections.Immutable;

namespace AxiomSharp.Algorithms;

/// <summary>Two occurrences of one block of symbols in a text; they may overlap.</summary>
/// <param name="First">Start of the one occurrence.</param>
/// <param name="Second">Start of the other one.</param>
/// <param name="Length">Number of symbols; 0 if no symbol occurs twice (then both starts are 0).</param>
public readonly record struct RepeatedSubstring(int First, int Second, int Length);

/// <summary>A block of symbols that two texts share.</summary>
/// <param name="StartInFirst">Where it starts in the first text.</param>
/// <param name="StartInSecond">Where it starts in the second text.</param>
/// <param name="Length">Number of symbols; 0 if the texts have no symbol in common (then both starts are 0).</param>
public readonly record struct CommonSubstring(int StartInFirst, int StartInSecond, int Length);

/// <summary>
/// The suffixes of a text in lexicographic order. The symbols are numbered by their order, and the numbers are sorted by
/// induced sorting in linear time: only the suffixes at the left ends of ascending runs are sorted by recursion, the order
/// of all others follows from theirs in two passes. Numbering the symbols takes $O(n \log n)$.
/// </summary>
/// <typeparam name="T">The symbols, such as <c>char</c>, <c>byte</c> or an own comparable type.</typeparam>
public sealed class SuffixArray<T>
    where T : IComparable<T>
{
    private readonly T[] _text;
    private readonly T[] _alphabet;
    private readonly int[] _codes;
    private readonly int[] _starts;
    private readonly IComparer<T> _comparer;
    private int[]? _lcp;

    internal SuffixArray(ReadOnlySpan<T> text, IComparer<T>? comparer)
    {
        _comparer = comparer ?? SuffixArray.DefaultComparer<T>();
        _text = text.ToArray();
        _alphabet = SuffixArray.Alphabet(_text, _comparer);
        _codes = new int[_text.Length];
        for (int i = 0; i < _codes.Length; i++)
        {
            _codes[i] = Array.BinarySearch(_alphabet, _text[i], _comparer) + 1;
        }

        _starts = SuffixArray.Sort(_codes, _alphabet.Length);
    }

    /// <summary>The text.</summary>
    public ReadOnlySpan<T> Text => _text;

    /// <summary>The starts of the suffixes, smallest suffix first; a proper prefix precedes the longer suffix.</summary>
    public ReadOnlySpan<int> Starts => _starts;

    /// <summary>
    /// Entry $i$ is the length of the longest common prefix of the suffixes <c>Starts[i - 1]</c> and <c>Starts[i]</c>, entry 0
    /// is 0. Computed on first use in linear time: going through the text, the length falls by at most 1 from one start to the next.
    /// </summary>
    public ReadOnlySpan<int> CommonPrefixes => _lcp ??= SuffixArray.Prefixes(_codes, _starts);

    /// <summary>The number of different non-empty blocks of the text: $n(n+1)/2$ minus the sum of the common prefixes.</summary>
    public long DistinctSubstrings
    {
        get
        {
            long n = _text.Length, count = n * (n + 1) / 2;
            foreach (var common in CommonPrefixes)
            {
                count -= common;
            }

            return count;
        }
    }

    /// <summary>
    /// The starts of all occurrences of the pattern, in the order of their suffixes, found by two binary searches in
    /// $O(m \log n)$. The empty pattern occurs at every position of the text.
    /// </summary>
    public ReadOnlySpan<int> Occurrences(ReadOnlySpan<T> pattern)
    {
        var codes = new int[pattern.Length];
        for (int i = 0; i < pattern.Length; i++)
        {
            var found = Array.BinarySearch(_alphabet, pattern[i], _comparer);
            if (found < 0)
            {
                return [];
            }

            codes[i] = found + 1;
        }

        var first = Bound(codes, after: false);
        return _starts.AsSpan(first, Bound(codes, after: true) - first);
    }

    /// <summary>Whether the pattern occurs in the text.</summary>
    public bool Contains(ReadOnlySpan<T> pattern) => pattern.IsEmpty || !Occurrences(pattern).IsEmpty;

    // the first suffix that is not below the pattern, or (after) the first one above all that begin with it
    private int Bound(ReadOnlySpan<int> pattern, bool after)
    {
        int low = 0, high = _starts.Length;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            var suffix = _codes.AsSpan(_starts[middle]);
            var head = suffix[..Math.Min(suffix.Length, pattern.Length)];
            var order = head.SequenceCompareTo(pattern);
            if (order < 0 || (after && order == 0))
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>A longest block that occurs at two places: the largest common prefix of neighbours in the order.</summary>
    public RepeatedSubstring LongestRepeated()
    {
        var lcp = CommonPrefixes;
        var best = default(RepeatedSubstring);
        for (int i = 1; i < lcp.Length; i++)
        {
            if (lcp[i] > best.Length)
            {
                best = new(Math.Min(_starts[i - 1], _starts[i]), Math.Max(_starts[i - 1], _starts[i]), lcp[i]);
            }
        }

        return best;
    }
}

/// <summary>Suffix arrays and what follows from them.</summary>
public static class SuffixArray
{
    /// <summary>The suffix array of a text, a copy of which is kept.</summary>
    /// <param name="text">The symbols.</param>
    /// <param name="comparer">Their order; ordinal for strings, otherwise the order of the type.</param>
    public static SuffixArray<T> Of<T>(ReadOnlySpan<T> text, IComparer<T>? comparer = null)
        where T : IComparable<T> => new(text, comparer);

    /// <summary>The suffix array of the characters of a string in ordinal order.</summary>
    public static SuffixArray<char> Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(text, null);
    }

    /// <summary>
    /// A longest block that occurs in both texts: the suffixes of the first text, a separator and the second text are sorted,
    /// and the largest common prefix of neighbours from different texts is taken.
    /// </summary>
    public static CommonSubstring LongestCommon<T>(ReadOnlySpan<T> first, ReadOnlySpan<T> second, IComparer<T>? comparer = null)
        where T : IComparable<T>
    {
        comparer ??= DefaultComparer<T>();
        T[] both = [.. first, .. second];
        var alphabet = Alphabet(both, comparer);
        var codes = new int[both.Length + 1];
        for (int i = 0; i < both.Length; i++)
        {
            // the separator gets the code 1, which no symbol has, so that no common prefix runs across it
            codes[i < first.Length ? i : i + 1] = Array.BinarySearch(alphabet, both[i], comparer) + 2;
        }

        codes[first.Length] = 1;
        var starts = Sort(codes, alphabet.Length + 1);
        var lcp = Prefixes(codes, starts);
        var best = default(CommonSubstring);
        for (int i = 1; i < starts.Length; i++)
        {
            int a = Math.Min(starts[i - 1], starts[i]), b = Math.Max(starts[i - 1], starts[i]);
            if (lcp[i] > best.Length && a < first.Length && b > first.Length)
            {
                best = new(a, b - first.Length - 1, lcp[i]);
            }
        }

        return best;
    }

    internal static IComparer<T> DefaultComparer<T>()
        => typeof(T) == typeof(string) ? (IComparer<T>)StringComparer.Ordinal : Comparer<T>.Default;

    internal static T[] Alphabet<T>(ReadOnlySpan<T> text, IComparer<T> comparer)
    {
        var sorted = text.ToArray();
        Array.Sort(sorted, comparer);
        var count = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            if (count == 0 || comparer.Compare(sorted[count - 1], sorted[i]) != 0)
            {
                sorted[count++] = sorted[i];
            }
        }

        return sorted[..count];
    }

    // codes in 1..largest; the sort needs a smallest last symbol, 0, whose suffix is dropped again
    internal static int[] Sort(ReadOnlySpan<int> codes, int largest)
    {
        var text = new int[codes.Length + 1];
        codes.CopyTo(text);
        var order = new int[text.Length];
        Induced(text, order, largest + 1);
        return order[1..];
    }

    // common prefixes of neighbouring suffixes
    internal static int[] Prefixes(ReadOnlySpan<int> codes, ReadOnlySpan<int> starts)
    {
        var rank = new int[codes.Length];
        for (int i = 0; i < starts.Length; i++)
        {
            rank[starts[i]] = i;
        }

        var lcp = new int[codes.Length];
        for (int i = 0, length = 0; i < codes.Length; i++)
        {
            if (rank[i] == 0)
            {
                length = 0;
                continue;
            }

            var j = starts[rank[i] - 1];
            while (i + length < codes.Length && j + length < codes.Length && codes[i + length] == codes[j + length])
            {
                length++;
            }

            lcp[rank[i]] = length;
            length = Math.Max(length - 1, 0);
        }

        return lcp;
    }

    // induced sorting; text ends with its only 0, all symbols are below size
    private static void Induced(int[] text, int[] order, int size)
    {
        var n = text.Length;
        if (n == 1)
        {
            order[0] = 0;
            return;
        }

        // small[i]: the suffix at i is below the suffix at i + 1
        var small = new bool[n];
        small[n - 1] = true;
        for (int i = n - 2; i >= 0; i--)
        {
            small[i] = text[i] < text[i + 1] || (text[i] == text[i + 1] && small[i + 1]);
        }

        bool IsLeftmost(int i) => i > 0 && small[i] && !small[i - 1];

        var count = new int[size];
        foreach (var c in text)
        {
            count[c]++;
        }

        var bucket = new int[size];
        void Reset(bool ends)
        {
            for (int c = 0, sum = 0; c < size; c++)
            {
                sum += count[c];
                bucket[c] = ends ? sum : sum - count[c];
            }
        }

        var leftmost = new List<int>();
        for (int i = 1; i < n; i++)
        {
            if (IsLeftmost(i))
            {
                leftmost.Add(i);
            }
        }

        void Induce(ReadOnlySpan<int> seeds)
        {
            order.AsSpan().Fill(-1);
            Reset(ends: true);
            for (int i = seeds.Length - 1; i >= 0; i--)
            {
                order[--bucket[text[seeds[i]]]] = seeds[i];
            }

            Reset(ends: false);
            for (int i = 0; i < n; i++)
            {
                var j = order[i] - 1;
                if (j >= 0 && !small[j])
                {
                    order[bucket[text[j]]++] = j;
                }
            }

            Reset(ends: true);
            for (int i = n - 1; i >= 0; i--)
            {
                var j = order[i] - 1;
                if (j >= 0 && small[j])
                {
                    order[--bucket[text[j]]] = j;
                }
            }
        }

        // a first pass sorts the blocks between leftmost positions; equal blocks get the same name
        Induce(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(leftmost));
        var name = new int[n];
        int names = 0, previous = -1;
        foreach (var start in order)
        {
            if (!IsLeftmost(start))
            {
                continue;
            }

            if (previous >= 0 && !SameBlock(previous, start))
            {
                names++;
            }

            name[start] = names;
            previous = start;
        }

        bool SameBlock(int a, int b)
        {
            for (int d = 0; ; d++)
            {
                if (text[a + d] != text[b + d] || small[a + d] != small[b + d])
                {
                    return false;
                }

                if (d > 0 && (IsLeftmost(a + d) || IsLeftmost(b + d)))
                {
                    return IsLeftmost(a + d) && IsLeftmost(b + d);
                }
            }
        }

        var reduced = new int[leftmost.Count];
        for (int i = 0; i < reduced.Length; i++)
        {
            reduced[i] = name[leftmost[i]];
        }

        var reducedOrder = new int[reduced.Length];
        if (names + 1 == reduced.Length)
        {
            for (int i = 0; i < reduced.Length; i++)
            {
                reducedOrder[reduced[i]] = i;
            }
        }
        else
        {
            Induced(reduced, reducedOrder, names + 1);
        }

        var sorted = new int[reduced.Length];
        for (int i = 0; i < sorted.Length; i++)
        {
            sorted[i] = leftmost[reducedOrder[i]];
        }

        Induce(sorted);
    }
}
