using System.Collections.Immutable;
using System.Runtime.InteropServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The orthogonal wavelet families of <see cref="Wavelets"/>.</summary>
public enum WaveletFamily
{
    /// <summary>The Haar wavelet: two-tap averages and differences with $1/\sqrt{2}$.</summary>
    Haar,

    /// <summary>The Daubechies wavelet with four taps (two vanishing moments), coefficients $(1 \pm \sqrt{3}, 3 \pm \sqrt{3}, \dots)/(4\sqrt{2})$.</summary>
    Daubechies4,

    /// <summary>The Daubechies wavelet with six taps (three vanishing moments), in radicals of $\sqrt{10}$ and $\sqrt{5+2\sqrt{10}}$.</summary>
    Daubechies6,

    /// <summary>The Daubechies wavelet with eight taps (four vanishing moments), in radicals of the real root of $20y^3+10y^2+4y+1$.</summary>
    Daubechies8,
}

/// <summary>A multi-level wavelet decomposition: the coarsest approximation and the details, finest first.</summary>
public sealed partial record WaveletDecomposition(ImmutableArray<double> Approximation, ImmutableArray<ImmutableArray<double>> Details);

/// <summary>A multi-level decomposition of a rational signal: the coarsest approximation and the details, finest first.</summary>
public sealed partial record ExactWaveletDecomposition(Sequence Approximation, IReadOnlyList<Sequence> Details);

/// <summary>
/// Orthogonal discrete wavelet transforms with periodic (circular) boundary handling: the <see cref="Sequence"/> overloads are accurate
/// to any number of digits (from the closed forms in radicals,
/// see <see cref="ScalingFilter"/>), the <c>double</c> overloads are floating point.
/// </summary>
/// <remarks>
/// One level maps $x$ of even length $N$ to $a[k] = \sum_n h[n]\,x[(2k+n) \bmod N]$ and $d[k] = \sum_n g[n]\,x[(2k+n) \bmod N]$
/// with the quadrature mirror $g[n] = (-1)^n h[L-1-n]$. The transform is orthogonal: $\sum_k a_k^2 + \sum_k d_k^2 = \sum_n x_n^2$, and the
/// inverse is the transpose. A Daubechies-4 detail of a polynomial of degree at most one vanishes away from the wrap-around, and a constant signal
/// has zero details and approximation $\sqrt{2}\,c$ for constant $c$.
/// </remarks>
public static class Wavelets
{
    /// <summary>The largest signal length accepted.</summary>
    public const int MaxLength = 1 << 20;

    /// <summary>The largest number of decomposition levels accepted.</summary>
    public const int MaxLevels = 20;

    private static readonly double Root2 = Math.Sqrt(2);

    private static readonly Lazy<double[]>[] Doubles =
        [.. Enum.GetValues<WaveletFamily>().Select(f => new Lazy<double[]>(() => [.. DaubechiesFilters.Numeric(f, 30).Select(v => v.ToDouble())]))];

    /// <summary>The low-pass analysis filter $h$ of a family.</summary>
    public static double[] LowPass(WaveletFamily family) => family switch
    {
        WaveletFamily.Haar => [1 / Root2, 1 / Root2],
        _ => (uint)family < (uint)Doubles.Length ? [.. Doubles[(int)family].Value] : throw new ArgumentOutOfRangeException(nameof(family)),
    };

    /// <summary>The high-pass analysis filter $g[n] = (-1)^n h[L-1-n]$ of a family.</summary>
    public static double[] HighPass(WaveletFamily family)
    {
        var h = LowPass(family);
        int l = h.Length;
        return [.. Enumerable.Range(0, l).Select(n => (n % 2 == 0 ? 1.0 : -1.0) * h[l - 1 - n])];
    }

    /// <summary>One analysis level: returns the approximation and the detail coefficients, each of length $N/2$.</summary>
    /// <exception cref="ArgumentException">The length is zero, odd or exceeds $2^{20}$.</exception>
    public static (double[] Approximation, double[] Detail) Forward(ReadOnlySpan<double> x, WaveletFamily family)
    {
        CheckLength(x.Length, 2);
        var h = LowPass(family);
        var g = HighPass(family);
        int n = x.Length, half = n / 2;
        var a = new double[half];
        var d = new double[half];
        for (int k = 0; k < half; k++)
        {
            double sa = 0, sd = 0;
            for (int i = 0; i < h.Length; i++)
            {
                double v = x[(2 * k + i) % n];
                sa += h[i] * v;
                sd += g[i] * v;
            }
            a[k] = sa;
            d[k] = sd;
        }
        return (a, d);
    }

