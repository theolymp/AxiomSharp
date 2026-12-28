using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry;

/// <summary>A common point of a Bézier curve and a line.</summary>
/// <param name="Lower">Lower end of an interval that contains exactly this parameter.</param>
/// <param name="Upper">Upper end; equal to <paramref name="Lower"/> for a rational parameter.</param>
/// <param name="Parameter">The exact parameter (rational or with square roots), or <c>null</c> for a root of higher degree.</param>
/// <param name="Point">The exact point, or <c>null</c> if <paramref name="Parameter"/> is.</param>
/// <param name="Multiplicity">Multiplicity of the parameter as a root ($2$ or more: the line is tangent there or meets a singular point).</param>
public sealed record CurveLineIntersection(Rational Lower, Rational Upper, Expression? Parameter, Point? Point, int Multiplicity);

/// <summary>
/// A plane Bézier curve $B(t) = \sum_{i=0}^n \binom ni t^i (1-t)^{n-i} P_i$ with rational control points.
/// </summary>
public sealed class BezierCurve
{
    private readonly P2[] _p;

    /// <summary>Creates the curve of degree $n$ from its $n + 1$ control points.</summary>
    /// <exception cref="ArgumentException">There is no control point.</exception>
    public BezierCurve(IReadOnlyList<Point> controlPoints)
        : this(Exact2D.From(controlPoints, nameof(controlPoints)))
    {
    }

    internal BezierCurve(P2[] p)
    {
        if (p.Length == 0)
        {
            throw new ArgumentException("A curve needs a control point.", nameof(p));
        }

        _p = p;
    }

    /// <summary>The degree $n$ of the representation.</summary>
    public int Degree => _p.Length - 1;

    /// <summary>The control points.</summary>
    public IReadOnlyList<Point> ControlPoints => Exact2D.To(_p);

    /// <summary>$B(t)$ by de Casteljau's algorithm, $O(n^2)$; $t$ outside $[0, 1]$ continues the polynomial curve.</summary>
    public Point Evaluate(Rational t) => Exact2D.To(Casteljau(t).Left[^1]);

    /// <summary>The control points of the two pieces on $[0, t]$ and $[t, 1]$, each reparametrised to $[0, 1]$.</summary>
    public (BezierCurve Left, BezierCurve Right) Split(Rational t)
    {
        var (left, right) = Casteljau(t);
        return (new BezierCurve(left), new BezierCurve(right));
    }

    /// <summary>The same curve with the degree raised by <paramref name="times"/>: $Q_i = \frac{i}{n+1}P_{i-1} + \bigl(1-\frac{i}{n+1}\bigr)P_i$.</summary>
    public BezierCurve Elevate(int times = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(times);
        var p = _p;
        for (int k = 0; k < times; k++)
        {
            var q = new P2[p.Length + 1];
            q[0] = p[0];
            q[^1] = p[^1];
            for (int i = 1; i < p.Length; i++)
            {
                var a = new Rational(i, p.Length);
                q[i] = a * p[i - 1] + (Rational.One - a) * p[i];
            }

            p = q;
        }

        return new BezierCurve(p);
    }

    /// <summary>The derivative $B'(t)$, the curve with control points $n(P_{i+1} - P_i)$; zero for degree $0$.</summary>
    public BezierCurve Derivative()
    {
        if (Degree == 0)
        {
            return new BezierCurve([new P2(0, 0)]);
        }

        var q = new P2[Degree];
        for (int i = 0; i < q.Length; i++)
        {
            q[i] = (Rational)Degree * (_p[i + 1] - _p[i]);
        }

        return new BezierCurve(q);
    }

    /// <summary>The coordinate polynomials $x(t)$, $y(t)$: $a_k = \binom nk \sum_{i \le k} (-1)^{k-i} \binom ki P_i$.</summary>
    public (Polynomial<Rational> X, Polynomial<Rational> Y) ToPolynomials()
    {
        int n = Degree;
        var x = new Rational[n + 1];
        var y = new Rational[n + 1];
        for (int k = 0; k <= n; k++)
        {
            var sum = new P2(0, 0);
            for (int i = 0; i <= k; i++)
            {
                BigInteger c = Binomial(k, i);
                sum += (Rational)((k - i) % 2 == 0 ? c : -c) * _p[i];
            }

            (x[k], y[k]) = (Binomial(n, k) * sum.X, Binomial(n, k) * sum.Y);
        }

        return (Polynomial.Of(x), Polynomial.Of(y));
    }

