using System.Numerics;

namespace AxiomSharp.Calculus;

public static partial class ImproperIntegrals
{
    private const int MaxQuadratureDigits = 500;
    private const int MaxLevel = 10;

    /// <summary>
    /// <see cref="Evaluate(Expression, Expression, Rational?, Rational?)"/> with a value of <paramref name="digits"/> digits: an exact
    /// result is evaluated to that accuracy; a convergent integral without closed form is computed by
    /// <see cref="Quadrature(Expression, Expression, Rational?, Rational?, int)"/> (<see cref="ImproperIntegralResult.Exact"/> stays <c>null</c>).
    /// </summary>
    /// <remarks>Convergence is decided as by the overload without digits; divergent and undecided results are returned unchanged.
    /// The quadrature value is an estimate: the agreement of two step sizes is not a proof of its accuracy.</remarks>
    /// <exception cref="ArithmeticException">No value of that accuracy can be computed, for example for a very slowly decaying tail.</exception>
    public static ImproperIntegralResult Evaluate(Expression f, Expression variable, Rational? lower, Rational? upper, int digits)
    {
        CheckDigits(digits);
        var result = Evaluate(f, variable, lower, upper);
        if (result.Convergence != Convergence.Convergent || (result.Exact is null && result.Value is null))
        {
            return result;
        }

        if (result.Exact is { } exact)
        {
            // letters: no value
            return result.Value is null ? result
                : result with { Value = RationalMath.RoundRelative(exact.Evaluate(EvaluationContext.Empty.WithDigits(digits + 10)), digits) };
        }

        return result with { Value = Quadrature(f, variable, lower, upper, digits) };
    }

    /// <summary>
    /// Numerical value of $\int_a^b f(x)\,dx$ with <paramref name="digits"/> digits by double-exponential quadrature, where
    /// <c>null</c> stands for $\mp\infty$. With $u = \frac\pi2\sinh t$ the substitutions are
    /// $x = a + \frac{b-a}{1+e^{-2u}}$ (tanh-sinh, finite interval), $x = a + e^{u}$ or $x = b - e^{u}$ (exp-sinh, one infinite end)
    /// and $x = \sinh u$ (sinh-sinh, both ends infinite). The interval is first split at the rational points where $f$ is undefined,
    /// so integrable singularities lie at end points.
    /// </summary>
    /// <remarks>
    /// <para>The step $h$ in $t$ is halved until two successive sums agree. This agreement is an <b>estimate, not a proof</b>:
    /// the method assumes an integrand that is analytic near the open interval; a narrow peak or a feature far from the origin
    /// can be missed by every level. Convergence of the integral is not decided here; use
    /// <see cref="Evaluate(Expression, Expression, Rational?, Rational?, int)"/> for a proof.</para>
    /// <para>An infinite piece $h(x)\sin(ax+b)$ or $h(x)\cos(ax+b)$ with rational $a, b$ and an eventually monotone $h \to 0$ is
    /// computed by tanh-sinh quadrature over half periods followed by the Ooura-Mori formula for Fourier integrals; a phase
    /// $ax^n + b$ is made linear by $u = x^n$, and a quadratic phase with a linear term is first brought to that form by completing
    /// the square, $ax^2 + bx + c = a\left(x + \frac{b}{2a}\right)^2 + c - \frac{b^2}{4a}$. Phases of degree three or more with
    /// further terms are not treated.</para>
    /// <para>If the factor has roots or poles far out, the half periods are summed up to them, as for
    /// $\frac{\sin x}{(x-1000)^2+1}$; the number of half periods is limited to the smaller of 2048 and $50\,000/\max(25, d)$ for
    /// $d$ digits (never below 64), and beyond that the integral is refused. Each half period costs a full quadrature, so such
    /// integrals take minutes.</para>
    /// <para>The digits are decimal places, relative to the size of the result below about $10^{-5}$.</para>
    /// </remarks>
    /// <exception cref="ArithmeticException">The terms do not decay (divergence suspected, or a slowly decaying tail), the levels
    /// do not agree, or the integrand cannot be evaluated.</exception>
    public static Rational Quadrature(Expression f, Expression variable, Rational? lower, Rational? upper, int digits)
    {
        ArgumentNullException.ThrowIfNull(f);
        CheckDigits(digits);
        var x = VariableNames.Of(variable);
        f = f.Tidy();
        if (lower is { } l0 && upper is { } u0 && l0 >= u0)
        {
            throw new ArgumentException("The lower bound must be below the upper bound.");
        }

        if (f.GetVariables().Any(v => v != x))
        {
            throw new ArgumentException("Quadrature needs numbers for all letters except the variable of integration.", nameof(f));
        }

        if (InnerSingularities(f, variable, lower, upper) is not { } inner)
        {
            throw new ArithmeticException("Quadrature: irrational singular point inside the interval.");
        }

        var cuts = new List<Rational?> { lower };
        cuts.AddRange(inner.Select(r => (Rational?)r));
        if (lower is null && upper is null && inner.Count == 0 && AsFourierTail(f, x, Rational.Zero, 1) is not null)
        {
            cuts.Add(Rational.Zero);                       // two ends, each of which may oscillate
        }

        cuts.Add(upper);
        var total = Rational.Zero;
        var scale = Rational.Zero;
        for (int k = 0; k + 1 < cuts.Count; k++)
        {
            var (value, size) = PieceSum(f, x, cuts[k], cuts[k + 1], digits);
            total += value;
            scale += size;
        }

        // cancellation down to the noise of the terms is zero
        var result = Rational.Abs(total) <= scale * Tenth(digits + 1) ? Rational.Zero : RationalMath.RoundRelative(total, digits);
        Steps.AddValue($"Numerical value (double-exponential quadrature, {digits} digits; agreement of step sizes is an estimate)", "I", result, approximate: true);
        return result;
    }

