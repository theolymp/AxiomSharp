using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

/// <summary>The smallest $H_2$ norm over the stabilising values of one parameter.</summary>
/// <param name="Parameter">The exact minimiser (the smallest one when there are several).</param>
/// <param name="NormSquared">The squared norm there.</param>
public sealed record H2Minimum(Expression Parameter, Expression NormSquared)
{
    /// <summary>The parameter that was chosen, as the variable of the transfer function: <c>Variable.Is(value)</c>.</summary>
    public required VariableExpression Variable { get; init; }
}

public sealed partial class ParametricTransferFunction
{
    private const int MaxNormDegree = 8;

    /// <summary>
    /// $\|G\|_2^2 = \int_0^\infty g(t)^2\,dt$ for a strictly proper $G$ of degree up to 8 in $s$, with the Hurwitz condition of the denominator. It
    /// is the integral of the squared error (ISE) when $G$ is the Laplace transform of the error. With $G = N/D$ the polynomial $B$ of
    /// lower degree solving $D(s)B(-s) + D(-s)B(s) = N(s)N(-s)$ gives $\|G\|_2^2 = b_{n-1}/d_n$. For $1/(s^2 + s + k)$: $1/(2k)$.
    /// </summary>
    /// <remarks>
    /// The value holds where the condition holds. The condition requires the leading coefficient of $D$ not to vanish; at a parameter value
    /// where it does vanish the function has a lower degree and may still be stable, with a norm that this formula does not give.
    /// Use <see cref="At"/> there.
    /// </remarks>
    /// <exception cref="ArgumentException">The degree of the denominator exceeds 8.</exception>
    /// <exception cref="InvalidOperationException">Not strictly proper, or no unique solution for any values of the letters.</exception>
    public SymbolicH2Result H2NormSquared()
    {
        var (numerator, denominator) = SquaredNorm(_n, _d);
        return new SymbolicH2Result(Lyapunov.Fraction(numerator, denominator), StabilityConditions().Condition);
    }

