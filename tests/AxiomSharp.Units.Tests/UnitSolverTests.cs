using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Units.Solving;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class UnitSolverTests
{
    private static Quantity Q(string text) => Quantity.Parse(text);

    [Fact]
    public void Unit_of_the_unknown_follows_from_the_equation()
    {
        var scope = new SymbolScope();
        scope.Variable(out var s); scope.Variable(out var v); scope.Variable(out var t);
        // 36 km at 72 km/h take half an hour
        var r = Solver.Solve(v * t - s, t, v.Is(Q("72 km/h")), s.Is(Q("36 km")));
        Assert.Equal(Q("1800 s"), r[t]);
        Assert.Equal("t = 1800 s", r.ToString());
        Assert.Contains(r.Steps, x => x.Description.Contains("72 km/h = 20 m/s"));
        var typed = Solver.Solve([(s, v * t)], [t], v.Is(72.KilometersPerHour()), s.Is(36.Kilometers()));
        Assert.Equal(Q("1800 s"), typed[t]);
    }

    [Fact]
    public void Declared_units_fix_the_unit_of_the_result()
    {
        var scope = new SymbolScope();
        scope.Variable(out var s, PhysicalUnit.Meter); scope.Variable(out var v, PhysicalUnit.Parse("m/s"));
        scope.Variable(out var t, PhysicalUnit.Parse("min"));
        Assert.Equal(new Rational(30), Solver.Solve(v * t - s, t, v.Is(Q("72 km/h")), s.Is(Q("36 km")))[t].Value);
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(v * t - s, t, v.Is(Q("72 km")), s.Is(Q("36 km"))));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(v * t - s, t, v.Is(20), s.Is(Q("36 km"))));
        Assert.Equal(Dimensions.AccelerationDimension, (v / t).InferDimensions());
        Assert.Throws<DimensionalAnalysisException>(() => (v + t).InferDimensions());
    }

    [Fact]
    public void Solving_with_letters_checks_declared_units_too()
    {
        var scope = new SymbolScope();
        scope.Variable(out var s, PhysicalUnit.Meter); scope.Variable(out var v, PhysicalUnit.Parse("m/s")); scope.Variable(out var t, PhysicalUnit.Second);
        Assert.Equal((s / v).Simplify(), Solver.Solve(v * t - s, t).Single.Simplify());
        var e = Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(v + t - s, t));
        Assert.Contains("m/s", e.Message);
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve([(s, v * t)], [t], t > 5));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Minimize(s + t, [t], t > 0));
    }

    [Fact]
    public void Domain_holds_for_the_number_in_the_declared_unit()
    {
        var scope = new SymbolScope();
        scope.Variable(out var s); scope.Variable(out var v);
        scope.Variable(out var t, PhysicalUnit.Parse("min"), Domain.Integers);
        // 1800 m and 5400 m at 60 m/min: 30 min and 90 min; 90 m take 1.5 min = 90 s, which is no whole number of minutes
        Assert.Equal(Q("30 min"), Solver.Solve(v * t - s, t, v.Is(Q("1 m/s")), s.Is(Q("1800 m")))[t]);
        var none = Solver.Solve(v * t - s, t, v.Is(Q("1 m/s")), s.Is(Q("90 m")));
        Assert.Empty(none.All(t));
        Assert.True(none.Numbers.HasNoSolution);
        // a given value must be a whole number of minutes as well
        Assert.Equal(Q("120 m"), Solver.Solve(v * t - s, s, v.Is(Q("1 m/s")), t.Is(Q("120 s")))[s]);
        Assert.ThrowsAny<Exception>(() => Solver.Solve(v * t - s, s, v.Is(Q("1 m/s")), t.Is(Q("90 s"))));
    }

    [Fact]
    public void Positive_temperature_in_Celsius_and_angles_in_degrees()
    {
        var scope = new SymbolScope();
        scope.Variable(out var K); scope.Variable(out var h); scope.Variable(out var c);
        scope.Variable(out var T, PhysicalUnit.Parse("°C"), Domain.PositiveReals);
        // 300.15 K = 27 °C; 263.15 K = -10 °C is not positive
        Assert.Equal(27, Solver.Solve(T - K, T, K.Is(Q("300.15 K")))[T].Value);
        Assert.Empty(Solver.Solve(T - K, T, K.Is(Q("263.15 K"))).All(T));
        // arc 1 m on the radius 2 m: 1/2 rad = 90/pi degrees; sin w = 1/2 has the solution 30 degrees
        scope.Variable(out var w, PhysicalUnit.Parse("°"));
        var r = Solver.Solve(w * c - h, w, c.Is(Q("2 m")), h.Is(Q("1 m")));
        Assert.Equal(90 / Math.PI, r[w].Value.ToDouble(), 1e-12);
        var angle = Solver.Solve(h - c * Expression.Sin(w), w, c.Is(Q("2 m")), h.Is(Q("1 m")));
        Assert.Equal(2, angle.Exact(w).Count);                                  // 30 and 150 degrees, each plus k turns
        Assert.Throws<InvalidOperationException>(() => angle.All(w));
        scope.Variable(out var a, PhysicalUnit.Parse("°"), Domain.Reals.Where(x => x > 0 & x < 90));
        var acute = Solver.Solve(h - c * Expression.Sin(a), a, c.Is(Q("2 m")), h.Is(Q("1 m")));
        Assert.Equal(30, acute[a].Value.ToDouble(), 1e-12);
    }

    [Fact]
    public void Wrong_equations_and_open_units_are_errors()
    {
        var scope = new SymbolScope();
        scope.Variable(out var s); scope.Variable(out var v); scope.Variable(out var t); scope.Variable(out var m);
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(v + t - s, t, v.Is(Q("72 km/h")), s.Is(Q("36 km"))));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(Expression.Sin(s) - t, t, s.Is(Q("3 m"))));
        // m cancels: every mass would do
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(m * v - m * s, m, v.Is(Q("2 m")), s.Is(Q("2 m"))));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(t + s - 5, t, s.Is(Q("3 m"))));
    }

    [Fact]
    public void Quadratic_equation_and_conditions()
    {
        var scope = new SymbolScope();
        scope.Variable(out var h); scope.Variable(out var g); scope.Variable(out var t);
        // h = g t^2 / 2: 20 m with 10 m/s^2 give t^2 = 4 s^2
        var both = Solver.Solve([(h, g * t * t / 2)], [t], h.Is(Q("20 m")), g.Is(Q("10 m/s^2")));
        Assert.Equal([-2, 2], both.All(t).Select(q => q.Value).Order());
        Assert.Throws<InvalidOperationException>(() => both[t]);
        Assert.Equal(Q("2 s"), Solver.Solve([(h, g * t * t / 2)], [t], h.Is(Q("20 m")), g.Is(Q("10 m/s^2")), t > 0)[t]);
        // 10 m: t = sqrt(2) s, exact
        var root = Solver.Solve([(h, g * t * t / 2)], [t], h.Is(Q("10 m")), g.Is(Q("10 m/s^2")), t > 0);
        Assert.True(root.Numbers.IsExact);
        Assert.Equal("(2^(1/2)) s", root.Exact(t)[0].ToString());
        Assert.StartsWith("t ≈ 1.41421 s", root.ToString());
    }

    [Fact]
    public void System_of_equations_infers_all_units()
    {
        var scope = new SymbolScope();
        scope.Variable(out var i); scope.Variable(out var u1); scope.Variable(out var u); scope.Variable(out var r1); scope.Variable(out var r2);
        // voltage divider: 12 V at 1 kOhm + 2 kOhm: 4 mA, and 4 V at the first resistor
        var r = Solver.Solve([(u, i * (r1 + r2)), (u1, i * r1)], [i, u1], u.Is(12.Volts()), r1.Is(1.Kiloohms()), r2.Is(2.Kiloohms()));
        Assert.Equal(new Quantity(new Rational(1, 250), PhysicalUnit.Ampere), r[i]);
        Assert.Equal(Q("4 V"), r[u1]);
    }

    [Fact]
    public void Optimum_with_units()
    {
        var scope = new SymbolScope();
        scope.Variable(out var a); scope.Variable(out var b); scope.Variable(out var p);
        // 20 m of fence for two sides: the square 10 m x 10 m
        var best = Solver.Maximize(a * b, [a, b], (a + b).EqualTo(p), p.Is(Q("20 m")));
        Assert.Equal(Q("10 m"), best[a]);
        Assert.Equal(100, best.Value!.Value);
        Assert.Equal(Dimensions.AreaDimension, best.Value.Dimensions);
    }

    [Fact]
    public void Angles_stay_exact_and_temperatures_have_an_offset()
    {
        var scope = new SymbolScope();
        scope.Variable(out var h); scope.Variable(out var c); scope.Variable(out var w); scope.Variable(out var T); scope.Variable(out var k);
        // sin 30 degrees = 1/2
        Assert.Equal(Q("5 m"), Solver.Solve(h - c * Expression.Sin(w), h, c.Is(Q("10 m")), w.Is(Q("30 °")))[h]);
        // 27 degrees Celsius = 300.15 K
        Assert.Equal(new Rational(6003, 10), Solver.Solve(T - k * h, T, k.Is(2), h.Is(Q("27 °C")))[T].Value);
    }

    [Fact]
    public void Bare_numbers_next_to_offset_temperatures_are_errors()
    {
        var scope = new SymbolScope();
        scope.Variable(out var K); scope.Variable(out var h);
        scope.Variable(out var Tc, PhysicalUnit.Parse("°C"));
        scope.Variable(out var Tf, PhysicalUnit.Parse("°F"));
        var k = K.Is(Q("268.15 K"));                                                        // -5 °C
        // 0 would silently mean 0 K, so -5 °C would pass as "above zero"
        foreach (var condition in new Condition[] { Tc > 0, 0 < Tc, Tc.EqualTo(0), Tc > 5, -Tc < 0, 2 * Tc > 0, Tc - 0 > 0, (Tc + h) / 2 > 0, Tc > 0 & Tc < K })
        {
            var error = Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(Tc - K, Tc, k, h.Is(Q("20 °C")), condition));
            Assert.Contains("state the unit", error.Message);
        }

        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(Tf - K, Tf, k, Tf > 0));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(Tc, Tc));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve([(Tc, Expression.Constant(new Rational(0)))], [Tc]));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(Tc > 0, Tc));
        Assert.Throws<DimensionalAnalysisException>(() => Solver.Maximize(K - Tc, [Tc], k, Tc > 0));
        Assert.Contains("state the unit", Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(h - K, K, Tc.Is(Q("20 °C")), h.Is(Q("0 °C")), h > 0)).Message);
        var bare = Assert.Throws<DimensionalAnalysisException>(() => Solver.Solve(K - Tc, K, Tc.Is(new Quantity(0, PhysicalUnit.One))));
        Assert.Contains("state the unit", bare.Message);
    }

    [Fact]
    public void Stated_units_and_temperature_differences_stay_valid()
    {
        var scope = new SymbolScope();
        scope.Variable(out var K); scope.Variable(out var z); scope.Variable(out var d);
        scope.Variable(out var Tc, PhysicalUnit.Parse("°C"));
        scope.Variable(out var Ta, PhysicalUnit.Parse("°C"));
        var k = K.Is(Q("268.15 K"));
        // the limit with its unit: -5 °C is not above 0 °C
        Assert.Empty(Solver.Solve(Tc - K, Tc, k, z.Is(Q("0 °C")), Tc > z).All(Tc));
        // 25 °C - 20 °C is a difference of 5 K, which is positive and may be compared with 0
        var r = Solver.Solve(d - (Tc - Ta), d, Tc.Is(Q("25 °C")), Ta.Is(Q("20 °C")), Tc - Ta > 0);
        Assert.Equal(Q("5 K"), r[d]);
        Assert.Equal(20, Solver.Solve(Tc - Ta, Tc, Ta.Is(Q("20 °C")))[Tc].Value);
        // kelvin is a ratio unit: 0 is absolute zero
        scope.Variable(out var T, PhysicalUnit.Kelvin);
        Assert.Equal(Q("268.15 K"), Solver.Solve(T - K, T, k, T > 0)[T]);
    }
}
