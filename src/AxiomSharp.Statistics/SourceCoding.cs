using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>
/// A discrete memoryless source: finitely many distinct symbols with exact positive probabilities of sum $1$.
/// </summary>
/// <typeparam name="T">The type of the symbols.</typeparam>
public sealed class DiscreteSource<T> where T : notnull
{
    private readonly Dictionary<T, int> _index;

    /// <summary>A source from symbols and their probabilities.</summary>
    /// <exception cref="ArgumentException">A symbol occurs twice, a probability is not positive, or the sum is not $1$.</exception>
    public DiscreteSource(ReadOnlySpan<(T Symbol, Rational Probability)> entries)
    {
        if (entries.Length == 0)
        {
            throw new ArgumentException("A source needs at least one symbol.", nameof(entries));
        }

        _index = new Dictionary<T, int>(entries.Length);
        var symbols = new T[entries.Length];
        var probabilities = new Rational[entries.Length];
        var sum = Rational.Zero;
        for (int i = 0; i < entries.Length; i++)
        {
            var (symbol, p) = entries[i];
            if (!p.IsPositive)
            {
                throw new ArgumentException($"The probability of {symbol} is {p}; leave out symbols that never occur.", nameof(entries));
            }

            if (!_index.TryAdd(symbol, i))
            {
                throw new ArgumentException($"The symbol {symbol} occurs twice.", nameof(entries));
            }

            symbols[i] = symbol;
            probabilities[i] = p;
            sum += p;
        }

        if (!sum.IsOne)
        {
            throw new ArgumentException($"The probabilities sum to {sum}, not to 1.", nameof(entries));
        }

        Symbols = ImmutableArray.Create(symbols);
        Probabilities = ImmutableArray.Create(probabilities);
    }

    /// <summary>The symbols in the given order.</summary>
    public ImmutableArray<T> Symbols { get; }

    /// <summary>The probabilities in the order of <see cref="Symbols"/>.</summary>
    public ImmutableArray<Rational> Probabilities { get; }

    /// <summary>The number of symbols.</summary>
    public int Count => Symbols.Length;

    /// <summary>The probability of a symbol.</summary>
    public Rational this[T symbol] => Probabilities[IndexOf(symbol)];

    /// <summary>The position of a symbol in <see cref="Symbols"/>.</summary>
    /// <exception cref="ArgumentException">The source does not produce the symbol.</exception>
    public int IndexOf(T symbol) => _index.TryGetValue(symbol, out var i)
        ? i
        : throw new ArgumentException($"The source does not produce the symbol {symbol}.", nameof(symbol));

    /// <summary>The entropy $H=-\sum_ip_i\log_2p_i$ in bits as an exact expression.</summary>
    public Expression Entropy() => InformationMeasures.Entropy(Probabilities);

    /// <summary>The entropy in bits to <paramref name="digits"/> decimal places.</summary>
    public Rational EntropyValue(int digits = 20) => SourceCoding.EntropyValue(Probabilities.AsSpan(), 2, digits);

    /// <summary>
    /// An optimal prefix code over <paramref name="radix"/> digits (Huffman). The $r$ least probable nodes are merged
    /// until one is left; ties go to the node that was created first. For $r&gt;2$ nodes of probability $0$ are added so that
    /// $n-1$ is a multiple of $r-1$.
    /// </summary>
    public HuffmanCode<T> Huffman(int radix = 2) => SourceCoding.Huffman(this, radix);

    /// <summary>
    /// The Shannon-Fano-Elias code: with $\bar F_i=\sum_{j&lt;i}p_j+p_i/2$ the word of symbol $i$ is the first
    /// $\lceil\log_2(1/p_i)\rceil+1$ binary places of $\bar F_i$. It is prefix free with mean length below $H+2$.
    /// </summary>
    public SourceCode<T> ShannonFanoElias()
    {
        var words = new CodeWord[Count];
        var below = Rational.Zero;
        for (int i = 0; i < Count; i++)
        {
            var p = Probabilities[i];
            var middle = below + p / 2;
            int length = 1;
            for (var power = p; power < Rational.One; power *= 2)
            {
                length++;
            }

            words[i] = SourceCoding.Places(middle, length);
            Steps.Add($"Symbol {Symbols[i]}: middle {middle} of its interval, {length} binary places give {words[i]}", Expression.Constant(middle), rule: "Shannon-Fano-Elias");
            below += p;
        }

        return new SourceCode<T>(this, 2, [.. words]);
    }

