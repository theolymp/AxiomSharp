using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Units.Solving;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/articles/solving.md (solving with units).</summary>
public class UnitSolverExamples
{
    [Fact]
    public void ValuesWithUnits()
    {
        #region ValuesWithUnits
        var scope = new SymbolScope();
        scope.Variable(out var s); scope.Variable(out var v); scope.Variable(out var t);

        var r = Solver.Solve(v * t - s, t, v.Is(72.KilometersPerHour()), s.Is(36.Kilometers()));
        Quantity time = r[t];                                     // 1800 s: the unit follows from the equation

        var early = Solver.Solve([(s, v * t)], [s], v.Is(72.KilometersPerHour()), t.Is(Quantity.Parse("90 min")));
        var distance = early[s];                                  // 108000 m

        var (p, q) = (Var.New(), Var.New());                                                     // 1E-70 m, not 0
        var tiny = (p * Fn.Sin(p / q)).Evaluate(p.Is(Quantity.Parse("1e-26 nm")), q.Is(1.Meters()));
        #endregion

        Assert.Equal("1800 s", time.ToString());
        Assert.Equal("108000 m", distance.ToString());
        Assert.Equal(1e-70, tiny.ToSI().Value.ToDouble(), 1e-82);
    }

    [Fact]
    public void DeclaredUnit()
    {
        #region DeclaredUnit
        var scope = new SymbolScope();
        scope.Variable(out var s, PhysicalUnit.Meter);
        scope.Variable(out var v, PhysicalUnit.Parse("m/s"));
        scope.Variable(out var t, PhysicalUnit.Parse("min"));

        var r = Solver.Solve(v * t - s, t, v.Is(72.KilometersPerHour()), s.Is(36.Kilometers()));    // t = 30 min

        // nonsense is an error, also with letters only
        var sum = Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(v + t - s, t));
        var wrong = Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(v * t - s, t, v.Is(72.Kilometers())));
        var area = (s * s).InferDimensions();                     // L²
        #endregion

        Assert.Equal("t = 30 min", r.ToString());
        Assert.Contains("Cannot add", sum.Message);
        Assert.Contains("declared in m/s", wrong.Message);
        Assert.Equal(Dimensions.AreaDimension, area);
    }

    [Fact]
    public void UnitAndDomain()
    {
        #region UnitAndDomain
        var scope = new SymbolScope();
        scope.Variable(out var t, PhysicalUnit.Parse("min"), Domain.Integers);      // whole minutes
        scope.Variable(out var s); scope.Variable(out var v);

        var exact = Solver.Solve(v * t - s, t, v.Is(1.MetersPerSecond()), s.Is(90.Meters()));        // no solution: 1.5 min
        var first = Solver.Minimize(t, [t], v * t >= s, v.Is(1.MetersPerSecond()), s.Is(90.Meters()));   // t = 2 min
        #endregion

        Assert.True(exact.Numbers.HasNoSolution);
        Assert.Equal("2 min", first[t].ToString());
        Assert.Equal(120, first.Value!.SIValue);
    }

    [Fact]
    public void ConditionsWithUnits()
    {
        #region ConditionsWithUnits
        var scope = new SymbolScope();
        scope.Variable(out var h); scope.Variable(out var g); scope.Variable(out var t);
        scope.Variable(out var a); scope.Variable(out var b); scope.Variable(out var fence);

        var fall = Solver.Solve([(h, g * t * t / 2)], [t], h.Is(10.Meters()), g.Is(Quantity.Parse("10 m/s^2")), t > 0);
        var exact = fall.Exact(t)[0];                             // 2^(1/2) s

        var field = Solver.Maximize(a * b, [a, b], (a + b).EqualTo(fence), fence.Is(20.Meters()));
        var best = field.Value;                                   // 100 m²
        #endregion

        Assert.StartsWith("t ≈ 1.41421 s", fall.ToString());
        Assert.Equal("sqrt(2) s", exact.ToString());
        Assert.Equal(100, best!.Value);
        Assert.Equal(Dimensions.AreaDimension, best.Dimensions);
    }

    [Fact]
    public void OffsetTemperatureLimits()
    {
        #region OffsetTemperatureLimits
        var scope = new SymbolScope();
        scope.Variable(out var T, PhysicalUnit.Parse("°C"));
        scope.Variable(out var measured); scope.Variable(out var freezing);

        // T > 0 would be ambiguous (0 K or 0 °C) and throws: state the unit of the limit
        var above = Solver.Solve(T - measured, T, measured.Is(Quantity.Parse("268.15 K")),
            freezing.Is(Quantity.Parse("0 °C")), T > freezing);   // no solution: -5 °C
        #endregion

        Assert.Empty(above.All(T));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(T - measured, T, measured.Is(Quantity.Parse("268.15 K")), T > 0));
    }

    [Fact]
    public void CalculusWithUnits()
    {
        #region CalculusWithUnits
        var scope = new SymbolScope();
        scope.Variable(out var g); scope.Variable(out var t); scope.Variable(out var m); scope.Variable(out var k);

        var s = g * t * t / 2;
        var speed = s.Differentiate(t).Evaluate(g.Is(Quantity.Parse("10 m/s^2")), t.Is(2.Seconds()));              // 20 m/s
        var way = (g * t).Integrate(t, 0.Seconds(), 2.Seconds(), g.Is(Quantity.Parse("10 m/s^2")));                 // 20 m

        var spring = Solver.Differential((t, y, dy, d2y) => m * d2y + k * y)
            .For(m.Is(2.Kilograms()), k.Is(Quantity.Parse("8 N/m")))                                                // the argument is a time
            .At(0.Seconds(), Quantity.Parse("10 cm"), 0.MetersPerSecond());                                        // results in cm
        var y1 = spring.ValueAt(1.Seconds());                                                                       // 10 cos 2 cm, about -4.16 cm
        #endregion

        Assert.Equal("20 m/s", speed.ToString());
        Assert.Equal("20 m", way.ToString());
        Assert.Equal(10 * Math.Cos(2), y1.Value.ToDouble(), 1e-12);
        Assert.Equal("cm", y1.Unit.Symbol);
    }
}
