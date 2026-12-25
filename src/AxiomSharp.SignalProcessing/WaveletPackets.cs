using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The bands of a wavelet packet transform in natural order: after one level (approximation, detail), after two (aa, ad, da, dd), and so
/// on. All bands have the same length. The order is that of the filter tree, not of increasing frequency.
/// </summary>
public sealed record WaveletPacket(IReadOnlyList<Sequence> Bands);

/// <summary>One band of a wavelet packet tree: the band number <paramref name="Index"/> (natural order) after <paramref name="Level"/> splits.</summary>
/// <param name="Level">The depth in the tree, 0 for the signal itself.</param>
/// <param name="Index">The position among the $2^{\text{Level}}$ bands of this depth.</param>
/// <param name="Coefficients">The values of the band.</param>
public sealed record WaveletPacketNode(int Level, int Index, Sequence Coefficients)
{
    /// <summary>The filters applied, outermost first: <c>a</c> approximation, <c>d</c> detail; empty for the signal itself.</summary>
    public string Path => string.Create(Level, Index, static (span, index) =>
    {
        for (int i = 0; i < span.Length; i++)
        {
            span[i] = (index >> (span.Length - 1 - i) & 1) == 0 ? 'a' : 'd';
        }
    });
}

/// <summary>
/// A basis chosen from a wavelet packet tree: the bands from left to right, which together cover the tree, and the total cost.
/// </summary>
public sealed record WaveletPacketBasis(IReadOnlyList<WaveletPacketNode> Nodes, Rational Cost);

/// <summary>
/// An additive cost for best-basis selection: the cost of a band is the sum of the costs of its values.
/// </summary>
public sealed class WaveletCost
{
    private readonly Func<Rational, Rational> _cost;

    private WaveletCost(Func<Rational, Rational> cost, Rational tolerance) => (_cost, Tolerance) = (cost, tolerance);

    // the largest rounding error of the cost of one value (0 for exact costs)
    internal Rational Tolerance { get; }

    /// <summary>The number of nonzero values.</summary>
    public static WaveletCost Nonzero { get; } = new(v => v.IsZero ? 0 : 1, 0);

    /// <summary>The sum of the absolute values (the $\ell^1$ norm).</summary>
    public static WaveletCost Magnitude { get; } = new(Rational.Abs, 0);

    /// <summary>The number of values with $|v| > $ <paramref name="threshold"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A negative threshold.</exception>
    public static WaveletCost Above(Rational threshold)
    {
        if (threshold.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(threshold), threshold, "The threshold must not be negative.");
        }

        return new(v => Rational.Abs(v) > threshold ? 1 : 0, 0);
    }

    /// <summary>A cost of one value, evaluated and compared exactly.</summary>
    public static WaveletCost Of(Func<Rational, Rational> cost)
    {
        ArgumentNullException.ThrowIfNull(cost);
        return new(cost, 0);
    }

    /// <summary>
    /// The entropy cost $-\sum v^2 \ln v^2$ ($0$ for $v = 0$). It is transcendental: each term is accurate to
    /// <paramref name="digits"/> decimals, and a split must be better by more than the accumulated rounding error.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    public static WaveletCost Entropy(int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        return new(
            v =>
            {
                if (v.IsZero)
                {
                    return 0;
                }

                var square = v * v;
                int work = digits + 2 * Precise.Magnitude(v) + 5;
                return RationalMath.Round(-(square * RationalMath.Ln(square, work)), digits);
            },
            Rational.Pow(10, -digits));
    }

    internal Rational Total(Sequence band)
    {
        var sum = Rational.Zero;
        foreach (var v in band.Values)
        {
            sum += _cost(v);
        }

        return sum;
    }
}

