using AxiomSharp.Calculus;
using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Circuits.Tests;

public class ThreePhaseTests
{
    private static double D(Expression e) => Real.FromExpression(e).ToDouble();

    private static void Same(ComplexExpression expected, ComplexExpression actual)
    {
        Assert.Equal(D(expected.Real), D(actual.Real), 1e-8);
        Assert.Equal(D(expected.Imaginary), D(actual.Imaginary), 1e-8);
    }

    // at w = 1 a reactance x is an inductance x or a capacitance -1/x
    private static IEnumerable<CircuitElement> Branch(string name, string from, string to, int r, int x)
    {
        string middle = name + "m";
        yield return new Resistor(name + "r", from, x == 0 ? to : middle, r);
        if (x > 0)
        {
            yield return new Inductor(name + "l", middle, to, x);
        }
        else if (x < 0)
        {
            yield return new Capacitor(name + "c", middle, to, new Rational(1, -x));
        }
    }

    private static ComplexImpedance Z(int r, int x) => ComplexImpedance.Of(r, x);

    private static Circuit Sources(int u1, int u2, int u3, IEnumerable<CircuitElement> load) =>
    [
        new VoltageSource("u1", "1", "0", u1),
        new VoltageSource("u2", "2", "0", u2) { Phase = -2 * Expression.Pi / 3 },
        new VoltageSource("u3", "3", "0", u3) { Phase = 2 * Expression.Pi / 3 },
        .. load,
    ];

    private static ThreePhaseSource Source(int u1, int u2, int u3)
    {
        var turned = ThreePhaseSource.Star(1);
        ComplexExpression Scale(int u, ComplexExpression z) => new((u * z.Real).Simplify(), (u * z.Imaginary).Simplify());
        return ThreePhaseSource.Star(Scale(u1, turned.U1), Scale(u2, turned.U2), Scale(u3, turned.U3));
    }

    [Theory]
    [InlineData(230, 230, 230, 10, 5, 10, 5, 10, 5, 0)]
    [InlineData(230, 200, 180, 10, 5, 20, -4, 7, 0, 0)]
    [InlineData(230, 230, 230, 10, 5, 20, -4, 7, 0, 3)]
    [InlineData(100, 230, 150, 4, -3, 6, 8, 9, 1, 2)]
    public void StarAgreesWithNodeAnalysis(int u1, int u2, int u3, int r1, int x1, int r2, int x2, int r3, int x3, int neutral)
    {
        // neutral 0: none, otherwise its resistance
        var solution = Source(u1, u2, u3).Feed(
            ThreePhaseLoad.Star(Z(r1, x1), Z(r2, x2), Z(r3, x3)),
            neutral == 0 ? Neutral.None : Neutral.Through(neutral));
        var elements = Branch("a", "1", "n", r1, x1).Concat(Branch("b", "2", "n", r2, x2)).Concat(Branch("c", "3", "n", r3, x3));
        if (neutral != 0)
        {
            elements = elements.Append(new Resistor("rn", "n", "0", neutral));
        }

        var ac = Sources(u1, u2, u3, elements).SolveAc(1, AmplitudeScale.Rms);
        Same(ac.Voltage(new CircuitNode("n")), solution.StarPointShift!);
        Same(ac.Current("ar"), solution.LineCurrents[0]);
        Same(ac.Current("br"), solution.LineCurrents[1]);
        Same(ac.Current("cr"), solution.LineCurrents[2]);
        if (neutral != 0)
        {
            Same(ac.Current("rn"), solution.NeutralCurrent);
        }
        else
        {
            var meters = solution.TwoWattmeters();
            Assert.Equal(D(solution.TotalPower.Active), D(meters.First) + D(meters.Second), 1e-8);
        }

        // Tellegen: the sources give what the resistors take
        double taken = new[] { (r1, 0), (r2, 1), (r3, 2) }
            .Sum(p => p.Item1 * Math.Pow(D(solution.LineCurrentMagnitudes[p.Item2]), 2));
        Assert.Equal(taken, D(solution.TotalPower.Active), 1e-7);
    }