    /// <summary>
    /// The value of the single parameter that minimises $\|G\|_2$ among the values for which the denominator is stable, or <c>null</c> when the
    /// infimum is not attained, when the norm does not depend on the parameter or when no value is stabilising. The minimiser is a
    /// stationary point of the norm or a value at which the leading coefficient of the denominator vanishes (the degree drops); it is global because its value is compared exactly with all other stationary points in the stability
    /// set and with the limits at the ends of that set, all as exact algebraic numbers. For $(s + k)/(s^2 + s + k)$ the norm squared is $(1 + k)/2$, which has no minimum on $k &gt; 0$.
    /// </summary>
    /// <exception cref="InvalidOperationException">Not exactly one parameter, or see <see cref="H2NormSquared"/>.</exception>
    public H2Minimum? MinimizeH2Norm()
    {
        var names = _d.Ring.Variables;
        if (names.Count != 2)
        {
            throw new InvalidOperationException("The minimisation needs exactly one parameter besides the variable.");
        }

        var (numerator, denominator) = SquaredNorm(_n, _d);
        if (numerator.IsZero)
        {
            return null;
        }

        var (p, q) = Reduced(numerator, denominator);
        var derivative = (p.Derivative() * q) - (p * q.Derivative());
        int n = _d.DegreeIn(0);
        var bottomCoefficients = InVariable(_d, n);
        var topCoefficients = InVariable(_n, n);
        var d = bottomCoefficients.Select(InParameter).ToArray();
        var m = topCoefficients.Select(InParameter).ToArray();

        // the boundary of the stability set lies among the roots of the leading coefficient and of the Hurwitz minors; they are kept
        // as exact roots, so that the tests below never depend on a rounded end
        var k = _variables[1];
        var (leading, minors) = Hurwitz(_d);
        var boundary = Roots([leading, .. minors]);

        bool StableAt(Rational x) => Routh.Analyze(Polynomial.Of([.. d.Select(c => c.Evaluate(x))])).IsStable;

        // the open gaps between consecutive boundary points on which the denominator is stable (null: unbounded)
        var gaps = new List<(Point? Lower, Point? Upper)>();
        for (int g = 0; g <= boundary.Count; g++)
        {
            var lower = g == 0 ? null : boundary[g - 1];
            var upper = g == boundary.Count ? null : boundary[g];
            if (StableAt(Between(lower, upper)))
            {
                gaps.Add((lower, upper));
            }
        }

        Candidate? best = null;
        void Offer(Point point, Real value)
        {
            int c = best is { } b ? value.CompareTo(b.Value) : -1;
            if (c < 0 || (c == 0 && point.X.CompareTo(best!.Point.X) < 0))
            {
                best = new(point, value);
            }
        }

        // stationary points where the denominator has its full degree and is stable
        if (!derivative.IsZero)
        {
            foreach (var point in Roots([derivative]).Where(x => IsStableAt(leading, minors, x)))
            {
                Offer(point, Value(p, point.X) / Value(q, point.X));
            }
        }

        // values where the leading coefficient vanishes: the function there has a lower degree and its own norm
        var lowerDegree = new Dictionary<int, (bool Usable, Polynomial<Rational> P, Polynomial<Rational> Q, Polynomial<Rational> Leading, Polynomial<Rational>[] Minors)>();
        var exceptional = new List<(Point Point, Polynomial<Rational> P, Polynomial<Rational> Q)>();
        foreach (var point in Roots([d[n]]))
        {
            int degree = Array.FindLastIndex(d, c => Sign(c, point) != 0);
            if (degree < 0 || m.Skip(degree).Any(c => Sign(c, point) != 0))
            {
                continue; // no function or not strictly proper there
            }

            var top = Truncated(topCoefficients, degree);
            var bottom = Truncated(bottomCoefficients, degree + 1);
            var (truncatedLeading, truncatedMinors) = Hurwitz(bottom);
            if (!IsStableAt(truncatedLeading, truncatedMinors, point))
            {
                continue;
            }

            var (above, below) = SquaredNorm(top, bottom);
            var (pm, qm) = above.IsZero ? (Polynomial.Of(Rational.Zero), Polynomial.Of(Rational.One)) : Reduced(above, below);
            exceptional.Add((point, pm, qm));
            Offer(point, Value(pm, point.X) / Value(qm, point.X));
        }

        if (best is not { } minimum)
        {
            return null;
        }

        // a norm that is constant on the stability set has a minimiser only if a value of lower degree does better
        if (derivative.IsZero && gaps.Count > 0 && minimum.Value.CompareTo(Real.Of(p.LeadingCoefficient / q.LeadingCoefficient)) >= 0)
        {
            return null;
        }

        // the norm is continuous on the stability set: compare with its limits at the ends of the gaps
        foreach (var (lower, upper) in gaps)
        {
            foreach (var end in new[] { lower, upper })
            {
                if (end is null)
                {
                    int difference = p.Degree - q.Degree;
                    var limit = difference < 0 ? Rational.Zero : p.LeadingCoefficient / q.LeadingCoefficient;
                    // for difference > 0 the nonnegative norm grows without bound
                    if (difference <= 0 && Real.Of(limit).CompareTo(minimum.Value) < 0)
                    {
                        return null;
                    }
                }
                else if (Sign(q, end) != 0 && (Value(p, end.X) / Value(q, end.X)).CompareTo(minimum.Value) < 0)
                {
                    return null;
                }
            }
        }

        var at = minimum.Point;
        var chosen = exceptional.FirstOrDefault(e => ReferenceEquals(e.Point.Factor, at.Factor) && e.Point.X.CompareTo(at.X) == 0);
        var (numeratorAt, denominatorAt) = chosen.Point is null ? (p, q) : (chosen.P, chosen.Q);
        return new H2Minimum(at.Root, (At(numeratorAt, at.Root) / At(denominatorAt, at.Root)).Tidy()) { Variable = k };

        (Polynomial<Rational> Leading, Polynomial<Rational>[] Minors) Hurwitz(MultivariatePolynomial<Rational> polynomial)
        {
            var conditions = Routh.StabilityConditions(polynomial.ToExpression(), Variable);
            Polynomial<Rational> Parse(Expression e) => Polynomial.TryFrom(e, k, out var result)
                ? result
                : throw new InvalidOperationException($"{e} is not a polynomial in {k.Name}.");
            return (Parse(conditions.LeadingCoefficient), [.. conditions.Minors.Select(Parse)]);
        }

        // the coefficients of s^0 ... s^(count - 1) of a polynomial, put together again
        MultivariatePolynomial<Rational> Truncated(MultivariatePolynomial<Rational>[] coefficients, int count)
        {
            var ring = (MultivariatePolynomialRing)_d.Ring;
            return ring.Create(coefficients.Take(count).SelectMany((c, i) => c.Terms.Select(t => (new Monomial([i, t.Monomial[1]]), t.Coefficient))));
        }

        static Expression At(Polynomial<Rational> c, Expression x)
        {
            Expression sum = Expression.Constant(Rational.Zero);
            for (int i = c.Degree; i >= 0; i--)
            {
                sum = (sum * x) + Expression.Constant(c[i]);
            }

            return sum;
        }
    }