    /// <summary>
    /// The Bézier form of a polynomial curve, $P_i = \sum_{k \le i} \binom ik \big/ \binom nk\, a_k$, of degree
    /// <paramref name="degree"/> (default: the larger polynomial degree).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The requested degree is smaller than a polynomial degree.</exception>
    public static BezierCurve FromPolynomials(Polynomial<Rational> x, Polynomial<Rational> y, int? degree = null)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        int least = Math.Max(0, Math.Max(x.Degree, y.Degree));
        int n = degree ?? least;
        ArgumentOutOfRangeException.ThrowIfLessThan(n, least, nameof(degree));
        var p = new P2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            var sum = new P2(0, 0);
            for (int k = 0; k <= i; k++)
            {
                sum += new Rational(Binomial(i, k), Binomial(n, k)) * new P2(x[k], y[k]);
            }

            p[i] = sum;
        }

        return new BezierCurve(p);
    }

    /// <summary>
    /// An implicit equation $F(x, y) = 0$ of the whole algebraic curve, $F = \operatorname{Res}_t(x(t) - x, y(t) - y)$, with
    /// coprime integer coefficients. If the parametrisation runs several times through its image, $F$ is a power of the
    /// minimal equation. If one coordinate is constant, say
    /// $x(t) = c$, the result is the line $x - c = 0$ itself and not a power of it (for $(0,0), (0,1), (0,0)$ it is $x$, while the
    /// resultant is $x^2$). The resultant is interpolated from its values at integer points.
    /// </summary>
    /// <exception cref="InvalidOperationException">The curve is a single point.</exception>
    public Expression ImplicitEquation(VariableExpression x, VariableExpression y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        var (px, py) = ToPolynomials();
        if (px.Degree <= 0 && py.Degree <= 0)
        {
            throw new InvalidOperationException("The curve is a single point.");
        }

        // coefficients[i, j] belongs to x^i y^j.
        Rational[,] f;
        if (px.Degree <= 0)
        {
            f = new Rational[2, 1] { { -px[0] }, { 1 } };
        }
        else if (py.Degree <= 0)
        {
            f = new Rational[1, 2] { { -py[0], 1 } };
        }
        else
        {
            int dx = py.Degree, dy = px.Degree;   // degrees of the resultant in x and in y
            var rows = new Polynomial<Rational>[dx + 1];
            for (int i = 0; i <= dx; i++)
            {
                var values = new Rational[dy + 1];
                for (int j = 0; j <= dy; j++)
                {
                    values[j] = PolyMath.Resultant(px - (Rational)i, py - (Rational)j);
                }

                rows[i] = Interpolate(values);
            }

            f = new Rational[dx + 1, dy + 1];
            for (int j = 0; j <= dy; j++)
            {
                var column = Interpolate(rows.Select(r => r[j]).ToArray());
                for (int i = 0; i <= dx; i++)
                {
                    f[i, j] = column[i];
                }
            }
        }

        BigInteger lcm = 1, gcd = 0;
        foreach (var c in f)
        {
            lcm = lcm / Exact2D.Gcd(lcm, c.Denominator) * c.Denominator;
        }

        foreach (var c in f)
        {
            gcd = Exact2D.Gcd(gcd, (c * lcm).Numerator);
        }

        var scale = new Rational(lcm, gcd);
        Expression? sum = null;
        for (int total = f.GetLength(0) + f.GetLength(1); total >= 0; total--)
        {
            for (int i = Math.Min(total, f.GetLength(0) - 1); i >= 0; i--)
            {
                int j = total - i;
                if (j >= f.GetLength(1) || f[i, j].IsZero)
                {
                    continue;
                }

                if (sum is null && f[i, j].IsNegative)
                {
                    scale = -scale;
                }

                Expression term = Expression.Constant(scale * f[i, j]);
                if (i > 0)
                {
                    term *= i == 1 ? x : Expression.Pow(x, i);
                }

                if (j > 0)
                {
                    term *= j == 1 ? y : Expression.Pow(y, j);
                }

                sum = sum is null ? term : sum + term;
            }
        }

        return sum!.Simplify();
    }

    // Intervals of one factor are disjoint already; those of different factors are refined until no two hits overlap.
    private static void Separate(
        List<CurveLineIntersection> hits,
        List<(int Index, Polynomial<Rational> Factor, List<Polynomial<Rational>> Sturm)> irrational)
    {
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var (i, factor, sturm) in irrational)
            {
                var hit = hits[i];
                if (hits.Where((other, j) => j != i && other.Lower <= hit.Upper && hit.Lower <= other.Upper).Any())
                {
                    var (lo, hi) = factor.Refine(sturm, hit.Lower, hit.Upper);
                    hits[i] = hit with { Lower = lo, Upper = hi };
                    changed = true;
                }
            }
        }
    }

    /// <summary>
    /// The points of the curve with $t \in [0, 1]$ on the line $ax + by + c = 0$: the real roots of $a\,x(t) + b\,y(t) + c$,
    /// found by factorisation over $\mathbb{Q}$ and Sturm isolation. Roots of factors of degree $1$ and $2$ (and of quartics
    /// that split over a quadratic field) are exact; others are enclosed in an interval of width at most $10^{-\text{digits}}$.
    /// The results are sorted by parameter; their intervals are pairwise disjoint.
    /// </summary>
    /// <exception cref="InvalidOperationException">The line contains the whole curve.</exception>
    public IReadOnlyList<CurveLineIntersection> Intersect(ImplicitLine2D line, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(line);
        var a = Exact2D.Coordinate(line.A, nameof(line));
        var b = Exact2D.Coordinate(line.B, nameof(line));
        var c = Exact2D.Coordinate(line.C, nameof(line));
        if (a.IsZero && b.IsZero)
        {
            throw new ArgumentException("Not a line.", nameof(line));
        }

        var (x, y) = ToPolynomials();
        var f = a * x + b * y + c;
        if (f.IsZero)
        {
            throw new InvalidOperationException("The whole curve lies on the line.");
        }

        var result = new List<CurveLineIntersection>();
        if (f.IsConstant)
        {
            return result;
        }

        var width = new Rational(1, BigInteger.Pow(10, (context ?? EvaluationContext.Empty).Digits));
        var irrational = new List<(int Index, Polynomial<Rational> Factor, List<Polynomial<Rational>> Sturm)>();
        foreach (var factor in PolynomialRoots.Factor([.. f.Coefficients]).Factors)
        {
            var q = Polynomial.Of(factor.Factor.Coefficients.AsEnumerable());
            if (q.Degree == 1)
            {
                var t = -q[0] / q[1];
                if (t >= Rational.Zero && t <= Rational.One)
                {
                    result.Add(new CurveLineIntersection(t, t, Expression.Constant(t), Evaluate(t), factor.Multiplicity));
                }

                continue;
            }

            var exact = PolynomialRoots.RootsOfFactor(factor, context)
                .Where(r => r.Exact is { IsReal: true }).Select(r => r.Exact!.Value).ToList();
            exact.Sort(AlgebraicNumber.CompareReal);
            var intervals = q.IsolateRoots();
            var sturm = q.SturmSequence();
            for (int k = 0; k < intervals.Count; k++)
            {
                var (lo, hi) = intervals[k];
                // An irreducible factor of degree >= 2 has no rational root, so 0 and 1 are never roots.
                while (hi - lo > width || (lo < Rational.Zero && hi > Rational.Zero) || (lo < Rational.One && hi > Rational.One))
                {
                    (lo, hi) = q.Refine(sturm, lo, hi);
                }

                if (lo < Rational.Zero || hi > Rational.One)
                {
                    continue;
                }

                Expression? parameter = null;
                Point? point = null;
                if (exact.Count == intervals.Count)
                {
                    var t = exact[k];
                    parameter = t.ToExpression();
                    point = new Point(At(x, t).ToExpression(), At(y, t).ToExpression());
                }

                irrational.Add((result.Count, q, sturm));
                result.Add(new CurveLineIntersection(lo, hi, parameter, point, factor.Multiplicity));
            }
        }

        Separate(result, irrational);
        result.Sort((u, v) => u.Lower.CompareTo(v.Lower));
        return result;
    }

    private static AlgebraicNumber At(Polynomial<Rational> p, AlgebraicNumber t)
    {
        var value = AlgebraicNumber.Zero;
        for (int k = p.Degree; k >= 0; k--)
        {
            value = value * t + AlgebraicNumber.Of(p[k]);
        }

        return value;
    }

    /// <summary>The polynomial with the given values at $0, 1, \dots, n$ (Newton's forward differences).</summary>
    private static Polynomial<Rational> Interpolate(Rational[] values)
    {
        var d = (Rational[])values.Clone();
        var result = Polynomial.Of(d[0]);
        var basis = Polynomial.Of(Rational.One);
        for (int k = 1; k < d.Length; k++)
        {
            for (int i = 0; i < d.Length - k; i++)
            {
                d[i] = d[i + 1] - d[i];
            }

            basis = basis * Polynomial.Of(-(k - 1), 1) * new Rational(1, k);
            result += d[0] * basis;
        }

        return result;
    }

    private static BigInteger Binomial(int n, int k)
    {
        BigInteger result = 1;
        for (int i = 1; i <= k; i++)
        {
            result = result * (n - k + i) / i;
        }

        return result;
    }

    private (P2[] Left, P2[] Right) Casteljau(Rational t)
    {
        var w = (P2[])_p.Clone();
        var left = new P2[w.Length];
        var right = new P2[w.Length];
        for (int k = 0; k < w.Length; k++)
        {
            left[k] = w[0];
            right[w.Length - 1 - k] = w[w.Length - 1 - k];
            for (int i = 0; i + 1 < w.Length - k; i++)
            {
                w[i] = (Rational.One - t) * w[i] + t * w[i + 1];
            }
        }

        return (left, right);
    }
}

