using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The bands of a wavelet packet transform in natural order: after one level (approximation, detail), after two (aa, ad, da, dd), and so
/// on. All bands have the same length. The order is that of the filter tree, not of increasing frequency.
/// </summary>
public sealed partial record WaveletPacket(IReadOnlyList<Sequence> Bands);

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
public sealed partial record WaveletPacketBasis(IReadOnlyList<WaveletPacketNode> Nodes, Rational Cost);

/// <summary>
/// An additive cost for best-basis selection: the cost of a band is the sum of the costs of its values.
/// </summary>
public sealed class WaveletCost
{
    private readonly Func<Rational, Rational> _cost;

    private WaveletCost(CostKind kind, Func<Rational, Rational> cost, Rational tolerance, Rational threshold = default, int digits = 0) =>
        (Kind, _cost, Tolerance, Threshold, Digits) = (kind, cost, tolerance, threshold, digits);

    internal enum CostKind
    {
        Nonzero,
        Magnitude,
        Above,
        Custom,
        Entropy,
    }

    internal CostKind Kind { get; }

    // the bound of Above
    internal Rational Threshold { get; }

    // the decimals of Entropy
    internal int Digits { get; }

    // the largest rounding error of the cost of one value (0 for exact costs)
    internal Rational Tolerance { get; }

    /// <summary>The number of nonzero values.</summary>
    public static WaveletCost Nonzero { get; } = new(CostKind.Nonzero, v => v.IsZero ? 0 : 1, 0);

    /// <summary>The sum of the absolute values (the $\ell^1$ norm).</summary>
    public static WaveletCost Magnitude { get; } = new(CostKind.Magnitude, Rational.Abs, 0);

    /// <summary>The number of values with $|v| > $ <paramref name="threshold"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A negative threshold.</exception>
    public static WaveletCost Above(Rational threshold)
    {
        if (threshold.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(threshold), threshold, "The threshold must not be negative.");
        }

        return new(CostKind.Above, v => Rational.Abs(v) > threshold ? 1 : 0, 0, threshold);
    }

    /// <summary>A cost of one value, evaluated and compared exactly.</summary>
    public static WaveletCost Of(Func<Rational, Rational> cost)
    {
        ArgumentNullException.ThrowIfNull(cost);
        return new(CostKind.Custom, cost, 0);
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
            CostKind.Entropy,
            v =>
            {
                if (v.IsZero)
                {
                    return 0;
                }

                return EntropyTerm(v * v, digits);
            },
            Rational.Pow(10, -digits),
            digits: digits);
    }

    // -s ln s for s = v^2 > 0, to the given decimals
    private static Rational EntropyTerm(Rational square, int digits)
    {
        int work = digits + Precise.Magnitude(square) + 5;
        return RationalMath.Round(-(square * RationalMath.Ln(square, work)), digits);
    }

    // the entropy term of a value given by its square, for coefficients that are irrational
    internal Rational EntropyOfSquare(Rational square) => square.IsPositive ? EntropyTerm(square, Digits) : 0;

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
/// Wavelet packet transforms: unlike a multi-level decomposition, every level splits the detail bands as well as
/// the approximations, giving $2^{\text{levels}}$ bands of length $N/2^{\text{levels}}$. The <see cref="BiorthogonalFamily"/> transforms
/// are exact over the rationals (<see cref="BiorthogonalFamily.Cdf97"/> rounds its lifting steps to <c>digits</c>, see <see cref="BiorthogonalWavelets"/>)
/// and take periodic or symmetric boundaries (<see cref="BoundaryExtension"/>); the <see cref="WaveletFamily"/>
/// transforms are accurate to the requested digits and periodic.
/// </summary>
public static class WaveletPackets
{
    /// <summary>The exact packet transform over <paramref name="levels"/> levels.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20.</exception>
    /// <exception cref="ArgumentException">The length is not a positive multiple of $2^{\text{levels}}$ up to $2^{20}$.</exception>
    /// <example><code>WaveletPackets.Decompose(x, BiorthogonalFamily.Cdf53, 2).Bands   // aa, ad, da, dd</code></example>
    public static WaveletPacket Decompose(Sequence x, BiorthogonalFamily family, int levels, BoundaryExtension boundary = BoundaryExtension.Periodic,
        int digits = RationalMath.DefaultDigits)
    {
        Check(x, levels);
        return Split(x, levels, band => BiorthogonalWavelets.Forward(band, family, boundary, digits));
    }

