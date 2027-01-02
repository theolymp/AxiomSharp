using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>Closed conditions as C# conditions (<c>operator true/false</c>) and the fluent solving members.</summary>
public class ConditionTruthTests
{
    private static readonly Expression Pi = Expression.Pi;
    private static Expression Sqrt(Expression e) => Expression.Sqrt(e);

    [Fact]
    public void Irrational_comparisons_are_decided()
    {
        // pi = 3.14159..., e = 2.71828..., sqrt 2 = 1.41421...: published decimal expansions
        Assert.True(Pi < 4 ? true : false);
        if (Pi < 3)
        {
            Assert.Fail("pi < 3");
        }

        if (!(Pi > 3))
        {
            Assert.Fail("pi > 3");
        }

        if (!(Sqrt(2) < Expression.Constant(new Rational(3, 2))))
        {
            Assert.Fail("sqrt 2 < 3/2");
        }

        if (Sqrt(2) > Expression.Constant(new Rational(3, 2)))
        {
            Assert.Fail("sqrt 2 > 3/2");
        }
    }

    [Fact]
    public void Exact_values_compare_exactly()
    {
        Expression half = Expression.Constant(new Rational(1, 2));
        Assert.True((half + half).EqualTo(1).Decide());
        Assert.True((half < 1).Decide());
        Assert.False((half >= 1).Decide());
        Assert.True(half.NotEqualTo(1).Decide());
    }

    [Fact]
    public void Equality_of_exactly_evaluated_roots_is_decided()
    {
        // sqrt 9 = 3 is evaluated exactly
        Assert.True(Sqrt(9).EqualTo(3).Decide());
        if (!Sqrt(9).EqualTo(3))
        {
            Assert.Fail("sqrt 9 = 3");
        }

        Assert.False(Sqrt(2).EqualTo(Expression.Constant(new Rational(3, 2))).Decide());
    }

    [Fact]
    public void Equality_of_surds_is_decided_exactly()
    {
        // sqrt2*sqrt2 = 2, sqrt8 = 2 sqrt2, 1/(1+sqrt2) = sqrt2 - 1 (rationalised denominator): exact surd arithmetic
        Assert.True((Sqrt(2) * Sqrt(2)).EqualTo(2).Decide());
        Assert.True(Sqrt(8).EqualTo(2 * Sqrt(2)).Decide());
        Assert.True((1 / (1 + Sqrt(2))).EqualTo(Sqrt(2) - 1).Decide());
        Assert.False((Sqrt(2) + Sqrt(3)).EqualTo(Sqrt(10)).Decide());   // squares: 5 + 2 sqrt6 = 9.899 vs 10
        if (!(Sqrt(2) * Sqrt(2)).EqualTo(2))
        {
            Assert.Fail("sqrt2 * sqrt2 = 2");
        }
    }

    [Fact]
    public void Limitation_equality_of_transcendental_values_needs_a_proof_by_Simplify()
    {
        // pins the limit in docs/modules/core.md: atan(1/2) + atan(1/3) = pi/4 (Machin-type identity: (1/2+1/3)/(1-1/6) = 1)
        // holds, but neither Real (enclosures never separate) nor Simplify proves it, so it is undecided (never wrong)
        var d = (Fn.Atan(Expression.Constant(new Rational(1, 2))) + Fn.Atan(Expression.Constant(new Rational(1, 3))))
            .EqualTo(Pi / 4).Decide();
        Assert.NotEqual(false, d);
    }

    [Fact]
    public void Free_symbols_are_neither_true_nor_false()
    {
        var x = Expression.Variable("x");
        var c = x > 0;
        Assert.Null(c.Decide());
#pragma warning disable AXS0001 // deliberately tests the free-variable case the analyzer warns about
        Assert.False(c ? true : false);
        Assert.False(!c ? true : false);
#pragma warning restore AXS0001
        Assert.Null((x > 0 & Pi < 4).Decide());
        Assert.Equal(false, (x > 0 & Pi > 4).Decide());   // a decided false operand decides the conjunction
        Assert.Equal(true, (x > 0 | Pi < 4).Decide());
    }

