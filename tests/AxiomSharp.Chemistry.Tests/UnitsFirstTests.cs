using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Chemistry.Tests;

public class UnitsFirstTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    private static Expression E(long n, long d = 1) => Expression.Constant(R(n, d));

    private static Reaction Water => Reaction.Parse("H2 + O2 -> H2O");

    [Fact]
    public void MassesAndAmountsMix()
    {
        // 4.032 g H2 are 2 mol, 1 mol O2: 2 mol water, both used up
        var run = Water.React(("H2", R(4032, 1000).Grams()), ("O2", 1.Moles()));
        Assert.Equal(E(1), run.Extent);
        Assert.Equal(E(36030, 1000000), run.Mass("H2O").Value);
        // the plain number means mol
        Assert.Equal(E(1), Water.React(("H2", 2), ("O2", 1000.Millimoles())).Extent);
        Assert.Equal(E(2), Stoichiometry.Moles("H2", R(4032, 1000).Grams()).Value);
        Assert.Equal(E(2), Stoichiometry.Moles("H2", new Quantity(R(4032, 1000000), "kg")).Value);
    }

    [Fact]
    public void ElementsAreObjects()
    {
        var oxygen = Element.Of(8);
        var water = ChemicalFormula.Parse("H2O");
        Assert.Equal(1, water.Count(oxygen));
        // 2*1.008 + 16 g/mol
        Assert.Equal(E(18016, 1000000), water.MolarMass((oxygen, 16.GramsPerMole())).Value);
        // a plain number means kg/mol
        Assert.Equal(E(18016, 1000000), water.MolarMass((oxygen, R(16, 1000))).Value);
        Assert.Equal(E(18016, 1000000), water.MolarMass(("O", 16.GramsPerMole())).Value);
        Assert.Equal(E(36032, 1000000), Water.React(("H2", 2), ("O2", 1)).Mass("H2O", (oxygen, 16.GramsPerMole())).Value);
        Assert.Equal("CH2", Stoichiometry.Empirical([(Element.Of(6), R(12011)), (Element.Of(1), R(2016))]).Formula.ToString());
        Assert.Equal(R(-2), Oxidation.Numbers("H2O", (Element.Of(8), R(-2)))["O"]);
    }

    [Fact]
    public void ConcentrationsCarryUnits()
    {
        // 0.2 mol in 2 L: 0.1 mol/L = 100 mol/m^3
        var c = Stoichiometry.Concentration(R(1, 5).Moles(), 2.Liters());
        Assert.Equal(E(100), c.Value);
        var diluted = Stoichiometry.Dilute(c, 100.Milliliters(), 1.Liters());
        Assert.Equal(E(10), diluted.Value);
        Assert.Equal(E(1, 10000), Stoichiometry.StockVolume(c, diluted, 1.Liters()).Value);
        Assert.Equal(E(55), Stoichiometry.Mix((c, 1.Liters()), (R(1, 100).MolesPerLiter(), 1.Liters())).Value);
    }

    [Fact]
    public void WrongQuantitiesAreRefused()
    {
        var volume = Assert.Throws<ArgumentException>(() => Water.React(("H2", new Quantity(1, "L")), ("O2", 1)));
        Assert.Contains("neither a mass nor an amount", volume.Message);
        Assert.Throws<ArgumentException>(() => Stoichiometry.Concentration(1.Moles(), new Quantity(1, "g")));
        var negative = Assert.Throws<ArgumentOutOfRangeException>(() => Water.React(("H2", (-1).Grams()), ("O2", 1)));
        Assert.Equal("start", negative.ParamName);
        Assert.Throws<ArgumentException>(() => Water.React(("H2", default(ReactantAmount)), ("O2", 1)));
        var letters = Assert.Throws<ArgumentException>(() => ChemicalFormula.Parse("H2O").MolarMass((Element.Of(8), Expression.Variable("m"))));
        Assert.Contains("number is needed", letters.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => ChemicalFormula.Parse("H2O").MolarMass((Element.Of(8), 0)));
    }
}

