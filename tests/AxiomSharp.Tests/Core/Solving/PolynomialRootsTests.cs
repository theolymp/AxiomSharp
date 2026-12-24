#nullable enable

using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Factorisation over Q and roots with guaranteed error bounds; expected values are derived in the comments.</summary>
public class PolynomialRootsTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static Expression N(long n) => Expression.Constant(new Rational(n));
    private static Rational R(long p, long q = 1) => new(p, q);
    private static Rational[] P(params long[] ascending) => [.. ascending.Select(c => new Rational(c))];

    private static string Show(Factored<Polynomial<Rational>, Rational> f) =>
        string.Join(" * ", f.Factors.Select(x => $"({string.Join(",", x.Factor.Coefficients)})^{x.Multiplicity}"));

    private static void AssertFactors(Factored<Polynomial<Rational>, Rational> f, params (long[] Coefficients, int Multiplicity)[] expected)
    {
        Assert.Equal(expected.Length, f.Factors.Count);
        foreach (var (c, m) in expected)
        {
            Assert.Contains(f.Factors, x => x.Multiplicity == m && x.Factor.Coefficients.SequenceEqual(c.Select(v => new Rational(v))));
        }

        Assert.True(f.IsComplete, Show(f));
    }

    /// <summary>$p(z)$ for a rational complex $z$ (exact).</summary>
    private static ComplexOf<Rational> Eval(Rational[] p, ComplexOf<Rational> z)
    {
        ComplexOf<Rational> r = ComplexOf<Rational>.Zero;
        for (int k = p.Length - 1; k >= 0; k--)
        {
            r = r * z + new ComplexOf<Rational>(p[k]);
        }

        return r;
    }

    [Fact]
    public void Factor_SplitsOffNonPrimitiveCandidatesBeforeSearchingOn()
    {
        // (x + 1)(4x^2 + 5x - 5)(3x^2 + x + 1)(x^4 + 6x^3 - 6x^2 + 6x + 6): the search finds the second factor as
        // 12x^2 + 15x - 15 (scaled by the leading coefficient 12); dividing by it must not lose the factor 3x^2 + x + 1
        var f = PolynomialRoots.Factor(P(-30, -60, -36, 42, 265, 139, -42, 127, 103, 12));
        var expected = new[]
        {
            new[] { R(1), R(1) },
            new[] { R(-5, 4), R(5, 4), R(1) },
            new[] { R(1, 3), R(1, 3), R(1) },
            new[] { R(6), R(6), R(-6), R(6), R(1) },
        };
        Assert.Equal(expected.Length, f.Factors.Count);
        Assert.All(expected, c => Assert.Contains(f.Factors, x => x.Factor.Coefficients.SequenceEqual(c)));
        Assert.True(f.IsComplete, Show(f));
    }

    [Fact]
    public void Factor_CyclotomicPolynomials()
    {
        // x^6 - 1 = (x^3 - 1)(x^3 + 1) = (x - 1)(x^2 + x + 1)(x + 1)(x^2 - x + 1)
        AssertFactors(PolynomialRoots.Factor(P(-1, 0, 0, 0, 0, 0, 1)),
            ([-1, 1], 1), ([1, 1], 1), ([1, 1, 1], 1), ([1, -1, 1], 1));

        // x^8 - 1 = (x - 1)(x + 1)(x^2 + 1)(x^4 + 1); x^4 + 1 has no rational root and no quadratic factor over Q
        // (its roots are the primitive 8th roots of unity, a product of two of them is never real and rational
        // except for conjugate pairs, which give x^2 -+ sqrt2 x + 1)
        AssertFactors(PolynomialRoots.Factor(P(-1, 0, 0, 0, 0, 0, 0, 0, 1)),
            ([-1, 1], 1), ([1, 1], 1), ([1, 0, 1], 1), ([1, 0, 0, 0, 1], 1));

        // x^5 - 1 = (x - 1)(x^4 + x^3 + x^2 + x + 1), the second factor is irreducible (cyclotomic)
        AssertFactors(PolynomialRoots.Factor(P(-1, 0, 0, 0, 0, 1)), ([-1, 1], 1), ([1, 1, 1, 1, 1], 1));
    }

    [Fact]
    public void Factor_SophieGermainIdentity_FindsQuadraticFactorsWithoutRealRoots()
    {
        // x^4 + 4 = (x^2 + 2)^2 - (2x)^2 = (x^2 - 2x + 2)(x^2 + 2x + 2)
        AssertFactors(PolynomialRoots.Factor(P(4, 0, 0, 0, 1)), ([2, -2, 1], 1), ([2, 2, 1], 1));
    }

    [Fact]
    public void Factor_TwoIrreducibleCubics_AndMultiplicities()
    {
        // (x^3 - 2)(x^3 - x - 1)(x + 1)^2 (x^2 - 2)^3, multiplied out by the polynomial class itself is not independent,
        // so the product is built from the expression and its coefficients are read back.
        var e = ((Expression.Pow(X, N(3)) - 2) * (Expression.Pow(X, N(3)) - X - 1) * Expression.Pow(X + 1, N(2))
                 * Expression.Pow(X * X - 2, N(3))).Expand();
        var f = PolynomialRoots.Factor(e, "x");
        // x^3 - 2 and x^3 - x - 1 have no rational roots (candidates +-1, +-2 fail), so they are irreducible;
        // x^2 - 2 likewise (sqrt 2 is irrational)
        AssertFactors(f, ([1, 1], 2), ([-2, 0, 1], 3), ([-2, 0, 0, 1], 1), ([-1, -1, 0, 1], 1));
        Assert.Equal(R(1), f.Unit);
    }

    [Fact]
    public void Factor_NonMonicAndRationalCoefficients()
    {
        // 6x^4 - 5x^3 - 5x^2 + 5x - 1 = (2x - 1)(3x - 1)(x^2 - 1)... check: (2x-1)(3x-1) = 6x^2 - 5x + 1,
        // (6x^2 - 5x + 1)(x^2 - 1) = 6x^4 - 5x^3 + x^2 - 6x^2 + 5x - 1 = 6x^4 - 5x^3 - 5x^2 + 5x - 1
        var f = PolynomialRoots.Factor(P(-1, 5, -5, -5, 6));
        Assert.Equal(R(6), f.Unit);
        Assert.Equal(4, f.Factors.Count);
        Assert.All(f.Factors, x => Assert.Equal(1, x.Degree));
        var roots = f.Factors.Select(x => -x.Factor.Coefficients[0]).OrderBy(r => r).ToArray();
        Assert.Equal(new[] { R(-1), R(1, 3), R(1, 2), R(1) }, roots);
        Assert.Equal(P(-1, 5, -5, -5, 6), f.Expand().Coefficients.ToArray());
    }

    [Fact]
    public void Factor_DegreeSixIntoTwoQuadraticsTimesQuadratic_WithIrrationalRoots()
    {
        // (x^2 - 3)(x^2 + x + 1)(x^2 - 5x + 3): all three quadratics have non-square discriminants (12, -3, 13)
        var e = ((X * X - 3) * (X * X + X + 1) * (X * X - 5 * X + 3)).Expand();
        AssertFactors(PolynomialRoots.Factor(e, "x"), ([-3, 0, 1], 1), ([1, 1, 1], 1), ([3, -5, 1], 1));
    }

    [Fact]
    public void Roots_Quintic_HaveGuaranteedBounds()
    {
        // x^5 - x - 1 is irreducible over Q (it is irreducible modulo 5: x^5 - x - 1 is an Artin-Schreier polynomial
        // without root in F_5). p' = 5x^4 - 1 has two real zeros +-5^(-1/4); p(-5^(-1/4)) < 0, so there is exactly one
        // real root, near 1.1673 (p(1.1673) < 0 < p(1.1674)).
        var p = P(-1, -1, 0, 0, 0, 1);
        var ctx = EvaluationContext.Empty.WithDigits(30);
        var roots = PolynomialRoots.Roots(p, ctx);
        Assert.Equal(5, roots.Length);
        Assert.All(roots, r => Assert.False(r.IsExact));
        Assert.All(roots, r => Assert.True(r.ErrorBound <= new Rational(BigInteger.One, BigInteger.Pow(10, 30))));
        var real = Assert.Single(roots, r => r.IsReal);
        // independent check of the real root: sign change of p across the disk
        var lo = real.Real - real.ErrorBound - new Rational(BigInteger.One, BigInteger.Pow(10, 40));
        var hi = real.Real + real.ErrorBound + new Rational(BigInteger.One, BigInteger.Pow(10, 40));
        Assert.True(Eval(p, new ComplexOf<Rational>(lo)).Re.IsNegative && Eval(p, new ComplexOf<Rational>(hi)).Re.IsPositive);
        Assert.True(real.Real > R(11673, 10000) && real.Real < R(11674, 10000));
        // the complex roots come in conjugate pairs and nearly vanish
        var complex = roots.Where(r => !r.IsReal).ToList();
        Assert.Equal(4, complex.Count);
        foreach (var z in complex)
        {
            Assert.Contains(complex, w => w.Real == z.Real && w.Imaginary == -z.Imaginary);
            var v = Eval(p, z.Approximation);
            Assert.True(Rational.Abs(v.Re) + Rational.Abs(v.Im) < new Rational(BigInteger.One, BigInteger.Pow(10, 25)));
        }
        // Vieta: the sum of the roots is -a_4 = 0, within the sum of the error bounds
        var sumRe = roots.Aggregate(Rational.Zero, (s, r) => s + r.Real);
        Assert.True(Rational.Abs(sumRe) <= roots.Aggregate(Rational.Zero, (s, r) => s + r.ErrorBound));
    }

    [Fact]
    public void Roots_FifthRootsOfUnity_MatchCosines()
    {
        // x^5 - 1: 1 exactly, the other four are cos(2 pi k/5) +- i sin(2 pi k/5), k = 1, 2, approximated with bound 1e-25
        var ctx = EvaluationContext.Empty.WithDigits(25);
        var roots = PolynomialRoots.Roots(P(-1, 0, 0, 0, 0, 1), ctx);
        Assert.Equal(5, roots.Length);
        var one = Assert.Single(roots, r => r.IsExact);
        Assert.Equal(AlgebraicNumber.One, one.Exact);
        var pi = RationalMath.Pi(40);
        foreach (var k in new[] { 1, 2 })
        {
            var (s, c) = RationalMath.SinCos(2 * pi * k / 5, 40);
            Assert.Contains(roots, r => Rational.Abs(r.Real - c) + Rational.Abs(r.Imaginary - s) <= 2 * r.ErrorBound + new Rational(1, BigInteger.Pow(10, 35)));
            Assert.Contains(roots, r => Rational.Abs(r.Real - c) + Rational.Abs(r.Imaginary + s) <= 2 * r.ErrorBound + new Rational(1, BigInteger.Pow(10, 35)));
        }
    }

    [Fact]
    public void ExactRoots_InBiquadraticFields()
    {
        // x^4 - 2x^2 + 9 = (x^2 - 2 sqrt2 x + 3)(x^2 + 2 sqrt2 x + 3): roots +-sqrt2 +- i (check: (sqrt2 + i)^2 = 1 + 2 sqrt2 i,
        // (1 + 2 sqrt2 i)^2 = 1 - 8 + 4 sqrt2 i = -7 + 4 sqrt2 i, so x^4 - 2x^2 + 9 = -7 + 4 sqrt2 i - 2 - 4 sqrt2 i + 9 = 0)
        Assert.True(PolynomialRoots.TryExactRoots(P(9, 0, -2, 0, 1), out var roots));
        Assert.Equal(4, roots.Length);
        foreach (var (sr, si) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
        {
            Assert.Contains(roots, r => r.Root == new AlgebraicNumber(0, sr, si, 0, 2) && r.Multiplicity == 1);
        }

        // (x^2 + 1)^2 (x - 3): i and -i twice, 3 once
        Assert.True(PolynomialRoots.TryExactRoots(P(-3, 1, -6, 2, -3, 1), out var r2));
        // (x^2+1)^2 = x^4 + 2x^2 + 1; times (x - 3): x^5 - 3x^4 + 2x^3 - 6x^2 + x - 3
        Assert.Contains(r2, r => r.Root == AlgebraicNumber.I && r.Multiplicity == 2);
        Assert.Contains(r2, r => r.Root == -AlgebraicNumber.I && r.Multiplicity == 2);
        Assert.Contains(r2, r => r.Root == AlgebraicNumber.Of(3) && r.Multiplicity == 1);

        // x^3 - 2 has the real root 2^(1/3), which lies in no quadratic field
        Assert.False(PolynomialRoots.TryExactRoots(P(-2, 0, 0, 1), out _));
    }

    [Fact]
    public void AlgebraicNumber_FieldArithmetic()
    {
        // (1 + sqrt2)(1 - sqrt2) = 1 - 2 = -1, and 1/(1 + sqrt2) = sqrt2 - 1
        var a = new AlgebraicNumber(1, 1, 0, 0, 2);
        Assert.Equal(AlgebraicNumber.Of(-1), a * a.FlipSurd());
        Assert.Equal(new AlgebraicNumber(-1, 1, 0, 0, 2), a.Reciprocal());
        // i^2 = -1 and |3 + 4i|^2 = 25
        Assert.Equal(AlgebraicNumber.Of(-1), AlgebraicNumber.I * AlgebraicNumber.I);
        Assert.Equal(AlgebraicNumber.Of(25), AlgebraicNumber.Gaussian(3, 4).AbsSquared);
        // 1 + sqrt2 > 2 because 1 + 1.414... = 2.414...
        Assert.Equal(1, AlgebraicNumber.CompareReal(a, 2));
        Assert.Equal(@"1 + \sqrt{2}", a.ToLatex());
    }

    [Fact]
    public void EquationSolver_DegreeFive_FactorsAndKeepsRootOf()
    {
        // x^5 - x - 1 = 0 is irreducible: five exact RootOf values
        var quintic = new EquationSolver().Solve(Expression.Pow(X, N(5)) - X - 1, "x");
        Assert.Equal(5, quintic.Solutions.Length);
        Assert.True(quintic.IsExact);
        Assert.All(quintic.Solutions, s => Assert.IsType<RootOfExpression>(s));

        // x^6 - 1 = 0 factors over Q into linear and quadratic factors: all six roots are exact
        var sextic = new EquationSolver().Solve(Expression.Pow(X, N(6)) - 1, "x");
        Assert.Equal(6, sextic.Solutions.Length);
        Assert.True(sextic.IsExact);

        // (x^2 - 2)(x^5 - x - 1): exact +-sqrt2 plus five RootOf values
        var mixed = new EquationSolver().Solve(((X * X - 2) * (Expression.Pow(X, N(5)) - X - 1)).Expand(), "x");
        Assert.Equal(7, mixed.Solutions.Length);
        Assert.True(mixed.IsExact);
        var two = mixed.Solutions.Select(s => s.GetVariables().Count == 0 ? s.Evaluate(EvaluationContext.Empty.WithDigits(30)) : (Rational?)null)
            .Where(v => v is { } r && Rational.Abs(r * r - 2) < new Rational(1, BigInteger.Pow(10, 20))).Count();
        Assert.Equal(2, two);
    }
}