/// <summary>
/// Wavelet packet transforms with periodic boundaries: unlike a multi-level decomposition, every level splits the detail bands as well as
/// the approximations, giving $2^{\text{levels}}$ bands of length $N/2^{\text{levels}}$. The <see cref="BiorthogonalFamily"/> transforms
/// are exact over the rationals, the <see cref="WaveletFamily"/> transforms accurate to the requested digits.
/// </summary>
public static class WaveletPackets
{
    /// <summary>The exact packet transform over <paramref name="levels"/> levels.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20.</exception>
    /// <exception cref="ArgumentException">The length is not a positive multiple of $2^{\text{levels}}$ up to $2^{20}$.</exception>
    /// <example><code>WaveletPackets.Decompose(x, BiorthogonalFamily.Cdf53, 2).Bands   // aa, ad, da, dd</code></example>
    public static WaveletPacket Decompose(Sequence x, BiorthogonalFamily family, int levels)
    {
        Check(x, levels);
        return Split(x, levels, band => BiorthogonalWavelets.Forward(band, family));
    }

    /// <summary>The exact inverse of <see cref="Decompose(Sequence, BiorthogonalFamily, int)"/>.</summary>
    /// <exception cref="ArgumentException">The number of bands is not a power of two of at least 2, or the bands differ in length.</exception>
    public static Sequence Reconstruct(WaveletPacket packet, BiorthogonalFamily family)
    {
        Check(packet);
        return Merge(packet, (a, d) => BiorthogonalWavelets.Inverse(a, d, family));
    }

    /// <summary>
    /// The best basis of the packet tree over at most <paramref name="levels"/> levels (Coifman-Wickerhauser): from the leaves upwards a band
    /// is split when the best bases of its two halves cost less than the band itself; on a tie it is kept. The result has the least
    /// total cost among all bases of the tree.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20.</exception>
    /// <exception cref="ArgumentException">The length is not a positive multiple of $2^{\text{levels}}$ up to $2^{20}$.</exception>
    /// <example><code>WaveletPackets.BestBasis(x, BiorthogonalFamily.Cdf53, 3, WaveletCost.Nonzero).Nodes</code></example>
    public static WaveletPacketBasis BestBasis(Sequence x, BiorthogonalFamily family, int levels, WaveletCost cost)
    {
        ArgumentNullException.ThrowIfNull(cost);
        Check(x, levels);
        using var section = Steps.Section("Wavelet packet best basis");
        var nodes = new List<WaveletPacketNode>();
        var total = Best(0, 0, x);
        return new WaveletPacketBasis(nodes, total);

        // appends the best basis below the node and returns its cost
        Rational Best(int level, int index, Sequence band)
        {
            var own = cost.Total(band);
            int start = nodes.Count;
            if (level < levels)
            {
                var (a, d) = BiorthogonalWavelets.Forward(band, family);
                var children = Best(level + 1, 2 * index, a) + Best(level + 1, 2 * index + 1, d);

                // both sides carry at most one rounding error per value
                if (children < own - 2 * band.Length * cost.Tolerance)
                {
                    return children;
                }

                nodes.RemoveRange(start, nodes.Count - start);
            }

            nodes.Add(new WaveletPacketNode(level, index, band));
            return own;
        }
    }

