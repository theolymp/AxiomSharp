using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Units.Solving;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class UnitAccuracyTests
{
    // x^2 = 2·10^-70 m^2 has the positive root sqrt(2)·10^-35 m in every unit
    [Theory]
    [InlineData("m")]
    [InlineData("nm")]
    [InlineData("km")]
    [InlineData("fm")]
    public void A_tiny_root_does_not_depend_on_the_unit(string name)
    {
        var scope = new SymbolScope();
        scope.Variable(out var x, PhysicalUnit.Parse(name));
        scope.Variable(out var area, PhysicalUnit.Parse("m^2"));
        var given = Quantity.FromSI(new Rational(2, System.Numerics.BigInteger.Pow(10, 70)), PhysicalUnit.Parse("m^2").Dimensions);
        var solution = Solver.Solve(x * x - area, x, area.Is(given), x > 0);

        Assert.Equal(Math.Sqrt(2) * 1e-35, solution[x].ToSI().Value.ToDouble(), 1e-47);
    }

    [Fact]
    public void A_tiny_irrational_value_keeps_its_digits() // sqrt(2)·10^-40 m
    {
        var a = Var.New();
        var value = (Expression.Sqrt(2) * a).Evaluate(a.Is(Quantity.FromSI(new Rational(1, System.Numerics.BigInteger.Pow(10, 40)), Dimensions.LengthDimension)));
        Assert.Equal(Math.Sqrt(2) * 1e-40, value.Value.ToDouble(), 1e-52);
    }

    [Fact]
    public void A_tiny_optimum_keeps_its_digits() // x + 2·10^-80/x has the minimum 2 sqrt(2)·10^-40 at x = sqrt(2)·10^-40
    {
        var scope = new SymbolScope();
        scope.Variable(out var x, PhysicalUnit.Parse("m"));
        scope.Variable(out var area, PhysicalUnit.Parse("m^2"));
        var given = Quantity.FromSI(new Rational(2, System.Numerics.BigInteger.Pow(10, 80)), PhysicalUnit.Parse("m^2").Dimensions);
        var solution = Solver.Minimize(x + area / x, x, area.Is(given), x > 0);

        Assert.Equal(2 * Math.Sqrt(2) * 1e-40, solution.Value!.Value.ToDouble(), 1e-52);
    }

    // p sin(p/q) = p^2/q (1 - ...) with p = 10^-35 m and q = 1 m: 10^-70 m, far below 30 decimals in any of the units
    [Theory]
    [InlineData("m")]
    [InlineData("nm")]
    [InlineData("km")]
    public void A_function_of_a_tiny_ratio_does_not_depend_on_the_unit(string name)
    {
        var scope = new SymbolScope();
        scope.Variable(out var x, PhysicalUnit.Parse(name));
        var (p, q) = (Var.New(), Var.New());
        var small = Quantity.FromSI(new Rational(1, System.Numerics.BigInteger.Pow(10, 35)), Dimensions.LengthDimension);
        var solution = Solver.Solve(x - p * Fn.Sin(p / q), x, p.Is(small), q.Is(1.Meters()));

        Assert.Equal(1e-70, solution[x].ToSI().Value.ToDouble(), 1e-82);
        Assert.Equal(1e-70, (p * Fn.Sin(p / q)).Evaluate(p.Is(small), q.Is(1.Meters())).ToSI().Value.ToDouble(), 1e-82);
    }

    [Fact]
    public void A_value_that_is_zero_is_zero() // sin(pi) m
    {
        var a = Var.New();
        Assert.True((a * Fn.Sin(Expression.Pi)).Evaluate(a.Is(1.Meters())).Value.IsZero);
    }

    [Fact]
    public void An_identity_that_is_not_recognized_is_zero() // cosh^2 - sinh^2 = 1, tan = sin / cos
    {
        var (a, b) = (Var.New(), Var.New());
        var r = a / b;
        var hyperbolic = a * (Fn.Cosh(r) * Fn.Cosh(r) - Fn.Sinh(r) * Fn.Sinh(r) - 1);
        var tangent = a * (Fn.Tan(r) - Fn.Sin(r) / Fn.Cos(r));

        Assert.True(hyperbolic.Evaluate(a.Is(0.3.Meters()), b.Is(1.Meters())).Value.IsZero);
        Assert.True(tangent.Evaluate(a.Is(0.3.Meters()), b.Is(1.Meters())).Value.IsZero);
    }
}
