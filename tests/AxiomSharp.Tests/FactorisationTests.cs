using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Tests;

/// <summary>
/// Factorisation over Q of higher degree. The expected degrees come from theory: cyclotomic polynomials and
/// Swinnerton-Dyer polynomials are irreducible, Eisenstein's criterion gives irreducible factors by construction, and the
/// roots 2 cos(k pi / (n + 1)) of the path graph on n vertices group by the order m of exp(i k pi / (n + 1)), each group
/// having a minimal polynomial of degree phi(m) / 2.
/// </summary>
public class FactorisationTests
{
    private static Polynomial<Rational> P(params long[] ascending) => Polynomial.Of(ascending.Select(c => (Rational)c).ToArray());

    private static Factored<Polynomial<Rational>, Rational> Checked(Polynomial<Rational> p)
    {
        var f = PolynomialRoots.Factor(p.Coefficients);
        Assert.True(f.IsComplete);
        var product = Polynomial.Of(f.Unit);
        foreach (var factor in f.Factors)
        {
            for (int i = 0; i < factor.Multiplicity; i++)
            {
                product *= factor.Factor;
            }
        }

        Assert.Equal(p, product);
        return f;
    }

    private static int[] Degrees(Factored<Polynomial<Rational>, Rational> f) => [.. f.Factors.Select(x => x.Degree).Order()];

    private static Polynomial<Rational> PathGraph(int n)
    {
        var (a, b) = (P(1), P(0, 1));
        for (int i = 1; i < n; i++)
        {
            (a, b) = (b, b * P(0, 1) - a);
        }

        return b;
    }

    [Theory]
    [InlineData(10)]
    [InlineData(24)]
    [InlineData(30)]
    [InlineData(41)]
    [InlineData(60)]
    public void PathGraphFactorsByTheOrderOfTheRootsOfUnity(int n)
    {
        int period = 2 * (n + 1);
        var expected = Enumerable.Range(3, period - 2).Where(m => period % m == 0)
            .Select(m => Enumerable.Range(1, m - 1).Count(k => Gcd(k, m) == 1) / 2).Order().ToArray();
        Assert.Equal(expected, Degrees(Checked(PathGraph(n))));

        static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
    }

    [Theory]
    [InlineData(30, 8)]
    [InlineData(60, 12)]
    public void PowersMinusOneSplitIntoOneCyclotomicFactorPerDivisor(int n, int divisors)
    {
        var c = new long[n + 1];
        (c[0], c[n]) = (-1, 1);
        var f = Checked(P(c));
        Assert.Equal(divisors, f.Factors.Count());
        Assert.Equal(n, Degrees(f).Sum());
    }

    // minimal polynomials of sqrt 2 + sqrt 3 + sqrt 5 (+ sqrt 7): many factors modulo every prime
    [Fact]
    public void SwinnertonDyerPolynomialsAreIrreducible()
    {
        Assert.Equal([8], Degrees(Checked(P(576, 0, -960, 0, 352, 0, -40, 0, 1))));
        Assert.Equal([16], Degrees(Checked(P(46225, 0, -5596840, 0, 13950764, 0, -7453176, 0, 1513334, 0, -141912, 0, 6476, 0, -136, 0, 1))));
    }

    // x^d + 2 (x^(d-1) + ...) + 2 with an odd constant factor is Eisenstein at 2
    [Fact]
    public void ProductsOfEisensteinPolynomialsComeApartAgain()
    {
        var a = P(2, 4, 0, 6, 1);
        var b = P(6, 0, 2, 0, 0, 0, 0, 1);
        var c = P(-10, 8, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1);
        var f = Checked(a * a * a * b * c * c);
        Assert.Equal([(4, 3), (7, 1), (13, 2)], f.Factors.Select(x => (x.Degree, x.Multiplicity)).OrderBy(x => x.Degree));
    }

    [Fact]
    public void LargeNonMonicAndRationalCoefficients()
    {
        var a = P(1_000_000_000_000_037, 0, 0, 3);     // 3x^3 + N: N / 3 is no cube
        var b = P(5, -999_999_999_999_989, 7);         // discriminant is no square
        var f = Checked(a * b * Polynomial.Of(new Rational(3, 14)));
        Assert.Equal([2, 3], Degrees(f));
        Assert.Equal(new Rational(9, 2), f.Unit);
    }

    [Fact]
    public void ConstantAndLinearCases()
    {
        Assert.Empty(Checked(P(7)).Factors);
        Assert.Equal([1], Degrees(Checked(P(3, 2))));
        Assert.Throws<ArgumentException>(() => PolynomialRoots.Factor([]));
    }

    [Fact]
    public void WorkLimitAndCancellationReachTheModularSearch()
    {
        var p = PathGraph(60);
        var x = Expression.Variable("x");
        Expression e = p.Coefficients.Select((c, k) => (Expression)Expression.Constant(c) * Expression.Pow(x, k)).Aggregate((s, t) => s + t);
        var problem = new Problem().Equation(e).Find(VariableList.Of(x));
        var stopped = problem.Solve(new SolverOptions { WorkLimit = 5 });
        Assert.NotNull(stopped.Limit);
        Assert.NotEqual(SolutionStatus.Complete, stopped.Status);
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => { problem.Solve(new SolverOptions(), source.Token); });
    }
}
