using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Circuits.Tests;

public sealed class AnalogueDelayTests
{
    private static readonly Expression U = Expression.Variable("U"), R = Expression.Variable("R"), C = Expression.Variable("C"),
        t = Expression.Variable("t");

    private static Expression N(int n, int d = 1) => Expression.Constant(new Rational(n, d));


    private static void Same(Expression expected, Expression actual) =>
        Assert.Equal("0", (expected - actual).Simplify().ToString());

    private static TransientSolution LowPass(Expression u, Expression r, Expression c)
    {
        Circuit circuit = [new VoltageSource("U", "in", "0", u), new Resistor("R", "in", "out", r), new Capacitor("C", "out", "0", c)];
        return circuit.SolveTransient((VariableExpression)t);
    }

    [Fact]
    public void RcReachesHalfAfterRcLn2()
    {
        var step = LowPass(U, R, C);
        var half = step.TimeToReach("out", U / N(2));

        // U (1 - exp(-t/RC)) = U/2
        Same(R * C * Expression.Log(N(2)), half.Time);
        Same(R * C, half.TimeConstant);
        Assert.NotEmpty(half.Conditions);
        Same(R * C * Expression.Log(N(9)), step.RiseTime("out").Time);
        Assert.Throws<InvalidOperationException>(() => step.TimeToReach("out", U));
        Assert.Throws<NotSupportedException>(() => step.TimeToReach("out", N(1)));
    }

    [Fact]
    public void DischargeAndDivider()
    {
        Circuit discharge =
        [
            new VoltageSource("U", "in", "0", N(0)), new Resistor("R", "in", "out", N(3)),
            new Capacitor("C", "out", "0", N(2)) { InitialVoltage = N(8) },
        ];
        var fall = discharge.SolveTransient((VariableExpression)t).TimeToReach("out", N(2));
        Same(N(6) * Expression.Log(N(4)), fall.Time);

        // two equal resistors: the capacitor sees R/2 and ends at U/2
        Circuit divider =
        [
            new VoltageSource("U", "in", "0", N(10)), new Resistor("R1", "in", "out", N(4)), new Resistor("R2", "out", "0", N(4)),
            new Capacitor("C", "out", "0", N(1)),
        ];
        var response = divider.SolveTransient((VariableExpression)t);
        Same(N(2) * Expression.Log(N(2)), response.TimeToReach("out", N(5, 2)).Time);
    }

    [Fact]
    public void ElmoreOfALadderAndHalfTimeOfOneSection()
    {
        RcTree ladder = [new("a", "in", R, C), new("b", "a", R, C)];
        Same(N(3) * R * C, ladder.ElmoreDelay("b"));
        Same(N(2) * R * C, ladder.ElmoreDelay("a"));

        RcTree one = [new("a", "in", N(1), N(1))];
        var half = one.HalfTime("a", 40);
        // ln 2 = 0.6931471805599453094172321214581765680755...
        var ln2 = Rational.Parse("6931471805599453094172321214581765680755/10000000000000000000000000000000000000000");
        var error = half - ln2;
        Assert.True((error.IsNegative ? -error : error) < Rational.Parse("1/1000000000000000000000000000000000000000"));
        Assert.InRange(one.CrossingTime("a", new Rational(1, 2), 100).ToDouble(), 0.693147, 0.693148);
    }

    [Fact]
    public void HalfTimeOfABranchedTreeAgreesWithTheCircuitSolution()
    {
        RcTree tree = [new("a", "in", N(1), N(1)), new("b", "a", N(2), N(1)), new("c", "a", N(1), N(3))];
        var half = tree.HalfTime("b", 15);

        // independent route: transfer function of the circuit and its step response
        var voltage = tree.ToCircuit(N(1)).SolveTransient((VariableExpression)t).Voltage("b");
        Assert.InRange(voltage.Evaluate(new Binding("t", half)).ToDouble(), 0.5 - 1e-9, 0.5 + 1e-9);
        Assert.True(half < ((ConstantExpression)tree.ElmoreDelay("b")).Value);
    }

    [Fact]
    public void BounceTableSumsToTheDcValue()
    {
        var line = new TransmissionLine(N(50), N(1));
        var response = line.Drive(N(10), N(25), 100);

        Same(N(-1, 3), response.SourceReflection);
        Same(N(1, 3), response.LoadReflection);
        Same(N(20, 3), response.FirstWave);
        Same(N(8), response.FinalVoltage!);
        var table = response.Table(40);
        // 20/3 (1 + 1/3) at the first arrival, then the factor -1/9 per round trip
        Same(N(80, 9), table[0].LoadVoltage);
        Same(N(0), response.LoadVoltage(N(1, 2)));
        Same(N(80, 9), response.LoadVoltage(N(5, 2)));
        Same(N(20, 3), response.SourceVoltage(N(1)));
        var last = ((ConstantExpression)table[^1].LoadVoltage).Value - new Rational(8);
        Assert.True((last.IsNegative ? -last : last) < new Rational(1, 1_000_000_000));
        Assert.Contains("<svg", response.ToSvg(), StringComparison.Ordinal);
        // a negative source gives level labels below zero
        Assert.Contains(">-10</text>", new TransmissionLine(50, 1).Drive(-10, 25, 100).ToSvg(), StringComparison.Ordinal);
        Assert.Contains("array", response.ToLatex(2), StringComparison.Ordinal);
    }

    [Fact]
    public void OpenShortedMatchedAndTerminations()
    {
        var line = new TransmissionLine(N(50), N(1));

        var series = line.Drive(N(10), N(50), LineEnd.Open);    // half wave, doubled at the open end
        Same(N(10), series.LoadVoltage(N(1)));
        Same(N(5), series.SourceVoltage(N(3, 2)));
        Same(N(10), series.SourceVoltage(N(2)));

        var shorted = line.Drive(N(10), N(50), LineEnd.Shorted);
        Same(N(0), shorted.SourceVoltage(N(2)));
        Same(N(0), shorted.FinalVoltage!);

        var matched = line.Drive(N(10), N(0), LineEnd.Matched);
        Same(N(10), matched.LoadVoltage(N(1)));
        Same(N(10), matched.LoadVoltage(N(20)));

        Assert.Null(line.Drive(N(10), N(0), LineEnd.Open).FinalVoltage);
        Same(N(33), line.SeriesTermination(N(17)));
        Same(N(100), line.ParallelTermination(N(100)));
        Assert.Throws<InvalidOperationException>(() => line.SeriesTermination(N(60)));
        Assert.Throws<ArgumentException>(() => new TransmissionLine(N(0), N(1)));

        var cable = TransmissionLine.FromPerLength(N(1, 4), N(1, 10000), N(4));
        Same(N(50), cable.Impedance);
        Same(N(1, 50), cable.Delay);
    }

    [Fact]
    public void LineWithLetters()
    {
        var Z = Expression.Variable("Z");
        var response = new TransmissionLine(Z, Expression.Variable("T")).Drive(U, Z, LineEnd.Open);

        Same(U / N(2), response.FirstWave);
        Same(U, response.LoadVoltage(Expression.Variable("T")));
    }
}