    /// <summary>
    /// Arithmetic coding of a message: the interval starts as $[0,1)$ and every symbol keeps its share of it, in the
    /// order of <see cref="Symbols"/>. The code word is the shortest binary word whose whole dyadic interval
    /// $[0.w,\,0.w+2^{-\lvert w\rvert})$ lies in the final interval, so the words of different messages of one length are
    /// prefix free. The numbers stay exact; their size grows with the length of the message.
    /// </summary>
    public ArithmeticCode Arithmetic(ReadOnlySpan<T> message)
    {
        var low = Rational.Zero;
        var width = Rational.One;
        var cumulative = Cumulative();
        foreach (var symbol in message)
        {
            int i = IndexOf(symbol);
            low += width * cumulative[i];
            width *= Probabilities[i];
            if (Steps.IsRecording)
            {
                Steps.Add($"Symbol {symbol}: interval from {low} of width {width}", Expression.Constant(low), rule: "arithmetic coding");
            }
        }

        if (width.IsOne)
        {
            return new ArithmeticCode(low, width, CodeWord.Empty, message.Length);
        }

        var scale = BigInteger.One;
        for (int places = 0; ; places++, scale *= 2)
        {
            var first = SourceCoding.Ceiling(low * scale);
            if (new Rational(first + 1, scale) <= low + width)
            {
                return new ArithmeticCode(low, width, SourceCoding.Bits(first, places), message.Length);
            }
        }
    }

    /// <summary>The message of <paramref name="length"/> symbols whose interval contains <paramref name="point"/>.</summary>
    public ImmutableArray<T> ArithmeticDecode(Rational point, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (point.IsNegative || point >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(point), point, "The point lies in [0, 1).");
        }

        var cumulative = Cumulative();
        var builder = ImmutableArray.CreateBuilder<T>(length);
        for (int k = 0; k < length; k++)
        {
            int i = Count - 1;
            while (cumulative[i] > point)
            {
                i--;
            }

            builder.Add(Symbols[i]);
            point = (point - cumulative[i]) / Probabilities[i];
        }

        return builder.MoveToImmutable();
    }

    /// <summary>The message of <paramref name="length"/> symbols of a binary code word.</summary>
    public ImmutableArray<T> ArithmeticDecode(CodeWord word, int length)
    {
        var value = BigInteger.Zero;
        for (int i = 0; i < word.Length; i++)
        {
            if (word[i] > 1)
            {
                throw new ArgumentException($"{word} is not a binary word.", nameof(word));
            }

            value = value * 2 + word[i];
        }

        return ArithmeticDecode(new Rational(value, BigInteger.One << word.Length), length);
    }

    private Rational[] Cumulative()
    {
        var result = new Rational[Count];
        for (int i = 1; i < Count; i++)
        {
            result[i] = result[i - 1] + Probabilities[i - 1];
        }

        return result;
    }

    /// <summary>The symbols with their probabilities.</summary>
    public override string ToString() => string.Join(", ", Symbols.Select((s, i) => $"{s}: {Probabilities[i]}"));
}

/// <summary>Builds discrete sources.</summary>
public static class DiscreteSource
{
    /// <summary>A source of symbols with probabilities: <c>DiscreteSource.Of(('a', new Rational(1, 2)), ...)</c>.</summary>
    public static DiscreteSource<T> Of<T>(params ReadOnlySpan<(T Symbol, Rational Probability)> entries) where T : notnull => new(entries);

