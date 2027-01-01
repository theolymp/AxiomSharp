using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Tests;

/// <summary>Logarithms to base 2 and 10 in the solvers, cancelling factors 1/ln 2, and implied conditions.</summary>
public class LogarithmFindingTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static Rational Value(Expression e) => Assert.IsType<ConstantExpression>(e.Simplify()).Value;

    private static EquationSolver.SolutionResult Solve(Expression f) => new EquationSolver().Solve(f, X);

    // (1 - x)/x = 1 is the only zero of a logarithm of it, so x = 1/2 for every base
    [Fact]
    public void EveryBaseSolvesTheLogarithmOfAQuotient()
    {
        var u = (1 - X) / X;
        foreach (var f in new[] { Fn.Ln(u), Fn.Log(u, 2), Fn.Log2(u), Fn.Log10(u) })
        {
            Assert.Equal(Rational.Half, Value(Solve(f).Solutions.Single()));
        }

        // (1 - x)/x = 2
        Assert.Equal(new Rational(1, 3), Value(Solve(Fn.Log2(u) - 1).Solutions.Single()));
    }

    [Fact]
    public void FixedBasesHaveExactInverses()
    {
        Assert.Equal(new Rational(8), Value(Solve(Fn.Log2(X) - 3).Solutions.Single()));
        Assert.Equal(new Rational(100), Value(Solve(Fn.Log10(X) - 2).Solutions.Single()));
        // x (x - 2) = 8 and x (x - 3) = 10; the negative roots make an argument negative
        Assert.Equal(new Rational(4), Value(Solve(Fn.Log2(X) + Fn.Log2(X - 2) - 3).Solutions.Single()));
        Assert.Equal(new Rational(5), Value(Solve(Fn.Log10(X) + Fn.Log10(X - 3) - 1).Solutions.Single()));
    }

    [Fact]
    public void FixedBasesInInequalities()
    {
        // log2 x > 1 is x > 2, log10 x < 2 is 0 < x < 100
        Assert.Equal("(2, ∞)", InequalitySolver.Solve(Fn.Log2(X), InequalityKind.Greater, 1, X).Solution.ToString());
        Assert.Equal("(0, 100)", InequalitySolver.Solve(Fn.Log10(X), InequalityKind.Less, 2, X).Solution.ToString());
    }

    [Fact]
    public void FixedBasesAskForAPositiveArgument()
    {
        foreach (var f in new[] { Fn.Log2(X), Fn.Log10(X) })
        {
            var condition = Assert.Single(((Expression)f).DefinitionConditions(true));
            Assert.Equal((X > Expression.Constant(Rational.Zero)).ToString(), condition.Condition.ToString());
        }
    }

    // (5/6)/(ln 2/2) = (5/3)/ln 2, so each sum is 0
    [Fact]
    public void QuotientsThatDifferInNumbersCancel()
    {
        var ln2 = Fn.Ln(2);
        var half = Rational.Half;
        var c = new Rational(5, 6);
        Assert.True((-half * (c / (half * ln2)) - half * (-c / (half * ln2))).Simplify().IsZero);
        Assert.True((c / (half * ln2) + -c / (half * ln2)).Simplify().IsZero);
        Assert.True((1 / (2 * Fn.Ln(X)) - half * (1 / Fn.Ln(X))).Simplify().IsZero);
        // 1/ln 2 + 1/(2 ln 2) = (3/2)/ln 2
        var sum = (1 / ln2 + 1 / (2 * ln2)).Simplify();
        Assert.Equal((Expression.Constant(new Rational(3, 2)) * (1 / ln2)).ToString(), sum.ToString());
    }

    // I'(r) = (1 - 2p) log2((1 - q)/q) with q = P(Y = 1), zero exactly at q = 1/2, that is r = 1/2
    [Fact]
    public void EntropyOfTheSymmetricChannelOutputIsLargestAtOneHalf()
    {
        var p = new Rational(1, 12);
        var q = X * (1 - p) + (1 - X) * p;
        var c = Expression.Constant(1 - 2 * p);
        var minus = Expression.Constant(-(1 - 2 * p));
        var ln2 = Fn.Ln(2);
        // the derivative of -(q log2 q + (1 - q) log2(1 - q)) term by term, as the product rule leaves it
        var derivative = -(c * Fn.Log2(q) + q * (c / (q * ln2)) + minus * Fn.Log2(1 - q) + (1 - q) * (minus / ((1 - q) * ln2)));
        foreach (var f in new[] { derivative, derivative.Simplify() })
        {
            Assert.Equal(Rational.Half, Value(Solve(f).Solutions.Single()));
        }
    }

    // x > 0 implies x x > 0 and 2x > 0 is the same condition as x > 0
    [Fact]
    public void ImpliedConditionsOfAnIdentityAreDropped()
    {
        foreach (var f in new[] { Fn.Ln(X * X) - 2 * Fn.Ln(X), Fn.Log2(X * X) - 2 * Fn.Log2(X), Fn.Log10(2 * X) - Fn.Log10(X) - Fn.Log10(2) })
        {
            var result = Solve(f);
            Assert.Equal(SolutionMethod.Identity, result.Method);
            var condition = Assert.Single(result.Requirements).Condition;
            var holds = condition.ToIntervals(X)!;
            Assert.Equal((X > Expression.Constant(Rational.Zero)).ToIntervals(X)!.ToString(), holds.ToString());
        }
    }

    // x (3 - x) > 0 means 0 < x < 3 and implies both x > 0 and 3 - x > 0; neither of these two implies another one
    [Fact]
    public void TheStrongestConditionStays()
    {
        var result = Solve(Fn.Ln(X) + Fn.Ln(3 - X) - Fn.Ln(X * (3 - X)));
        Assert.Equal(SolutionMethod.Identity, result.Method);
        var condition = Assert.Single(result.Requirements).Condition;
        Assert.Equal("(0, 3)", condition.ToIntervals(X)!.ToString());
    }
}
