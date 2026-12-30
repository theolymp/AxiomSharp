using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

using Poly = Polynomial<AlgebraicNumber>;

/// <summary>
/// A rational function $P/Q$ with coefficients in one field $\mathbb{Q}(\sqrt d, i)$ (the variable <c>i</c> is the imaginary unit,
/// $\sqrt r$ of a rational $r$ a surd), in lowest terms. The roots of $Q$ are found through its norm: the product of $Q$ with its
/// conjugates under $\sqrt d \mapsto -\sqrt d$ and $i \mapsto -i$ has rational coefficients; for every irreducible rational factor $R$
/// of it, $\gcd(Q, R)$ holds the roots of $Q$ that belong to $R$.
/// </summary>
internal sealed class AlgebraicRationalFunction
{
    private AlgebraicRationalFunction(Poly num, Poly den) => (Num, Den) = (num, den);

    public Poly Num { get; }

    public Poly Den { get; }

    /// <summary>The function, or <c>null</c> if it is not rational in <paramref name="x"/> with coefficients in such a field.</summary>
    public static AlgebraicRationalFunction? TryParse(Expression e, string x)
    {
        try
        {
            if (Parse(e, x) is not var (n, d) || d.IsZero)
            {
                return null;
            }

            var g = PolyMath.Gcd(n, d);
            if (g.Degree >= 1)
            {
                (n, d) = (n.DivRem(g).Quotient, d.DivRem(g).Quotient);
            }

            var lead = Polynomial.Of(d.LeadingCoefficient.Reciprocal());
            return new(n * lead, d * lead);
        }
        catch (InvalidOperationException)   // two different surds
        {
            return null;
        }
    }

    /// <summary>All roots of the denominator with multiplicities.</summary>
    /// <exception cref="NotSupportedException">A root does not lie in one field $\mathbb{Q}(\sqrt d, i)$ with the coefficients.</exception>
    public List<AlgebraicRoot> Roots()
    {
        const string Unsupported = "A pole does not lie in one field Q(√d, i) together with the coefficients of the function.";
        var result = new List<AlgebraicRoot>();
        if (Den.Degree < 1)
        {
            return result;
        }

        try
        {
            var simple = Den.DivRem(PolyMath.Gcd(Den, Den.Derivative())).Quotient;
            var flipped = Map(simple, c => c.FlipSurd());
            var norm = simple * flipped * Map(simple, c => c.Conjugate()) * Map(flipped, c => c.Conjugate());
            var rational = Polynomial.Of([.. norm.Coefficients.Select(c => c.A)]);
            var found = new List<AlgebraicNumber>();
            foreach (var factor in PolynomialRoots.Factor(rational.Coefficients).Factors)
            {
                var r = Polynomial.Of<AlgebraicNumber>([.. factor.Factor.Coefficients.Select(AlgebraicNumber.Of)]);
                var g = PolyMath.Gcd(simple, r);
                if (g.Degree == 1)
                {
                    found.Add(-g[0] / g[1]);
                }
                else if (g.Degree > 1)
                {
                    var roots = AlgebraicRoots.Of(factor.Factor) ?? throw new NotSupportedException(Unsupported);
                    found.AddRange(roots.Select(z => z.Value).Where(z => Value(g, z).IsZero));
                }
            }

            var rest = Den;
            foreach (var z in found.Distinct())
            {
                int m = 0;
                var linear = Polynomial.Of(-z, AlgebraicNumber.One);
                while (rest.Degree >= 1 && rest.DivRem(linear) is var (q, remainder) && remainder.IsZero)
                {
                    (rest, m) = (q, m + 1);
                }

                result.Add(new AlgebraicRoot(z, m));
            }

            return rest.Degree == 0 ? result : throw new NotSupportedException(Unsupported);
        }
        catch (InvalidOperationException e)
        {
            throw new NotSupportedException(Unsupported, e);
        }
    }

    private static Poly Map(Poly p, Func<AlgebraicNumber, AlgebraicNumber> f) => Polynomial.Of<AlgebraicNumber>([.. p.Coefficients.Select(f)]);