/// <summary>A polynomial piece of a B-spline curve.</summary>
/// <param name="Start">Parameter of the B-spline where the piece begins.</param>
/// <param name="End">Parameter where it ends.</param>
/// <param name="Curve">The piece as a Bézier curve over $[0, 1]$, $t = \text{Start} + s(\text{End} - \text{Start})$.</param>
public sealed record BezierPiece(Rational Start, Rational End, BezierCurve Curve);

/// <summary>
/// A plane B-spline curve of degree $p$ with rational control points $P_0, \dots, P_{n-1}$ and rational knots
/// $u_0 \le \dots \le u_{n+p}$, defined on $[u_p, u_n]$.
/// </summary>
public sealed class BSplineCurve
{
    private readonly P2[] _p;
    private readonly Rational[] _u;

    /// <summary>Creates the curve.</summary>
    /// <exception cref="ArgumentException">
    /// The counts do not match ($n \ge p+1$ control points, $n + p + 1$ knots), the knots decrease, a knot occurs more than
    /// $p + 1$ times or $u_p = u_n$.
    /// </exception>
    public BSplineCurve(int degree, IReadOnlyList<Point> controlPoints, IReadOnlyList<Rational> knots)
        : this(degree, Exact2D.From(controlPoints, nameof(controlPoints)), [.. knots ?? throw new ArgumentNullException(nameof(knots))])
    {
    }

