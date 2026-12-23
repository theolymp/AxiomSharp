using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Rational functions with coefficients in a quadratic field $\mathbb{Q}(\sqrt d)$, $d \gt 0$ not a square: $F = P/Q$ is
/// rationalised with the conjugate denominator, $F = \frac{P\bar Q}{Q\bar Q}$, where $Q\bar Q = Q_0^2 - dQ_1^2 \in \mathbb{Q}[s]$ for
/// $Q = Q_0 + \sqrt d\,Q_1$. Splitting the numerator gives $F = R_1 + \sqrt d\,R_2$ with rational functions $R_1$, $R_2$ over
/// $\mathbb{Q}$, so every linear operation (inverse Laplace and Z-transform) reduces to rational coefficients.
/// </summary>
internal static class QuadraticFieldFunctions
{
    /// <summary>$A + \alpha B$ with $\alpha = \sqrt d$.</summary>
    private readonly record struct QPoly(Polynomial<Rational> A, Polynomial<Rational> B)
    {
        public static QPoly Rational(Polynomial<Rational> a) => new(a, Polynomial.Of());
        public QPoly Add(QPoly o) => new(A + o.A, B + o.B);
        public QPoly Sub(QPoly o) => new(A - o.A, B - o.B);
        public QPoly Mul(QPoly o, Rational d) => new(A * o.A + d * (B * o.B), A * o.B + B * o.A);
        public bool IsZero => A.IsZero && B.IsZero;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static bool TrySplit(Expression f, VariableExpression x, out Polynomial<Rational> first, out Polynomial<Rational> second, out Polynomial<Rational> denominator, out Expression radical)
        => TrySplit(f, x.Name, out first, out second, out denominator, out radical);

    /// <summary>
    /// Writes <paramref name="f"/> as $R_1 + \sqrt d\,R_2$ (common denominator <c>Den</c>) when it is a rational function in
    /// <paramref name="x"/> whose coefficients involve one square root $\sqrt d$ (and rational multiples $\sqrt{r^2d}$ of it).
    /// </summary>
    public static bool TrySplit(Expression f, string x, out Polynomial<Rational> first, out Polynomial<Rational> second,
        out Polynomial<Rational> denominator, out Expression radical)
    {
        first = second = Polynomial.Of();
        denominator = Polynomial.Of(1);
        radical = Expression.Constant(Rational.One);
        if (FindRadicand(f) is not { } d)
        {
            return false;
        }

        var parsed = Parse(f, x, d);
        if (parsed is not { } p || p.Den.IsZero)
        {
            return false;
        }

        var (n, q) = (p.Num, p.Den);
        var norm = q.A * q.A - d * (q.B * q.B);
        if (norm.IsZero)
        {
            return false;
        }

        first = n.A * q.A - d * (n.B * q.B);
        second = n.B * q.A - n.A * q.B;
        denominator = norm;
        radical = Expression.Sqrt(Expression.Constant(d));
        Steps.AddFormula("Rationalise with the conjugate denominator",
            $"F = \\frac{{P\\bar Q}}{{Q\\bar Q}} = R_1 + \\sqrt{{{LatexFormatter.Format(d)}}}\\,R_2,\\quad Q\\bar Q = {norm.ToExpression(Expression.Variable(x)).ToLatex()}",
            "quadratic field");
        return true;
    }

    private static Rational? FindRadicand(Expression e)
    {
        if (e is PowerExpression { Left: ConstantExpression { Value: var c }, Right: ConstantExpression { Value: var h } }
            && h == new Rational(1, 2) && c.IsPositive && !PolynomialRoots.IsSquare(c, out _))
        {
            return SquareFreePart(c);
        }

        foreach (var child in e.GetChildren())
        {
            if (FindRadicand(child) is { } d)
            {
                return d;
            }
        }

        return null;
    }

    /// <summary>The square-free integer $d$ with $c = r^2d$ ($r$ rational).</summary>
    private static Rational SquareFreePart(Rational c)
    {
        var n = c.Numerator * c.Denominator;   // c = n / den², same square class
        BigInteger d = 1;
        for (BigInteger p = 2; p * p <= n && p < 1_000_000; p++)
        {
            int k = 0;
            while ((n % p).IsZero) { n /= p; k++; }
            if (k % 2 == 1)
            {
                d *= p;
            }
        }
        return new Rational(d * n);
    }

    private static (QPoly Num, QPoly Den)? Parse(Expression e, string x, Rational d)
    {
        var one = QPoly.Rational(Polynomial.Of(1));
        switch (e)
        {
            case ConstantExpression c: return (QPoly.Rational(Polynomial.Of(c.Value)), one);
            case VariableExpression v: return v.Name == x ? (QPoly.Rational(Polynomial.X), one) : null;
            case PowerExpression { Left: ConstantExpression { Value: var c }, Right: ConstantExpression { Value: var h } } when h == new Rational(1, 2):
                if (PolynomialRoots.IsSquare(c, out var root))
                {
                    return (QPoly.Rational(Polynomial.Of(root)), one);
                }

                if (!PolynomialRoots.IsSquare(c / d, out var multiple))
                {
                    return null;
                }

                return (new QPoly(Polynomial.Of(), Polynomial.Of(multiple)), one);
            case NegateExpression n:
                return Parse(n.Operand, x, d) is { } o ? (new QPoly(-o.Num.A, -o.Num.B), o.Den) : null;
            case AddExpression a when Parse(a.Left, x, d) is { } l && Parse(a.Right, x, d) is { } r:
                return (l.Num.Mul(r.Den, d).Add(r.Num.Mul(l.Den, d)), l.Den.Mul(r.Den, d));
            case SubtractExpression s when Parse(s.Left, x, d) is { } l && Parse(s.Right, x, d) is { } r:
                return (l.Num.Mul(r.Den, d).Sub(r.Num.Mul(l.Den, d)), l.Den.Mul(r.Den, d));
            case MultiplyExpression m when Parse(m.Left, x, d) is { } l && Parse(m.Right, x, d) is { } r:
                return (l.Num.Mul(r.Num, d), l.Den.Mul(r.Den, d));
            case DivideExpression q when Parse(q.Left, x, d) is { } l && Parse(q.Right, x, d) is { } r:
                if (r.Num.IsZero)
                {
                    return null;
                }

                return (l.Num.Mul(r.Den, d), l.Den.Mul(r.Num, d));
            case PowerExpression { Right: ConstantExpression { Value: var k } } p when k.IsInteger && BigInteger.Abs(k.Numerator) <= 32:
                {
                    if (Parse(p.Left, x, d) is not { } b)
                    {
                        return null;
                    }

                    int n = (int)BigInteger.Abs(k.Numerator);
                    var (num, den) = (one, one);
                    for (int i = 0; i < n; i++) { num = num.Mul(b.Num, d); den = den.Mul(b.Den, d); }
                    if (k.IsNegative) { if (b.Num.IsZero) { return null; } (num, den) = (den, num); }
                    return (num, den);
                }
            default: return null;
        }
    }
}
