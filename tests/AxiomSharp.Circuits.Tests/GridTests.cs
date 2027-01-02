using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Circuits.Tests;

/// <summary>Load flow and per unit.</summary>
public class GridTests
{
    private static double D(Expression value) => value.Evaluate(20).ToDouble();

    [Fact]
    public void NewtonFindsTheHighVoltageOfTheClosedForm()
    {
        var source = GridBus.Slack(400);
        var load = GridBus.Load(10_000, 5_000);
        var line = new GridLine(source, load, ComplexImpedance.Of(0.5, 1));
        var result = LoadFlow.Solve(line);
        var exact = LoadFlow.TwoBus(400, ComplexImpedance.Of(0.5, 1), 10_000, 5_000);

        Assert.Equal(LoadFlowStatus.Converged, result.Status);
        Assert.Equal(TwoBusStatus.TwoSolutions, exact.Status);
        Assert.Equal(D(exact.Solutions[0].Magnitude.Value), D(result[load].Voltage.Value), 1e-10);
        Assert.Equal(D(exact.Solutions[0].Phasor.Imaginary), D(result[load].Phasor.Imaginary), 1e-10);
        Assert.Equal(D(exact.Solutions[0].Losses.Value), D(result[line].Losses.Value), 1e-8);

        // both solutions satisfy V = E - Z conj(S / V)
        foreach (var v in exact.Solutions)
        {
            var voltage = new Complex(D(v.Phasor.Real), D(v.Phasor.Imaginary));
            var current = Complex.Conjugate(new Complex(10_000, 5_000) / voltage);
            Assert.Equal(0, (400 - new Complex(0.5, 1) * current - voltage).Magnitude, 1e-9);
        }
    }

    [Fact]
    public void PowersBalanceWithGeneratorAndJunction()
    {
        var slack = GridBus.Slack(20_000);
        var generator = GridBus.Generator(2_000_000, 20_100);
        var node = GridBus.Junction();
        var city = GridBus.Load(5_000_000, 2_000_000);
        var lines = new[]
        {
            new GridLine(slack, node, ComplexImpedance.Of(1, 3)),
            new GridLine(node, city, ComplexImpedance.Of(1, 2)),
            new GridLine(node, generator, ComplexImpedance.Of(2, 4)),
            new GridLine(slack, generator, ComplexImpedance.Of(2, 5)),
        };

        var result = LoadFlow.Solve(lines, 10);

        Assert.Equal(LoadFlowStatus.Converged, result.Status);
        var injected = new[] { slack, generator, node, city }.Sum(b => D(result[b].ActivePower.Value));
        var reactive = new[] { slack, generator, node, city }.Sum(b => D(result[b].ReactivePower.Value));
        Assert.Equal(lines.Sum(l => D(result[l].Losses.Value)), injected, 1e-6);
        Assert.Equal(lines.Sum(l => D(result[l].ReactiveLosses.Value)), reactive, 1e-6);
        Assert.Equal(20_100, D(result[generator].Voltage.Value), 1e-8);
        Assert.Equal(-5_000_000, D(result[city].ActivePower.Value), 1e-6);
        Assert.Equal(0, D(result[node].ActivePower.Value), 1e-6);
    }

    [Fact]
    public void TheCollapseLimitHasOneSolutionAndBeyondItNone()
    {
        // resistive line and load: P max = E^2 / (4 R) = 100^2 / 4 = 2500 W at half the voltage
        var line = ComplexImpedance.Of(1, 0);
        Assert.Equal(Expression.Constant(new Rational(2500)), LoadFlow.MaximumLoad(100, line, 1).Value);
        var limit = LoadFlow.TwoBus(100, line, 2500);
        Assert.Equal(TwoBusStatus.CollapseLimit, limit.Status);
        Assert.Equal(Expression.Constant(new Rational(50)), Assert.Single(limit.Solutions).Magnitude.Value);
        Assert.Equal(TwoBusStatus.NoSolution, LoadFlow.TwoBus(100, line, 2501).Status);

        var source = GridBus.Slack(100);
        var load = GridBus.Load(2600);
        var result = LoadFlow.Solve(new GridLine(source, load, line));
        Assert.NotEqual(LoadFlowStatus.Converged, result.Status);
        Assert.Throws<InvalidOperationException>(() => result[load]);
    }

