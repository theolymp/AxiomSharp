using AxiomSharp.Calculus;
using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;
using Xunit;
using static AxiomSharp.Circuits.CircuitNode;

namespace AxiomSharp.Circuits.Tests;

public class ScatteringTests
{
    private static double D(Expression e) => Real.FromExpression(e).ToDouble();

    private static void Same(ComplexExpression expected, ComplexExpression actual)
    {
        Assert.Equal(D(expected.Real), D(actual.Real), 1e-8);
        Assert.Equal(D(expected.Imaginary), D(actual.Imaginary), 1e-8);
    }

    private static void Exact(ComplexExpression expected, ComplexExpression actual)
    {
        Assert.Equal(expected.Real, actual.Real);
        Assert.Equal(expected.Imaginary, actual.Imaginary);
    }

    [Fact]
    public void RandomRoundTripsAreExact()
    {
        var random = new Random(112);
        Expression Number() => new Rational(random.Next(-20, 21), random.Next(1, 6));
        int compared = 0;
        for (int round = 0; round < 210; round++)
        {
            var m = new ComplexExpression[2, 2];
            for (int i = 0; i < 2; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    m[i, j] = new(Number(), Number());
                }
            }

            Si<ElectricResistance> z1 = random.Next(1, 100), z2 = random.Next(1, 100);
            var s = (round % 3) switch
            {
                0 => ScatteringParameters.FromImpedance(m, z1, z2),
                1 => ScatteringParameters.FromAdmittance(m, z1, z2),
                _ => ScatteringParameters.FromChain(m[0, 0], m[0, 1], m[1, 0], m[1, 1], z1, z2),
            };
            if (s is null)
            {
                continue;
            }

            var back = (round % 3) switch { 0 => s.ToImpedance(), 1 => s.ToAdmittance(), _ => s.ToChain() };
            if (back.Status == PortMatrixStatus.DoesNotExist)
            {
                continue;
            }

            compared++;
            for (int i = 0; i < 2; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    Exact(m[i, j], back[i, j]);
                }
            }
        }

        Assert.True(compared >= 200, $"only {compared}");
    }

    [Fact]
    public void SingularConversionsSayDoesNotExist()
    {
        // a single series element has no Z matrix, a single shunt element no Y matrix
        var zero = ComplexExpression.FromReal(0);
        var one = ComplexExpression.FromReal(1);
        var series = ScatteringParameters.FromChain(one, ComplexExpression.FromReal(50), zero, one, 50)!;
        Assert.Equal(PortMatrixStatus.DoesNotExist, series.ToImpedance().Status);
        Assert.Equal(PortMatrixStatus.Found, series.ToAdmittance().Status);
        Assert.Throws<InvalidOperationException>(() => series.ToImpedance()[0, 0]);
        var shunt = ScatteringParameters.FromChain(one, zero, one, one, 50)!;
        Assert.Equal(PortMatrixStatus.DoesNotExist, shunt.ToAdmittance().Status);
        var isolator = ScatteringParameters.Of(zero, one, zero, zero, 50);
        Assert.Equal(PortMatrixStatus.DoesNotExist, isolator.ToChain().Status);
        Assert.Equal(PropertyVerdict.No, isolator.IsReciprocal);
        Assert.Equal(PropertyVerdict.No, isolator.IsLossless);
        Assert.Equal(PropertyVerdict.Yes, isolator.IsPassive);
    }

    [Fact]
    public void LosslessLadderIsUnitary()
    {
        Circuit circuit =
        [
            new Capacitor("c1", "a", "0", new Rational(1, 50)),
            new Inductor("l", "a", "b", 40),
            new Capacitor("c2", "b", "0", new Rational(1, 70)),
        ];
        var s = circuit.Scattering(1, [50, 75], (new CircuitNode("a"), Ground), (new CircuitNode("b"), Ground));
        Assert.Equal(PropertyVerdict.Yes, s.IsLossless);
        Assert.Equal(PropertyVerdict.Yes, s.IsReciprocal);
        Assert.Equal(PropertyVerdict.Yes, s.IsPassive);
        double power = Math.Pow(D(s.S11.Real), 2) + Math.Pow(D(s.S11.Imaginary), 2)
            + Math.Pow(D(s.S21.Real), 2) + Math.Pow(D(s.S21.Imaginary), 2);
        Assert.Equal(1, power, 1e-9);
    }

    [Fact]
    public void CircuitCascadeAndChainAgree()
    {
        CircuitNode a = new("a"), b = new("b"), c = new("c");
        Circuit first = [new Resistor("r1", "a", "b", 30), new Resistor("r2", "b", "0", 100)];
        Circuit second = [new Inductor("l", "b", "c", 20), new Capacitor("c", "c", "0", new Rational(1, 100))];
        var joined = first.Scattering(1, 50, (a, Ground), (b, Ground))
            .Cascade(second.Scattering(1, [75, 50], (b, Ground), (c, Ground)))!;
        Circuit both = [.. first.Elements, .. second.Elements];
        var direct = both.Scattering(1, 50, (a, Ground), (c, Ground));
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Same(direct[i, j], joined[i, j]);
            }
        }

        // loaded port 2: the input reflection is that of the input impedance
        var loaded = direct.InputReflection(100);
        Circuit terminated = [.. both.Elements, new Resistor("load", "c", "0", 100)];
        var one = terminated.Scattering(1, 50, (a, Ground));
        Same(one.S11, loaded.Coefficient);
        Same(one.S11, one.InputReflection().Coefficient);
    }

    [Fact]
    public void ReflectionFiguresAreExact()
    {
        // Γ = 1/3, SWR 2, return loss 20 log10 3
        var figures = ReflectionFigures.Of(100, 50);
        Assert.Equal((Expression)new Rational(1, 9), figures.SquaredMagnitude);
        Assert.Equal((Expression)2, figures.StandingWaveRatio);
        Assert.Equal(20 * Math.Log10(3), D(figures.ReturnLoss!), 1e-9);
        Assert.Null(ReflectionFigures.Of(50, 50).ReturnLoss);
        Assert.Null(ReflectionFigures.Of(ComplexImpedance.Open, 50).StandingWaveRatio);
        Assert.Throws<ArgumentOutOfRangeException>(() => ReflectionFigures.Of(100, -50));
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(10, 0)]
    [InlineData(25, -30)]
    [InlineData(200, 80)]
    [InlineData(50, 40)]
    [InlineData(20, 100)]
    public void MatchedNetworksDoNotReflect(int r, int x)
    {
        var omega = 2 * Expression.Pi * 1_000_000;
        var load = ComplexImpedance.Of(r, x);
        var result = Matching.LSections(omega, load, 50);
        Assert.Equal(MatchingStatus.Found, result.Status);
        Assert.NotEmpty(result.Solutions);
        foreach (var network in result.Solutions)
        {
            Assert.Equal((Expression)0, network.Reflection.SquaredMagnitude);
            var circuit = network.ToCircuit();
            var s = circuit.Scattering(omega, 50, (MatchingNetwork.Input, Ground));
            Same(ComplexExpression.FromReal(0), s.S11);
        }

        foreach (var end in (StubEnd[])[StubEnd.Open, StubEnd.Shorted])
        {
            var stubs = Matching.SingleStub(load, 50, end);
            Assert.Equal(2, stubs.Solutions.Length);
            foreach (var stub in stubs.Solutions)
            {
                Assert.Equal((Expression)0, stub.Reflection.SquaredMagnitude);

                // independent: the line and stub formulas in floating point
                double d = D(stub.Distance), l = D(stub.Length);
                Assert.InRange(d, 0, 0.5);
                Assert.InRange(l, 0, 0.5);
                var zl = new System.Numerics.Complex(r, x) / 50;
                var t = System.Numerics.Complex.ImaginaryOne * Math.Tan(2 * Math.PI * d);
                var y = ((1 / zl) + t) / (1 + ((1 / zl) * t));
                double theta = 2 * Math.PI * l;
                y += System.Numerics.Complex.ImaginaryOne * (end == StubEnd.Open ? Math.Tan(theta) : -1 / Math.Tan(theta));
                Assert.Equal(1, y.Real, 1e-7);
                Assert.Equal(0, y.Imaginary, 1e-7);
            }
        }
    }

    [Fact]
    public void ImpossibleMatchesSayWhy()
    {
        var reactive = Matching.LSections(1, ComplexImpedance.Of(0, 10), 50);
        Assert.Equal(MatchingStatus.Impossible, reactive.Status);
        Assert.Contains("no power", reactive.Reason, StringComparison.Ordinal);
        Assert.Equal(MatchingStatus.Impossible, Matching.LSections(1, ComplexImpedance.Open, 50).Status);
        Assert.Equal(MatchingStatus.Impossible, Matching.QuarterWave(ComplexImpedance.Of(100, 1), 50).Status);
        Assert.Equal(MatchingStatus.AlreadyMatched, Matching.LSections(1, 50, 50).Status);
        var quarter = Matching.QuarterWave(200, 50);
        Assert.Equal((Expression)100, quarter.Solutions[0].Impedance);
        Assert.Throws<ArgumentException>(() => Matching.QuarterWave(Expression.Variable("R"), 50));
    }

    [Fact]
    public void StabilityOfAnAmplifier()
    {
        ComplexExpression Real(int n, int d) => ComplexExpression.FromReal(new Rational(n, d));

        // S11 = 1/2, S12 = 1/10, S21 = 2, S22 = 2/5: Δ = 0, K = (1 - 1/4 - 4/25)/(2/5) = 59/40
        var s = ScatteringParameters.Of(Real(1, 2), Real(1, 10), Real(2, 1), Real(2, 5), 50);
        var stability = s.Stability();
        Assert.Equal(PropertyVerdict.Yes, stability.Unconditional);
        Assert.Equal((Expression)new Rational(59, 40), stability.RolletFactor);
        double k = 59.0 / 40;
        Assert.Equal(20 * (k - Math.Sqrt((k * k) - 1)), D(stability.MaximumGain!), 1e-9);

        // on the load circle |Γin| = 1
        var circle = stability.LoadCircle!;
        double gl = D(circle.Center.Real) + D(circle.Radius);
        Assert.Equal(1, Math.Abs(0.5 + (0.2 * gl / (1 - (0.4 * gl)))), 1e-9);

        var unilateral = ScatteringParameters.Of(Real(1, 2), Real(0, 1), Real(3, 1), Real(1, 2), 50).Stability();
        Assert.Null(unilateral.RolletFactor);
        Assert.Equal((Expression)16, unilateral.MaximumGain);
        var unstable = ScatteringParameters.Of(Real(9, 10), Real(1, 2), Real(3, 1), Real(9, 10), 50).Stability();
        Assert.Equal(PropertyVerdict.No, unstable.Unconditional);
        Assert.Null(unstable.MaximumGain);
    }

    [Fact]
    public void SmithChartDrawsGridAndPaths()
    {
        var chart = new SmithChart(50);
        chart.AddImpedances([25, 100, ComplexImpedance.Of(50, 50)], "load")
            .AddMatching(Matching.LSections(1, 100, 50).Solutions[0], "match")
            .AddCircle(new StabilityCircle(ComplexExpression.FromReal(2), 1), "circle");
        var svg = chart.ToSvg();
        Assert.Contains("<svg", svg, StringComparison.Ordinal);
        Assert.Contains("load", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void WorkedStepsAreRecorded()
    {
        using var steps = Steps.Record();
        _ = ThreePhaseSource.Star(230.Volts()).Feed(ThreePhaseLoad.Star(ComplexImpedance.Of(10, 5)));
        _ = Matching.LSections(1000, ComplexImpedance.Of(10, 0), 50.Ohms());
        Assert.NotEmpty(steps.Steps);
    }
}