    /// <summary>A source over the symbols $0,\dots,n-1$ with the given probabilities.</summary>
    public static DiscreteSource<int> Of(params ReadOnlySpan<Rational> probabilities)
    {
        var entries = new (int, Rational)[probabilities.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            entries[i] = (i, probabilities[i]);
        }

        return new DiscreteSource<int>(entries);
    }

    /// <summary>The relative frequencies of the symbols in a sample, in the order of their first occurrence.</summary>
    public static DiscreteSource<T> FromSample<T>(ReadOnlySpan<T> sample) where T : notnull
    {
        var counts = new Dictionary<T, int>();
        var order = new List<T>();
        foreach (var x in sample)
        {
            if (!counts.TryGetValue(x, out var count))
            {
                order.Add(x);
            }

            counts[x] = count + 1;
        }

        var length = sample.Length;
        return new DiscreteSource<T>([.. order.Select(s => (s, new Rational(counts[s], length)))]);
    }
}

/// <summary>A code of a source: one word for every symbol.</summary>
public class SourceCode<T> where T : notnull
{
    internal SourceCode(DiscreteSource<T> source, int radix, ImmutableArray<CodeWord> words)
    {
        Source = source;
        Radix = radix;
        Words = words;
    }

    /// <summary>The source.</summary>
    public DiscreteSource<T> Source { get; }

    /// <summary>The number of code digits $r$.</summary>
    public int Radix { get; }

    /// <summary>The words in the order of the symbols of the source.</summary>
    public ImmutableArray<CodeWord> Words { get; }

    /// <summary>The word of a symbol.</summary>
    public CodeWord this[T symbol] => Words[Source.IndexOf(symbol)];

    /// <summary>The mean word length $\sum_ip_i\ell_i$.</summary>
    public Rational MeanLength
    {
        get
        {
            var sum = Rational.Zero;
            for (int i = 0; i < Words.Length; i++)
            {
                sum += Source.Probabilities[i] * Words[i].Length;
            }

            return sum;
        }
    }

    /// <summary>The Kraft sum of the word lengths.</summary>
    public Rational KraftSum => CodeWordLists.KraftSum([.. Words.Select(w => w.Length)], Radix);

    /// <summary>
    /// The efficiency $H_r/\bar\ell$ with the entropy in base $r$; null if the mean length is $0$ (a source of one symbol).
    /// </summary>
    public Expression? Efficiency => MeanLength.IsZero
        ? null
        : (InformationMeasures.Entropy(Source.Probabilities, Expression.Constant(Radix)) / Expression.Constant(MeanLength)).Simplify();

    /// <summary>The efficiency to <paramref name="digits"/> decimal places; null if the mean length is $0$.</summary>
    public Rational? EfficiencyValue(int digits = 20) => MeanLength.IsZero
        ? null
        : RationalMath.Round(SourceCoding.EntropyValue(Source.Probabilities.AsSpan(), Radix, digits + 5) / MeanLength, digits);

    /// <summary>The words of a message one after another.</summary>
    public CodeWord Encode(ReadOnlySpan<T> message)
    {
        var digits = new List<int>();
        foreach (var symbol in message)
        {
            var word = this[symbol];
            for (int i = 0; i < word.Length; i++)
            {
                digits.Add(word[i]);
            }
        }

        return CodeWord.Of(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(digits));
    }

