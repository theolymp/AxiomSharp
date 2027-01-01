using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Optimization;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>The mark of a number that is only known numerically survives algebra.</summary>
public class ApproximateMarkTests
{
    // the root of erf(x) = 1/2, about 0.4769362762044699
    private static ConstantExpression Root()
    {
        var y = Var.New();
        return (ConstantExpression)Fn.Erf(y).EqualTo(new Rational(1, 2)).Solve(y).Solution.Intervals[0].Lower!;
    }

    private static ConstantExpression Mark(Expression e)
    {
        var c = Assert.IsType<ConstantExpression>(e);
        Assert.True(c.IsApproximate, e.ToString());
        return c;
    }

    [Fact]
    public void ArithmeticWithAMarkedNumberGivesAMarkedNumber()
    {
        var a = Root();
        Assert.True(a.IsApproximate);
        foreach (var e in new[] { a + 1, a - 1, 2 * a, a / 3, -a, Expression.Pow(a, 2), a - a, 1 / a, (a + 1) * (a - 1) })
        {
            Mark(e.Simplify());
            Mark(e.Expand());
        }

        Assert.Equal((a.Value + 1).ToDouble(), Mark((a + 1).Simplify()).Value.ToDouble(), 1e-15);
    }

    [Fact]
    public void AnExactZeroFactorStaysExact()
    {
        var zero = Assert.IsType<ConstantExpression>((0 * Root()).Simplify());
        Assert.False(zero.IsApproximate);
        Assert.True(zero.IsZero);
    }

    [Fact]
    public void TheMarkSurvivesNextToVariablesAndFunctions()
    {
        var x = Var.New();
        var a = Root();
        foreach (var e in new[]
        {
            (a * x) + x, (x + a) * (x - a), Fn.Sin(a), Fn.Sqrt(4 * a), (x * a) / x, x.Substitute(x, a + 1), Fn.Exp(a * x),
        })
        {
            Assert.Contains("≈", e.Simplify().ToString());
            Assert.Contains("≈", e.Expand().ToString());
            Assert.Contains("\\approx", e.Simplify().ToLatex());
        }

        Assert.Contains("≈", (x + a).ToMathMl());
        Assert.Contains("approx", (x + a).ToTypst());
    }

    [Fact]
    public void NoCacheReplacesAMarkedNumberByItsExactTwinOrBack()
    {
        var x = Var.New();
        var marked = Root();
        var exact = Expression.Constant(marked.Value);
        Assert.Equal(exact, marked); // equality compares the values
        foreach (var (first, second) in new (Expression First, Expression Second)[] { (marked, exact), (exact, marked) })
        {
            ExpressionCache.ClearCache();
            var one = (x * first) + (first * x);
            var two = (x * second) + (second * x);
            Assert.Equal(ReferenceEquals(first, marked), one.Simplify().ToString().Contains('≈'));
            Assert.Equal(ReferenceEquals(second, marked), two.Simplify().ToString().Contains('≈'));
            Assert.Equal(ReferenceEquals(first, marked), Fn.Sin((x + 1) * first).Expand().ToString().Contains('≈'));
            Assert.Equal(ReferenceEquals(second, marked), Fn.Sin((x + 1) * second).Expand().ToString().Contains('≈'));
        }
    }

    [Fact]
    public void ExactAlgorithmsDoNotClaimExactnessForMarkedInput()
    {
        var x = Var.New();
        var a = Root();
        var polynomial = (x * x) - a;
        Assert.Throws<ArgumentException>(() => PolynomialRoots.Factor(polynomial, x));
        Assert.Throws<ArgumentException>(() => PolynomialRoots.Roots(polynomial, x));

        var solved = new EquationSolver().Solve(polynomial, x);
        Assert.False(solved.IsExact);
        Assert.Equal(2, solved.Solutions.Length);
        Assert.All(solved.Solutions, s => Mark(s));

        var above = InequalitySolver.Solve(x, InequalityKind.Greater, a, x);
        Assert.False(above.IsExact);
        Assert.StartsWith("(≈ ", above.ToString(), StringComparison.Ordinal);

        var found = CertifiedRoots.Find(polynomial, x);
        Assert.All(found.Roots, r => Assert.Null(r.Exact));
    }

    [Fact]
    public void ComplexNumericalRootsAreMarked()
    {
        var x = Var.New();
        var roots = new EquationSolver().Solve((x * x) + Root(), x);
        Assert.False(roots.IsExact);
    }
}