    private BSplineCurve(int degree, P2[] p, Rational[] u)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(degree);
        if (p.Length < degree + 1 || u.Length != p.Length + degree + 1)
        {
            throw new ArgumentException("Degree p needs n >= p + 1 control points and n + p + 1 knots.", nameof(u));
        }

        for (int i = 0; i + 1 < u.Length; i++)
        {
            if (u[i] > u[i + 1] || (i + degree + 1 < u.Length && u[i] == u[i + degree + 1]))
            {
                throw new ArgumentException("Knots must be non-decreasing with multiplicity at most p + 1.", nameof(u));
            }
        }

        if (u[degree] >= u[p.Length])
        {
            throw new ArgumentException("The parameter interval is empty.", nameof(u));
        }

        Degree = degree;
        _p = p;
        _u = u;
    }

    /// <summary>The degree $p$.</summary>
    public int Degree { get; }

    /// <summary>The control points.</summary>
    public IReadOnlyList<Point> ControlPoints => Exact2D.To(_p);

    /// <summary>The knots.</summary>
    public IReadOnlyList<Rational> Knots => _u;

    /// <summary>The point at $t \in [u_p, u_n]$ by de Boor's algorithm, $O(p^2 + n)$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$t$ is outside the parameter interval.</exception>
    public Point Evaluate(Rational t)
    {
        if (t < _u[Degree] || t > _u[_p.Length])
        {
            throw new ArgumentOutOfRangeException(nameof(t), "The parameter is outside the interval of the curve.");
        }

        return Exact2D.To(Blossom(Span(t), _ => t));
    }

    /// <summary>Boehm's knot insertion: the same curve with one more knot $t \in [u_p, u_n)$ and one more control point.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$t$ is outside $[u_p, u_n)$.</exception>
    /// <exception cref="ArgumentException">The knot already occurs $p + 1$ times.</exception>
    public BSplineCurve InsertKnot(Rational t)
    {
        if (t < _u[Degree] || t >= _u[_p.Length])
        {
            throw new ArgumentOutOfRangeException(nameof(t), "A knot is inserted into [u_p, u_n).");
        }

        int k = Span(t);
        var q = new P2[_p.Length + 1];
        for (int i = 0; i < q.Length; i++)
        {
            if (i <= k - Degree)
            {
                q[i] = _p[i];
            }
            else if (i > k)
            {
                q[i] = _p[i - 1];
            }
            else
            {
                var a = (t - _u[i]) / (_u[i + Degree] - _u[i]);
                q[i] = (Rational.One - a) * _p[i - 1] + a * _p[i];
            }
        }

        Rational[] knots = [.. _u[..(k + 1)], t, .. _u[(k + 1)..]];
        return new BSplineCurve(Degree, q, knots);
    }

    /// <summary>
    /// The polynomial pieces on the non-empty knot intervals in $[u_p, u_n]$; the control points of $[a, b]$ are the blossom
    /// values $f(a, \dots, a, b, \dots, b)$.
    /// </summary>
    public IReadOnlyList<BezierPiece> ToBezierPieces()
    {
        var pieces = new List<BezierPiece>();
        for (int k = Degree; k < _p.Length; k++)
        {
            Rational a = _u[k], b = _u[k + 1];
            if (a == b)
            {
                continue;
            }

            var control = new P2[Degree + 1];
            for (int j = 0; j <= Degree; j++)
            {
                int copies = Degree - j;
                control[j] = Blossom(k, r => r <= copies ? a : b);
            }

            pieces.Add(new BezierPiece(a, b, new BezierCurve(control)));
        }

        return pieces;
    }

    /// <summary>The index $k$ of the non-empty knot interval $[u_k, u_{k+1})$ containing $t$ (the last one for $t = u_n$).</summary>
    private int Span(Rational t)
    {
        int k = _p.Length - 1;
        while (k > Degree && (_u[k] > t || _u[k] == _u[k + 1]))
        {
            k--;
        }

        return k;
    }

    /// <summary>de Boor's scheme on interval <paramref name="k"/> with its own argument at every level.</summary>
    private P2 Blossom(int k, Func<int, Rational> argument)
    {
        var d = new P2[Degree + 1];
        Array.Copy(_p, k - Degree, d, 0, d.Length);
        for (int r = 1; r <= Degree; r++)
        {
            var t = argument(r);
            for (int j = Degree; j >= r; j--)
            {
                var low = _u[j + k - Degree];
                var a = (t - low) / (_u[j + 1 + k - r] - low);
                d[j] = (Rational.One - a) * d[j - 1] + a * d[j];
            }
        }

        return d[Degree];
    }
}