public class StandardConcentrationTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    private static Expression E(long n, long d = 1) => Expression.Constant(R(n, d));

    private static AqueousSolution Water => AqueousSolution.Water(R(1, 100_000_000_000_000));

    private static Rational Number(Expression e) => e.Evaluate(30);

    // pH is defined relative to 1 mol/L: 0.1 mol/L of a strong acid has pH 1, not pH -2 as with 100 read as mol/L
    [Fact]
    public void StrongAcidOfATenthMolPerLiterHasPhOne()
    {
        // h = (c + sqrt(c^2 + 4 Kw))/2 differs from c = 0.1 by about 1e-13
        Assert.Equal(1.0, Number(Water.StrongAcid(R(1, 10).MolesPerLiter()).Ph()).ToDouble(), 1e-9);
        Assert.Equal(1.0, Number(Water.StrongAcid(100).Ph()).ToDouble(), 1e-9);
        Assert.Equal(1.0, Number(Water.StrongAcid(new Quantity(100, "mmol/L")).Ph()).ToDouble(), 1e-9);
        Assert.Equal(1.0, Number(AqueousSolution.Water(0).StrongAcid(100).Ph()).ToDouble(), 1e-12);
        Assert.Equal(100.0, Number(Water.StrongAcid(100).HydrogenIons()).ToDouble(), 1e-6);
    }

    [Fact]
    public void ConstantsAreRelativeToOneMolPerLiter()
    {
        // 0.1 mol/L silver nitrate: s (s + 0.1) = 1.8e-10, s close to 1.8e-9 mol/L = 1.8e-6 mol/m^3
        var s = Solubility.Molar(R(18, 100_000_000_000), 1, 1, 100, 0);
        Assert.Equal(1.8e-6, Number(s).ToDouble(), 1e-12);
        // 2 NO2 <=> N2O4 with K = 2: Q = c(N2O4)/c(NO2)^2 in mol/L
        var q = Reaction.Parse("NO2 <=> N2O4").Quotient(("NO2", 100), ("N2O4", 20));
        Assert.Equal(E(2), q);
        Assert.Equal(E(2), Reaction.Parse("NO2 <=> N2O4").Quotient(("NO2", R(1, 10).MolesPerLiter()), ("N2O4", R(1, 50).MolesPerLiter())));
    }

    [Fact]
    public void TitrationVolumesCarryUnits()
    {
        var titration = new Titration(Water.StrongAcid(R(1, 10).MolesPerLiter()), 20.Milliliters(), R(1, 10).MolesPerLiter(), WithBase: true);
        var end = Assert.Single(titration.EquivalenceVolumes());
        Assert.Equal(E(20, 1_000_000), end.Value);
        Assert.Equal(7.0, Number(titration.PhAt(20.Milliliters())).ToDouble(), 1e-9);
    }
}

/// <summary>Thermochemistry, gas laws, cells and kinetics with quantities; plain numbers are the same values in SI units.</summary>
public class EnergyAndRateQuantityTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    [Fact]
    public void QuantitiesAndPlainNumbersAgree()
    {
        // G = H - TS = 1000 J/mol - 300 K * 1 J/(mol K) = 700 J/mol.
        Assert.Equal("700 J/mol", Thermochemistry.Gibbs(1.KilojoulesPerMole(), 300.Kelvin(), 1.JoulesPerMoleKelvin()).ToString());

        // T = pV/(nR) of p = nRT/V returns the 300 K that went in.
        var pressure = IdealGas.Pressure(2.Moles(), 300.Kelvin(), 1000.Liters());
        Assert.Equal(IdealGas.Pressure(2, 300, 1).ToString(), pressure.ToString());
        Assert.Equal("300 K", IdealGas.Temperature(pressure, 1, 2000.Millimoles()).ToString());

        // 0.34 V - (-0.76 V) = 1.1 V.
        Assert.Equal("11/10 V", Electrochemistry.CellVoltage(340.Millivolts(), R(-76, 100).Volts()).ToString());

        // First order: the half-life ln 2 / k does not depend on the start; 1 mol/L is 1000 mol/m^3.
        var first = new RateLaw(R(1, 10), 1);
        Assert.Equal(first.HalfLife(1000).ToString(), first.HalfLife(1.MolesPerLiter()).ToString());

        // Second order: t = 1/(k c0) = 1/(2 L/(mol s) * 1 mol/L) = 0.5 s.
        var second = new RateLaw(new Quantity(2, "L/(mol*s)"), 2);
        Assert.Equal("1/500", second.Constant.ToString());
        Assert.Equal("1/2 s", second.HalfLife(1.MolesPerLiter()).ToString());
    }

    [Fact]
    public void WrongQuantitiesAreRefused()
    {
        var error = Assert.Throws<ArgumentException>(() => new RateLaw(new Quantity(2, "1/s"), 2));
        Assert.Contains("is not a rate constant of order 2", error.Message, StringComparison.Ordinal);
        var kind = Assert.Throws<ArgumentException>(() => IdealGas.Pressure(2, 300, new Quantity(1, "kg")));
        Assert.Contains("is not a volume", kind.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Mechanism_constants_take_quantities_of_the_order_of_their_step()
    {
        // 6 L/(mol min) = 1e-4 m^3/(mol s), so d[D]/dt = 1e-4 [A][B]
        var mech = new Mechanism(("A + B -> D", new Quantity(6, "L/(mol*min)")));
        Assert.Equal(R(1, 10000), mech.Rates()["D"].Evaluate(20, ("A", 1), ("B", 1)));

        var error = Assert.Throws<ArgumentException>(() => new Mechanism(("2 A -> D", new Quantity(1, "1/s"))));
        Assert.Contains("2 A -> D", error.Message, StringComparison.Ordinal);
        Assert.Contains("order 2", error.Message, StringComparison.Ordinal);
        Assert.Throws<FormatException>(() => new Mechanism(("A = B", new Quantity(1, "1/s"))));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Mechanism(("A -> B", new Quantity(-1, "1/s"))));
    }

    [Fact]
    public void The_prefactor_of_Arrhenius_takes_a_quantity_of_the_order()
    {
        var law = Kinetics.Arrhenius(new Quantity(3, "1/min"), 1, 0, 300);
        Assert.Equal(R(1, 20), law.Constant.Evaluate(20));
        Assert.Equal((Rational)1, law.Order);
        Assert.Throws<ArgumentException>(() => Kinetics.Arrhenius(new Quantity(3, "1/s"), 2, 0, 300));
    }
}
