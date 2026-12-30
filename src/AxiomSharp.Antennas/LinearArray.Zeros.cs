using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Antennas;

public sealed partial record LinearArray
{
    /// <summary>
    /// The zeros of the array factor as direction cosines, ascending, for equally spaced sources with a constant phase step.
    /// </summary>
    /// <remarks>
    /// With $s = d\cos\theta + \delta$ in turns the zeros are $s = t_0 + m$. Equal amplitudes give $t_0 = k/n$, Chebyshev
    /// amplitudes $t_0 = \arccos(x_k/x_0)/\pi$ with $x_k = \cos((2k-1)\pi/(2M))$. Other rational amplitudes are treated
    /// through $|AF|^2 = r_0 + 2\sum_k r_k T_k(x)$, $x = \cos 2\pi s$, $r_k = \sum_n w_n w_{n+k}$: its real roots in
    /// $[-1, 1]$ give $t_0 = \pm\arccos(x)/(2\pi)$. Roots of irreducible factors of degree above 4 are rounded to
    /// <paramref name="digits"/> decimals and marked <see cref="ArrayZero.IsExact"/> = false.
    /// </remarks>
    public ImmutableArray<ArrayZero> Zeros(int digits = 20)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, Antenna.MaxDigits);
        var d = NumberOf(UniformSpacing(), "spacing");
        var delta = NumberOf(PhaseStep(), "phase step");
        CheckAperture(d * (Count - 1));

        var found = new List<(Expression Turns, Rational Value, bool Exact)>();
        foreach (var (turns, value, exact) in BaseZeros(digits))
        {
            // all m with -d <= t0 + m - delta <= d
            for (var m = Rational.Ceiling(delta - d - value); m <= Rational.Floor(delta + d - value); m += 1)
            {
                var u = (value + m - delta) / d;
                found.Add((((turns + Expression.Constant(m - delta)) / Expression.Constant(d)).Tidy(), u, exact));
            }
        }

        return [.. found.OrderBy(z => z.Value).DistinctBy(z => z.Value).Select(z => new ArrayZero(z.Turns, z.Exact))];
    }

    // the zeros in one period: expression in turns, its value, exactness
    private IEnumerable<(Expression Turns, Rational Value, bool Exact)> BaseZeros(int digits)
    {
        int w = digits + 8;
        var context = EvaluationContext.Empty.WithDigits(w);
        if (_law == Law.Uniform)
        {
            for (int k = 1; k < Count; k++)
            {
                var t = new Rational(k, Count);
                yield return (Expression.Constant(t), t, true);
            }

            yield break;
        }

        if (_law == Law.Chebyshev)
        {
            int m = Count - 1;
            for (int k = 1; k <= m; k++)
            {
                var turns = (Expression.Acos(Fn.Cos(N((2 * k) - 1, 2 * m) * Fn.Pi) / _x0!) / Fn.Pi).Tidy();
                yield return (turns, turns.Evaluate(context), true);
            }

            yield break;
        }

        var weights = Weights.Select(x => NumberOf(x, "amplitude")).ToArray();
        var r = new Rational[Count];
        for (int k = 0; k < Count; k++)
        {
            for (int n = 0; n + k < Count; n++)
            {
                r[k] += weights[n] * weights[n + k];
            }
        }

        if (r[0].IsZero)
        {
            throw new InvalidOperationException("All amplitudes are zero.");
        }

        var t2 = new Rational[Count];
        t2[0] = r[0];
        for (int k = 1; k < Count; k++)
        {
            var c = ChebyshevCoefficients(k);
            for (int j = 0; j < c.Length; j++)
            {
                t2[j] += 2 * r[k] * new Rational(c[j]);
            }
        }

        int degree = Count - 1;
        while (degree > 0 && t2[degree].IsZero)
        {
            degree--;
        }

        if (degree == 0)
        {
            yield break;
        }

        foreach (var factor in PolynomialRoots.Factor(t2[..(degree + 1)]).Factors)
        {
            foreach (var root in PolynomialRoots.RootsOfFactor(factor, context))
            {
                var x = root.Real;
                if (root.Exact is { } e)
                {
                    if (!e.IsReal)
                    {
                        continue;
                    }
                }
                else if (Rational.Abs(root.Imaginary) > root.ErrorBound || !ChangesSign(factor.Factor, x, root.ErrorBound))
                {
                    continue;
                }

                var margin = root.IsExact ? Rational.Zero : root.ErrorBound;
                if (Rational.Abs(x) > 1 + margin)
                {
                    continue;
                }

                Expression turns;
                bool exact = root.IsExact;
                if (exact)
                {
                    turns = (x.IsZero ? N(1, 4)
                        : x == Rational.One ? N(0)
                        : x == -1 ? N(1, 2)
                        : x == new Rational(1, 2) ? N(1, 6)
                        : x == new Rational(-1, 2) ? N(1, 3)
                        : Expression.Acos(root.Value) / (2 * Fn.Pi)).Tidy();
                }
                else
                {
                    turns = Expression.Constant(RationalMath.Round(
                        RationalMath.Acos(x, w) / (2 * RationalMath.Pi(w)), digits));
                }

                var value = turns.Evaluate(context);
                yield return (turns, value, exact);
                yield return ((N(-1) * turns).Tidy(), -value, exact);
            }
        }
    }

    private static bool ChangesSign(Polynomial<Rational> p, Rational x, Rational error) =>
        p.Evaluate(x).IsZero || p.Evaluate(x - error).Numerator.Sign * p.Evaluate(x + error).Numerator.Sign < 0;
}
