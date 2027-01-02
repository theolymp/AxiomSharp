using System.Collections.Immutable;

namespace AxiomSharp.Algorithms;

/// <summary>
/// The Burrows-Wheeler transform of a text: with an end mark below all symbols appended, the suffixes are sorted and the
/// symbol before each of them is listed. The mark itself is not stored, only the row where it stands.
/// </summary>
/// <param name="Symbols">The symbols of the transform, as many as the text has.</param>
/// <param name="EndRow">The row of the end mark, from 0 to the length of the text; 0 only for the empty text.</param>
public sealed partial record BurrowsWheelerTransform<T>(ImmutableArray<T> Symbols, int EndRow)
    where T : IComparable<T>
{
    /// <summary>
    /// The text. The $k$-th occurrence of a symbol in the transform and the $k$-th row that begins with it are the same
    /// position of the text, so the text is read backwards from row 0, which begins with the end mark.
    /// </summary>
    /// <param name="comparer">The order that was used for the transform.</param>
    /// <exception cref="ArgumentException">No text has this transform.</exception>
    public ImmutableArray<T> Invert(IComparer<T>? comparer = null)
    {
        comparer ??= SuffixArray.DefaultComparer<T>();
        var n = Symbols.IsDefault ? throw new ArgumentException("The transform has no symbols.") : Symbols.Length;
        if (EndRow < 0 || EndRow > n || (EndRow == 0) != (n == 0))
        {
            throw new ArgumentException($"The end mark of {n} symbols cannot stand in row {EndRow}.");
        }

        var alphabet = SuffixArray.Alphabet(Symbols.AsSpan(), comparer);
        var codes = new int[n];
        var first = new int[alphabet.Length + 1];
        for (int i = 0; i < n; i++)
        {
            codes[i] = Array.BinarySearch(alphabet, Symbols[i], comparer);
            first[codes[i] + 1]++;
        }

        // row 0 begins with the end mark, the rows of each symbol follow in the order of the alphabet
        first[0] = 1;
        for (int c = 1; c < first.Length; c++)
        {
            first[c] += first[c - 1];
        }

        var next = new int[n + 1];
        for (int row = 0; row <= n; row++)
        {
            if (row != EndRow)
            {
                next[row] = first[codes[row < EndRow ? row : row - 1]]++;
            }
        }

        var text = new T[n];
        for (int i = n - 1, row = 0; i >= 0; i--, row = next[row])
        {
            if (row == EndRow)
            {
                throw new ArgumentException("No text has this transform: the end mark is reached before all symbols are read.");
            }

            text[i] = Symbols[row < EndRow ? row : row - 1];
        }

        return System.Runtime.InteropServices.ImmutableCollectionsMarshal.AsImmutableArray(text);
    }
}

/// <summary>The Burrows-Wheeler transform.</summary>
public static class BurrowsWheeler
{
    /// <summary>The transform of a suffix array's text.</summary>
    public static BurrowsWheelerTransform<T> Transform<T>(SuffixArray<T> suffixes)
        where T : IComparable<T>
    {
        ArgumentNullException.ThrowIfNull(suffixes);
        var text = suffixes.Text;
        var n = text.Length;
        var symbols = ImmutableArray.CreateBuilder<T>(n);
        var end = 0;
        if (n > 0)
        {
            // row 0 is the end mark alone, before it stands the last symbol
            symbols.Add(text[n - 1]);
            for (int i = 0; i < n; i++)
            {
                var start = suffixes.Starts[i];
                if (start == 0)
                {
                    end = i + 1;
                }
                else
                {
                    symbols.Add(text[start - 1]);
                }
            }
        }

        return new(symbols.MoveToImmutable(), end);
    }

    /// <summary>The transform of a text.</summary>
    public static BurrowsWheelerTransform<T> Transform<T>(ReadOnlySpan<T> text, IComparer<T>? comparer = null)
        where T : IComparable<T> => Transform(SuffixArray.Of(text, comparer));

    /// <summary>The transform of the characters of a string.</summary>
    public static BurrowsWheelerTransform<char> Transform(string text) => Transform(SuffixArray.Of(text));
}