    /// <summary>One synthesis level: the inverse of <see cref="Forward(ReadOnlySpan{double}, WaveletFamily)"/>, of length twice the coefficient length.</summary>
    /// <exception cref="ArgumentException">The coefficient lengths differ, are zero, or the result exceeds $2^{20}$.</exception>
    public static double[] Inverse(ReadOnlySpan<double> approximation, ReadOnlySpan<double> detail, WaveletFamily family)
    {
        if (approximation.Length != detail.Length)
        {
            throw new ArgumentException("The approximation and detail must have the same length.", nameof(detail));
        }

        CheckLength(2 * approximation.Length, 2);
        var h = LowPass(family);
        var g = HighPass(family);
        int n = 2 * approximation.Length;
        var x = new double[n];
        for (int k = 0; k < approximation.Length; k++)
        {
            for (int i = 0; i < h.Length; i++)
            {
                x[(2 * k + i) % n] += h[i] * approximation[k] + g[i] * detail[k];
            }
        }
        return x;
    }

    /// <summary>
    /// Decomposes $x$ over <paramref name="levels"/> levels: the length must be divisible by $2^{\text{levels}}$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20.</exception>
    /// <exception cref="ArgumentException">The length is not divisible by $2^{\text{levels}}$, or it exceeds $2^{20}$.</exception>
    public static WaveletDecomposition Decompose(ReadOnlySpan<double> x, WaveletFamily family, int levels)
    {
        if (levels < 1 || levels > MaxLevels)
        {
            throw new ArgumentOutOfRangeException(nameof(levels), levels, $"The number of levels must be between 1 and {MaxLevels}.");
        }

        CheckLength(x.Length, 1 << levels);
        var details = new ImmutableArray<double>[levels];
        var approximation = x.ToArray();
        for (int level = 0; level < levels; level++)
        {
            var (a, d) = Forward(approximation, family);
            details[level] = ImmutableCollectionsMarshal.AsImmutableArray(d);
            approximation = a;
        }
        return new WaveletDecomposition(ImmutableCollectionsMarshal.AsImmutableArray(approximation), ImmutableCollectionsMarshal.AsImmutableArray(details));
    }

    /// <summary>Reconstructs the signal from a decomposition: the inverse of <see cref="Decompose(ReadOnlySpan{double}, WaveletFamily, int)"/>.</summary>
    public static double[] Reconstruct(WaveletDecomposition decomposition, WaveletFamily family)
    {
        ArgumentNullException.ThrowIfNull(decomposition);
        var x = decomposition.Approximation.AsSpan();
        double[]? signal = null;
        for (int level = decomposition.Details.Length - 1; level >= 0; level--)
        {
            x = signal = Inverse(x, decomposition.Details[level].AsSpan(), family);
        }
        return signal ?? [.. x];
    }

    /// <summary>
    /// The low-pass analysis filter $h$ exactly, in real radicals. $h$ is $\sqrt2\,\bigl(\tfrac{1+x}{2}\bigr)^N Q(x)/Q(1)$ read as a polynomial
    /// in $x$, where $N$ is the number of vanishing moments and $Q$ has the zeros outside the unit circle that solve
    /// $\sum_{k&lt;N}\binom{N-1+k}{k}y^k = 0$ with $y = (2 - x - 1/x)/4$.
    /// </summary>
    /// <example><code>Wavelets.ScalingFilter(WaveletFamily.Daubechies4)[0].ToLatex()</code></example>
    public static IReadOnlyList<Expression> ScalingFilter(WaveletFamily family) => DaubechiesFilters.Radicals(family);

    /// <summary>The high-pass analysis filter $g[n] = (-1)^n h[L-1-n]$ exactly, in real radicals.</summary>
    public static IReadOnlyList<Expression> WaveletFilter(WaveletFamily family)
    {
        var h = DaubechiesFilters.Radicals(family);
        return [.. h.Select((_, n) => n % 2 == 0 ? h[h.Length - 1 - n] : -h[h.Length - 1 - n])];
    }

    /// <summary>
    /// The low-pass analysis filter from its closed form, accurate to <paramref name="digits"/> decimals: Haar $(\sqrt2/2, \sqrt2/2)$,
    /// Daubechies-4 $\sqrt2\,(1+\sqrt3, 3+\sqrt3, 3-\sqrt3, 1-\sqrt3)/8$, Daubechies-6 and -8 as in <see cref="ScalingFilter"/>.
    /// </summary>
    public static Sequence LowPass(WaveletFamily family, int digits)
    {
        Precise.CheckDigits(digits);
        return Sequence.Of(Coefficients(family, digits + 3));
    }

    /// <summary>The high-pass analysis filter $g[n] = (-1)^n h[L-1-n]$ to <paramref name="digits"/> decimals.</summary>
    public static Sequence HighPass(WaveletFamily family, int digits) => Sequence.Of(Mirror(LowPass(family, digits).ToArray()));

    private static Rational[] Coefficients(WaveletFamily family, int digits) => DaubechiesFilters.Numeric(family, digits);