    [Fact]
    public void Limitation_transcendental_difference_below_the_digit_limit_is_undecided()
    {
        // pins the limit in docs/articles/domains.md: surds are exact (10^-30 sqrt2 > 0 is decided); a transcendental
        // difference is examined up to 2000 digits, so a cancellation beyond that is undecided (never wrong)
        var tiny = Expression.Constant(new Rational(1, System.Numerics.BigInteger.Pow(10, 30)));
        Assert.Equal(true, (tiny > 0).Decide());
        Assert.Equal(true, (tiny * Sqrt(2) > 0).Decide());
        Assert.Equal(true, (tiny * Pi > 0).Decide());
        var smallPi = Expression.Constant(new Rational(1, System.Numerics.BigInteger.Pow(10, 200))) * Pi;
        Assert.Equal(true, (smallPi > 0).Decide());
        var tinyPi = Expression.Constant(new Rational(1, System.Numerics.BigInteger.Pow(10, 3000))) * Pi;
        Assert.Equal(true, (tinyPi > 0).Decide());      // a product keeps its digits, however small it is
        // exp(10^-3000) - 1 > 0 is true, but 3000 digits cancel
        var lost = Fn.Exp(Expression.Constant(new Rational(1, System.Numerics.BigInteger.Pow(10, 3000)))) - 1;
        Assert.Null((lost > 0).Decide());
        Assert.False(lost > 0 ? true : false);
        Assert.False(!(lost > 0) ? true : false);
    }

    [Fact]
    public void Undefined_values_are_undecided()
    {
        Assert.Null((Expression.Constant(Rational.One) / Expression.Constant(Rational.Zero) > 0).Decide());
    }

    [Fact]
    public void AndAlso_and_OrElse_build_conditions()
    {
        var x = Expression.Variable("x");
        Condition a = x > 0 && x < 10;                 // free symbols: combined with & like before
        Assert.IsType<Condition.Conjunction>(a);
        Condition b = x > 0 || x < -10;
        Assert.IsType<Condition.Disjunction>(b);
        Assert.Equal(x > 0 & x < 10, a);
        Condition shortCircuit = Pi > 4 && x > 0;       // decided false on the left
        Assert.Equal(false, shortCircuit.Decide());
        Condition passThrough = Pi < 4 && x > 0;        // not decided on the left side alone: combined with &
        Assert.Equal(Pi < 4 & x > 0, passThrough);
        Assert.Null(passThrough.Decide());
        Assert.Equal(true, (Pi < 4 || x > 0).Decide());
    }

    [Fact]
    public void Inequality_is_a_condition_too()
    {
        Assert.True(new Inequality(Pi, InequalityKind.Less, 4) ? true : false);
        Assert.False(new Inequality(Pi, InequalityKind.Greater, 4) ? true : false);
        Assert.Equal((Pi < 4), new Inequality(Pi, InequalityKind.Less, 4).ToCondition());
    }

    [Fact]
    public void Conditions_print_without_being_evaluated()
    {
        // no implicit bool conversion: string interpolation and StringBuilder.Append(object) print the condition
        var sb = new System.Text.StringBuilder().Append(Pi < 4);
        Assert.Contains("<", sb.ToString());
        Assert.Contains("<", $"{Pi < 4}");
    }

    [Fact]
    public void Fluent_solve_of_expressions_and_conditions()
    {
        var x = Expression.Variable("x");
        var eq = (x * x - 4).Solve(x);
        Assert.Equal(["-2", "2"], eq.Solutions.Select(s => s.ToString()).Order().ToArray());
        Assert.Equal("3", Assert.Single((2 * x + 1).Solve(x, 7).Solutions).ToString());

        var ineq = (x * x < 4).Solve(x);
        Assert.True(ineq.Contains(0));
        Assert.False(ineq.Contains(2));
        Assert.Equal(IntervalSet.Of(RealInterval.Open(-2, 2)), ineq.Solution);

        var points = (x * x).EqualTo(4).Solve(x);
        Assert.Equal(IntervalSet.Points(-2, 2), points.Solution);

        var both = (x > 0 & x < 3).Solve(x);
        Assert.Equal(IntervalSet.Of(RealInterval.Open(0, 3)), both.Solution);

        var asInequality = new Inequality(x * x, InequalityKind.LessOrEqual, 4).Solve(x);
        Assert.Equal(IntervalSet.Of(RealInterval.Closed(-2, 2)), asInequality.Solution);
    }
}
