using AxiomSharp.Calculus;
using AxiomSharp.Chemistry;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/chemistry.md.</summary>
public class ChemistryExamples
{
    [Fact]
    public void Balancing()
    {
        #region Balancing
        var iron = Element.Of("Fe");                                   // [Ar] 3d6 4s2
        ChemicalFormula sulfate = "CuSO4*5H2O";
        var mass = sulfate.MolarMass();                                // 249.677 g/mol
        var redox = Reaction.Parse("MnO4- + Fe^2+ + H+ -> Mn^2+ + Fe^3+ + H2O").Balanced();
        var states = Oxidation.Numbers("K2Cr2O7");                     // Cr +6
        #endregion

        Assert.Equal("[Ar] 3d6 4s2", iron.Configuration.Shorthand);
        Assert.Equal(new Rational(249677, 1000), mass.Value);
        Assert.Equal("MnO4- + 5 Fe^2+ + 8 H+ -> Mn^2+ + 5 Fe^3+ + 4 H2O", redox.ToString());
        Assert.Equal(new Rational(6), states["Cr"]);
    }

    [Fact]
    public void Amounts()
    {
        #region Amounts
        var burn = Reaction.Parse("H2 + O2 -> H2O");                   // balanced when used
        var run = burn.React(("H2", 5), ("O2", 2));                    // O2 limits, 1 mol H2 remains
        var water = run.Mass("H2O");                                   // 4 mol, 72.06 g
        var sugar = Stoichiometry.Empirical([("C", 40), ("H", new Rational(67, 10)), ("O", new Rational(533, 10))]);
        var glucose = sugar.Molecular(180);                            // C6H12O6
        #endregion

        Assert.Equal("1", run["H2"].ToString());
        Assert.Equal(new Rational(3603, 50), water.Evaluate(10));
        Assert.Equal(("CH2O", "C6H12O6"), (sugar.Formula.ToString(), glucose.ToString()));
    }

    [Fact]
    public void Equilibria()
    {
        #region Equilibria
        var state = Reaction.Parse("H2 + I2 <=> 2 HI").Equilibrium(4, ("H2", 1), ("I2", 1));    // HI: 1
        var water = AqueousSolution.Water(new Rational(1, 100_000_000_000_000));
        var acid = water.Acid(new Rational(1, 10), new Rational(18, 1_000_000));
        var ph = acid.Ph(6);                                           // 2.875...
        var titration = new Titration(acid, 25, new Rational(1, 10), WithBase: true);
        var end = titration.EquivalenceVolumes()[0];                   // 25

        var c = Expression.Variable("c");
        var k = Expression.Variable("K");
        var weak = AqueousSolution.Water(0).Acid(c, k).HydrogenIons(); // 2Kc/(K + sqrt(K^2 + 4Kc))
        #endregion

        Assert.Equal("1", state["HI"].ToString());
        Assert.Equal(2.875, ph.ToDouble(), 0.001);
        Assert.Equal("25", end.ToString());
        Assert.Equal((Math.Sqrt(5) - 1) / 2, weak.Evaluate(20, ("c", 1), ("K", 1)).ToDouble(), 1e-9);
    }

    [Fact]
    public void Energy()
    {
        #region Energy
        var chain = new Mechanism(("A -> B", 2), ("B -> C", 1));
        var at = chain.Solve(Expression.Variable("t"), ("A", 1));      // exact functions of t
        var half = new RateLaw(3, 1).HalfLife(1);                      // ln(2)/3
        var hess = Thermochemistry.Hess("2 C + O2 -> 2 CO", ("C + O2 -> CO2", -394), ("2 CO + O2 -> 2 CO2", -566));
        var cell = Electrochemistry.Nernst(new Rational(11, 10), 2, 100, new Rational(29815, 100));   // 1.0408 V
        #endregion

        Assert.Equal(2 * (Math.Exp(-1) - Math.Exp(-2)), at["B"].Evaluate(20, ("t", 1)).ToDouble(), 1e-9);
        Assert.Equal(Math.Log(2) / 3, half.Evaluate(20).ToDouble(), 1e-12);
        Assert.Equal("-222", hess.Value.ToString());
        Assert.Equal(1.0408, cell.Evaluate(20).ToDouble(), 1e-4);
    }
}