    [Fact]
    public void DeltaAgreesWithNodeAnalysisAndItsStar()
    {
        var source = Source(230, 210, 190);
        var load = ThreePhaseLoad.Delta(Z(30, 12), Z(20, -9), Z(45, 0));
        var solution = source.Feed(load);
        var elements = Branch("a", "1", "2", 30, 12).Concat(Branch("b", "2", "3", 20, -9)).Concat(Branch("c", "3", "1", 45, 0));
        var ac = Sources(230, 210, 190, elements).SolveAc(1, AmplitudeScale.Rms);
        Same(ac.Current("ar"), solution.PhaseCurrents[0]);
        Same(ac.Current("br"), solution.PhaseCurrents[1]);
        Same(ac.Current("cr"), solution.PhaseCurrents[2]);

        var star = source.Feed(load.ToStar());
        var back = load.ToStar().ToDelta();
        for (int i = 0; i < 3; i++)
        {
            Same(solution.LineCurrents[i], star.LineCurrents[i]);
        }

        Same(load.First.Value, back.First.Value);
        Same(load.Third.Value, back.Third.Value);
    }

    [Fact]
    public void BalancedValuesAreExact()
    {
        var solution = ThreePhaseSource.Delta(400).Feed(ThreePhaseLoad.Star(ComplexImpedance.Of(8, 6)));

        // |U_ph| = 400/sqrt 3, |I| = 40/sqrt 3, P = 3 I^2 R = 12800, Q = 9600
        Assert.Equal((Expression)12800, solution.TotalPower.Active);
        Assert.Equal((Expression)9600, solution.TotalPower.Reactive);
        Assert.Equal((Expression)16000, solution.TotalPower.Apparent);
        var meters = solution.TwoWattmeters();
        Assert.Equal(9600, D(meters.ReactiveIfBalanced!), 1e-8);
        Assert.True(solution.NeutralCurrent.Real is ConstantExpression { Value: var zero } && zero == Rational.Zero);
    }

    [Fact]
    public void LettersStayExact()
    {
        var r = Expression.Variable("R");
        var u = Expression.Variable("U");
        var solution = ThreePhaseSource.Star(u).Feed(ThreePhaseLoad.Star(ComplexImpedance.Of(r, 0)));

        // P = 3 U^2 / R
        Assert.Equal(3 * 4 * 4 / 2.0, D(solution.TotalPower.Active.Substitute("U", 4).Substitute("R", 2)), 1e-9);
        Assert.NotEmpty(solution.Conditions);
    }

    [Theory]
    [InlineData(PhaseConnection.Star)]
    [InlineData(PhaseConnection.Delta)]
    public void CompensationReachesThePowerFactor(PhaseConnection connection)
    {
        var source = ThreePhaseSource.Delta(400);
        var solution = source.Feed(ThreePhaseLoad.Star(ComplexImpedance.Of(8, 6)));
        var bank = solution.Compensate(50, new Rational(95, 100), connection);
        Assert.Equal(CompensationStatus.Found, bank.Status);

        // add the capacitors as admittance jwC and compute again
        double c = D(bank.Capacitance!);
        var x = -1 / (2 * Math.PI * 50 * c);
        var capacitor = ComplexImpedance.Of(0, Rational.FromDouble(x));
        var added = source.Feed(connection == PhaseConnection.Star ? ThreePhaseLoad.Star(capacitor) : ThreePhaseLoad.Delta(capacitor));
        double p = D(solution.TotalPower.Active), q = D(solution.TotalPower.Reactive) + D(added.TotalPower.Reactive);
        Assert.Equal(0.95, p / Math.Sqrt((p * p) + (q * q)), 1e-9);
        Assert.Equal(CompensationStatus.NotNeeded, solution.Compensate(50, new Rational(1, 2), connection).Status);
    }

    [Fact]
    public void ComponentsAndBack()
    {
        var one = new ComplexExpression(5, 1);
        var two = new ComplexExpression(-2, 3);
        var three = new ComplexExpression(0, -7);
        var parts = SymmetricalComponents.Of(one, two, three);
        var (a, b, c) = parts.ToPhases();
        Same(one, a);
        Same(two, b);
        Same(three, c);
        var balanced = ThreePhaseSource.Star(230, PhaseSequence.Negative);
        var negative = SymmetricalComponents.Of(balanced.U1, balanced.U2, balanced.U3);
        Same(ComplexExpression.FromReal(230), negative.Negative);
        Assert.Null(negative.NegativeUnbalance);
    }

