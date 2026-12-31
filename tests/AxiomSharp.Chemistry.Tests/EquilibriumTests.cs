using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Chemistry.Tests;

public class EquilibriumTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    private static double D(Rational r) => r.ToDouble();

    private static Rational Number(Expression e) => e.Evaluate(30);

    private static void Close(double expected, Expression actual, double tolerance = 1e-6) =>
        Assert.Equal(expected, D(Number(actual)), tolerance);

    [Fact]
    public void HydrogenIodide()
    {
        // (2x)^2 = K (1-x)^2 with K = 4: 2x = 2(1-x), x = 1/2
        var state = Reaction.Parse("H2 + I2 <=> 2 HI").Equilibrium(4, ("H2", 1), ("I2", 1));
        Assert.Equal("1/2", state.Extent.ToString());
        Assert.Equal("1", state["HI"].ToString());
        Assert.Equal(R(4), Number(Reaction.Parse("H2 + I2 <=> 2 HI").Quotient(("H2", state["H2"]), ("I2", state["I2"]), ("HI", state["HI"]))));
    }

    [Fact]
    public void LettersAndIrrationalRoots()
    {
        // A <=> 2 B: (2x)^2 = K (c - x): x = (-K + sqrt(K^2 + 16 K c))/8
        var state = Reaction.Parse("N2O4 <=> 2 NO2").Equilibrium(Expression.Variable("K"), ("N2O4", Expression.Variable("c")));
        var x = state.Extent.Evaluate(30, ("K", 1), ("c", 3));
        Assert.Equal((-1 + 7.0) / 8, D(x), 1e-9);
        // back to the start: without K the composition is all reactant
        Assert.Equal(0, D(state.Extent.Evaluate(30, ("K", new Rational(1, 1_000_000_000_000)), ("c", 1))), 1e-5);
    }

    [Fact]
    public void CubicRootIsExact()
    {
        // ammonia: (2x)^2 = K (1-x)(3-3x)^3, K = 1 gives 2x = sqrt(27) (1-x)^2
        var x = Reaction.Parse("N2 + 3 H2 <=> 2 NH3").Equilibrium(1, ("N2", 1), ("H2", 3)).Extent;
        var v = D(Number(x));
        Assert.InRange(v, 0, 1);
        Assert.Equal(2 * v, Math.Sqrt(27) * (1 - v) * (1 - v), 1e-9);
    }

    [Fact]
    public void SolidsDoNotCount()
    {
        var state = Reaction.Parse("CaCO3(s) <=> CaO(s) + CO2(g)").Equilibrium(R(1, 5));
        Assert.Equal("1/5", state["CO2(g)"].ToString());
    }

    [Fact]
    public void CoupledEquilibria()
    {
        // one substance in three states, A <=> B (K=2) and B <=> C (K=3), from 9 A: a + 2a + 6a = 9
        var state = MassAction.Equilibrium(
            [(Reaction.Parse("H2(g) <=> H2(aq)"), 2), (Reaction.Parse("H2(aq) <=> H2"), 3)], ("H2(g)", 9));
        Assert.Equal(("1", "2", "6"), (state["H2(g)"].ToString(), state["H2(aq)"].ToString(), state["H2"].ToString()));
    }

    [Fact]
    public void StrongAndWeakAcids()
    {
        var water = AqueousSolution.Water(R(1, 100_000_000_000_000));
        Close(7, water.Ph(), 1e-12);
        Close(2, water.StrongAcid(R(1, 100)).Ph(), 1e-9);
        Close(12, water.StrongBase(R(1, 100)).Ph(), 1e-9);
        // very dilute strong acid: h = (c + sqrt(c^2 + 4 Kw))/2, c = 1e-8
        Close(-Math.Log10((1e-8 + Math.Sqrt(1e-16 + 4e-14)) / 2), water.StrongAcid(R(1, 100_000_000)).Ph());
        // weak acid without water: h^2 + Ka h - Ka c = 0
        var h = AqueousSolution.Water(0).Acid(R(1, 10), R(18, 1_000_000)).HydrogenIons();
        Close((-18e-6 + Math.Sqrt(324e-12 + 7.2e-6)) / 2, h, 1e-12);
        // with water the cubic differs only slightly
        var full = water.Acid(R(1, 10), R(18, 1_000_000)).HydrogenIons();
        Close(14 - D(water.Acid(R(1, 10), R(18, 1_000_000)).Ph(20)), water.Base(R(1, 10), R(18, 1_000_000)).Ph(), 1e-9);
        // weak base mirrors the weak acid: pOH of the base equals the pH of the acid
        Close(14 - D(water.Acid(R(1, 10), R(18, 1_000_000)).Ph(20)), water.Base(R(1, 10), R(18, 1_000_000)).Ph(), 1e-9);
    }

    [Fact]
    public void Letters()
    {
        var h = AqueousSolution.Water(0).Acid(Expression.Variable("c"), Expression.Variable("K")).HydrogenIons();
        Assert.Equal((Math.Sqrt(5) - 1) / 2, D(h.Evaluate(30, ("c", 1), ("K", 1))), 1e-9);
        var w = AqueousSolution.Water(Expression.Variable("w")).HydrogenIons();
        Assert.Equal(2.0, D(w.Evaluate(30, ("w", 4))), 1e-9);
        Assert.Throws<NotSupportedException>(() => AqueousSolution.Water(Expression.Variable("w")).Acid(1, Expression.Variable("K")).HydrogenIons());
    }

    [Fact]
    public void TitrationCurve()
    {
        var water = AqueousSolution.Water(R(1, 100_000_000_000_000));
        var t = new Titration(water.Acid(R(1, 10), R(1, 100_000)), 20, R(1, 10), true);
        Assert.Equal("20", Assert.Single(t.EquivalenceVolumes()).ToString());
        // half way: pH close to pKa; the volume expression inverts the curve
        Close(5, t.PhAt(10), 1e-3);
        var h = t.At(13).HydrogenIons();
        Close(13, t.VolumeAt(h), 1e-12);
        Assert.InRange(D(Number(t.PhAt(20))), 8.5, 9);
        var diprotic = new Titration(water.Acid(R(1, 10), R(1, 100), R(1, 10_000_000)), 10, R(1, 10), true);
        Assert.Equal(2, diprotic.EquivalenceVolumes().Length);
        var fractions = water.Acid(1, R(1, 100), R(1, 10_000_000)).Fractions(0, R(1, 1000));
        Assert.Equal(R(1), fractions.Select(Number).Aggregate((a, b) => a + b));
        Close(5, Titration.HendersonHasselbalch(R(1, 100_000), R(1, 10), R(1, 10)), 1e-12);
    }

    [Fact]
    public void SolubilityProduct()
    {
        // PbCl2 type: 4 s^3 = K
        Assert.Equal("1/100", Solubility.Molar(R(4, 1_000_000), 1, 2).ToString());
        // AgCl with 0.1 chloride: s (s + 0.1) = 1.8e-10
        var s = Solubility.Molar(R(18, 100_000_000_000), 1, 1, 0, R(1, 10));
        Close((-0.1 + Math.Sqrt(0.01 + 7.2e-10)) / 2, s, 1e-15);
        Assert.True(Solubility.Precipitates(R(1, 100), 1, 1, 1, 1));
        Assert.False(Solubility.Precipitates(R(1, 100), 1, 1, R(1, 100), R(1, 100)));
        Assert.Throws<InvalidOperationException>(() => Solubility.Molar(R(1, 100), 1, 1, 1, 1));
    }
}