    // a real root of the irreducible Factor
    private sealed record Point(Expression Root, Real X, Polynomial<Rational> Factor);

    private sealed record Candidate(Point Point, Real Value);

    // the distinct real roots of the polynomials, in increasing order
    private static List<Point> Roots(IEnumerable<Polynomial<Rational>> polynomials)
    {
        var factors = new List<Polynomial<Rational>>();
        foreach (var polynomial in polynomials.Where(c => c.Degree >= 1))
        {
            foreach (var factor in PolynomialRoots.Factor(polynomial.Coefficients).Factors.Select(t => t.Factor.MakeMonic()))
            {
                if (factor.Degree >= 1 && !factors.Any(factor.Equals))
                {
                    factors.Add(factor);
                }
            }
        }

        var points = factors
            .SelectMany(f => f.Degree == 1
                ? [new Point(Expression.Constant(-f[0]), Real.Of(-f[0]), f)] // the factors are monic
                : RootOfExpression.AllRoots([.. f.Coefficients]).Where(r => r.IsReal).Select(r => new Point(r, Real.FromExpression(r), f)))
            .ToList();
        points.Sort((a, b) => a.X.CompareTo(b.X));
        return points;
    }

    private static Real Value(Polynomial<Rational> c, Real x)
    {
        var sum = Real.Of(Rational.Zero);
        for (int i = c.Degree; i >= 0; i--)
        {
            sum = (sum * x) + Real.Of(c[i]);
        }

        return sum;
    }

    // exact: zero is decided by division by the minimal polynomial of the point
    private static int Sign(Polynomial<Rational> c, Point point) => (c % point.Factor).IsZero ? 0 : Value(c % point.Factor, point.X).Sign;

    // Hurwitz: with sigma the sign of the leading coefficient, the j-th minor has the sign sigma^j
    private static bool IsStableAt(Polynomial<Rational> leading, Polynomial<Rational>[] minors, Point point)
    {
        int sigma = Sign(leading, point);
        return sigma != 0 && minors.Select((c, i) => Sign(c, point) == (i % 2 == 0 ? sigma : 1)).All(ok => ok);
    }