    [Fact]
    public void AReactiveLoadReachesItsLimitWhereTheDiscriminantVanishes()
    {
        var line = ComplexImpedance.Of(1, 2);
        var p = LoadFlow.MaximumLoad(400, line, new Rational(4, 5)).Value;
        var exact = p.Evaluate(40);

        // just below: two solutions; just above: none
        Assert.Equal(TwoBusStatus.TwoSolutions, LoadFlow.TwoBus(400, line, exact - new Rational(1, 1_000_000), (exact - new Rational(1, 1_000_000)) * 3 / 4).Status);
        Assert.Equal(TwoBusStatus.NoSolution, LoadFlow.TwoBus(400, line, exact + new Rational(1, 1_000_000), (exact + new Rational(1, 1_000_000)) * 3 / 4).Status);
    }

    [Fact]
    public void GridMisuseThrows()
    {
        var a = GridBus.Slack(100);
        var b = GridBus.Load(1);
        var c = GridBus.Load(1);
        var d = GridBus.Load(1);
        var z = ComplexImpedance.Of(1, 1);
        Assert.Throws<ArgumentException>(() => new GridLine(a, a, z));
        Assert.Throws<ArgumentException>(() => new GridLine(a, b, ComplexImpedance.Of(0, 0)));
        Assert.Throws<ArgumentException>(() => new GridLine(a, b, ComplexImpedance.Open));
        Assert.Throws<ArgumentException>(() => LoadFlow.Solve());
        Assert.Throws<ArgumentException>(() => LoadFlow.Solve(new GridLine(b, c, z)));
        Assert.Throws<ArgumentException>(() => LoadFlow.Solve(new GridLine(a, b, z), new GridLine(c, d, z)));
        var result = LoadFlow.Solve(new GridLine(a, b, z));
        Assert.Throws<ArgumentException>(() => result[c]);
    }

    [Fact]
    public void PerUnitValuesChangeTheBaseExactly()
    {
        var own = PerUnitBase.ThreePhase(1_000_000, 400);
        var grid = PerUnitBase.ThreePhase(10_000_000, 400);
        var z = own.Impedance(ComplexImpedance.Of(0.008, 0.016));

        // Z base = 400^2 / 1 MVA = 0.16 ohm, so 0.05 + 0.1j per unit; ten times on ten times the power
        Assert.Equal(Expression.Constant(new Rational(1, 20)), z.Value.Real);
        Assert.Equal(Expression.Constant(new Rational(1, 2)), z.On(grid).Value.Real);
        Assert.Equal(z.Value.Imaginary, z.On(grid).On(own).Value.Imaginary);
        Assert.Equal(Expression.Constant(new Rational(2, 125)), z.On(grid).Ohms.Value.Imaginary);
        Assert.Throws<ArgumentException>(() => z + z.On(grid));
        Assert.Throws<ArgumentException>(() => z.On(PerUnitBase.SinglePhase(1, 1)));

        // I base = S / (sqrt 3 U)
        Assert.Equal(1_000_000 / (Math.Sqrt(3) * 400), D(own.BaseCurrent.Value), 1e-9);
        Assert.Equal(700, D(own.Current(700).Amperes.Value), 1e-9);
        Assert.Equal(700, D(own.Current(700).On(grid).Amperes.Value), 1e-9);
    }

    [Fact]
    public void ATransformerBetweenTwoBases()
    {
        var transformer = PerUnitTransformer.ThreePhase(630_000, 20_000, 420, new Rational(1, 100), new Rational(6, 100));
        var high = PerUnitBase.ThreePhase(1_000_000, 20_000);
        var low = PerUnitBase.ThreePhase(1_000_000, 400);
        var result = transformer.Between(high, low);

        // off-nominal ratio (20000/420)/(20000/400) = 20/21
        Assert.Equal(new Rational(20, 21), result.Ratio);
        Assert.Equal(Expression.Constant(new Rational(6, 100) * new Rational(100, 63)), result.Impedance.Value.Imaginary);
        // the same ohms seen from both sides differ by the square of the rated ratio
        var ohmsHigh = D(result.Impedance.Ohms.Value.Imaginary);
        var ohmsLow = D(result.SecondaryImpedance.Ohms.Value.Imaginary);
        Assert.Equal(Math.Pow(20_000.0 / 420, 2), ohmsHigh / ohmsLow, 1e-9);
    }
}
