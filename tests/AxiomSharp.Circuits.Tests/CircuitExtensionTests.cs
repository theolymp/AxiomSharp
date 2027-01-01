using AxiomSharp.Calculus;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Circuits.Tests;

public partial class CircuitTests
{
    private static readonly VariableExpression t = Expression.Variable("t");

    private static double At(Expression f, Rational time) => f.Evaluate(EvaluationContext.Of(t.Is(time)).WithDigits(30)).ToDouble();

    private static double Value(Expression f) => f.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    private static Circuit Net(params CircuitElement[] elements) => Circuit.Create(elements);

    private static Matrix M(Expression a, Expression b, Expression c, Expression d) => new(new[,] { { a, b }, { c, d } });

    private static void Same(Matrix expected, TwoPortParameters actual)
    {
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Same(expected[i, j], actual[i, j]);
            }
        }
    }

    // series R = 3, L = 4 at omega = 1: Z = 3 + 4i, I = 10 / Z = 6/5 - 8i/5
    private static Circuit SeriesRl(Expression? phase = null) =>
    [
        new VoltageSource("U", "in", "0", 10) { Phase = phase }, new Resistor("R", "in", "a", 3), new Inductor("L", "a", "0", 4),
    ];

    [Fact]
    public void AcPhasorsAndPower()
    {
        var ac = SeriesRl().SolveAc(1, AmplitudeScale.Peak);
        Same(Q(6, 5), ac.Current("R").Real);
        Same(Q(-8, 5), ac.Current("R").Imaginary);
        Same(3, ac.InputImpedance("U").Real);
        Same(4, ac.InputImpedance("U").Imaginary);
        Same(4, ac.Impedance("L").Imaginary);
        // |I|^2 = 4: P = 4 * 3 / 2 = 6, Q = 4 * 4 / 2 = 8, the source delivers both
        Same(6, ac.ActivePower("R"));
        Same(8, ac.ReactivePower("L"));
        Same(-6, ac.ActivePower("U"));
        Same(-8, ac.ReactivePower("U"));
        Assert.Equal(10, Value(ac.ApparentPower("U")), 1e-9);
        Assert.Equal(-0.6, Value(ac.PowerFactor("U")), 1e-9);
        Assert.Equal(2, Value(AcSolution.Magnitude(ac.Current("R"))), 1e-9);
        Balance(SeriesRl(), ac);
        // RMS values: no factor 1/2
        Same(12, SeriesRl().SolveAc(1, AmplitudeScale.Rms).ActivePower("R"));
        // i(t) = 6/5 cos t + 8/5 sin t, times sqrt 2 for RMS
        double expected = (1.2 * Math.Cos(0.5)) + (1.6 * Math.Sin(0.5));
        Assert.Equal(expected, At(ac.CurrentAt("R", t), new Rational(1, 2)), 1e-9);
        Assert.Equal(expected * Math.Sqrt(2), At(SeriesRl().SolveAc(1, AmplitudeScale.Rms).CurrentAt("R", t), new Rational(1, 2)), 1e-9);
    }

    private static void Balance(Circuit circuit, AcSolution ac)
    {
        var sum = circuit.Elements.Where(e => e is not MutualInductance).Select(e => ac.ComplexPower(e.Name)).Aggregate((a, b) => a + b);
        Assert.Equal(0, Value(sum.Real), 1e-9);
        Assert.Equal(0, Value(sum.Imaginary), 1e-9);
    }

    [Fact]
    public void AcPhaseAndLetters()
    {
        // a phase of pi/2 turns the phasors by i: I = 8/5 + 6i/5; a phase of 1 rad stays symbolic
        var turned = SeriesRl(Expression.Pi / 2).SolveAc(1, AmplitudeScale.Peak);
        Assert.Equal(1.6, Value(turned.Current("R").Real), 1e-9);
        Assert.Equal(1.2, Value(turned.Current("R").Imaginary), 1e-9);
        var circuit = SeriesRl(1);
        var one = circuit.SolveAc(1, AmplitudeScale.Peak);
        Assert.Equal((1.2 * Math.Cos(1)) + (1.6 * Math.Sin(1)), Value(one.Current("R").Real), 1e-9);
        Balance(circuit, one);

        var w = Expression.Variable("w");
        Circuit lowPass = [Source(U), new Resistor("R", "in", "out", R), new Capacitor("C", "out", "0", C)];
        var ac = lowPass.SolveAc(w, AmplitudeScale.Rms);
        var norm = 1 + (w * w * R * R * C * C);
        Same(U / norm, ac.Voltage("out").Real);
        Same(-U * w * R * C / norm, ac.Voltage("out").Imaginary);
        Same(0, ac.ActivePower("C"));
        Same(-(U * U) * w * C / norm, ac.ReactivePower("C"));
        Assert.Contains(ac.Conditions, c => c.ToString()!.Contains("Im", StringComparison.Ordinal));
        Assert.Contains(ac.Conditions, c => c is Condition.Relation { Kind: RelationKind.Greater });
    }

    [Fact]
    public void AcErrors()
    {
        Circuit tank = [Source(1), new Inductor("L", "in", "a", 1), new Capacitor("C", "a", "0", 1)];
        var resonance = Assert.Throws<InvalidOperationException>(() => tank.SolveAc(1, AmplitudeScale.Peak));
        Assert.Contains("omega = 1", resonance.Message);
        Same(0, tank.SolveAc(2, AmplitudeScale.Peak).ActivePower("L"));
        Assert.Throws<ArgumentException>(() => tank.SolveAc(0, AmplitudeScale.Peak));
        Assert.Throws<NotSupportedException>(() => SeriesRl(1).SolveDc());
        Assert.Throws<NotSupportedException>(() => SeriesRl(1).SolveLaplace());
        Assert.Throws<InvalidOperationException>(() => SeriesRl().SolveAc(AmplitudeScale.Peak));
    }

    [Fact]
    public void AcSuperposition()
    {
        // two sources in series over 1 ohm: i = cos t + cos 2t, P = 1/2 + 1/2
        Circuit c =
        [
            new VoltageSource("U1", "a", "0", 1) { AngularFrequency = 1 }, new VoltageSource("U2", "in", "a", 1) { AngularFrequency = 2 },
            new Resistor("R", "in", "0", 1),
        ];
        var ac = c.SolveAc(AmplitudeScale.Peak);
        Assert.Equal(2, ac.Solutions.Length);
        Assert.Equal(Math.Cos(0.5) + Math.Cos(1), At(ac.CurrentAt("R", t), new Rational(1, 2)), 1e-9);
        Assert.Equal(Math.Cos(0.5) + Math.Cos(1), At(ac.VoltageAt("in", t), new Rational(1, 2)), 1e-9);
        Same(1, ac.ActivePower("R"));
        Assert.Throws<InvalidOperationException>(() => c.SolveAc(1, AmplitudeScale.Peak));
    }

    [Fact]
    public void IdealTransformer()
    {
        // n = 2 and 100 ohm: the primary sees n^2 R = 400; v2 = 5, i1 = 10/400, i2 = -2 i1
        Circuit c = [Source(10), new IdealTransformer("T", "in", "0", "out", "0", 2), new Resistor("R", "out", "0", 100)];
        var dc = c.SolveDc();
        Assert.Equal(Q(5), dc.Voltage("out"));
        Assert.Equal(Q(1, 40), dc.Current("T"));
        Assert.Equal(Q(-1, 20), dc.SecondaryCurrent("T"));
        Assert.Equal(Q(0), dc.Power("T"));
        Balance(c);
        var ac = c.SolveAc(3, AmplitudeScale.Peak);
        Same(400, ac.InputImpedance("U").Real);
        Same(0, ac.ComplexPower("T").Real);
        Balance(c, ac);

        Circuit isolated = [Source(10), new IdealTransformer("T", "in", "0", "x", "y", 2), new Resistor("R", "x", "y", 100)];
        var error = Assert.Throws<InvalidOperationException>(isolated.SolveDc);
        Assert.Contains("secondary of T", error.Message);
        Assert.Contains("R", error.Message);
    }

    [Fact]
    public void CoupledInductors()
    {
        // Z = i w L1 + w^2 M^2 / (R + i w L2) = 4i + 4/(1 + i) = 2 + 2i with coupling factor 1
        Circuit Coupled(Expression m) =>
        [
            Source(1), new Inductor("L1", "in", "0", 4), new Inductor("L2", "out", "0", 1), new MutualInductance("K", "L1", "L2", m),
            new Resistor("R", "out", "0", 1),
        ];
        var z = Coupled(2).SolveAc(1, AmplitudeScale.Peak).InputImpedance("U");
        Same(2, z.Real);
        Same(2, z.Imaginary);
        // the other winding sense changes the sign of the output, not the impedance
        var plus = Coupled(2).SolveAc(1, AmplitudeScale.Peak).Voltage("out");
        var minus = Coupled(-2).SolveAc(1, AmplitudeScale.Peak).Voltage("out");
        Same(0, plus.Real + minus.Real);
        Same(0, plus.Imaginary + minus.Imaginary);
        Assert.Throws<ArgumentException>(() => Coupled(3).SolveLaplace());
        // with a letter the passivity condition 4 - M^2 >= 0 is listed
        Assert.Contains(Coupled(Expression.Variable("M")).SolveLaplace().Conditions,
            c => c is Condition.Relation { Kind: RelationKind.GreaterOrEqual });
        Balance(Coupled(2), Coupled(2).SolveAc(1, AmplitudeScale.Peak));
        Circuit bad = [Source(1), new Inductor("L1", "in", "0", 1), new MutualInductance("K", "L1", "L2", 1)];
        Assert.Throws<ArgumentException>(bad.SolveLaplace);
    }

    // x' = dx/dt numerically checked against the element law at a few times
    private static void Vanishes(Expression residual)
    {
        foreach (var time in new Rational[] { new(1, 10), 1, new(5, 2) })
        {
            Assert.Equal(0, At(residual, time), 1e-9);
        }
    }

    [Fact]
    public void StepAndInitialValue()
    {
        Circuit charge = [Source(1), new Resistor("R", "in", "out", 1), new Capacitor("C", "out", "0", 1)];
        var response = charge.SolveTransient(t);
        Vanishes(response.Voltage("out") - (1 - Expression.Exp(-t)));
        Same(0, response.InitialVoltage("out"));
        Same(1, response.InitialCurrent("C"));
        Assert.Empty(response.CurrentImpulses("C"));

        Circuit discharge = [Source(0), new Resistor("R", "in", "out", 1), new Capacitor("C", "out", "0", 1) { InitialVoltage = 5 }];
        Vanishes(discharge.SolveTransient(t).Voltage("out") - (5 * Expression.Exp(-t)));
        Same(5, discharge.SolveTransient(t).InitialVoltage("out"));
    }

    [Fact]
    public void DifferentialEquationsHold()
    {
        // L i' + R i + v = sin 2t, C v' = i, v(0) = 1, i(0) = 2
        Circuit c =
        [
            Source(Expression.Sin(2 * t)), new Resistor("R", "in", "a", 2),
            new Inductor("L", "a", "b", 1) { InitialCurrent = 2 }, new Capacitor("C", "b", "0", new Rational(1, 5)) { InitialVoltage = 1 },
        ];
        var response = c.SolveTransient(t);
        Expression i = response.Current("L"), v = response.Voltage("b");
        Vanishes(i.Differentiate(t) + (2 * i) + v - Expression.Sin(2 * t));
        Vanishes((v.Differentiate(t) / 5) - i);
        Same(2, response.InitialCurrent("L"));
        Same(1, response.InitialVoltage("b"));
    }

    [Fact]
    public void CapacitorLoopConservesChargeAndReportsImpulses()
    {
        // 1 F at 3 V in parallel with 2 F at 0 V: 3 coulomb on 3 F give 1 V at 0+, 2 coulomb move as an impulse
        Circuit c =
        [
            new Capacitor("C1", "a", "0", 1) { InitialVoltage = 3 }, new Capacitor("C2", "a", "0", 2), new Resistor("R", "a", "0", 1),
        ];
        var response = c.SolveTransient(t);
        Same(1, response.InitialVoltage("a"));
        Same(-2, Assert.Single(response.CurrentImpulses("C1")));
        Same(2, Assert.Single(response.CurrentImpulses("C2")));
        Vanishes(response.Voltage("a") - Expression.Exp(-t / 3));

        // a step across a capacitor charges it at once
        Circuit across = [Source(7), new Capacitor("C", "in", "0", 2)];
        Same(-14, Assert.Single(across.SolveTransient(t).CurrentImpulses("U")));
        Same(7, across.SolveTransient(t).InitialVoltage("in"));
    }

    [Fact]
    public void InductorCutConservesFlux()
    {
        // 1 H at 3 A in series with 2 H at 0 A: flux 3 over 3 H gives 1 A at 0+
        Circuit c =
        [
            new Inductor("L1", "0", "a", 1) { InitialCurrent = 3 }, new Inductor("L2", "a", "b", 2), new Resistor("R", "b", "0", 1),
        ];
        var response = c.SolveTransient(t);
        Same(1, response.InitialCurrent("L1"));
        Same(1, response.InitialCurrent("L2"));
        Assert.Single(response.VoltageImpulses("a"));
        Vanishes(response.Current("R") - Expression.Exp(-t / 3));
    }

    [Fact]
    public void TransientWithLettersHasCases()
    {
        Circuit c = [Source(U), new Resistor("R", "in", "a", R), new Inductor("L", "a", "b", L), new Capacitor("C", "b", "0", C)];
        var response = c.SolveTransient(t);
        Assert.True(response.CurrentCases("L").Count > 1);
        Assert.Throws<InvalidOperationException>(() => response.Current("L"));
        Same(0, response.InitialCurrent("L"));
        Assert.NotEmpty(response.Conditions);
        Assert.Throws<ArgumentException>(() => c.SolveTransient(Expression.Variable("R")));
    }

    private static void SameTransfer(Circuit circuit, CircuitNode node, int order)
    {
        var model = circuit.ToStateSpace([node]);
        Assert.Equal(order, model.States.Length);
        var h = circuit.TransferFunction(model.Inputs[0], node);
        var g = model.Model.ToTransferFunction();
        foreach (var s0 in new Rational[] { new(1, 3), 2, 7 })
        {
            Assert.Equal(h.Evaluate(s0), g.Evaluate(s0));
        }
    }

    [Fact]
    public void StateSpaceModels()
    {
        Circuit rlc = [Source(1), new Resistor("R", "in", "a", 2), new Inductor("L", "a", "b", 3), new Capacitor("C", "b", "0", 4)];
        SameTransfer(rlc, "b", 2);
        Assert.Equal(["v(C)", "i(L)"], rlc.ToStateSpace(["b"]).States.ToArray());

        // parallel capacitors: one state
        SameTransfer(
            [Source(1), new Resistor("R", "in", "a", 1), new Capacitor("C1", "a", "0", 1), new Capacitor("C2", "a", "0", 2)], "a", 1);

        // capacitive divider: the state follows the source directly, v(mid) = s C1 / (s (C1 + C2) + 1/R) U
        Circuit divider = [Source(1), new Capacitor("C1", "in", "mid", 1), new Capacitor("C2", "mid", "0", 3), new Resistor("R", "mid", "0", 1)];
        SameTransfer(divider, "mid", 1);
        var model = divider.ToStateSpace(["mid"]);
        Assert.False(model.InputShift[0, 0].IsZero);

        // a current that needs u' has no state space model
        Circuit across = [Source(1), new Capacitor("C", "in", "0", 1), new Resistor("R", "in", "a", 1), new Capacitor("C2", "a", "0", 1)];
        Assert.Throws<NotSupportedException>(() => across.ToStateSpace([], ["C"]));
        Assert.Equal(["v(C2)"], across.ToStateSpace(["a"]).States.ToArray());

        // a mode that no output shows stays in A: the branch across the ideal source
        Circuit hidden =
        [
            Source(1), new Resistor("R1", "in", "0", 1), new Resistor("R2", "in", "a", 1), new Capacitor("C", "a", "0", 1),
        ];
        Assert.Equal(1, hidden.ToStateSpace(["in"]).Model.A.Rows);

        // coupled inductors: two states, one with coupling factor 1
        Circuit Coupled(int m) =>
        [
            Source(1), new Resistor("R1", "in", "a", 1), new Inductor("L1", "a", "0", 4), new Inductor("L2", "out", "0", 1),
            new MutualInductance("K", "L1", "L2", m), new Resistor("R2", "out", "0", 1),
        ];
        SameTransfer(Coupled(1), "out", 2);
        SameTransfer(Coupled(2), "out", 1);

        Assert.Throws<NotSupportedException>(() => Net(Source(1), new Resistor("R", "in", "0", R)).ToStateSpace(["in"]));
    }

    [Fact]
    public void StateSpaceWithTwoInputsAndCurrentOutputs()
    {
        // every entry of C (sI - A)^-1 B + D equals the transfer function of the circuit from that source
        Circuit c =
        [
            Source(1), new CurrentSource("I", "0", "b", 1), new Resistor("R1", "in", "a", 2), new Inductor("L", "a", "b", 3),
            new Capacitor("C", "b", "0", 4), new Resistor("R2", "b", "0", 5),
        ];
        var model = c.ToStateSpace(["b"], ["R1", "C"]).Model;
        foreach (var s0 in new Rational[] { new(1, 3), 2 })
        {
            var a = model.A;
            Expression D(int i, int j) => Expression.Constant(i == j ? s0 : Rational.Zero) - a[i, j];
            var det = (D(0, 0) * D(1, 1)) - (D(0, 1) * D(1, 0));
            Expression[,] inverse = { { D(1, 1) / det, -D(0, 1) / det }, { -D(1, 0) / det, D(0, 0) / det } };
            string[] sources = ["U", "I"];
            for (int input = 0; input < 2; input++)
            {
                TransferFunction[] expected =
                    [c.TransferFunction(sources[input], (CircuitNode)"b"), c.TransferFunction(sources[input], c["R1"]), c.TransferFunction(sources[input], c["C"])];
                for (int output = 0; output < 3; output++)
                {
                    Expression g = model.D[output, input];
                    for (int i = 0; i < 2; i++)
                    {
                        for (int j = 0; j < 2; j++)
                        {
                            g += model.C[output, i] * inverse[i, j] * model.B[j, input];
                        }
                    }

                    Same(expected[output].Evaluate(s0), g);
                }
            }
        }
    }

    [Fact]
    public void TheveninAndNorton()
    {
        // divider 12 V, 1000 and 2000 ohm: 8 V behind 2000/3 ohm
        Circuit c = [Source(12), new Resistor("R1", "in", "out", 1000), new Resistor("R2", "out", "0", 2000)];
        var thevenin = c.TheveninDc("out", "0");
        Same(8, thevenin.Voltage);
        Same(Q(2000, 3), thevenin.Impedance);
        var norton = c.NortonDc("out", "0");
        Same(Q(3, 250), norton.Current);
        Same(Q(3, 2000), norton.Admittance);
        Same(Q(2000, 3), c.Thevenin("out", "0").Impedance);

        Circuit ideal = [Source(12), new Resistor("R", "in", "0", 1)];
        Same(0, ideal.TheveninDc("in", "0").Impedance);
        Assert.Contains("Norton", Assert.Throws<InvalidOperationException>(() => ideal.NortonDc("in", "0")).Message);

        Circuit current = [new CurrentSource("I", "0", "a", 2)];
        Same(2, current.NortonDc("a", "0").Current);
        Same(0, current.NortonDc("a", "0").Admittance);
        Assert.Contains("Thevenin", Assert.Throws<InvalidOperationException>(() => current.TheveninDc("a", "0")).Message);
        Assert.Throws<ArgumentException>(() => c.Thevenin("out", "nowhere"));
    }

    [Fact]
    public void TwoPortParameterSets()
    {
        // T network with arms 1 and 2 and shunt 3: Z = [[4, 3], [3, 5]], det 11
        Circuit c = [new Resistor("R1", "a", "m", 1), new Resistor("R2", "b", "m", 2), new Resistor("R3", "m", "0", 3)];
        var two = c.TwoPort(("a", "0"), ("b", "0"));
        Same(M(4, 3, 3, 5), two.Z());
        Same(M(Q(5, 11), Q(-3, 11), Q(-3, 11), Q(4, 11)), two.Y());
        Same(M(Q(11, 5), Q(3, 5), Q(-3, 5), Q(1, 5)), two.H());
        Same(M(Q(4, 3), Q(11, 3), Q(1, 3), Q(5, 3)), two.Abcd());
        Assert.True(two.IsReciprocal);
        Assert.False(two.IsSymmetric);
        Same(M(4, 3, 3, 5), TwoPort.FromY(two.Y().Values).Z());
        Same(M(4, 3, 3, 5), TwoPort.FromH(two.H().Values).Z());
        Same(M(4, 3, 3, 5), TwoPort.FromAbcd(two.Abcd().Values).Z());
        Same(M(8, 6, 6, 10), two.Series(two).Z());
        Same(M(8, 6, 6, 10), TwoPort.FromY(two.Parallel(two).Y().Values.ScalarMultiply(Q(1, 4))).Y() is var y ? TwoPort.FromY(y.Values).Z() : null!);

        // a series element has no Z, an ideal transformer neither Z nor Y
        var series = Net(new Resistor("R", "a", "b", R), new Resistor("Rg", "b", "0", 1)).TwoPort(("a", "0"), ("b", "0"));
        Same(M(1, 1, 0, 1), Net(new Resistor("R", "a", "b", 1)).TwoPort(("a", "0"), ("b", "0")).Abcd());
        var two2 = Net(new Resistor("R", "a", "b", R)).TwoPort(("a", "0"), ("b", "0"));
        Assert.Contains("Z parameters", Assert.Throws<InvalidOperationException>(() => two2.Z()).Message);
        Same(M(1, 2 * R, 0, 1), two2.Cascade(two2).Abcd());
        Assert.True(series.IsReciprocal);

        var transformer = Net(new IdealTransformer("T", "a", "0", "b", "0", 3)).TwoPort(("a", "0"), ("b", "0"));
        Same(M(3, 0, 0, Q(1, 3)), transformer.Abcd());
        Assert.Throws<InvalidOperationException>(() => transformer.Z());
        Assert.Throws<InvalidOperationException>(() => transformer.Y());
        Assert.True(transformer.IsReciprocal);

        Circuit amplifier =
        [
            new Resistor("Ri", "a", "0", 10), new VoltageControlledCurrentSource("G", "b", "0", "a", "0", 2), new Resistor("Ro", "b", "0", 5),
        ];
        Assert.False(amplifier.TwoPort(("a", "0"), ("b", "0")).IsReciprocal);
        Assert.True(TwoPort.FromZ(M(4, 3, 3, 4)).IsSymmetric);
    }
}
