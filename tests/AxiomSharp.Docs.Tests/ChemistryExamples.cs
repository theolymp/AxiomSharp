using AxiomSharp.Calculus;
using AxiomSharp.Chemistry;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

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
        var mass = sulfate.MolarMass();                                // 249.677 g/mol = 0.249677 kg/mol
        var redox = Reaction.Parse("MnO4- + Fe^2+ + H+ -> Mn^2+ + Fe^3+ + H2O").Balanced();
        var states = Oxidation.Numbers("K2Cr2O7");                     // Cr +6
        #endregion

        Assert.Equal("[Ar] 3d6 4s2", iron.Configuration.Shorthand);
        Assert.Equal(new Rational(249677, 1_000_000), mass.Value);
        Assert.Equal("MnO4- + 5 Fe^2+ + 8 H+ -> Mn^2+ + 5 Fe^3+ + 4 H2O", redox.ToString());
        Assert.Equal(new Rational(6), states["Cr"]);
    }

    [Fact]
    public void Amounts()
    {
        #region Amounts
        var burn = Reaction.Parse("H2 + O2 -> H2O");                   // balanced when used
        var run = burn.React(("H2", 5), ("O2", 2));                    // O2 limits, 1 mol H2 remains
        var water = run.Mass("H2O");                                   // 4 mol, 0.07206 kg
        var weighed = burn.React(("H2", 4.Grams()), ("O2", 1.Moles()));   // masses and amounts mix
        var sugar = Stoichiometry.Empirical([("C", 40), ("H", new Rational(67, 10)), ("O", new Rational(533, 10))]);
        var glucose = sugar.Molecular(180.GramsPerMole());             // C6H12O6
        #endregion

        Assert.Equal("1", run["H2"].ToString());
        Assert.Equal(new Rational(3603, 50_000), water.Value.Evaluate(10));
        Assert.Equal(["H2"], weighed.Limiting.Select(f => f.ToString()));
        Assert.Equal(("CH2O", "C6H12O6"), (sugar.Formula.ToString(), glucose.ToString()));
    }

    [Fact]
    public void Equilibria()
    {
        #region Equilibria
        var mol = 1.MolesPerLiter();
        var state = Reaction.Parse("H2 + I2 <=> 2 HI").Equilibrium(4, ("H2", mol), ("I2", mol));    // HI: 1 mol/L
        var water = AqueousSolution.Water(new Rational(1, 100_000_000_000_000));
        var acid = water.Acid(0.1m.MolesPerLiter(), new Rational(18, 1_000_000));
        var ph = acid.Ph(6);                                           // 2.875...
        var titration = new Titration(acid, 25.Milliliters(), 0.1m.MolesPerLiter(), WithBase: true);
        var end = titration.EquivalenceVolumes()[0];                   // 25 mL

        var c = Expression.Variable("c");                              // c in mol/m^3
        var k = Expression.Variable("K");                              // relative to 1 mol/L
        var weak = AqueousSolution.Water(0).Acid(c, k).HydrogenIons(); // [H+] in mol/m^3
        #endregion

        Assert.Equal("1000", state["HI"].Value.ToString());            // mol/m^3
        Assert.Equal(2.875, ph.ToDouble(), 0.001);
        Assert.Equal("1/40000", end.Value.ToString());                 // m^3
        Assert.Equal((Math.Sqrt(5) - 1) / 2 * 1000, weak.Value.Evaluate(20, ("c", 1000), ("K", 1)).ToDouble(), 1e-6);
    }

    [Fact]
    public void Energy()
    {
        #region Energy
        var chain = new Mechanism(("A -> B", 2), ("B -> C", 1));
        var at = chain.Solve(Expression.Variable("t"), ("A", 1));      // exact functions of t, 1 mol/m^3
        var half = new RateLaw(3, 1).HalfLife(1.MolesPerLiter());                    // ln(2)/3 s
        var hess = Thermochemistry.Hess("2 C + O2 -> 2 CO",
            ("C + O2 -> CO2", -394.KilojoulesPerMole()), ("2 CO + O2 -> 2 CO2", -566.KilojoulesPerMole()));
        var gas = IdealGas.Pressure(2.Moles(), 300.Kelvin(), 50.Liters());           // exact pascals
        var cell = Electrochemistry.Nernst(1100.Millivolts(), 2, 100, new Rational(29815, 100).Kelvin());   // 1.0408 V
        #endregion

        Assert.Equal(2 * (Math.Exp(-1) - Math.Exp(-2)), at["B"].Evaluate(20, ("t", 1)).ToDouble(), 1e-9);
        Assert.Equal(Math.Log(2) / 3, half.Evaluate(20).ToDouble(), 1e-12);
        Assert.Equal("-222000 J/mol", hess.Value.ToString());
        Assert.Equal(2 * 8.314462618 * 300 / 0.05, gas.Evaluate(20).ToDouble(), 1e-3);
        Assert.Equal(1.0408, cell.Evaluate(20).ToDouble(), 1e-4);
    }

    [Fact]
    public void MechanismSpecies()
    {
        #region MechanismSpecies
        var t = Var.New();
        var mech = new Mechanism(("A -> B", 2), ("B -> C", 1));
        var (a, b, c) = mech;

        var at = mech.Solve(t, (a, 1));       // [A] = e^(-2t)
        var rateOfB = mech.Rates()[b];        // 2 [A] - [B]
        var sum = at[a] + at[b] + at[c];      // 1: matter is conserved
        #endregion

        Assert.Equal(Math.Exp(-3), at[a].Evaluate(20, ("t", new Rational(3, 2))).ToDouble(), 1e-12);
        Assert.Equal((Rational)3, rateOfB.Evaluate(20, ("A", 5), ("B", 7)));
        Assert.Equal(1.0, sum.Evaluate(20, ("t", new Rational(7, 3))).ToDouble(), 1e-12);
    }

    [Fact]
    public void RateConstantsWithUnits()
    {
        #region RateConstantsWithUnits
        var mech = new Mechanism(("A -> B", new AxiomSharp.Units.Core.Quantity(2, "1/s")), ("B -> C", new AxiomSharp.Units.Core.Quantity(60, "1/min")));
        var law = Kinetics.Arrhenius(new AxiomSharp.Units.Core.Quantity(1000, "L/(mol*s)"), 2, 50.KilojoulesPerMole(), 300.Kelvin());
        #endregion

        Assert.Equal((Rational)3, mech.Rates()["B"].Evaluate(20, ("A", 5), ("B", 7)));      // 2*5 - 1*7
        Assert.Equal(Math.Exp(-50000 / (8.314462618 * 300)), law.Constant.Evaluate(20).ToDouble(), 1e-15);   // A = 1 m^3/(mol s)
    }
}
