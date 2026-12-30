using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Circuits.Tests;

public partial class CircuitTests
{
    private static readonly Expression U = Expression.Variable("U");
    private static readonly Expression R = Expression.Variable("R");
    private static readonly Expression C = Expression.Variable("C");
    private static readonly Expression L = Expression.Variable("L");
    private static readonly Expression R1 = Expression.Variable("R1");
    private static readonly Expression R2 = Expression.Variable("R2");
    private static readonly Expression C1 = Expression.Variable("C1");
    private static readonly Expression C2 = Expression.Variable("C2");
    private static readonly Expression s = Circuit.S;

    // zero as a rational function, proved on the polynomial numerator
    private static void Same(Expression expected, Expression actual)
    {
        var difference = expected - actual;
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, [.. difference.GetVariables().DefaultIfEmpty("_")]);
        Assert.True(MultivariatePolynomials.ToQuotient(ring, difference, []).Numerator.IsZero, $"expected {expected}, got {actual}");
    }

    private static Expression Q(int n, int d = 1) => Expression.Constant(new Rational(n, d));

    private static VoltageSource Source(Expression u, string node = "in") => new("U", node, "0", u);

    private static void Balance(Circuit circuit)
    {
        var dc = circuit.SolveDc();
        Same(0, circuit.Aggregate(Q(0), (sum, e) => sum + dc.Power(e)));
    }

    [Fact]
    public void VoltageDivider()
    {
        // 12 V over 1000 + 2000: current 1/250, out = 2000/250 = 8; the source delivers 12/250
        Circuit c = [Source(12), new Resistor("R1", "in", "out", 1000), new Resistor("R2", "out", "gnd", 2000)];
        var dc = c.SolveDc();
        Assert.Equal(Q(8), dc.Voltage("out"));
        Assert.Equal(Q(4), dc.Voltage("in", "out"));
        Assert.Equal(Q(1, 250), dc.Current("R1"));
        Assert.Equal(Q(-1, 250), dc.Current("U"));
        Assert.Equal(Q(-6, 125), dc.Power("U"));
        Assert.Empty(dc.Conditions);
        Balance(c);
        Assert.Contains("V_{\\mathrm{out}}", dc.ToLatex());
    }

    [Fact]
    public void BalancedAndUnbalancedBridge()
    {
        static Circuit Bridge(int u, int r1, int r2, int r3, int r4) =>
        [
            Source(u, "a"), new Resistor("R1", "a", "b", r1), new Resistor("R2", "b", "0", r2),
            new Resistor("R3", "a", "c", r3), new Resistor("R4", "c", "0", r4), new Resistor("R5", "b", "c", 1),
        ];

        // r1/r2 = r3/r4: no current in the diagonal, b = 6 * 2/3
        var balanced = Bridge(6, 1, 2, 2, 4).SolveDc();
        Assert.Equal(Q(0), balanced.Current("R5"));
        Assert.Equal(Q(4), balanced.Voltage("b"));

        // node b: (b-1) + b/2 + (b-c) = 0, node c: (c-1)/3 + c + (c-b) = 0, so b = 16/29 and c = 11/29
        var unbalanced = Bridge(1, 1, 2, 3, 1).SolveDc();
        Assert.Equal(Q(16, 29), unbalanced.Voltage("b"));
        Assert.Equal(Q(11, 29), unbalanced.Voltage("c"));
        Assert.Equal(Q(5, 29), unbalanced.Current("R5"));
        Balance(Bridge(1, 1, 2, 3, 1));
    }

    [Fact]
    public void Superposition()
    {
        // (a-10)/2 + a/3 - 1 = 0: a = 36/5 = 6 (voltage source alone) + 6/5 (current source alone)
        static Circuit With(int u, int j) =>
        [
            Source(u), new Resistor("R1", "in", "a", 2), new Resistor("R2", "a", "0", 3), new CurrentSource("J", "0", "a", j),
        ];
        Assert.Equal(Q(36, 5), With(10, 1).SolveDc().Voltage("a"));
        Assert.Equal(Q(6), With(10, 0).SolveDc().Voltage("a"));
        Assert.Equal(Q(6, 5), With(0, 1).SolveDc().Voltage("a"));
        Balance(With(10, 1));
    }

    [Fact]
    public void RcLowPass()
    {
        // H = (1/sC) / (R + 1/sC) = 1/(1 + sRC)
        Circuit c = [Source(U), new Resistor("R", "in", "out", R), new Capacitor("C", "out", "0", C)];
        var h = c.ParametricTransferFunction("U", "out");
        Same(1 / (1 + (s * R * C)), h.Numerator / h.Denominator);
        var solution = c.SolveLaplace();
        Same(U / (1 + (s * R * C)), solution.Voltage("out"));
        Same(s * C * U / (1 + (s * R * C)), solution.Current("C"));
        Same(R + (1 / (s * C)), c.InputImpedance("U"));
        Assert.Contains(solution.Conditions, x => x.ToString()!.StartsWith('R'));
        var conditions = c.StabilityConditions();
        Assert.Equal(1, conditions.Degree);

        var i = c.ParametricTransferFunction("U", c["R"]);
        Same(s * C / (1 + (s * R * C)), i.Numerator / i.Denominator);
    }

    [Fact]
    public void SeriesResonantCircuit()
    {
        Circuit c = [Source(U), new Resistor("R", "in", "a", R), new Inductor("L", "a", "out", L), new Capacitor("C", "out", "0", C)];
        var h = c.ParametricTransferFunction("U", "out");
        Same(1 / ((s * s * L * C) + (s * R * C) + 1), h.Numerator / h.Denominator);
        Same(R + (s * L) + (1 / (s * C)), c.InputImpedance("U"));

        // at DC the capacitor carries the whole voltage and no current flows
        var dc = c.SolveDc();
        Same(U, dc.Voltage("out"));
        Same(0, dc.Current("L"));

        Circuit numbers = [Source(1), new Resistor("R", "in", "a", 3), new Inductor("L", "a", "out", 1), new Capacitor("C", "out", "0", Q(1, 2))];
        var g = numbers.TransferFunction("U", "out");
        Assert.Equal<Rational>([2, 3, 1], g.Denominator.Coefficients); // (1/2) s^2 + (3/2) s + 1, made monic
        Assert.Equal(new Rational(1), g.Evaluate(0));
        Assert.Equal(new Rational(1, 3), g.Evaluate(1)); // 2/(1 + 3 + 2)
        Assert.True(numbers.IsInternallyStable());
    }

    [Fact]
    public void OperationalAmplifiers()
    {
        Circuit inverting = [Source(U), new Resistor("R1", "in", "m", R1), new Resistor("R2", "m", "out", R2), new IdealOpAmp("A", "0", "m", "out")];
        Same(-R2 * U / R1, inverting.SolveDc().Voltage("out"));
        Same(R1, inverting.InputImpedance("U"));
        Balance(inverting);
        Assert.Throws<NotSupportedException>(() => inverting.IsInternallyStable());

        Circuit follower = [Source(U), new Resistor("R1", "m", "0", R1), new Resistor("R2", "m", "out", R2), new IdealOpAmp("A", "in", "m", "out")];
        Same((1 + (R2 / R1)) * U, follower.SolveDc().Voltage("out"));
        var infinite = Assert.Throws<InvalidOperationException>(() => follower.InputImpedance("U"));
        Assert.Contains("infinite", infinite.Message);
        Balance(follower);
    }

    [Fact]
    public void SallenKeyLowPass()
    {
        // unity gain: H = 1/(R1 R2 C1 C2 s^2 + C2 (R1 + R2) s + 1)
        Circuit c =
        [
            Source(U), new Resistor("R1", "in", "a", R1), new Resistor("R2", "a", "b", R2),
            new Capacitor("C1", "a", "out", C1), new Capacitor("C2", "b", "0", C2), new IdealOpAmp("A", "b", "out", "out"),
        ];
        var expected = 1 / ((R1 * R2 * C1 * C2 * s * s) + (C2 * (R1 + R2) * s) + 1);
        var h = c.ParametricTransferFunction("U", "out");
        Same(expected, h.Numerator / h.Denominator);
    }

    [Fact]
    public void FourStageLadderWithLetters()
    {
        Circuit ladder = [Source(U, "n0")];
        for (int k = 1; k <= 4; k++)
        {
            ladder += new Resistor($"R{k}", $"n{k - 1}", $"n{k}", Expression.Variable($"R{k}"));
            ladder += new Capacitor($"C{k}", $"n{k}", "0", Expression.Variable($"C{k}"));
        }

        var h = ladder.ParametricTransferFunction("U", "n4");
        Assert.Equal(Q(1), h.Numerator);

        // independent route: with all values 1 the chain matrices give 1 + 10s + 15s^2 + 7s^3 + s^4
        var at = h.At(("R1", 1), ("R2", 1), ("R3", 1), ("R4", 1), ("C1", 1), ("C2", 1), ("C3", 1), ("C4", 1));
        Assert.Equal<Rational>([1, 10, 15, 7, 1], at.Denominator.Coefficients);
        Assert.Equal(4, ladder.StabilityConditions().Degree);
    }

    [Fact]
    public void ControlledSources()
    {
        Circuit Base(CircuitElement controlled) =>
            [Source(2), new Resistor("Ri", "in", "0", 4), controlled, new Resistor("Ro", "out", "0", 10)];

        // control voltage 2, control current I(Ri) = 1/2
        var vcvs = Base(new VoltageControlledVoltageSource("E", "out", "0", "in", "0", 3));
        Assert.Equal(Q(6), vcvs.SolveDc().Voltage("out"));
        var vccs = Base(new VoltageControlledCurrentSource("G", "out", "0", "in", "0", 3));
        Assert.Equal(Q(-60), vccs.SolveDc().Voltage("out"));
        var ccvs = Base(new CurrentControlledVoltageSource("H", "out", "0", "Ri", 8));
        Assert.Equal(Q(4), ccvs.SolveDc().Voltage("out"));
        var cccs = Base(new CurrentControlledCurrentSource("F", "out", "0", "Ri", 6));
        Assert.Equal(Q(-30), cccs.SolveDc().Voltage("out"));
        foreach (var circuit in new[] { vcvs, vccs, ccvs, cccs })
        {
            Balance(circuit);
        }

        // controlled by the current of the voltage source (-1/2)
        Assert.Equal(Q(30), Base(new CurrentControlledCurrentSource("F", "out", "0", "U", 6)).SolveDc().Voltage("out"));
        var unknown = Base(new CurrentControlledCurrentSource("F", "out", "0", "nothing", 6));
        Assert.Throws<ArgumentException>(() => unknown.SolveDc());
    }

    [Fact]
    public void ACancelledModeStaysInTheModePolynomial()
    {
        // the RC branch across the ideal source does not show at the divider: H = 1/2, the mode s = -1/(RC) remains
        static Circuit With(int r) =>
        [
            Source(1), new Resistor("R1", "in", "out", 1), new Resistor("R2", "out", "0", 1),
            new Resistor("R3", "in", "x", r), new Capacitor("C", "x", "0", 1),
        ];
        var stable = With(2);
        Assert.Equal("1/2", stable.TransferFunction("U", "out").ToString());
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, ["s"]);
        var mode = ring.TryFromExpression(stable.ModePolynomial())!;
        Assert.True(mode.Evaluate(("s", new Rational(-1, 2))).IsZero);
        Assert.True(stable.IsInternallyStable());

        // a negative resistance gives the hidden mode s = +1/2
        Assert.Equal("1/2", With(-2).TransferFunction("U", "out").ToString());
        Assert.False(With(-2).IsInternallyStable());
    }

    [Fact]
    public void SeriesAndParallelResistances()
    {
        Circuit series = [Source(1, "a"), new Resistor("R1", "a", "b", 2), new Resistor("R2", "b", "c", 3), new Resistor("R3", "c", "0", 5)];
        Assert.Equal(Q(10), series.InputImpedance("U"));
        Circuit parallel = [new CurrentSource("J", "0", "a", 1), new Resistor("R1", "a", "0", 2), new Resistor("R2", "a", "0", 3), new Resistor("R3", "a", "0", 6)];
        Assert.Equal(Q(1), parallel.InputImpedance("J")); // 1/2 + 1/3 + 1/6 = 1
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void PowerBalanceOfRandomResistorNetworks(int seed)
    {
        var random = new Random(seed);
        int nodes = 3 + (seed % 4);
        Circuit c = [new VoltageSource("U", "n1", "0", random.Next(1, 20))];
        for (int i = 1; i <= nodes; i++)
        {
            // a tree keeps every node connected, the second resistor adds meshes
            c += new Resistor($"T{i}", $"n{i}", $"n{random.Next(i)}", random.Next(1, 20));
            c += new Resistor($"M{i}", $"n{i}", $"n{random.Next(nodes + 1)}", random.Next(1, 20));
        }

        c += new CurrentSource("J", "0", $"n{nodes}", random.Next(-9, 10));
        c += new VoltageControlledCurrentSource("G", "0", $"n{nodes}", "n1", "0", new Rational(1, 100));
        Balance(c);
    }

    [Fact]
    public void PowerBalanceWithLetters() =>
        Balance([Source(U), new Resistor("R1", "in", "a", R1), new Resistor("R2", "a", "0", R2), new CurrentSource("J", "0", "a", Expression.Variable("J"))]);

    private static string Error(Circuit circuit, bool dc = true) =>
        Assert.Throws<InvalidOperationException>(() => dc ? (CircuitResult)circuit.SolveDc() : circuit.SolveLaplace()).Message;

    [Fact]
    public void StructuralErrorsNameElementsAndNodes()
    {
        Assert.Contains("Floating node x, y", Error([Source(1), new Resistor("R", "in", "0", 1), new Resistor("R2", "x", "y", 1)]));
        Assert.Contains("ground", Error([new Resistor("R", "x", "y", 1)]));
        Assert.Contains("(U, V2)", Error([Source(1), new VoltageSource("V2", "in", "0", 1)], dc: false));

        Circuit inductor = [Source(1), new Inductor("L", "in", "0", 1)];
        Assert.Contains("(U, L)", Error(inductor));
        Same(1 / s, inductor.SolveLaplace().Current("L"));

        Circuit charged = [new CurrentSource("J", "0", "a", 1), new Capacitor("C", "a", "0", 1)];
        var cut = Error(charged);
        Assert.Contains("(J, C)", cut);
        Assert.Contains("node a", cut);
        Same(1 / s, charged.SolveLaplace().Voltage("a"));
        Assert.Contains("(J, K)", Error([new CurrentSource("J", "0", "a", 1), new CurrentSource("K", "a", "0", 1)], dc: false));
    }

    [Fact]
    public void TheDeterminantDecidesWithControlledSourcesAndOpAmps()
    {
        // v(a) - 1 v(a) = 0 says nothing
        Circuit self = [new VoltageControlledVoltageSource("E", "a", "0", "a", "0", 1), new Resistor("R", "a", "0", 1)];
        Assert.Contains("no unique solution", Error(self, dc: false));

        // an integrator: regular in s, singular at DC
        Circuit integrator = [Source(1), new Resistor("R", "in", "m", 1), new Capacitor("C", "m", "out", 1), new IdealOpAmp("A", "0", "m", "out")];
        Assert.Contains("no unique solution at DC", Error(integrator));
        Same(-1 / s, integrator.SolveLaplace().Voltage("out"));
    }

    [Fact]
    public void Arguments()
    {
        Circuit c = [Source(U), new Resistor("R", "in", "0", R)];
        Assert.Throws<ArgumentException>(() => c + new Resistor("R", "in", "0", 1));
        Assert.Throws<ArgumentException>(() => c + new Resistor("R2", "in", "0", 2 * s));
        Assert.Throws<ArgumentException>(() => c.SolveDc().Voltage("nowhere"));
        Assert.Throws<ArgumentException>(() => c.SolveDc().Current("nothing"));
        Assert.Throws<ArgumentException>(() => c.TransferFunction("U", "in"));
        Assert.Throws<ArgumentException>(() => c.ParametricTransferFunction("R", "in"));
        Assert.Throws<ArgumentException>(() => (c + new Resistor("Z", "in", "0", R - R)).SolveDc());
        Assert.Throws<NotSupportedException>(() => (c + new Resistor("Q", "in", "0", Expression.Sqrt(R))).SolveDc());
        Assert.Throws<ArgumentException>(() => (c + new Capacitor("C", "in", "0", C)).IsInternallyStable());

        Circuit same = [Source(U), new Resistor("R", "in", "0", R)];
        Assert.Equal(c, same);
        Assert.Equal(c.GetHashCode(), same.GetHashCode());
        Assert.Equal(CircuitNode.Ground, new CircuitNode("GND"));
        Assert.Equal("0", CircuitNode.Ground.ToString());
    }

    [Fact]
    public void WorkedSteps()
    {
        Circuit c = [Source(U), new Resistor("R", "in", "out", R), new Capacitor("C", "out", "0", C)];
        var steps = Steps.Capture(() => c.SolveLaplace());
        Assert.Contains(steps.Steps, x => x.Description == "Current balance at node out");
        Assert.Contains(steps.Steps, x => x.Description == "Solution");
    }
}
