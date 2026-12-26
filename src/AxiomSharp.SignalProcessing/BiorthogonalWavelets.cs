using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The biorthogonal wavelet families of <see cref="BiorthogonalWavelets"/>, built from rational lifting steps. $(p, \tilde p)$ are the
/// vanishing moments of the analysis high-pass and of the synthesis wavelet.
/// </summary>
public enum BiorthogonalFamily
{
    /// <summary>CDF (1,3): Haar differences with an update that keeps three moments.</summary>
    Cdf13,

    /// <summary>CDF (2,2), the (5,3) or LeGall wavelet.</summary>
    Cdf53,

    /// <summary>CDF (2,4), the (9,3) spline wavelet.</summary>
    Cdf93,

    /// <summary>Cubic interpolating (Deslauriers-Dubuc) prediction with the two-point update: (4,2).</summary>
    DeslauriersDubuc42,

    /// <summary>Cubic interpolating (Deslauriers-Dubuc) prediction with the four-point update: (4,4).</summary>
    DeslauriersDubuc44,

    /// <summary>
    /// CDF (4,4), the 9/7 wavelet: four lifting steps and a scaling with irrational constants, the constants and every lifting increment
    /// rounded to <c>digits</c> decimals (see <see cref="BiorthogonalWavelets"/>).
    /// </summary>
    Cdf97,
}

/// <summary>How a biorthogonal transform continues a finite signal $x_0, \dots, x_{N-1}$ beyond its ends.</summary>
public enum BoundaryExtension
{
    /// <summary>Periodically: $x_{n+N} = x_n$.</summary>
    Periodic,

    /// <summary>Mirrored about the end samples (whole-sample symmetry): $x_{-n} = x_n$ and $x_{N-1+n} = x_{N-1-n}$.</summary>
    Symmetric,
}

/// <summary>
/// Biorthogonal wavelet transforms by lifting (exact over the rationals) with periodic or symmetric boundary handling.
/// </summary>
/// <remarks>
/// The Cohen-Daubechies-Feauveau (5,3) transform (also called the LeGall 5/3 wavelet) has two lifting steps on the even and odd samples.
/// In the periodic case, with indices modulo $n = N/2$: the predict step $d_k = x_{2k+1} - \tfrac{1}{2}(x_{2k} + x_{2k+2})$ gives the details, and the update step
/// $s_k = x_{2k} + \tfrac{1}{4}(d_{k-1} + d_k)$ gives the approximation. Each step is undone by subtracting the same term, so the inverse is exact.
/// Constant signals have zero details and approximation equal to the constant; linear signals have zero details away from the wrap-around,
/// and a quadratic $x_n = n^2$ has the constant detail $-1$ there (two vanishing moments of the analysis high-pass).
/// The <see cref="BiorthogonalFamily"/> overloads work on a <see cref="Sequence"/>: they start from the even samples $s_k = x_{2k}$ and the odd
/// samples $d_k = x_{2k+1}$ and apply the family's steps, each adding to one half a fixed combination of the other. The inverse subtracts the
/// steps in reverse order, so reconstruction is exact over the rationals. Constants have zero details and are their own approximation.
/// Where a step reaches beyond the signal, <see cref="BoundaryExtension"/> says which sample it takes. The mirror of <c>Symmetric</c> keeps
/// even positions even and odd positions odd, so each step still reads only the other half and reconstruction stays exact. The inverse needs
/// the same extension as the forward transform.
/// The family <see cref="BiorthogonalFamily.Cdf97"/> has irrational lifting constants, taken from <see cref="Cdf97Lifting(int)"/>. So that its
/// rationals do not grow from level to level, the amount added by every lifting step is rounded to a dyadic rational accurate to <c>digits</c>
/// decimals, and the scaling $(s, d) \to (s/K, K d)$ is done by four further such steps. The inverse recomputes the same rounded amounts and
/// subtracts them, so reconstruction stays exact, and at any depth a denominator divides the common denominator of the signal times one fixed
/// power of two. The coefficients agree with the CDF 9/7 transform to about <c>digits</c> decimals (absolute error); because of the rounding the
/// family is only approximately linear and has its vanishing moments only to that accuracy. <see cref="Cdf97Forward"/> rounds nothing but the constants and keeps
/// the moments exactly, at the price of rationals that grow with every level.
/// The argument <c>digits</c> (1 to 500, default 30) has no effect on the other families, whose steps are rational and not rounded.
/// </remarks>
public static partial class BiorthogonalWavelets
{
    /// <summary>The largest signal length accepted.</summary>
    public const int MaxLength = 1 << 20;

