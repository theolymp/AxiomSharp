using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The constants of the four lifting steps of the CDF 9/7 wavelet and the scaling: predict with $\alpha$, update with $\beta$, predict with
/// $\gamma$, update with $\delta$, then divide the approximation and multiply the detail by $K$ (<paramref name="Scale"/>).
/// </summary>
public sealed record Cdf97Constants<T>(T Alpha, T Beta, T Gamma, T Delta, T Scale);

public static partial class BiorthogonalWavelets
{
    /// <summary>
    /// The CDF 9/7 lifting constants exactly: with the real root $t$ of $2t^3 + 3t^2 - 2t + 2 = 0$,
    /// $t = -\tfrac12 - \sqrt[3]{\tfrac78 + \tfrac{7\sqrt{15}}{36}} - \sqrt[3]{\tfrac78 - \tfrac{7\sqrt{15}}{36}}$, they are
    /// $\alpha = \frac{t-1}{2}$, $\beta = -\frac{1}{4t^2}$, $\gamma = -\frac{t^2}{2t-1}$, $\delta = \frac{(2t-1)(2t^2-t+2)}{16t^3}$ and
    /// $K = 1 - \frac{1}{2t}$. These give four vanishing moments to the analysis high-pass and to the synthesis wavelet.
    /// </summary>
    /// <example><code>BiorthogonalWavelets.Cdf97Lifting().Alpha.ToLatex()</code></example>
    public static Cdf97Constants<Expression> Cdf97Lifting()
    {
        static Expression C(int n, int d = 1) => new ConstantExpression(new Rational(n, d));
        static Expression Cbrt(Expression x) => Expression.Pow(x, C(1, 3));
        var root = C(7, 36) * Expression.Sqrt(C(15));
        var t = C(-1, 2) - Cbrt(C(7, 8) + root) - Cbrt(C(7, 8) - root);
        var square = t * t;
        var odd = C(2) * t - C(1);
        return new Cdf97Constants<Expression>(
            (t - C(1)) / C(2),
            C(-1) / (C(4) * square),
            C(-1) * square / odd,
            odd * (C(2) * square - t + C(2)) / (C(16) * square * t),
            C(1) - C(1) / (C(2) * t));
    }

    /// <summary>
    /// The lifting constants of <see cref="Cdf97Lifting()"/> as rationals, with $t$ rounded to <paramref name="digits"/> + 5 decimals and the
    /// others computed exactly from it, so that the analysis high-pass keeps its four vanishing moments exactly.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    public static Cdf97Constants<Rational> Cdf97Lifting(int digits)
    {
        Precise.CheckDigits(digits);
        int work = digits + 10;
        var root = RationalMath.Sqrt(15, work) * new Rational(7, 36);
        var t = RationalMath.Round(
            -Precise.Half - RationalMath.Root(new Rational(7, 8) + root, 3, work) - RationalMath.Root(new Rational(7, 8) - root, 3, work),
            digits + 5);
        var square = t * t;
        var odd = 2 * t - 1;
        return new Cdf97Constants<Rational>(
            (t - 1) / 2,
            -1 / (4 * square),
            -square / odd,
            odd * (2 * square - t + 2) / (16 * square * t),
            1 - 1 / (2 * t));
    }