    private static (Rational Value, Rational Scale) PieceSum(Expression f, string x, Rational? a, Rational? b, int digits)
    {
        var tail = a is { } from && b is null ? AsFourierTail(f, x, from, 1)
            : b is { } to && a is null ? AsFourierTail(f, x, to, -1)
            : null;
        if (tail is null)
        {
            return DoubleExponentialSum(f, x, a, b, digits);
        }

        try
        {
            return OscillatorySum(tail, digits);
        }
        catch (ArithmeticException oscillatory)
        {
            // a fast decaying factor may still be within reach of the exp-sinh rule
            try
            {
                return DoubleExponentialSum(f, x, a, b, digits);
            }
            catch (ArithmeticException)
            {
                throw oscillatory;
            }
        }
    }

    private static void CheckDigits(int digits)
    {
        if (digits < 1 || digits > MaxQuadratureDigits)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), digits, $"Digits must be between 1 and {MaxQuadratureDigits}.");
        }
    }

    private static Rational Tenth(int power) => new(BigInteger.One, BigInteger.Pow(10, power));

    // the integral over one piece and the sum of the moduli (the scale of its rounding noise)
    private static (Rational Value, Rational Scale) DoubleExponentialSum(Expression f, string x, Rational? a, Rational? b, int digits)
    {
        var compiled = new Dictionary<int, CompiledExpression>();
        int boost = 0;
        for (int attempt = 0; ; attempt++)
        {
            var (value, scale) = Levels(f, x, a, b, digits, boost, compiled);
            // a small integral needs more places, since the integrand is evaluated to a number of decimal places
            int needed = scale.IsZero ? 0 : Math.Max(0, -Magnitude(scale));
            if (needed <= boost + 2 || attempt > 0)
            {
                return (value, scale);
            }

            boost = Math.Min(needed, 4 * MaxQuadratureDigits);
        }
    }

    // about log10 |r|
    private static int Magnitude(Rational r) => (int)((BigInteger.Abs(r.Numerator).GetBitLength() - r.Denominator.GetBitLength()) * 0.30103);

    private static (Rational Value, Rational Scale) Levels(Expression f, string x, Rational? a, Rational? b, int digits, int boost,
        Dictionary<int, CompiledExpression> compiled)
    {
        int places = digits + 12 + boost;
        var epsilon = Tenth(digits + 8);
        double uMax = 30.0 * (digits + 15);
        var sum = Rational.Zero;
        var moduli = Rational.Zero;

        Rational Term(Rational t)
        {
            double u = Math.PI / 2 * Math.Sinh(t.ToDouble());   // estimate, only for the working precision
            // places for the distance e^(-2|u|) to an end point, or for the size e^(|u|) of the weight
            int needed = places + (int)Math.Ceiling(Math.Abs(u) * (a is null || b is null ? 0.44 : 0.87)) + 4;
            int p = (needed + 39) / 40 * 40;
            if (!compiled.TryGetValue(p, out var g))
            {
                compiled[p] = g = f.Compile(EvaluationContext.Empty.WithDigits(p), x);
            }

            var (point, weight) = Node(t, a, b, p);
            try
            {
                return RationalMath.RoundRelative(g.Invoke(point) * weight, p);
            }
            catch (Exception e) when (e is ArithmeticException and not OverflowException || e is ArgumentException or NotSupportedException)
            {
                throw new ArithmeticException($"Quadrature: the integrand cannot be evaluated inside the interval ({e.Message})", e);
            }
        }

        void Add(Rational term)
        {
            sum += term;
            moduli += Rational.Abs(term);
        }

        // level 0 (h = 1/2): walk outwards until two successive terms are negligible; this fixes the range for all levels
        var h = new Rational(1, 2);
        Add(Term(Rational.Zero));
        var reach = new int[2];
        for (int side = 0; side < 2; side++)
        {
            int negligible = 0;
            for (int k = 1; negligible < 2; k++)
            {
                var t = (side == 0 ? k : -k) * h;
                double u = Math.PI / 2 * Math.Sinh(Math.Abs(t.ToDouble()));
                if (u > uMax)
                {
                    throw new ArithmeticException("Quadrature: the terms do not decay towards an end of the interval: divergence suspected, " +
                        "or a slowly decaying oscillation or tail.");
                }

                Rational term;
                try
                {
                    term = Term(t);
                }
                catch (OverflowException) when (negligible > 0)
                {
                    break;   // e^x beyond the supported size, after the terms have died out
                }
                catch (OverflowException e)
                {
                    throw new ArithmeticException("Quadrature: the integrand grows beyond the supported size: divergence suspected.", e);
                }

                Add(term);
                reach[side] = k;
                negligible = Rational.Abs(t) >= new Rational(5, 2) && Rational.Abs(term) <= epsilon * moduli ? negligible + 1 : 0;
            }
        }

        var previous = sum * h;
        for (int level = 1; level <= MaxLevel; level++)
        {
            h /= 2;
            for (int side = 0; side < 2; side++)
            {
                for (int k = 1; k < reach[side] << level; k += 2)
                {
                    Add(Term((side == 0 ? k : -k) * h));
                }
            }

            var current = sum * h;
            if (moduli.IsZero)
            {
                throw new ArithmeticException("Quadrature: the integrand vanishes to working precision at all sample points; " +
                    "its mass may lie in a narrow or distant region. Substitute or split the interval.");
            }

            if (level >= 2 && Rational.Abs(current - previous) <= moduli * h * Tenth(digits + 2))
            {
                return (current, moduli * h);
            }

            previous = RationalMath.RoundRelative(current, places + 10);
        }

        throw new ArithmeticException("Quadrature: the step sizes do not agree to the requested digits: oscillation, a singularity " +
            "near the interval, or divergence suspected.");
    }

    // the point x(t) and the weight x'(t), with the distance to a finite end point kept to p significant places
    private static (Rational Point, Rational Weight) Node(Rational t, Rational? a, Rational? b, int p)
    {
        var halfPi = RationalMath.Pi(p) / 2;
        var et = RationalMath.Exp(Rational.Abs(t), p);
        var sinh = (et - et.Reciprocal()) / 2;
        var cosh = (et + et.Reciprocal()) / 2;
        var u = RationalMath.Round(halfPi * sinh, p);          // |u|
        var du = RationalMath.Round(halfPi * cosh, p);
        bool positive = !t.IsNegative;
        // computed for the positive exponent, so that the reciprocal keeps its relative precision
        if (a is { } lo && b is { } hi)
        {
            var big = RationalMath.Exp(2 * u, p);
            var distance = RationalMath.RoundRelative((hi - lo) / (1 + big), p);   // to the nearer end
            var weight = RationalMath.RoundRelative(4 * (hi - lo) / 2 * du * big / ((1 + big) * (1 + big)), p);
            return (positive ? hi - distance : lo + distance, weight);
        }

        var e = RationalMath.Exp(u, p);
        var inverse = RationalMath.RoundRelative(e.Reciprocal(), p);
        if (a is null && b is null)
        {
            var point = (e - inverse) / 2;
            return (positive ? point : -point, RationalMath.RoundRelative((e + inverse) / 2 * du, p));
        }

        var offset = positive ? e : inverse;
        return (a is { } from ? from + offset : b!.Value - offset, RationalMath.RoundRelative(offset * du, p));
    }
}