    /// <summary>The signal of a basis from <see cref="BestBasis"/> (or any other basis of the packet tree), exactly.</summary>
    /// <exception cref="ArgumentException">The nodes do not cover the tree from left to right, or sibling bands differ in length.</exception>
    public static Sequence Reconstruct(WaveletPacketBasis basis, BiorthogonalFamily family)
    {
        ArgumentNullException.ThrowIfNull(basis);
        var stack = new Stack<WaveletPacketNode>();
        foreach (var node in basis.Nodes)
        {
            var current = node ?? throw Invalid();
            if (current.Level < 0 || current.Level > Wavelets.MaxLevels || current.Index < 0 || current.Index >= 1 << current.Level
                || current.Coefficients.Length == 0 || (long)current.Coefficients.Length << current.Level > Wavelets.MaxLength)
            {
                throw Invalid();
            }

            while (stack.TryPeek(out var left) && left.Level == current.Level && current.Level > 0 && left.Index % 2 == 0 && current.Index == left.Index + 1)
            {
                stack.Pop();
                if (left.Coefficients.Length != current.Coefficients.Length)
                {
                    throw Invalid();
                }

                current = new WaveletPacketNode(current.Level - 1, left.Index / 2, BiorthogonalWavelets.Inverse(left.Coefficients, current.Coefficients, family));
            }

            stack.Push(current);
        }

        return stack.Count == 1 && stack.Peek().Level == 0 ? stack.Peek().Coefficients : throw Invalid();

        static ArgumentException Invalid() =>
            new("The nodes must be a basis of a packet tree, from left to right, with sibling bands of equal length.", "basis");
    }

    /// <summary>The packet transform of an orthogonal family, each output accurate to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20, or digits out of range.</exception>
    /// <exception cref="ArgumentException">The length is not a positive multiple of $2^{\text{levels}}$ up to $2^{20}$.</exception>
    public static WaveletPacket Decompose(Sequence x, WaveletFamily family, int levels, int digits = RationalMath.DefaultDigits)
    {
        Check(x, levels);
        int work = Wavelets.Work(digits, x, levels);
        return Split(x, levels, band => Wavelets.Analyze(band, family, work));
    }

    /// <summary>The inverse of <see cref="Decompose(Sequence, WaveletFamily, int, int)"/> to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentException">The number of bands is not a power of two of at least 2, or the bands differ in length.</exception>
    public static Sequence Reconstruct(WaveletPacket packet, WaveletFamily family, int digits = RationalMath.DefaultDigits)
    {
        Check(packet);
        int levels = int.Log2(packet.Bands.Count);
        int work = packet.Bands.Max(band => Wavelets.Work(digits, band, levels));
        return Merge(packet, (a, d) => Wavelets.Synthesize(a, d, family, work));
    }

    private static void Check(Sequence x, int levels)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (levels < 1 || levels > Wavelets.MaxLevels)
        {
            throw new ArgumentOutOfRangeException(nameof(levels), levels, $"The number of levels must be between 1 and {Wavelets.MaxLevels}.");
        }

        if (x.Length == 0 || x.Length > Wavelets.MaxLength || x.Length % (1 << levels) != 0)
        {
            throw new ArgumentException($"The length must be a positive multiple of {1 << levels} up to 2^20.", nameof(x));
        }
    }

    private static void Check(WaveletPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        var bands = packet.Bands;
        if (bands.Count < 2 || !int.IsPow2(bands.Count) || bands[0].Length == 0 || bands.Any(b => b.Length != bands[0].Length)
            || (long)bands.Count * bands[0].Length > Wavelets.MaxLength)
        {
            throw new ArgumentException("A packet has a power of two (at least 2) of equally long, nonempty bands, up to 2^20 values.", nameof(packet));
        }
    }

    private static WaveletPacket Split(Sequence x, int levels, Func<Sequence, (Sequence, Sequence)> forward)
    {
        List<Sequence> bands = [x];
        for (int level = 0; level < levels; level++)
        {
            var next = new List<Sequence>(2 * bands.Count);
            foreach (var band in bands)
            {
                var (a, d) = forward(band);
                next.Add(a);
                next.Add(d);
            }

            bands = next;
        }

        return new WaveletPacket(bands);
    }

    private static Sequence Merge(WaveletPacket packet, Func<Sequence, Sequence, Sequence> inverse)
    {
        var bands = packet.Bands;
        while (bands.Count > 1)
        {
            var next = new Sequence[bands.Count / 2];
            for (int i = 0; i < next.Length; i++)
            {
                next[i] = inverse(bands[2 * i], bands[2 * i + 1]);
            }

            bands = next;
        }

        return bands[0];
    }
}