    private static AlgebraicNumber Value(Poly p, AlgebraicNumber z)
    {
        var r = AlgebraicNumber.Zero;
        for (int k = p.Degree; k >= 0; k--)
        {
            r = r * z + p[k];
        }

        return r;
    }

    private static (Poly Num, Poly Den)? Parse(Expression e, string x)
    {
        static (Poly, Poly) Whole(AlgebraicNumber c) => (Polynomial.Of(c), Polynomial.Of(AlgebraicNumber.One));
        switch (e)
        {
            case ConstantExpression c: return Whole(AlgebraicNumber.Of(c.Value));
            case VariableExpression v when v.Name == x: return (Polynomial.Of(AlgebraicNumber.Zero, AlgebraicNumber.One), Polynomial.Of(AlgebraicNumber.One));
            case VariableExpression { Name: "i" }: return Whole(AlgebraicNumber.I);
            case FunctionExpression { FunctionName: KnownFunctions.Sqrt } f when f.Argument.Simplify() is ConstantExpression { Value: var r }:
                return Surd(r) is { } surd ? Whole(surd) : null;
            case PowerExpression { Left: var b, Right: var k } when k.Simplify() is ConstantExpression { Value: var half } && half.Denominator == 2
                    && b.Simplify() is ConstantExpression { Value: var r }:
                return Surd(r) is { } root ? Power(Whole(root), half.Numerator) : null;
            case NegateExpression n: return Parse(n.Operand, x) is var (on, od) ? (Polynomial.Of(AlgebraicNumber.Of(-1)) * on, od) : null;
            case AddExpression a when Parse(a.Left, x) is var (ln, ld) && Parse(a.Right, x) is var (rn, rd):
                return (ln * rd + rn * ld, ld * rd);
            case SubtractExpression s when Parse(s.Left, x) is var (ln, ld) && Parse(s.Right, x) is var (rn, rd):
                return (ln * rd - rn * ld, ld * rd);
            case MultiplyExpression m when Parse(m.Left, x) is var (ln, ld) && Parse(m.Right, x) is var (rn, rd):
                return (ln * rn, ld * rd);
            case DivideExpression d when Parse(d.Left, x) is var (ln, ld) && Parse(d.Right, x) is var (rn, rd) && !rn.IsZero:
                return (ln * rd, ld * rn);
            case PowerExpression { Right: ConstantExpression { Value: var k } } p when k.IsInteger && BigInteger.Abs(k.Numerator) <= 64:
                return Parse(p.Left, x) is { } o ? Power(o, k.Numerator) : null;
            default: return null;
        }
    }

    private static (Poly, Poly)? Power((Poly Num, Poly Den) b, BigInteger k)
    {
        if (BigInteger.Abs(k) > 64 || (k.Sign < 0 && b.Num.IsZero))
        {
            return null;
        }

        var (num, den) = (Polynomial.Of(AlgebraicNumber.One), Polynomial.Of(AlgebraicNumber.One));
        for (int i = 0; i < (int)BigInteger.Abs(k); i++)
        {
            (num, den) = (num * (k.Sign < 0 ? b.Den : b.Num), den * (k.Sign < 0 ? b.Num : b.Den));
        }

        return (num, den);
    }

    // √(p/q) = √(pq)/q = (s/q)·√d with pq = s²d; square factors are taken out by trial division
    private static AlgebraicNumber? Surd(Rational r)
    {
        var (d, outside) = (BigInteger.Abs(r.Numerator * r.Denominator), BigInteger.One);
        for (BigInteger k = 2; k <= 1000 && k * k <= d; k++)
        {
            while (d % (k * k) == 0)
            {
                (d, outside) = (d / (k * k), outside * k);
            }
        }

        if (PolynomialRoots.IsSquare(new Rational(d), out var whole))
        {
            (d, outside) = (BigInteger.One, outside * whole.Numerator);
        }

        var factor = new Rational(outside, r.Denominator);
        var value = d == 1 ? AlgebraicNumber.Of(factor) : AlgebraicNumber.Make(Rational.Zero, factor, Rational.Zero, Rational.Zero, new Rational(d));
        return r.IsNegative ? AlgebraicNumber.I * value : value;
    }
}