    private static Rational[] Mirror(Rational[] h) => [.. h.Select((_, n) => n % 2 == 0 ? h[h.Length - 1 - n] : -h[h.Length - 1 - n])];

    // decimals needed so that the absolute error stays below 10^-digits for samples of this size and count
    internal static int Work(int digits, Sequence x, int levels)
    {
        Precise.CheckDigits(digits);
        int magnitude = 0;
        foreach (var v in x.Values)
        {
            if (Rational.Abs(v) > 1)
            {
                magnitude = Math.Max(magnitude, Precise.Magnitude(v));
            }
        }

        return digits + magnitude + levels / 3 + 5;
    }

    /// <summary>
    /// One analysis level of a rational signal, each output accurate to <paramref name="digits"/> decimals. Details of constants are exactly 0
    /// (Daubechies-$2N$: also of polynomials of degree below $N$ away from the wrap-around).
    /// </summary>
    /// <exception cref="ArgumentException">The length is zero, odd or exceeds $2^{20}$.</exception>
    public static (Sequence Approximation, Sequence Detail) Forward(Sequence x, WaveletFamily family, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckLength(x.Length, 2);
        return Analyze(x, family, Work(digits, x, 1));
    }

    internal static (Sequence, Sequence) Analyze(Sequence x, WaveletFamily family, int work)
    {
        var h = Coefficients(family, work);
        var g = Mirror(h);
        int n = x.Length, half = n / 2;
        var a = new Rational[half];
        var d = new Rational[half];
        for (int k = 0; k < half; k++)
        {
            Rational sa = 0, sd = 0;
            for (int i = 0; i < h.Length; i++)
            {
                var v = x[(2 * k + i) % n];
                sa += h[i] * v;
                sd += g[i] * v;
            }

            a[k] = RationalMath.Round(sa, work);
            d[k] = RationalMath.Round(sd, work);
        }

        return (Sequence.Of(a), Sequence.Of(d));
    }

    /// <summary>One synthesis level of rational coefficients: the inverse of <see cref="Forward(Sequence, WaveletFamily, int)"/>.</summary>
    /// <exception cref="ArgumentException">The coefficient lengths differ, are zero, or the result exceeds $2^{20}$.</exception>
    public static Sequence Inverse(Sequence approximation, Sequence detail, WaveletFamily family, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(approximation);
        ArgumentNullException.ThrowIfNull(detail);
        if (approximation.Length != detail.Length)
        {
            throw new ArgumentException("The approximation and detail must have the same length.", nameof(detail));
        }

        CheckLength(2 * approximation.Length, 2);
        return Synthesize(approximation, detail, family, Math.Max(Work(digits, approximation, 1), Work(digits, detail, 1)));
    }

    internal static Sequence Synthesize(Sequence approximation, Sequence detail, WaveletFamily family, int work)
    {
        var h = Coefficients(family, work);
        var g = Mirror(h);
        int n = 2 * approximation.Length;
        var x = new Rational[n];
        for (int k = 0; k < approximation.Length; k++)
        {
            for (int i = 0; i < h.Length; i++)
            {
                x[(2 * k + i) % n] += h[i] * approximation[k] + g[i] * detail[k];
            }
        }

        return Sequence.Of([.. x.Select(v => RationalMath.Round(v, work))]);
    }

    /// <summary>The multi-level decomposition of a rational signal (length divisible by $2^{\text{levels}}$), to <paramref name="digits"/> decimals.</summary>
    public static ExactWaveletDecomposition Decompose(Sequence x, WaveletFamily family, int levels, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (levels < 1 || levels > MaxLevels)
        {
            throw new ArgumentOutOfRangeException(nameof(levels), levels, $"The number of levels must be between 1 and {MaxLevels}.");
        }

        CheckLength(x.Length, 1 << levels);
        int work = Work(digits, x, levels);
        var details = new List<Sequence>(levels);
        var approximation = x;
        for (int level = 0; level < levels; level++)
        {
            var (a, d) = Analyze(approximation, family, work);
            details.Add(d);
            approximation = a;
        }

        return new ExactWaveletDecomposition(approximation, details);
    }

    /// <summary>Reconstructs a rational signal from its decomposition.</summary>
    public static Sequence Reconstruct(ExactWaveletDecomposition decomposition, WaveletFamily family, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(decomposition);
        var x = decomposition.Approximation;
        for (int level = decomposition.Details.Count - 1; level >= 0; level--)
        {
            x = Inverse(x, decomposition.Details[level], family, digits + 3);
        }

        return x;
    }

    private static void CheckLength(int length, int multiple)
    {
        if (length == 0 || length > MaxLength || length % multiple != 0)
        {
            throw new ArgumentException($"The length must be a positive multiple of {multiple} up to 2^20.", nameof(length));
        }
    }
}
