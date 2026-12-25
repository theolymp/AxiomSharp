using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class UnitCalculusTests
{
    private static Quantity Q(string text) => Quantity.Parse(text);

    [Fact]
    public void Values_and_derivatives_have_units()
    {
        var scope = new SymbolScope();
        scope.Variable(out var g); scope.Variable(out var t);
        var s = g * t * t / 2;
        // 10 m/s^2 for 2 s: 20 m, speed 20 m/s, acceleration 10 m/s^2
        Assert.Equal(Q("20 m"), s.Evaluate(g.Is(Q("10 m/s^2")), t.Is(Q("2 s"))));
        Assert.True(Q("20 m/s").IsEquivalentTo(s.Differentiate(t).Evaluate(g.Is(Q("10 m/s^2")), t.Is(Q("2 s")))));
        Assert.True(Q("10 m/s^2").IsEquivalentTo(s.Differentiate(t, 2).Evaluate(g.Is(Q("10 m/s^2")), t.Is(Q("2 s")))));
        Assert.Throws<DimensionalAnalysisException>(() => (g + t).Evaluate(g.Is(Q("10 m/s^2")), t.Is(Q("2 s"))));
        Assert.Throws<ArgumentException>(() => s.Evaluate(t.Is(Q("2 s"))));
    }

    [Fact]
    public void Integrals_have_the_unit_of_the_product()
    {
        var scope = new SymbolScope();
        scope.Variable(out var g); scope.Variable(out var t); scope.Variable(out var p); scope.Variable(out var V);
        Assert.Equal(Q("20 m"), (g * t).Integrate(t, Q("0 s"), Q("2000 ms"), g.Is(Q("10 m/s^2"))));
        // isothermal work: p V = 100 J from 1 l to 2 l gives 100 ln 2 J, although ln V alone has no unit
        var work = (p / V).Integrate(V, Q("1 l"), Q("2 l"), p.Is(Q("100 J")));
        Assert.Equal(100 * Math.Log(2), work.Value.ToDouble(), 1e-12);
        Assert.Equal(Dimensions.EnergyDimension, work.Dimensions);
        Assert.Throws<DimensionalAnalysisException>(() => (g * t).Integrate(t, Q("0 s"), Q("2 m"), g.Is(Q("10 m/s^2"))));
    }

    [Fact]
    public void Spring_with_units()
    {
        var scope = new SymbolScope();
        scope.Variable(out var m); scope.Variable(out var k);
        // omega^2 = 8/2 1/s^2: y = 10 cm cos(2 t)
        var spring = Solver.Differential((t, y, dy, d2y) => m * d2y + k * y).For(m.Is(Q("2 kg")), k.Is(Q("8 N/m")));
        Assert.Equal(Dimensions.TimeDimension, spring.Argument);
        Assert.Null(spring.Result);
        var motion = spring.At(Q("0 s"), Q("10 cm"), Q("0 m/s"));
        var y1 = motion.ValueAt(Q("1000 ms"));
        Assert.Equal(10 * Math.Cos(2), y1.Value.ToDouble(), 1e-12);
        Assert.Equal("cm", y1.Unit.Symbol);
        Assert.Throws<DimensionalAnalysisException>(() => motion.ValueAt(Q("1 m")));
        Assert.Throws<DimensionalAnalysisException>(() => spring.At(Q("0 s"), Q("10 cm"), Q("0 m")));        // a speed is needed
        Assert.Throws<DimensionalAnalysisException>(() => spring.At(Q("0 m"), Q("10 cm"), Q("0 m/s")));      // the argument is a time
        Assert.Throws<InvalidOperationException>(() => spring.ValueAt(Q("1 s")));
    }

    [Fact]
    public void Cooling_in_Celsius_and_numerical_solution()
    {
        var scope = new SymbolScope();
        scope.Variable(out var r); scope.Variable(out var u); scope.Variable(out var c); scope.Variable(out var g);
        // Newton's law of cooling: 20 °C + 70 K e^(-1) after 10 min with the rate 0.1/min
        var coffee = Solver.Differential((t, y, dy) => dy + r * (y - u)).For(r.Is(Q("0.1 1/min")), u.Is(Q("20 °C"))).At(Q("0 s"), Q("90 °C"));
        Assert.Equal(20 + 70 * Math.Exp(-1), coffee.ValueAt(Q("10 min")).Value.ToDouble(), 1e-9);
        // fall with air resistance v' = g - c v^2: v = sqrt(g/c) tanh(sqrt(g c) t)
        var fall = Solver.Differential((t, v, dv) => dv - g + c * v * v).For(g.Is(Q("10 m/s^2")), c.Is(Q("0.1 1/m"))).At(Q("0 s"), Q("0 km/h"));
        Assert.Equal(36 * Math.Tanh(1), fall.ValueAt(Q("1 s")).Value.ToDouble(), 1e-6);

        // v = 10 tanh(t) m/s = 36 tanh(1) km/h and tanh(1) = (e² - 1)/(e² + 1); far beyond double precision
        var e2 = RationalMath.Exp(2, 50);
        var error = Rational.Abs(fall.ValueAt(Q("1 s"), 35).Value - 36 * (e2 - 1) / (e2 + 1));
        Assert.True(error < new Rational(1, System.Numerics.BigInteger.Pow(10, 32)), $"error {error.ToDouble()}");
    }

    [Fact]
    public void Declared_units_are_checked_in_differential_equations()
    {
        var scope = new SymbolScope();
        scope.Variable(out var m, PhysicalUnit.Kilogram); scope.Variable(out var k, PhysicalUnit.Parse("N/m")); scope.Variable(out var c, PhysicalUnit.Parse("kg/s"));
        Assert.Equal(SolutionStatus.Complete, Solver.Differential((t, y, dy, d2y) => m * d2y + c * dy + k * y).Status);
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Differential((t, y, dy, d2y) => m * d2y + k * dy + k * y + c * y));
        // m y'' + c y' fixes x to seconds, so a term k y' does not fit
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Differential((t, y, dy, d2y) => m * d2y + c * dy + k * dy));
        // two tanks: the rate r is 1/s in both equations; a speed instead of a rate does not fit
        scope.Variable(out var r, PhysicalUnit.Hertz); scope.Variable(out var v, PhysicalUnit.Parse("m/s"));
        Assert.Equal(SolutionStatus.Complete, Solver.DifferentialSystem((t, x, y) => [-r * x, r * x]).Status);
        Assert.Throws<DimensionalAnalysisException>(() => Solver.DifferentialSystem((t, x, y) => [-r * x, r * x - v * y]));
    }

    [Fact]
    public void Bare_zero_as_offset_temperature_is_an_error()
    {
        var scope = new SymbolScope();
        scope.Variable(out var r); scope.Variable(out var Tc, PhysicalUnit.Parse("°C"));
        var zero = new Quantity(0, PhysicalUnit.One);
        var error = Assert.Throws<DimensionalAnalysisException>(
            () => Solver.Differential((t, y, dy) => dy + r * (y - Tc)).For(r.Is(Q("0.1 1/min")), Tc.Is(zero)));
        Assert.Contains("state the unit", error.Message);
        Assert.Contains("state the unit", Assert.Throws<DimensionalAnalysisException>(
            () => (Tc * r).Integrate(Tc, zero, Q("20 °C"), r.Is(Q("1 1/s")))).Message);
    }
}