    // a generator of three sources behind series impedances; the zero sequence comes from its grounding resistance
    [Theory]
    [InlineData(FaultKind.ThreePhase)]
    [InlineData(FaultKind.LineToLine)]
    [InlineData(FaultKind.LineToGround)]
    [InlineData(FaultKind.DoubleLineToGround)]
    public void FaultsAgreeWithNodeAnalysis(FaultKind kind)
    {
        const int r = 2, x = 5, rn = 3, rf = 1;
        var network = new SequenceNetwork(230, Z(r, x), Z(r, x), Z(r + (3 * rn), x));
        var result = network.Fault(kind, rf);

        List<CircuitElement> elements =
        [
            new VoltageSource("u1", "e1", "s", 230),
            new VoltageSource("u2", "e2", "s", 230) { Phase = -2 * Expression.Pi / 3 },
            new VoltageSource("u3", "e3", "s", 230) { Phase = 2 * Expression.Pi / 3 },
            new Resistor("rn", "s", "0", rn),
            .. Branch("a", "e1", "1", r, x),
            .. Branch("b", "e2", "2", r, x),
            .. Branch("c", "e3", "3", r, x),
        ];
        elements.AddRange(kind switch
        {
            FaultKind.ThreePhase => [new Resistor("f1", "1", "f", rf), new Resistor("f2", "2", "f", rf), new Resistor("f3", "3", "f", rf)],
            FaultKind.LineToLine => [new Resistor("f2", "2", "3", rf)],
            FaultKind.LineToGround => [new Resistor("f1", "1", "0", rf)],
            _ => [new VoltageSource("short", "2", "3", 0), new Resistor("f2", "3", "0", rf)],
        });
        Circuit circuit = [.. elements];
        var ac = circuit.SolveAc(1, AmplitudeScale.Rms);
        string[] lines = ["ar", "br", "cr"];
        for (int i = 0; i < 3; i++)
        {
            Same(ac.Current(lines[i]), result.Currents[i]);
            Same(ac.Voltage(new CircuitNode($"{i + 1}")), result.Voltages[i]);
        }
    }

    [Fact]
    public void OpenZeroSequenceCarriesNoGroundCurrent()
    {
        var network = new SequenceNetwork(230, Z(1, 4), Z(1, 4), ComplexImpedance.Open);
        var result = network.Fault(FaultKind.LineToGround);
        Same(ComplexExpression.FromReal(0), result.GroundCurrent);
        Same(ComplexExpression.FromReal(0), result.Voltages[0]);
        Same(ComplexExpression.FromReal(0), network.Fault(FaultKind.DoubleLineToGround).Voltages[2]);
    }

    [Theory]
    [InlineData(ClarkeScaling.AmplitudeInvariant)]
    [InlineData(ClarkeScaling.PowerInvariant)]
    public void ClarkeAndParkAreInvertible(ClarkeScaling scaling)
    {
        var angle = Expression.Variable("theta");
        var fixedFrame = Clarke.Transform((Expression)10, 3, -4, scaling);
        var back = fixedFrame.Park(angle).Inverse().Inverse();
        double At(Expression e) => D(e.Substitute("theta", new Rational(7, 10)).Simplify());
        Assert.Equal(10, At(back.First), 1e-9);
        Assert.Equal(3, At(back.Second), 1e-9);
        Assert.Equal(-4, At(back.Third), 1e-9);

        // power: u.i in both frames
        var i = Clarke.Transform((Expression)2, 5, 1, scaling);
        double factor = scaling == ClarkeScaling.PowerInvariant ? 1 : 1.5;
        double zero = scaling == ClarkeScaling.PowerInvariant ? 1 : 3;
        Assert.Equal((10 * 2) + (3 * 5) - (4 * 1),
            (factor * D((fixedFrame.Alpha * i.Alpha) + (fixedFrame.Beta * i.Beta))) + (zero * D(fixedFrame.Gamma * i.Gamma)), 1e-9);
    }

    [Fact]
    public void MisuseIsNamed()
    {
        Assert.Throws<ArgumentException>(() => ThreePhaseLoad.Star(0));
        Assert.Throws<ArgumentException>(() => ThreePhaseSource.Delta(
            ComplexExpression.FromReal(1), ComplexExpression.FromReal(1), ComplexExpression.FromReal(1)));
        Assert.Throws<ArgumentException>(() => ThreePhaseSource.Star(1).Feed(ThreePhaseLoad.Delta(1), Neutral.Solid));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clarke.Transform((Expression)1, 1, 1, (ClarkeScaling)7));
        var four = ThreePhaseSource.Star(1).Feed(ThreePhaseLoad.Star(1, 2, 3), Neutral.Solid);
        Assert.Throws<InvalidOperationException>(() => four.TwoWattmeters());
    }
}