    /// <summary>The message of an encoded word (for prefix codes).</summary>
    /// <exception cref="InvalidOperationException">The code is not prefix free, or all its words are empty.</exception>
    /// <exception cref="ArgumentException">The word is not a sequence of code words.</exception>
    public ImmutableArray<T> Decode(CodeWord encoded)
    {
        if (!CodeWordLists.IsPrefixFree(Words.AsSpan()))
        {
            throw new InvalidOperationException("Only prefix codes are decoded symbol by symbol.");
        }

        if (Words.Any(w => w.Length == 0))
        {
            throw new InvalidOperationException("A code with an empty word does not say how often its symbol was sent.");
        }

        var table = new Dictionary<CodeWord, int>();
        int longest = 0;
        for (int i = 0; i < Words.Length; i++)
        {
            table[Words[i]] = i;
            longest = Math.Max(longest, Words[i].Length);
        }

        var message = ImmutableArray.CreateBuilder<T>();
        var digits = new List<int>(longest);
        for (int i = 0; i < encoded.Length; i++)
        {
            digits.Add(encoded[i]);
            if (table.TryGetValue(CodeWord.Of(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(digits)), out var symbol))
            {
                message.Add(Source.Symbols[symbol]);
                digits.Clear();
            }
            else if (digits.Count >= longest)
            {
                throw new ArgumentException($"{encoded} is not a sequence of code words.", nameof(encoded));
            }
        }

        return digits.Count == 0
            ? message.ToImmutable()
            : throw new ArgumentException($"{encoded} ends inside a code word.", nameof(encoded));
    }

    /// <summary>
    /// The canonical code with the same lengths: the words are handed out by increasing length (symbols of equal length
    /// in the order of the source), each one the previous number plus one, extended with zeros to its length. It is fixed
    /// by the lengths alone.
    /// </summary>
    /// <exception cref="InvalidOperationException">The Kraft sum exceeds $1$.</exception>
    public SourceCode<T> Canonical()
    {
        if (KraftSum > Rational.One)
        {
            throw new InvalidOperationException("No prefix code has these lengths: the Kraft sum exceeds 1.");
        }

        var words = new CodeWord[Words.Length];
        var next = BigInteger.Zero;
        int length = 0;
        foreach (var i in Enumerable.Range(0, Words.Length).OrderBy(i => Words[i].Length).ThenBy(i => i))
        {
            next *= BigInteger.Pow(Radix, Words[i].Length - length);
            length = Words[i].Length;
            var digits = new int[length];
            var value = next;
            for (int k = length - 1; k >= 0; k--)
            {
                digits[k] = (int)(value % Radix);
                value /= Radix;
            }

            words[i] = CodeWord.Of(digits);
            next++;
        }

        return new SourceCode<T>(Source, Radix, [.. words]);
    }

    /// <summary>The symbols with their words.</summary>
    public override string ToString() => string.Join(", ", Source.Symbols.Select((s, i) => $"{s}: {Words[i]}"));
}

/// <summary>A node of a code tree: a leaf carries the index of a symbol, an inner node its children.</summary>
/// <param name="Weight">The probability of all leaves below.</param>
/// <param name="Symbol">The index of the symbol of a leaf; null for inner nodes and for unused leaves.</param>
/// <param name="Children">The children in the order of the code digits $0,1,\dots$</param>
public sealed partial record CodeTree(Rational Weight, int? Symbol, ImmutableArray<CodeTree> Children);

/// <summary>One merge of the Huffman algorithm.</summary>
/// <param name="Merged">The probabilities of the merged nodes.</param>
/// <param name="Weight">Their sum, the probability of the new node.</param>
public sealed partial record HuffmanMerge(ImmutableArray<Rational> Merged, Rational Weight);

/// <summary>
/// A Huffman code with its tree and merges. It is optimal among all prefix codes (and so among all uniquely decodable
/// codes): some optimal tree has the $r$ least probable leaves as siblings at the greatest depth, and merging them leaves
/// a source with fewer symbols whose optimal code has a mean length smaller by exactly the merged weight. Induction over
/// the merges gives the claim, and the mean length is the sum of the merged weights.
/// </summary>
public sealed class HuffmanCode<T> : SourceCode<T> where T : notnull
{
    internal HuffmanCode(DiscreteSource<T> source, int radix, ImmutableArray<CodeWord> words, CodeTree tree, ImmutableArray<HuffmanMerge> merges)
        : base(source, radix, words)
    {
        Tree = tree;
        Merges = merges;
    }

    /// <summary>The code tree.</summary>
    public CodeTree Tree { get; }

    /// <summary>The merges in the order of the algorithm.</summary>
    public ImmutableArray<HuffmanMerge> Merges { get; }
}