    /// <summary>One analysis level of the (5,3) lifting transform: the approximation and the details, each of length $N/2$, periodic unless
    /// <paramref name="boundary"/> says otherwise.</summary>
    /// <exception cref="ArgumentException">The length is zero, odd or exceeds <see cref="MaxLength"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Unknown boundary extension.</exception>
    /// <example><code>BiorthogonalWavelets.Cdf53Forward([0, 1, 2, 3], BoundaryExtension.Symmetric)  // ((0, 9/4), (0, 1))</code></example>
    public static (Rational[] Approximation, Rational[] Detail) Cdf53Forward(ReadOnlySpan<Rational> x, BoundaryExtension boundary = BoundaryExtension.Periodic)
    {
        CheckBoundary(boundary);
        CheckLength(x.Length);
        int n = x.Length / 2;
        var d = new Rational[n];
        var s = new Rational[n];
        var half = new Rational(1, 2);
        var quarter = new Rational(1, 4);
        for (int k = 0; k < n; k++)
        {
            d[k] = x[2 * k + 1] - half * (x[2 * k] + x[2 * Extend(k + 1, n, 0, boundary)]);
        }

        for (int k = 0; k < n; k++)
        {
            s[k] = x[2 * k] + quarter * (d[Extend(k - 1, n, 1, boundary)] + d[k]);
        }

        return (s, d);
    }

    /// <summary>One synthesis level: the exact inverse of <see cref="Cdf53Forward"/> with the same <paramref name="boundary"/>.</summary>
    /// <exception cref="ArgumentException">The coefficient lengths differ, are zero, or the result exceeds <see cref="MaxLength"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Unknown boundary extension.</exception>
    public static Rational[] Cdf53Inverse(ReadOnlySpan<Rational> approximation, ReadOnlySpan<Rational> detail,
        BoundaryExtension boundary = BoundaryExtension.Periodic)
    {
        CheckBoundary(boundary);
        if (approximation.Length != detail.Length)
        {
            throw new ArgumentException("The approximation and detail lengths must be equal.", nameof(detail));
        }

        int n = approximation.Length;
        CheckLength(2 * n);
        var half = new Rational(1, 2);
        var quarter = new Rational(1, 4);
        var x = new Rational[2 * n];
        for (int k = 0; k < n; k++)
        {
            x[2 * k] = approximation[k] - quarter * (detail[Extend(k - 1, n, 1, boundary)] + detail[k]);
        }

        for (int k = 0; k < n; k++)
        {
            x[2 * k + 1] = detail[k] + half * (x[2 * k] + x[2 * Extend(k + 1, n, 0, boundary)]);
        }

        return x;
    }

    /// <summary>One analysis level: the approximation and the details, each of length $N/2$.</summary>
    /// <exception cref="ArgumentException">The length is zero, odd or exceeds <see cref="MaxLength"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Unknown family or boundary extension, or digits outside 1 to 500.</exception>
    /// <example><code>BiorthogonalWavelets.Forward(Sequence.Of(4, 4, 4, 4), BiorthogonalFamily.Cdf93)  // ((4, 4), (0, 0))</code></example>
    public static (Sequence Approximation, Sequence Detail) Forward(Sequence x, BiorthogonalFamily family, BoundaryExtension boundary = BoundaryExtension.Periodic,
        int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        var lifting = Lifting(family, digits);
        CheckBoundary(boundary);
        CheckLength(x.Length);
        var (s, d) = Halves(x);
        foreach (var step in lifting.Steps)
        {
            Lift(step, s, d, boundary, subtract: false, lifting.Round);
        }

        return (Sequence.Of(s), Sequence.Of(d));
    }