    /// <summary>
    /// One analysis level of the CDF 9/7 wavelet (nine-tap low-pass, seven-tap high-pass): the approximation and the details, each of length
    /// $N/2$. The lifting steps run exactly over the rationals with the constants of <see cref="Cdf97Lifting(int)"/> at
    /// <paramref name="digits"/>, so <see cref="Cdf97Inverse"/> with the same arguments returns the signal exactly. A constant signal is its
    /// own approximation, and polynomials of degree at most three have exactly zero details away from the ends.
    /// </summary>
    /// <exception cref="ArgumentException">The length is zero, odd or exceeds <see cref="MaxLength"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500, or an unknown boundary extension.</exception>
    /// <example><code>BiorthogonalWavelets.Cdf97Forward(Sequence.Of(7, 7, 7, 7))  // ((7, 7), (0, 0))</code></example>
    public static (Sequence Approximation, Sequence Detail) Cdf97Forward(Sequence x, int digits = RationalMath.DefaultDigits,
        BoundaryExtension boundary = BoundaryExtension.Periodic)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckBoundary(boundary);
        CheckLength(x.Length);
        var k = Cdf97Lifting(digits);
        return Analyze97(x, k, boundary);
    }

    /// <summary>One synthesis level: the exact inverse of <see cref="Cdf97Forward"/> with the same <paramref name="digits"/> and <paramref name="boundary"/>.</summary>
    /// <exception cref="ArgumentException">The coefficient lengths differ, are zero, or the result exceeds <see cref="MaxLength"/>.</exception>
    public static Sequence Cdf97Inverse(Sequence approximation, Sequence detail, int digits = RationalMath.DefaultDigits,
        BoundaryExtension boundary = BoundaryExtension.Periodic)
    {
        ArgumentNullException.ThrowIfNull(approximation);
        ArgumentNullException.ThrowIfNull(detail);
        CheckBoundary(boundary);
        if (approximation.Length != detail.Length)
        {
            throw new ArgumentException("The approximation and detail lengths must be equal.", nameof(detail));
        }

        CheckLength(2 * approximation.Length);
        return Synthesize97(approximation, detail, Cdf97Lifting(digits), boundary);
    }

    /// <summary>The multi-level CDF 9/7 decomposition (length divisible by $2^{\text{levels}}$).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Levels outside 1 to 20, digits out of range, or an unknown boundary extension.</exception>
    /// <exception cref="ArgumentException">The length is not divisible by $2^{\text{levels}}$, or it exceeds <see cref="MaxLength"/>.</exception>
    public static ExactWaveletDecomposition Cdf97Decompose(Sequence x, int levels, int digits = RationalMath.DefaultDigits,
        BoundaryExtension boundary = BoundaryExtension.Periodic)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckBoundary(boundary);
        CheckLevels(x, levels);
        var k = Cdf97Lifting(digits);
        var details = new List<Sequence>(levels);
        var approximation = x;
        for (int level = 0; level < levels; level++)
        {
            CheckLength(approximation.Length);
            (approximation, var d) = Analyze97(approximation, k, boundary);
            details.Add(d);
        }

        return new ExactWaveletDecomposition(approximation, details);
    }

    /// <summary>The exact inverse of <see cref="Cdf97Decompose"/> with the same <paramref name="digits"/> and <paramref name="boundary"/>.</summary>
    public static Sequence Cdf97Reconstruct(ExactWaveletDecomposition decomposition, int digits = RationalMath.DefaultDigits,
        BoundaryExtension boundary = BoundaryExtension.Periodic)
    {
        ArgumentNullException.ThrowIfNull(decomposition);
        var x = decomposition.Approximation;
        for (int level = decomposition.Details.Count - 1; level >= 0; level--)
        {
            x = Cdf97Inverse(x, decomposition.Details[level], digits, boundary);
        }

        return x;
    }

    private static Step[] Steps97(Cdf97Constants<Rational> k) =>
    [
        new(true, 0, [k.Alpha, k.Alpha]),
        new(false, -1, [k.Beta, k.Beta]),
        new(true, 0, [k.Gamma, k.Gamma]),
        new(false, -1, [k.Delta, k.Delta]),
    ];

    private static (Sequence, Sequence) Analyze97(Sequence x, Cdf97Constants<Rational> k, BoundaryExtension boundary)
    {
        var (s, d) = Halves(x);
        foreach (var step in Steps97(k))
        {
            Lift(step, s, d, boundary, subtract: false);
        }

        var down = 1 / k.Scale;
        return (Sequence.Of([.. s.Select(v => v * down)]), Sequence.Of([.. d.Select(v => v * k.Scale)]));
    }

    private static Sequence Synthesize97(Sequence approximation, Sequence detail, Cdf97Constants<Rational> k, BoundaryExtension boundary)
    {
        var down = 1 / k.Scale;
        Rational[] s = [.. approximation.ToArray().Select(v => v * k.Scale)];
        Rational[] d = [.. detail.ToArray().Select(v => v * down)];
        var steps = Steps97(k);
        for (int i = steps.Length - 1; i >= 0; i--)
        {
            Lift(steps[i], s, d, boundary, subtract: true);
        }

        return Interleave(s, d);
    }
}