    /// <summary>The exact inverse of <see cref="Decompose(Sequence, BiorthogonalFamily, int, BoundaryExtension, int)"/> with the same boundary and digits.</summary>
    /// <exception cref="ArgumentException">The number of bands is not a power of two of at least 2, or the bands differ in length.</exception>
    public static Sequence Reconstruct(WaveletPacket packet, BiorthogonalFamily family, BoundaryExtension boundary = BoundaryExtension.Periodic,
        int digits = RationalMath.DefaultDigits)
    {
        Check(packet);
        return Merge(packet, (a, d) => BiorthogonalWavelets.Inverse(a, d, family, boundary, digits));
    }

    /// <summary>
    /// The best basis of the packet tree over at most <paramref name="levels"/> levels (Coifman-Wickerhauser): from the leaves upwards a band
    /// is split when the best bases of its two halves cost less than the band itself; on a tie it is kept. The result has the least
    /// total cost among all bases of the tree.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20.</exception>
    /// <exception cref="ArgumentException">The length is not a positive multiple of $2^{\text{levels}}$ up to $2^{20}$.</exception>
    /// <example><code>WaveletPackets.BestBasis(x, BiorthogonalFamily.Cdf53, 3, WaveletCost.Nonzero).Nodes</code></example>
    public static WaveletPacketBasis BestBasis(Sequence x, BiorthogonalFamily family, int levels, WaveletCost cost, BoundaryExtension boundary = BoundaryExtension.Periodic,
        int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(cost);
        Check(x, levels);
        using var section = Steps.Section("Wavelet packet best basis");
        var nodes = new List<WaveletPacketNode>();
        var total = Best(
            x,
            levels,
            (band, _) => cost.Total(band),
            band => BiorthogonalWavelets.Forward(band, family, boundary, digits),
            (a, d) => a + d,
            // both sides carry at most one rounding error per value
            (children, own, band) => children < own - 2 * band.Length * cost.Tolerance,
            (level, index, band) => nodes.Add(new WaveletPacketNode(level, index, band)),
            nodes);
        return new WaveletPacketBasis(nodes, total);
    }

    /// <summary>
    /// The best basis of the packet tree of an orthogonal family (see <see cref="BestBasis(Sequence, BiorthogonalFamily, int, WaveletCost, BoundaryExtension, int)"/>).
    /// The costs use the orthonormal normalisation of <see cref="Decompose(Sequence, WaveletFamily, int, int)"/> (low-pass coefficients
    /// summing to $\sqrt2$), so the energy of every basis is that of the signal. The tree itself is computed exactly: a coefficient at depth
    /// $L$ is $r\,2^{-L/2}$ with $r \in \mathbb{Q}$ (Haar), $r \in \mathbb{Q}(\sqrt3)$ (Daubechies-4), $r \in \mathbb{Q}(\sqrt{5+2\sqrt{10}})$ (Daubechies-6) or $r$ in a field of degree 24
    /// (Daubechies-8, noticeably slower), so
    /// <see cref="WaveletCost.Nonzero"/>, <see cref="WaveletCost.Above"/> and <see cref="WaveletCost.Magnitude"/> are compared exactly, and
    /// <see cref="WaveletCost.Entropy"/> to its own digits. The coefficients of the nodes and the returned cost are accurate to
    /// <paramref name="digits"/> decimals.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20, digits out of range, or an unknown family.</exception>
    /// <exception cref="ArgumentException">
    /// The length is not a positive multiple of $2^{\text{levels}}$ up to $2^{20}$, or the cost is from <see cref="WaveletCost.Of"/>, whose
    /// function takes rational values only.
    /// </exception>
    /// <example><code>WaveletPackets.BestBasis(x, WaveletFamily.Haar, 3, WaveletCost.Magnitude).Nodes</code></example>
    public static WaveletPacketBasis BestBasis(Sequence x, WaveletFamily family, int levels, WaveletCost cost, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(cost);
        Check(x, levels);
        CheckFamily(family);
        if (cost.Kind == WaveletCost.CostKind.Custom)
        {
            throw new ArgumentException("A custom cost takes rational values; the coefficients of the orthogonal families are irrational.", nameof(cost));
        }

        int work = Wavelets.Work(digits, x, levels);
        using var section = Steps.Section("Wavelet packet best basis");
        return family switch
        {
            WaveletFamily.Daubechies6 => OrthogonalBasis<Daubechies6Number>(x, family, levels, cost, digits, work),
            WaveletFamily.Daubechies8 => OrthogonalBasis<Daubechies8Number>(x, family, levels, cost, digits, work),
            _ => OrthogonalBasis<Root3Number>(x, family, levels, cost, digits, work),
        };
    }

