using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>Conditions with infinitely many solutions give families with an integer parameter.</summary>
public class PeriodicConditionTests
{
    [Fact]
    public void EquationsGiveFamiliesThatFulfilThem()
    {
        var x = Var.New();
        foreach (var (f, value, count) in new (Expression, Rational, int)[] { (Fn.Sin(x), new(1, 2), 2), (Fn.Asin(Fn.Sin(x)), 1, 2), (Fn.Cos(x), 1, 1), (Fn.Tan(x), 0, 1) })
        {
            var result = f.EqualTo(value).Solve(x);
            Assert.Equal(count, result.Families.Length);
            foreach (var family in result.Families)
            {
                var k = Assert.Single(family.GetVariables());
                foreach (var n in new[] { -3, 0, 2 })
                {
                    var at = family.Substitute(k, n).Evaluate(30);
                    Assert.Equal(value.ToDouble(), f.Evaluate((x.Name, at)).ToDouble(), 1e-12);
                }
            }

            Assert.Contains("∈ ℤ", result.ToString(), StringComparison.Ordinal);
            Assert.Throws<InvalidOperationException>(() => result.Solution);
            Assert.Throws<InvalidOperationException>(() => result.Contains(0));
        }
    }

    [Fact]
    public void RequirementsOfTheParameterAreKept()
    {
        var x = Var.New();
        var result = Fn.Sin(x * x).EqualTo(0).Solve(x);
        Assert.NotEmpty(result.Families);
        Assert.NotEmpty(result.Requirements);
        Assert.Contains("≥ 0", result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NoSolutionStaysTheEmptySet()
    {
        var x = Var.New();
        var result = Fn.Sin(x).EqualTo(2).Solve(x);
        Assert.Empty(result.Families);
        Assert.True(result.Solution.IsEmpty);
    }

    [Fact]
    public void UnknownSolutionsAreNotTheEmptySet()
    {
        var x = Var.New();
        Assert.Throws<NotSupportedException>(() => (x * Fn.Sin(x)).EqualTo(1).Solve(x));
    }

    [Fact]
    public void InequalitiesThatDoNotRepeatAreRefused()
    {
        var x = Var.New();
        Assert.Throws<NotSupportedException>(() => (x * Fn.Sin(x) > new Rational(1, 2)).Solve(x));
        Assert.Throws<NotSupportedException>(() => ((Fn.Sin(x) > new Rational(1, 2)) & (x > 0)).Solve(x));
    }
}

/// <summary>Limits that are not attained and functions that jump.</summary>
public class AsymptoteAndStepConditionTests
{
    [Fact]
    public void ALimitThatIsNotAttainedIsNoRoot()
    {
        var x = Var.New();

        // arccot maps onto (0, pi), arcsec onto [0, pi] without pi/2 and is 0 at 1 only, arccsc keeps the sign of x
        Assert.Equal("(-∞, ∞)", (Fn.Acot(x) > 0).Solve(x).ToString());
        Assert.Equal("(-∞, ∞)", (Fn.Acot(x) >= 0).Solve(x).ToString());
        Assert.Equal("∅", (Fn.Acot(x) < 0).Solve(x).ToString());
        Assert.Equal("(-∞, -1] ∪ (1, ∞)", (Fn.Asec(x) > 0).Solve(x).ToString());
        Assert.Equal("[1, ∞)", (Fn.Acsc(x) > 0).Solve(x).ToString());
        Assert.Equal("(-∞, -1]", (Fn.Acsc(x) < 0).Solve(x).ToString());
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(2, 1)]
    public void StepFunctionsAgreeWithEvaluation(int numerator, int denominator)
    {
        var x = Var.New();
        var c = new Rational(numerator, denominator);
        foreach (var f in new[] { Fn.Floor(x), Fn.Ceiling(x), Fn.Floor(2 * x) })
        {
            foreach (var condition in new[] { f > c, f >= c, f < c, f <= c, Fn.Sign(x - 1) > 0, Fn.Sign(x - 1) >= 0, Fn.Sign(x - 1) < 0, Fn.Sign(x - 1) <= 0 })
            {
                var solved = condition.Solve(x);
                for (int quarter = -16; quarter <= 16; quarter++)
                {
                    var at = new Rational(quarter, 4);
                    Assert.True(condition.Holds((x.Name, at)) == solved.Contains(at), $"{condition} at {at}: {solved}");
                }
            }
        }
    }

    // an identity holds wherever both sides are defined, not nowhere
    [Fact]
    public void IdentitiesHoldOnTheWholeDomain()
    {
        var x = Var.New();
        Assert.Equal("(-∞, ∞)", (x + 0).EqualTo(x).Solve(x).ToString());
        Assert.Equal("(-∞, ∞)", (Fn.Sin(x) * Fn.Sin(x) + Fn.Cos(x) * Fn.Cos(x)).EqualTo(1).Solve(x).ToString());
        Assert.Equal("(-∞, 0) ∪ (0, ∞)", (x / x).EqualTo(1).Solve(x).ToString());
        Assert.Equal("(0, ∞)", Fn.Ln(x).EqualTo(Fn.Ln(x)).Solve(x).ToString());
        Assert.Equal("(-∞, 0) ∪ (0, ∞)", (x / x).EqualTo(1).ToIntervals(x)!.ToString());
        Assert.Equal("∅", (x + 1).EqualTo(x).Solve(x).ToString());
    }
}
