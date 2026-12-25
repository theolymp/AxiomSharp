using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    private static Crossover FromU(PolynomialRoot u)
    {
        Expression omega = u.Exact is { IsRational: true } && PolynomialRoots.IsSquare(u.Real, out var r)
            ? Expression.Constant(r)
            : Expression.Sqrt(u.IsExact ? u.Value : Expression.Constant(u.Real)).Tidy();
        return new Crossover(omega.Tidy(), Math.Sqrt(u.Real.ToDouble()));
    }

    private static IEnumerable<PolynomialRoot> PositiveRealRoots(Polynomial<Rational> inU)
        => inU.IsZero || inU.IsConstant ? [] : PolynomialRoots.Roots(inU.Coefficients).Where(r => r.IsReal && !r.Real.IsNegative && !r.Real.IsZero).OrderBy(r => r.Real);

    /// <summary>
    /// The frequencies $\omega &gt; 0$ with $|G(j\omega)| = 1$, ascending: the positive roots of $N_r^2 + N_i^2 - D_r^2 - D_i^2$, a polynomial in $\omega^2$
    /// (exact where the root solver is exact). Empty when there is none (or $|G| \equiv 1$).
    /// </summary>
    public ImmutableArray<Crossover> GainCrossovers()
    {
        var p = Split();
        var diff = InU(p.MagNum - p.MagDen, 0);
        return [.. PositiveRealRoots(diff).Select(FromU)];
    }

    /// <summary>
    /// The frequencies $\omega &gt; 0$ at which the phase is $-\pi$ modulo $2\pi$, ascending: $\operatorname{Im} G = 0$ with $\operatorname{Re} G &lt; 0$,
    /// from the positive roots of $(N_i D_r - N_r D_i)/\omega$, a polynomial in $\omega^2$.
    /// </summary>
    public ImmutableArray<Crossover> PhaseCrossovers() => [.. PhaseCrossoverRoots().Select(x => x.Crossover)];

    private List<(Crossover Crossover, PolynomialRoot U)> PhaseCrossoverRoots()
    {
        var p = Split();
        var q = InU(p.ImNum, 1);
        var re = InU(p.ReNum, 0);
        var list = new List<(Crossover, PolynomialRoot)>();
        foreach (var u in PositiveRealRoots(q))
        {
            if (re.Evaluate(u.Real).IsNegative)   // exact sign: double Horner cancels
            {
                list.Add((FromU(u), u));
            }
        }

        return list;
    }

    // exact value of a polynomial in u at the root u (exact rational arithmetic when u is rational)
    private static Expression AtU(Polynomial<Rational> poly, PolynomialRoot u)
        => u.Exact is { IsRational: true }
            ? Expression.Constant(poly.Evaluate(u.Real))
            : poly.ToExpression(Expression.Variable("u")).Substitute("u", u.IsExact ? u.Value : Expression.Constant(u.Real)).Tidy();

    /// <summary>
    /// The gain margin: the factor $1/|G(j\omega_{pc})|$ by which the loop gain may grow before the Nyquist curve reaches $-1$, at the
    /// phase crossover with the smallest such factor; <c>null</c> without a phase crossover. For $1/(s(s+1)(s+2))$ it is $6$ at $\omega = \sqrt2$.
    /// Meaningful for a stable open loop.
    /// </summary>
    public StabilityMargin? GainMargin()
    {
        var p = Split();
        var den = InU(p.MagDen, 0);
        var re = InU(p.ReNum, 0);
        StabilityMargin? best = null;
        foreach (var (c, u) in PhaseCrossoverRoots())
        {
            // at a phase crossover G = Re G < 0, so 1/|G| = -D(u)/Re(u)
            var exact = (AtU(den, u) / -AtU(re, u)).Tidy();
            double v = (-den.Evaluate(u.Real) / re.Evaluate(u.Real)).ToDouble();
            if (best is null || v < best.Value)
            {
                best = new StabilityMargin(exact, v, c);
            }
        }
        return best;
    }

    /// <summary>The gain margin in dB, $20\log_{10}$ of <see cref="GainMargin"/>, or <c>null</c>.</summary>
    public double? GainMarginDb() => GainMargin() is { } m ? 20 * Math.Log10(m.Value) : null;

    /// <summary>
    /// The phase margin in radians: $\pi + \arg G(j\omega_{gc})$ reduced to $(-\pi, \pi]$, at the gain crossover where its magnitude is smallest
    /// (with several crossovers, e.g. around a resonance, the one closest to $-1$); <c>null</c> without a gain crossover.
    /// For $10/(s(s+1))$ it is $\pi/2 - \operatorname{atan}\omega_{gc} \approx 18^\circ$ with $\omega_{gc}^2 = (\sqrt{401}-1)/2$.
    /// </summary>
    public StabilityMargin? PhaseMargin()
    {
        var gc = GainCrossovers();
        if (gc.IsEmpty)
        {
            return null;
        }

        Crossover c = gc[0];
        double pm = double.PositiveInfinity;
        int turns = 0;
        foreach (var candidate in gc)
        {
            double v = Math.PI + PhaseRadiansAt(candidate.Value);
            int k = 0;
            while (v > Math.PI) { v -= 2 * Math.PI; k--; }
            while (v <= -Math.PI) { v += 2 * Math.PI; k++; }
            if (Math.Abs(v) < Math.Abs(pm))
            {
                (c, pm, turns) = (candidate, v, k);
            }
        }

        var w = Omega;
        var exact = Expression.Pi + PhaseRadians(w).Substitute(w.Name, c.Omega);
        if (turns != 0)
        {
            exact += turns * 2 * Expression.Pi;
        }

        return new StabilityMargin(exact.Tidy(), pm, c);
    }

    /// <summary>The phase margin in degrees, or <c>null</c>.</summary>
    public double? PhaseMarginDegrees() => PhaseMargin() is { } m ? m.Value * 180 / Math.PI : null;

    // ---------------------------------------------------------------- Nyquist criterion

    private static int RhpRoots(Polynomial<Rational> p)
    {
        if (p.IsZero)
        {
            throw new ArgumentException("The characteristic polynomial is zero.");
        }

        if (p.Degree > MaxOrder)
        {
            throw new NotSupportedException($"Limited to degree {MaxOrder}.");
        }

        return p.IsConstant ? 0 : Routh.Analyze(p).RightHalfPlaneRoots;
    }

    private (Polynomial<Rational> Loop, Polynomial<Rational> Characteristic) Loop(TransferFunction? h)
    {
        h ??= Gain(Rational.One);
        var loop = Denominator * h.Denominator;
        return (loop, loop + Numerator * h.Numerator);
    }

    /// <summary>The number of open-loop poles of $L = G H$ in the open right half plane (Routh count of the denominators' product; <paramref name="h"/> defaults to unity feedback).</summary>
    public int OpenLoopRhpPoles(TransferFunction? h = null) => RhpRoots(Loop(h).Loop);

    /// <summary>
    /// The number of closed-loop poles in the open right half plane, exact over $\mathbb{Q}$ from the Routh array of the characteristic
    /// polynomial $D_G D_H + N_G N_H$ of the negative feedback loop (<paramref name="h"/> defaults to unity feedback).
    /// </summary>
    public int ClosedLoopRhpPoles(TransferFunction? h = null) => RhpRoots(Loop(h).Characteristic);

    /// <summary>
    /// The net number of clockwise encirclements of $-1$ by the Nyquist curve of $L = G H$ required for the argument principle:
    /// $N = Z - P$ with $Z$ the closed-loop and $P$ the open-loop right-half-plane poles. The loop is stable exactly when $N = -P$,
    /// that is $Z = 0$. Open-loop poles on the imaginary axis are treated with the usual indentation (they do not count in $P$).
    /// </summary>
    public int NyquistEncirclements(TransferFunction? h = null) => ClosedLoopRhpPoles(h) - OpenLoopRhpPoles(h);

    // ---------------------------------------------------------------- root locus

    /// <summary>
    /// Root locus basics of $1 + K\,G(s) = 0$ for $K &gt; 0$: asymptote angles and centroid, breakaway points (real roots of
    /// $D'N - D N' = 0$ with $K = -D/N &gt; 0$, from $dK/ds = 0$; the sign of $K$ is exact), and the gain and frequency of the imaginary-axis crossing
    /// (upper end of the Routh stability range).
    /// </summary>
    public RootLocusInfo RootLocus()
    {
        Split();
        int n = Denominator.Degree, m = Numerator.IsZero ? 0 : Numerator.Degree;
        int q = n - m;
        var angles = ImmutableArray.CreateBuilder<Rational>();
        Rational? centroid = null;
        if (q > 0)
        {
            for (int k = 0; k < q; k++)
            {
                var a = new Rational(180 * (2 * k + 1), q);
                angles.Add(a > new Rational(180) ? a - new Rational(360) : a);
            }
            var poleSum = n >= 1 ? -Denominator[n - 1] / Denominator[n] : Rational.Zero;
            var zeroSum = m >= 1 ? -Numerator[m - 1] / Numerator[m] : Rational.Zero;
            centroid = (poleSum - zeroSum) / new Rational(q);
        }

        var breakaways = new List<BreakawayPoint>();
        var b = Denominator.Derivative() * Numerator - Denominator * Numerator.Derivative();
        if (!b.IsZero && !b.IsConstant)
        {
            // the distinct roots of b with their isolating intervals, both ascending
            var square = b.SquarefreePart();
            var intervals = square.IsolateRoots();
            var roots = PolynomialRoots.Roots(b.Coefficients).Where(r => r.IsReal).OrderBy(r => r.Real).ToList();
            for (int i = 0; i < roots.Count; i++)
            {
                var r = roots[i];
                if (BreakawayGain(square, intervals[i].Lo, intervals[i].Hi) is { } k)
                {
                    breakaways.Add(new BreakawayPoint(r.IsExact ? r.Value.Tidy() : Expression.Constant(r.Real), r.Real.ToDouble(), k));
                }
            }
        }

        Expression? critical = null;
        double? criticalValue = null;
        Crossover? crossing = null;
        var range = StableGainRange();
        var upper = range.Intervals.Where(i => i.Upper is not null).Select(i => i.Upper!).Select(e => (e, v: e.Evaluate())).Where(t => t.v.IsPositive).OrderBy(t => t.v).FirstOrDefault();
        if (upper.e is not null)
        {
            critical = upper.e.Tidy();
            var gain = upper.v.ToDouble();
            criticalValue = gain;
            // the crossing frequency: the phase crossover whose gain margin equals the critical gain
            crossing = PhaseCrossoverRoots().Select(x => x.Crossover)
                .OrderBy(c => Math.Abs(1 / MagnitudeAt(c.Value) - gain)).FirstOrDefault();
        }
        return new RootLocusInfo(n, [.. angles.OrderBy(a => a)], centroid, [.. breakaways.OrderBy(x => x.Value)], critical, criticalValue, crossing);
    }

    // The gain K = -D/N at the only root of the squarefree b in (lo, hi] if it is positive, else null. The sign is exact:
    // D N is 0 at the root (gcd), or the interval is bisected until D N has no root in it.
    private double? BreakawayGain(Polynomial<Rational> b, Rational lo, Rational hi)
    {
        var product = Denominator * Numerator;
        if (product.IsZero)
        {
            return null;
        }

        var common = b;
        for (var rest = product; !rest.IsZero;)
        {
            (common, rest) = (rest, common % rest);
        }

        if (!common.IsConstant && Polynomial.CountRoots(common.SturmSequence(), lo, hi) > 0)
        {
            return null;
        }

        var sturm = b.SturmSequence();
        var others = product.SquarefreePart().SturmSequence();
        while (product.SignAt(lo) == 0 || Polynomial.CountRoots(others, lo, hi) > 0)
        {
            Bisect();
        }

        if (product.SignAt(hi) >= 0)
        {
            return null;
        }

        // refine until the gain at both ends agrees to double accuracy
        for (int step = 0; step < 2000; step++)
        {
            Rational kl = Gain(lo), kh = Gain(hi);
            if (Rational.Abs(kl - kh) * new Rational(1_000_000_000_000_000) <= Rational.Abs(kh))
            {
                break;
            }

            Bisect();
        }

        return Gain(hi).ToDouble();

        Rational Gain(Rational x) => -Denominator.Evaluate(x) / Numerator.Evaluate(x);

        void Bisect()
        {
            var mid = b.SplitPoint(lo, hi);
            if (Polynomial.CountRoots(sturm, lo, mid) == 1)
            {
                hi = mid;
            }
            else
            {
                lo = mid;
            }
        }
    }
}
