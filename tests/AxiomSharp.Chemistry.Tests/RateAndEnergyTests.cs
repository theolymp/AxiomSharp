using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Chemistry.Tests;

public class RateAndEnergyTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    private static void Close(double expected, Expression actual, double tolerance = 1e-8) =>
        Assert.Equal(expected, actual.Evaluate(30).ToDouble(), tolerance);

    [Fact]
    public void RateLaws()
    {
        var k = R(1, 2);
        Close(1, new RateLaw(k, 0).Concentration(2, 2));
        Close(2 * Math.Exp(-1), new RateLaw(k, 1).Concentration(2, 2));
        // 1/c = 1/c0 + k t = 1/2 + 1
        Close(2.0 / 3, new RateLaw(k, 2).Concentration(2, 2));
        // 1/c^2 = 1/4 + 2 k t = 9/4
        Close(2.0 / 3, new RateLaw(k, 3).Concentration(2, 2));
        Close(2, new RateLaw(k, 0).HalfLife(2));
        Close(Math.Log(2) / 0.5, new RateLaw(k, 1).HalfLife(2));
        Close(1, new RateLaw(k, 2).HalfLife(2));
        Close(4, new RateLaw(k, 0).EndTime(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RateLaw(k, 0).Concentration(2, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RateLaw(-1, 1));
        // order 1/2: sqrt(c) falls by k t / 2: (2 - 1/4)^2 from c0 = 4, t = 1
        Close(3.0625, new RateLaw(k, R(1, 2)).Concentration(4, 1));
    }

    [Fact]
    public void ConsecutiveAndReversible()
    {
        var s = Kinetics.Consecutive(1, 2, 1, 1);
        double a = Math.Exp(-2), b = 2 * (Math.Exp(-1) - Math.Exp(-2));
        Close(a, s.A);
        Close(b, s.B);
        Close(1 - a - b, s.C);
        Close(Math.Log(2), s.PeakTime);
        Close(Math.Exp(-1), Kinetics.Consecutive(1, 1, 1, 1).B);
        var k = Expression.Variable("k");
        Assert.Single(Kinetics.Consecutive(1, k, 1, 1).Conditions);
        var (x, y) = Kinetics.Reversible(3, 0, 2, 1, 1);
        Close(1 + 2 * Math.Exp(-3), x);
        Close(2 - 2 * Math.Exp(-3), y);
    }

    [Fact]
    public void Mechanisms()
    {
        var chain = new Mechanism(("A -> B", 2), ("B -> C", 1));
        var at = chain.Solve(1, ("A", 1));
        var closed = Kinetics.Consecutive(1, 2, 1, 1);
        Close(closed.B.Evaluate(30).ToDouble(), at["B"]);
        Close(1, at["A"] + at["B"] + at["C"]);
        // 2 A -> D: d[A]/dt = -2 k A^2, d[D]/dt = k A^2
        var rates = new Mechanism(("2 A -> D", 3)).Rates();
        Assert.Equal(R(-24), rates["A"].Evaluate(30, ("A", 2)));
        Assert.Equal(R(12), rates["D"].Evaluate(30, ("A", 2)));
        Assert.Throws<NotSupportedException>(() => new Mechanism(("A + B -> C", 1)).Solve(1, ("A", 1)));
        Assert.Throws<FormatException>(() => new Mechanism(("A = B", 1)));
    }

    [Fact]
    public void Arrhenius()
    {
        const double gas = 8.31446261815324;
        var k1 = Kinetics.Arrhenius(1_000_000, 50_000, 300);
        Close(1e6 * Math.Exp(-50000 / (gas * 300)), k1);
        var k2 = Kinetics.Arrhenius(1_000_000, 50_000, 320);
        Close(50_000, Kinetics.ActivationEnergy(k1, 300, k2, 320), 1e-6);
    }

    [Fact]
    public void HessAndGibbs()
    {
        // C + O2 -> CO2 (-394), CO + 1/2 O2 -> CO2 (-283) give C + 1/2 O2 -> CO (-111)
        var result = Thermochemistry.Hess("2 C + O2 -> 2 CO",
            ("C + O2 -> CO2", -394), ("2 CO + O2 -> 2 CO2", -566));
        Assert.Equal("-222 J/mol", result.Value.ToString());
        Assert.Equal((R(2), R(-1)), (result.Factors[0], result.Factors[1]));
        Assert.Throws<InvalidOperationException>(() => Thermochemistry.Hess("H2 + O2 -> H2O2", ("C + O2 -> CO2", -394)));
        Assert.Throws<InvalidOperationException>(() => Thermochemistry.Hess("C + O2 -> CO2",
            ("C + O2 -> CO2", -394), ("2 C + 2 O2 -> 2 CO2", -700)));
        Assert.Equal("-572", Thermochemistry.OfReaction("H2 + O2 -> H2O", ("H2", 0), ("O2", 0), ("H2O", -286)).ToString());
        Assert.Equal("700 J/mol", Thermochemistry.Gibbs(1000, 300, 1).ToString());
        Assert.Equal("500 K", Thermochemistry.SwitchTemperature(1000, 2).ToString());
        Assert.Throws<InvalidOperationException>(() => Thermochemistry.SwitchTemperature(-1000, 2));
        var k = Thermochemistry.EquilibriumConstant(-5000, 300);
        Close(Math.Exp(5000 / (8.31446261815324 * 300)), k);
        Close(-5000, Thermochemistry.GibbsFromConstant(k, 300), 1e-6);
        // exothermic: K falls with temperature
        Assert.True(Thermochemistry.VanTHoff(10, 300, 400, -20_000).Evaluate(30) < R(10));
        Close(10 * Math.Exp(20000 / 8.31446261815324 * (1.0 / 400 - 1.0 / 300)), Thermochemistry.VanTHoff(10, 300, 400, -20_000));
    }

    [Fact]
    public void Gas()
    {
        // 1 mol at 273.15 K and 101325 Pa fills 22.414 L
        Close(0.022413969545, IdealGas.Volume(1, R(27315, 100), 101325), 1e-11);
        Assert.Equal("300 K", IdealGas.Temperature(IdealGas.Pressure(2, 300, 1), 1, 2).ToString());
        Close(2, IdealGas.Moles(IdealGas.Pressure(2, 300, 1), 1, 300));
        Assert.Equal("25 Pa", IdealGas.PartialPressures(100, 1, 3)[0].ToString());
    }

    [Fact]
    public void Cells()
    {
        const double f = 96485.33212331001, gas = 8.31446261815324;
        Close(f, ChemistryNumber(Electrochemistry.Faraday), 1e-6);
        // Daniell type: standard 1.10 V, Q = [Zn]/[Cu] = 100 lowers it by (RT/2F) ln 100
        var e = Electrochemistry.Nernst(R(11, 10), 2, 100, R(29815, 100));
        Close(1.1 - gas * 298.15 / (2 * f) * Math.Log(100), e);
        Assert.Equal("11/10 V", Electrochemistry.CellVoltage(R(34, 100), R(-76, 100)).ToString());
        Close(-2 * f * 1.1, Electrochemistry.Gibbs(R(11, 10), 2), 1e-6);
        Assert.True(Electrochemistry.EquilibriumConstant(R(11, 10), 2, 298).Evaluate(10) > R(1_000_000_000_000));
        // 1 A for 96485 s is very nearly one mole of electrons: half a mole of copper
        Close(63.546 / 2 * 96485 / f / 1000, Electrochemistry.Mass("Cu", 2, 1, 96485), 1e-9);

        static Expression ChemistryNumber(Rational r) => Expression.Constant(r);
    }
}