    /// <summary>One synthesis level: the exact inverse of <see cref="Forward(Sequence, BiorthogonalFamily, BoundaryExtension, int)"/> with the same arguments.</summary>
    /// <exception cref="ArgumentException">The coefficient lengths differ, are zero, or the result exceeds <see cref="MaxLength"/>.</exception>
    public static Sequence Inverse(Sequence approximation, Sequence detail, BiorthogonalFamily family, BoundaryExtension boundary = BoundaryExtension.Periodic,
        int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(approximation);
        ArgumentNullException.ThrowIfNull(detail);
        var lifting = Lifting(family, digits);
        CheckBoundary(boundary);
        if (approximation.Length != detail.Length)
        {
            throw new ArgumentException("The approximation and detail lengths must be equal.", nameof(detail));
        }

        CheckLength(2 * approximation.Length);
        var s = approximation.ToArray();
        var d = detail.ToArray();
        for (int i = lifting.Steps.Length - 1; i >= 0; i--)
        {
            Lift(lifting.Steps[i], s, d, boundary, subtract: true, lifting.Round);
        }

        return Interleave(s, d);
    }

    /// <summary>The multi-level decomposition (length divisible by $2^{\text{levels}}$), exact.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20.</exception>
    /// <exception cref="ArgumentException">The length is not divisible by $2^{\text{levels}}$, or it exceeds <see cref="MaxLength"/>.</exception>
    public static ExactWaveletDecomposition Decompose(Sequence x, BiorthogonalFamily family, int levels, BoundaryExtension boundary = BoundaryExtension.Periodic,
        int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckLevels(x, levels);

        var details = new List<Sequence>(levels);
        var approximation = x;
        for (int level = 0; level < levels; level++)
        {
            (approximation, var d) = Forward(approximation, family, boundary, digits);
            details.Add(d);
        }

        return new ExactWaveletDecomposition(approximation, details);
    }

    /// <summary>Reconstructs the signal from a decomposition: the exact inverse of <see cref="Decompose(Sequence, BiorthogonalFamily, int, BoundaryExtension, int)"/> with the same arguments.</summary>
    public static Sequence Reconstruct(ExactWaveletDecomposition decomposition, BiorthogonalFamily family, BoundaryExtension boundary = BoundaryExtension.Periodic,
        int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(decomposition);
        var x = decomposition.Approximation;
        for (int level = decomposition.Details.Count - 1; level >= 0; level--)
        {
            x = Inverse(x, decomposition.Details[level], family, boundary, digits);
        }

        return x;
    }

    private static void CheckLevels(Sequence x, int levels)
    {
        if (levels < 1 || levels > Wavelets.MaxLevels)
        {
            throw new ArgumentOutOfRangeException(nameof(levels), levels, $"The number of levels must be between 1 and {Wavelets.MaxLevels}.");
        }

        if (x.Length % (1 << levels) != 0)
        {
            throw new ArgumentException($"The length must be a positive multiple of {1 << levels}.", nameof(x));
        }
    }

    // the even and the odd samples
    private static (Rational[] Even, Rational[] Odd) Halves(Sequence x)
    {
        var s = new Rational[x.Length / 2];
        var d = new Rational[x.Length / 2];
        for (int k = 0; k < s.Length; k++)
        {
            s[k] = x[2 * k];
            d[k] = x[2 * k + 1];
        }

        return (s, d);
    }

    private static Sequence Interleave(Rational[] s, Rational[] d)
    {
        var x = new Rational[2 * s.Length];
        for (int k = 0; k < s.Length; k++)
        {
            x[2 * k] = s[k];
            x[2 * k + 1] = d[k];
        }

        return Sequence.Of(x);
    }

    // one lifting step: a predict step adds sum_i c[i] s[k + offset + i] to d[k], an update step adds the same form of d to s[k]
    private readonly record struct Step(bool Predict, int Offset, Rational[] Coefficients);

