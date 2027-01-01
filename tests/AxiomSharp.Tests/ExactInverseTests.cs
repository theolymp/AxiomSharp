using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>Arc and area functions are undone exactly; values that are only known numerically are marked as such.</summary>
public class ExactInverseTests
{
    private static readonly Dictionary<string, (Func<Expression, Expression> F, Func<double, double> Value)> s_functions = new()
    {
        ["asin"] = (Fn.Asin, Math.Asin),
        ["acos"] = (Fn.Acos, Math.Acos),
        ["atan"] = (Fn.Atan, Math.Atan),
        ["acot"] = (Fn.Acot, v => (Math.PI / 2) - Math.Atan(v)),
        ["asec"] = (Fn.Asec, v => Math.Acos(1 / v)),
        ["acsc"] = (Fn.Acsc, v => Math.Asin(1 / v)),
        ["asinh"] = (Fn.Asinh, Math.Asinh),
        ["acosh"] = (Fn.Acosh, Math.Acosh),
        ["atanh"] = (Fn.Atanh, Math.Atanh),
        ["acoth"] = (Fn.Acoth, v => Math.Atanh(1 / v)),
        ["asech"] = (Fn.Asech, v => Math.Acosh(1 / v)),
        ["acsch"] = (Fn.Acsch, v => Math.Asinh(1 / v)),
    };

    [Theory]
    [InlineData("asin")]
    [InlineData("acos")]
    [InlineData("atan")]
    [InlineData("acot")]
    [InlineData("asec")]
    [InlineData("acsc")]
    [InlineData("asinh")]
    [InlineData("acosh")]
    [InlineData("atanh")]
    [InlineData("acoth")]
    [InlineData("asech")]
    [InlineData("acsch")]
    public void AValueOfTheRangeIsUndoneExactly(string name)
    {
        var (f, value) = s_functions[name];
        var x = Var.New();
        foreach (var (argument, back) in new (Expression, Func<double, double>)[] { (x, v => v), ((2 * x) - 1, v => (2 * v) - 1) })
        {
            var result = f(argument).EqualTo(1).Solve(x);
            Assert.True(result.IsExact, result.ToString());
            var root = Assert.Single(result.Solution.Intervals).Lower!;
            Assert.False(root is ConstantExpression, result.ToString());
            // the function of the root, computed in double precision, gives back the right-hand side
            Assert.Equal(1, value(back(root.Evaluate(30).ToDouble())), 1e-12);
        }
    }

    [Fact]
    public void AValueOutsideTheRangeHasNoSolution()
    {
        var x = Var.New();
        var half = Expression.Pi / 2;
        foreach (var equation in new[]
        {
            Fn.Asin(x).EqualTo(2), Fn.Acos(x).EqualTo(4), Fn.Acos(x).EqualTo(-1), Fn.Atan(x).EqualTo(half),
            Fn.Acot(x).EqualTo(0), Fn.Acot(x).EqualTo(4), Fn.Asec(x).EqualTo(half), Fn.Acsc(x).EqualTo(0),
            Fn.Acosh(x).EqualTo(-1), Fn.Asech(x).EqualTo(-1), Fn.Acoth(x).EqualTo(0), Fn.Acsch(x).EqualTo(0),
        })
        {
            var result = equation.Solve(x);
            Assert.True(result.IsExact && result.Solution.IsEmpty, $"{equation}: {result}");
        }
    }

    [Fact]
    public void TheEndsOfTheRangeBelongToIt()
    {
        var x = Var.New();
        Assert.Equal("{1}", Fn.Asin(x).EqualTo(Expression.Pi / 2).Solve(x).ToString());
        Assert.Equal("{-1}", Fn.Acos(x).EqualTo(Expression.Pi).Solve(x).ToString());
        Assert.Equal("{1}", Fn.Acosh(x).EqualTo(0).Solve(x).ToString());
        Assert.Equal("{0}", Fn.Acot(x).EqualTo(Expression.Pi / 2).Solve(x).ToString());
    }

    [Fact]
    public void InequalitiesEndAtTheExactValue()
    {
        var x = Var.New();
        Assert.Equal("{cosh(1)}", Fn.Acosh(x).EqualTo(1).Solve(x).ToString());
        Assert.Equal("(cosh(1), ∞)", (Fn.Acosh(x) > 1).Solve(x).ToString());
        Assert.Equal("[1, cosh(1))", (Fn.Acosh(x) < 1).Solve(x).ToString());
        Assert.Equal("[-1, cos(1))", (Fn.Acos(x) > 1).Solve(x).ToString());
        Assert.True((Fn.Acos(x) > 1).Solve(x).IsExact);
    }

    [Fact]
    public void ANumericalEndIsMarkedAsApproximation()
    {
        var x = Var.New();
        var half = new Rational(1, 2);
        foreach (var result in new[]
        {
            (Fn.Erf(x) > half).Solve(x), (x + (Fn.Sin(x) / 2) > 1).Solve(x), (Fn.Acosh(x) + x > 2).Solve(x),
            Fn.Erf(x).EqualTo(half).Solve(x), (x + (Fn.Sin(x) / 2)).EqualTo(1).Solve(x), (x * x > Expression.Pi).Solve(x),
        })
        {
            Assert.False(result.IsExact, result.ToString());
            Assert.Contains("≈ ", result.ToString());
            Assert.Contains("\\approx", result.Solution.ToLatex());
        }

        // erf(0.4769362762044699) = 1/2 (the value of the inverse error function at 1/2)
        Assert.Equal("(≈ 0.4769362762044699, ∞)", (Fn.Erf(x) > half).Solve(x).ToString());
        // equality of values is unaffected by the mark
        var end = (ConstantExpression)(Fn.Erf(x) > half).Solve(x).Solution.Intervals[0].Lower!;
        Assert.True(end.IsApproximate);
        Assert.Equal(Expression.Constant(end.Value), end);
    }

    [Fact]
    public void ACubeRootOfZeroIsNotWritten()
    {
        var x = Var.New();
        Assert.Equal("(cbrt(2), ∞)", (Expression.Pow(x, 3) > 2).Solve(x).ToString());
    }
}