internal static class SourceCoding
{
    internal const int MaxDigits = 1000;

    internal static Rational EntropyValue(ReadOnlySpan<Rational> p, int radix, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
        int work = digits + 10;
        var sum = Rational.Zero;
        foreach (var x in p)
        {
            sum -= x * RationalMath.Ln(x, work);
        }

        return sum.IsZero ? sum : RationalMath.Round(sum / RationalMath.Ln(radix, work), digits);
    }

    internal static BigInteger Ceiling(Rational x)
    {
        var quotient = BigInteger.DivRem(x.Numerator, x.Denominator, out var remainder);
        return remainder.Sign > 0 ? quotient + 1 : quotient;
    }

    internal static CodeWord Bits(BigInteger value, int length)
    {
        var digits = new int[length];
        for (int k = length - 1; k >= 0; k--, value >>= 1)
        {
            digits[k] = (int)(value & 1);
        }

        return CodeWord.Of(digits);
    }

    // the first places of a number in [0, 1)
    internal static CodeWord Places(Rational x, int length) => Bits(x.Numerator * (BigInteger.One << length) / x.Denominator, length);

    internal static HuffmanCode<T> Huffman<T>(DiscreteSource<T> source, int radix) where T : notnull
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(radix, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(radix, CodeWord.MaxRadix);
        int n = source.Count;
        var queue = new PriorityQueue<CodeTree, (Rational Weight, int Order)>();
        int order = 0;
        for (int i = 0; i < n; i++)
        {
            queue.Enqueue(new CodeTree(source.Probabilities[i], i, []), (source.Probabilities[i], order++));
        }

        // unused leaves make every merge take exactly radix nodes
        if (n > 1)
        {
            for (int k = (radix - 1 - (n - 1) % (radix - 1)) % (radix - 1); k > 0; k--)
            {
                queue.Enqueue(new CodeTree(Rational.Zero, null, []), (Rational.Zero, -k));
            }
        }

        var merges = ImmutableArray.CreateBuilder<HuffmanMerge>();
        while (queue.Count > 1)
        {
            var children = new CodeTree[radix];
            var weight = Rational.Zero;
            for (int k = 0; k < radix; k++)
            {
                // the least probable node gets the largest digit
                children[radix - 1 - k] = queue.Dequeue();
                weight += children[radix - 1 - k].Weight;
            }

            var merge = new HuffmanMerge([.. children.Select(c => c.Weight)], weight);
            merges.Add(merge);
            if (Steps.IsRecording)
            {
                Steps.Add($"Merge the {radix} least probable nodes {string.Join(", ", merge.Merged)} into {weight}; the mean length grows by {weight}", Expression.Constant(weight), rule: "Huffman merge");
            }

            queue.Enqueue(new CodeTree(weight, null, [.. children]), (weight, order++));
        }

        var tree = queue.Dequeue();
        var words = new CodeWord[n];
        Assign(tree, CodeWord.Empty, words);
        var code = new HuffmanCode<T>(source, radix, [.. words], tree, merges.ToImmutable());
        Steps.AddValue("Mean length, the sum of the merged weights", @"\bar\ell", code.MeanLength);
        return code;
    }

    private static void Assign(CodeTree node, CodeWord word, CodeWord[] words)
    {
        if (node.Symbol is { } symbol)
        {
            words[symbol] = word;
            return;
        }

        for (int k = 0; k < node.Children.Length; k++)
        {
            Assign(node.Children[k], word + CodeWord.Of(k), words);
        }
    }
}

/// <summary>The result of arithmetic coding.</summary>
/// <param name="Low">The lower end of the final interval.</param>
/// <param name="Width">Its width, the probability of the message.</param>
/// <param name="Word">The shortest binary word whose dyadic interval lies inside.</param>
/// <param name="Length">The number of symbols of the message, which the decoder needs.</param>
public sealed partial record ArithmeticCode(Rational Low, Rational Width, CodeWord Word, int Length);