    // the lifting steps of a family and the decimals to which the amount added by a step is rounded (null: exact)
    private static (Step[] Steps, int? Round) Lifting(BiorthogonalFamily family, int digits)
    {
        Precise.CheckDigits(digits);
        if (family != BiorthogonalFamily.Cdf97)
        {
            return (Steps(family), null);
        }

        // diag(a, 1/a) as four steps: d += s; s += (a - 1) d; d -= s/a; s += (a - a^2) d
        var k = Cdf97Lifting(digits);
        var a = 1 / k.Scale;
        Step[] scaling =
        [
            new(true, 0, [1]),
            new(false, 0, [RationalMath.Round(a - 1, digits)]),
            new(true, 0, [RationalMath.Round(-k.Scale, digits)]),
            new(false, 0, [RationalMath.Round(a - a * a, digits)]),
        ];
        return ([.. Steps97(k), .. scaling], digits);
    }

    private static Step[] Steps(BiorthogonalFamily family)
    {
        static Rational Q(int n, int d) => new(n, d);
        var haar = new Step(true, 0, [-1]);
        var linear = new Step(true, 0, [Q(-1, 2), Q(-1, 2)]);
        var cubic = new Step(true, -1, [Q(1, 16), Q(-9, 16), Q(-9, 16), Q(1, 16)]);
        var two = new Step(false, -1, [Q(1, 4), Q(1, 4)]);
        return family switch
        {
            BiorthogonalFamily.Cdf13 => [haar, new(false, 0, [Q(1, 2)]), new(false, -1, [Q(1, 16), 0, Q(-1, 16)])],
            BiorthogonalFamily.Cdf53 => [linear, two],
            BiorthogonalFamily.Cdf93 => [linear, new(false, -2, [Q(-3, 64), Q(19, 64), Q(19, 64), Q(-3, 64)])],
            BiorthogonalFamily.DeslauriersDubuc42 => [cubic, two],
            BiorthogonalFamily.DeslauriersDubuc44 => [cubic, new(false, -2, [Q(-1, 32), Q(9, 32), Q(9, 32), Q(-1, 32)])],
            _ => throw new ArgumentOutOfRangeException(nameof(family)),
        };
    }

    private static void CheckBoundary(BoundaryExtension boundary)
    {
        if (boundary is not (BoundaryExtension.Periodic or BoundaryExtension.Symmetric))
        {
            throw new ArgumentOutOfRangeException(nameof(boundary));
        }
    }

    // the index into a half of length n for the index j outside it: odd = 1 for the half of the odd positions 2j + 1
    private static int Extend(int j, int n, int odd, BoundaryExtension boundary)
    {
        if (boundary == BoundaryExtension.Periodic)
        {
            return (j % n + n) % n;
        }

        // mirrored about the positions 0 and 2n - 1 of the signal, period 4n - 2; the parity of the position is kept
        int period = 4 * n - 2;
        int position = ((2 * j + odd) % period + period) % period;
        return (position < 2 * n ? position : period - position) / 2;
    }

    private static void Lift(Step step, Rational[] s, Rational[] d, BoundaryExtension boundary, bool subtract, int? round = null)
    {
        var (target, source) = step.Predict ? (d, s) : (s, d);
        int n = target.Length;
        for (int k = 0; k < n; k++)
        {
            var sum = Rational.Zero;
            for (int i = 0; i < step.Coefficients.Length; i++)
            {
                sum += step.Coefficients[i] * source[Extend(k + step.Offset + i, n, step.Predict ? 0 : 1, boundary)];
            }

            if (round is int digits)
            {
                sum = RationalMath.Round(sum, digits);
            }

            target[k] = subtract ? target[k] - sum : target[k] + sum;
        }
    }

    private static void CheckLength(int length)
    {
        if (length == 0 || length % 2 != 0)
        {
            throw new ArgumentException("The length must be even and positive.", nameof(length));
        }

        if (length > MaxLength)
        {
            throw new ArgumentException($"The length is limited to {MaxLength}.", nameof(length));
        }
    }
}