    // a rational number strictly between two points; a missing point stands for infinity
    private static Rational Between(Point? lower, Point? upper)
    {
        static Rational Floor(Real x) => (Rational)Real.Floor(x);
        if (lower is null)
        {
            return upper is null ? Rational.Zero : Floor(upper.X) - Rational.One;
        }

        if (upper is null)
        {
            return Floor(lower.X) + Rational.One;
        }

        for (var scale = Rational.One; ; scale *= new Rational(2))
        {
            var candidate = (Floor(lower.X * Real.Of(scale)) + Rational.One) / scale;
            if (Real.Of(candidate).CompareTo(upper.X) < 0)
            {
                return candidate;
            }
        }
    }

    private static (Polynomial<Rational> P, Polynomial<Rational> Q) Reduced(MultivariatePolynomial<Rational> numerator, MultivariatePolynomial<Rational> denominator)
    {
        var g = MultivariatePolynomials.Gcd(numerator, denominator);
        return g.IsConstant
            ? (InParameter(numerator), InParameter(denominator))
            : (InParameter(MultivariatePolynomials.DivideExact(numerator, g)), InParameter(MultivariatePolynomials.DivideExact(denominator, g)));
    }

    private static Polynomial<Rational> InParameter(MultivariatePolynomial<Rational> p)
    {
        var coefficients = new Rational[Math.Max(p.DegreeIn(1), 0) + 1];
        foreach (var (monomial, coefficient) in p.Terms)
        {
            coefficients[monomial[1]] += coefficient;
        }

        return Polynomial.Of(coefficients);
    }

    // numerator and denominator of the squared norm
    private (MultivariatePolynomial<Rational> Numerator, MultivariatePolynomial<Rational> Denominator) SquaredNorm(MultivariatePolynomial<Rational> top, MultivariatePolynomial<Rational> bottom)
    {
        var ring = (MultivariatePolynomialRing)_d.Ring;
        var zero = ring.One - ring.One;
        int n = bottom.DegreeIn(0);
        if (top.IsZero)
        {
            return (zero, ring.One);
        }

        if (top.DegreeIn(0) >= n)
        {
            throw new InvalidOperationException("The H2 norm needs a strictly proper transfer function.");
        }

        if (n > MaxNormDegree)
        {
            throw new ArgumentException($"The symbolic norm is for denominators of degree up to {MaxNormDegree}.");
        }

        var d = InVariable(bottom, n);
        var m = InVariable(top, n);
        var rows = new MultivariatePolynomial<Rational>[n][];
        for (int power = 0; power < n; power++)
        {
            var row = rows[power] = new MultivariatePolynomial<Rational>[n + 1];
            Array.Fill(row, zero);
            for (int j = 0; j < n; j++)
            {
                int i = (2 * power) - j;
                if (i >= 0 && i <= n)
                {
                    row[j] = d[i] * new Rational(j % 2 == 0 ? 2 : -2);
                }
            }

            for (int i = 0; i <= n; i++)
            {
                int j = (2 * power) - i;
                if (j >= 0 && j <= n)
                {
                    row[n] += m[i] * m[j] * new Rational(j % 2 == 0 ? 1 : -1);
                }
            }
        }

        var (determinant, solution) = Lyapunov.Eliminate(rows)
            ?? throw new InvalidOperationException("No unique solution for any values of the letters: the denominator has roots s and -s.");
        return (solution[n - 1, 0], determinant * d[n]);
    }

    // the coefficients in s of a polynomial in s and the parameters
    private MultivariatePolynomial<Rational>[] InVariable(MultivariatePolynomial<Rational> p, int degree)
    {
        var ring = (MultivariatePolynomialRing)_d.Ring;
        var zero = ring.One - ring.One;
        var result = new MultivariatePolynomial<Rational>[degree + 1];
        Array.Fill(result, zero);
        foreach (var (monomial, coefficient) in p.Terms)
        {
            var term = ring.One * coefficient;
            for (int v = 1; v < ring.Variables.Count; v++)
            {
                for (int e = 0; e < monomial[v]; e++)
                {
                    term *= ring.TryFromExpression(_variables[v])!;
                }
            }

            result[monomial[0]] += term;
        }

        return result;
    }
}