    private static WaveletPacketBasis OrthogonalBasis<T>(Sequence x, WaveletFamily family, int levels, WaveletCost cost, int digits, int work)
        where T : struct, ITreeNumber<T>
    {
        var tree = new OrthogonalTree<T>(family, work + levels + 12);
        var nodes = new List<WaveletPacketNode>();
        var total = Best(
            x.Values.ToArray().Select(T.Of).ToArray(),
            levels,
            (band, level) => tree.Total(cost, band, level),
            tree.Split,
            (a, d) => a + d,
            // only the entropy is rounded: at most one rounding error per value on both sides
            (children, own, band) => (own - children - Root2Number<T>.Of(2 * band.Length * cost.Tolerance)).Sign > 0,
            (level, index, band) => nodes.Add(new WaveletPacketNode(level, index, Sequence.Of([.. band.Select(r => RationalMath.Round(tree.Value(r, level), work))]))),
            nodes);
        return new WaveletPacketBasis(nodes, total.B.IsZero && total.A.TryRational(out var exact) ? exact : RationalMath.Round(tree.Value(total), digits));
    }

    // the Coifman-Wickerhauser selection: appends the best basis of the tree and returns its cost
    private static TCost Best<TBand, TCost>(
        TBand signal,
        int levels,
        Func<TBand, int, TCost> own,
        Func<TBand, (TBand, TBand)> split,
        Func<TCost, TCost, TCost> add,
        Func<TCost, TCost, TBand, bool> better,
        Action<int, int, TBand> keep,
        List<WaveletPacketNode> nodes)
    {
        return Visit(0, 0, signal);

        TCost Visit(int level, int index, TBand band)
        {
            var mine = own(band, level);
            int start = nodes.Count;
            if (level < levels)
            {
                var (a, d) = split(band);
                var children = add(Visit(level + 1, 2 * index, a), Visit(level + 1, 2 * index + 1, d));
                if (better(children, mine, band))
                {
                    return children;
                }

                nodes.RemoveRange(start, nodes.Count - start);
            }

            keep(level, index, band);
            return mine;
        }
    }

    /// <summary>The signal of a basis from <see cref="BestBasis(Sequence, BiorthogonalFamily, int, WaveletCost, BoundaryExtension, int)"/> (or any other basis of the packet tree), exactly.</summary>
    /// <exception cref="ArgumentException">The nodes do not cover the tree from left to right, or sibling bands differ in length.</exception>
    public static Sequence Reconstruct(WaveletPacketBasis basis, BiorthogonalFamily family, BoundaryExtension boundary = BoundaryExtension.Periodic,
        int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(basis);
        return Join(basis, (a, d) => BiorthogonalWavelets.Inverse(a, d, family, boundary, digits));
    }

    /// <summary>
    /// The signal of a basis of an orthogonal family, from <see cref="BestBasis(Sequence, WaveletFamily, int, WaveletCost, int)"/> or any
    /// other basis of the packet tree, to <paramref name="digits"/> decimals.
    /// </summary>
    /// <exception cref="ArgumentException">The nodes do not cover the tree from left to right, or sibling bands differ in length.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Digits out of range, or an unknown family.</exception>
    public static Sequence Reconstruct(WaveletPacketBasis basis, WaveletFamily family, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(basis);
        Precise.CheckDigits(digits);
        CheckFamily(family);
        return Join(basis, (a, d) => Wavelets.Synthesize(a, d, family, Math.Max(Wavelets.Work(digits, a, Wavelets.MaxLevels), Wavelets.Work(digits, d, Wavelets.MaxLevels))));
    }

    private static void CheckFamily(WaveletFamily family)
    {
        if (!Enum.IsDefined(family))
        {
            throw new ArgumentOutOfRangeException(nameof(family));
        }
    }

    private static Sequence Join(WaveletPacketBasis basis, Func<Sequence, Sequence, Sequence> inverse)
    {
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

                current = new WaveletPacketNode(current.Level - 1, left.Index / 2, inverse(left.Coefficients, current.Coefficients));
            }

            stack.Push(current);
        }

        return stack.Count == 1 && stack.Peek().Level == 0 ? stack.Peek().Coefficients : throw Invalid();

        static ArgumentException Invalid() =>
            new("The nodes must be a basis of a packet tree, from left to right, with sibling bands of equal length.", nameof(basis));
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
