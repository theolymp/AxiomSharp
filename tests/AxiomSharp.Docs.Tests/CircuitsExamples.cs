using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/circuits.md.</summary>
public class CircuitsExamples
{
    [Fact]
    public void OperatingPoint()
    {
        #region OperatingPoint
        Circuit divider =
        [
            new VoltageSource("U", "in", "0", 12),
            new Resistor("R1", "in", "out", 1000),
            new Resistor("R2", "out", "0", 2000),
        ];

        var dc = divider.SolveDc();
        var v = dc.Voltage("out");      // 8
        var i = dc.Current("R1");       // 1/250, from "in" to "out"
        var p = dc.Power("U");          // -6/125: the source delivers
        #endregion

        Assert.Equal("8", v.ToString());
        Assert.Equal(Expression.Constant(new Rational(1, 250)), i);
        Assert.Equal(Expression.Constant(new Rational(-6, 125)), p);
    }

    [Fact]
    public void Letters()
    {
        #region Letters
        Expression u = Expression.Variable("U"), r = Expression.Variable("R"), c = Expression.Variable("C");
        Circuit lowPass = [new VoltageSource("U", "in", "0", u), new Resistor("R", "in", "out", r)];
        lowPass += new Capacitor("C", "out", "0", c);

        var h = lowPass.ParametricTransferFunction("U", "out");   // 1/(s C R + 1)
        var z = lowPass.InputImpedance("U");                      // (s C R + 1)/(s C)
        var stability = lowPass.StabilityConditions();            // for the natural mode s = -1/(R C)
        var conditions = lowPass.SolveLaplace().Conditions;       // R != 0 and the determinant != 0
        #endregion

        var s = Circuit.S;
        Assert.Equal(new AxiomSharp.Control.ParametricTransferFunction(1, (s * r * c) + 1, s), h);
        Assert.Equal(1, stability.Degree);
        Assert.Equal(2, conditions.Length);
        Assert.False(z.GetVariables().Count() < 3);
    }

    [Fact]
    public void Numbers()
    {
        #region Numbers
        Circuit sallenKey =
        [
            new VoltageSource("U", "in", "0", 1),
            new Resistor("R1", "in", "a", 1), new Resistor("R2", "a", "b", 1),
            new Capacitor("C1", "a", "out", 2), new Capacitor("C2", "b", "0", new Rational(1, 2)),
            new IdealOpAmp("A", "b", "out", "out"),
        ];

        var g = sallenKey.TransferFunction("U", "out");           // 1/(s^2 + s + 1)
        var dcGain = g.Evaluate(0);                               // 1
        #endregion

        Assert.Equal<Rational>([1, 1, 1], g.Denominator.Coefficients);
        Assert.Equal(Rational.One, dcGain);
    }

    [Fact]
    public void AcPower()
    {
        #region AcPower
        Circuit coil =
        [
            new VoltageSource("U", "in", "0", 10),
            new Resistor("R", "in", "a", 3),
            new Inductor("L", "a", "0", 4),
        ];

        var ac = coil.SolveAc(1, AmplitudeScale.Peak);
        var z = ac.InputImpedance("U");     // 3 + 4i
        var i = ac.Current("R");            // 6/5 - 8i/5
        var p = ac.ActivePower("R");        // 6
        var q = ac.ReactivePower("L");      // 8
        #endregion

        Assert.Equal("3", z.Real.ToString());
        Assert.Equal("4", z.Imaginary.ToString());
        Assert.Equal(Expression.Constant(new Rational(6, 5)), i.Real);
        Assert.Equal(Expression.Constant(new Rational(-8, 5)), i.Imaginary);
        Assert.Equal("6", p.ToString());
        Assert.Equal("8", q.ToString());
    }

    [Fact]
    public void Transient()
    {
        #region Transient
        Circuit sharing =
        [
            new Capacitor("C1", "a", "0", 1) { InitialVoltage = 3 },
            new Capacitor("C2", "a", "0", 2),
            new Resistor("R", "a", "0", 1),
        ];

        var t = Expression.Variable("t");
        var response = sharing.SolveTransient(t);
        var v0 = response.InitialVoltage("a");          // 1: the charge 3 is now on 3 F
        var moved = response.CurrentImpulses("C2");     // 2 coulomb as an impulse
        var v = response.Voltage("a");                  // exp(-t/3)
        #endregion

        Assert.Equal("1", v0.ToString());
        Assert.Equal("2", Assert.Single(moved).ToString());
        var at = v.Evaluate(EvaluationContext.Of(t.Is(3)).WithDigits(30)).ToDouble();
        Assert.Equal(Math.Exp(-1), at, 1e-12);
    }

    [Fact]
    public void Equivalents()
    {
        #region Equivalents
        Circuit divider =
        [
            new VoltageSource("U", "in", "0", 12),
            new Resistor("R1", "in", "out", 1000),
            new Resistor("R2", "out", "0", 2000),
        ];
        var thevenin = divider.TheveninDc("out", "0");    // 8 V behind 2000/3 ohm

        Circuit tee =
        [
            new Resistor("R1", "a", "m", 1),
            new Resistor("R2", "b", "m", 2),
            new Resistor("R3", "m", "0", 3),
        ];
        var two = tee.TwoPort(("a", "0"), ("b", "0"));
        var z = two.Z();                                  // [[4, 3], [3, 5]]
        var chain = two.Cascade(two).Abcd();
        #endregion

        Assert.Equal("8", thevenin.Voltage.ToString());
        Assert.Equal(Expression.Constant(new Rational(2000, 3)), thevenin.Impedance);
        Assert.Equal("4", z[0, 0].ToString());
        Assert.Equal("3", z[0, 1].ToString());
        // [[4/3, 11/3], [1/3, 5/3]] squared has 3 in the first place
        Assert.Equal("3", chain[0, 0].ToString());
    }

    [Fact]
    public void Simulation()
    {
        #region Simulation
        var t = Expression.Variable("t");
        GateNetwork ring = [new Gate("a", "NOT c", t), new Gate("b", "NOT a", t), new Gate("c", "NOT b", t)];
        var run = ring.Simulate();                       // run.Period == 6 t

        GateNetwork latch = [new Gate("q", "NOT (r OR p)", 1), new Gate("p", "NOT (s OR q)", 1)];
        var set = latch.Simulate(("s", Waveform.Pulse(10, 4)), ("r", Waveform.Constant(false)));
        bool q = set["q"].At(100);                       // true: the latch keeps the pulse
        #endregion

        Assert.Equal("0", (run.Period! - (6 * t)).Simplify().ToString());
        Assert.True(q);
        Assert.True(set.IsSettled);
    }

    [Fact]
    public void Hazard()
    {
        #region Hazard
        BooleanExpression multiplexer = "a AND NOT s OR b AND s";
        var hazard = multiplexer.FindHazards()[0];       // Static1 hazard when s changes with a = 1, b = 1
        var safe = multiplexer.RemoveStaticHazards();    // adds the consensus term a AND b
        #endregion

        Assert.Equal((HazardKind.Static1, "s"), (hazard.Kind, hazard.Input));
        Assert.Empty(safe.FindHazards());
        Assert.Equal(safe.ToString(), (multiplexer | hazard.Fix!).ToString());
    }

    [Fact]
    public void Paths()
    {
        #region Paths
        GateNetwork net =
        [
            new Gate("slow", "a", 6), new Gate("m", "slow AND s OR a AND NOT s", 1),
            new Gate("late", "m", 6), new Gate("y", "m AND s OR late AND NOT s", 1),
        ];
        var structure = net.AnalyzeTiming(required: 15);   // Delay 14, Slack("a") 1
        var real = net.TrueDelay();                        // 8: the two long ways need different values of s
        #endregion

        Assert.Equal("14", structure.Delay.ToString());
        Assert.Equal("1", structure.Slack("a").ToString());
        Assert.Equal("8", real.Delay.ToString());
        Assert.True(real.HasFalsePath);
    }

    [Fact]
    public void Clock()
    {
        #region Clock
        GateNetwork logic = [new Gate("d", "NOT q", new DelayRange(2, 4))];
        var register = new Register("r", "d", "q") { Setup = 1, Hold = 1, ClockToOutput = 2 };
        var clock = logic.AnalyzeClock(register);         // period >= 2 + 4 + 1 = 7, frequency 1/7
        #endregion

        Assert.Equal("7", clock.MinimumPeriod.ToString());
        Assert.Equal("1/7", clock.MaximumFrequency!.ToString());
        Assert.Empty(clock.HoldViolations);
    }

    [Fact]
    public void Threshold()
    {
        #region Threshold
        var (u, r, c, t) = (Expression.Variable("U"), Expression.Variable("R"), Expression.Variable("C"), Expression.Variable("t"));
        Circuit lowPass = [new VoltageSource("U", "in", "0", u), new Resistor("R", "in", "out", r), new Capacitor("C", "out", "0", c)];
        var half = lowPass.SolveTransient(t).TimeToReach("out", u / 2);   // R C ln 2

        RcTree wire = [new("a", "in", r, c), new("b", "a", r, c)];
        var elmore = wire.ElmoreDelay("b");                              // 3 R C, an estimate

        RcTree numbers = [new("a", "in", 1, 1), new("b", "a", 1, 1)];
        var exact = numbers.HalfTime("b", digits: 10);                   // about 2.22, below the estimate 3
        #endregion

        Assert.Equal("0", (half.Time - (r * c * Expression.Log(2))).Simplify().ToString());
        Assert.Equal("0", (elmore - (3 * r * c)).Simplify().ToString());
        Assert.InRange(exact.ToDouble(), 2.224, 2.226);
    }

    [Fact]
    public void Line()
    {
        #region Line
        var line = new TransmissionLine(impedance: 50, delay: 1);
        var response = line.Drive(10, sourceResistance: 25, load: 100);
        var first = response.LoadVoltage(1);                  // 80/9
        var final = response.FinalVoltage;                    // 8
        var table = response.Table(6);                        // the bounce table
        #endregion

        Assert.Equal("80/9", first.ToString());
        Assert.Equal("8", final!.ToString());
        Assert.Equal(6, table.Length);
    }

    [Fact]
    public void HardwareDescription()
    {
        #region Hdl
        GateNetwork mux = [new Gate("n", "NOT s", 1), new Gate("u", "a AND s", 2), new Gate("v", "b AND n", 2), new Gate("y", "u OR v", 1)];
        var options = new HdlOptions { ModuleName = "mux", Delays = true };       // omit Delays for synthesis

        var design = mux.ToVerilog(options);                                      // assign #2 u = a & s; ...
        var bench = mux.ToTestBench(HdlLanguage.Verilog, options,                 // expected values from Simulate
            ("a", Waveform.Constant(true)), ("b", Waveform.Constant(true)), ("s", Waveform.Toggle(true, 10, 20)));

        BooleanExpression f = "a AND NOT b";
        var vhdl = f.ToVhdl("y");                                                 // y <= a and (not b);
        #endregion

        Assert.Contains("assign #2 u = a & s;", design.Code);
        Assert.Contains("mux_tb", bench.Code);
        Assert.Contains("y <= a and (not b);", vhdl.Code);
    }

    [Fact]
    public void HardwareRegisters()
    {
        #region HdlRegisters
        GateNetwork next = [new Gate("d0", "q0 XOR en", 1), new Gate("d1", "q1 XOR (q0 AND en)", 2)];
        var options = new HdlOptions
        {
            ModuleName = "counter",
            Registers = [new Register("r0", "d0", "q0"), new Register("r1", "d1", "q1")],
            Outputs = ["q0", "q1"],
            Reset = "rst",
        };
        var design = next.ToVerilog(options);                                     // always @(posedge clk) ...
        #endregion

        Assert.Contains("always @(posedge clk)", design.Code);
    }

    [Fact]
    public void Spice()
    {
        #region Spice
        Circuit lowPass =
        [
            new VoltageSource("V1", "in", "0", 5),
            new Resistor("R1", "in", "out", 1500),
            new Capacitor("C1", "out", "0", new Rational(1, 1000000)),
        ];
        var netlist = lowPass.ToSpice(new() { Analyses = [".ac dec 10 1 100k", ".print ac v(out)"] }).Code;

        var model = lowPass.TransferFunction("V1", "out").ToVerilogA("lowpass");
        #endregion

        Assert.Contains("R1 in out 1500\nC1 out 0 0.000001\n", netlist);
        Assert.Contains("laplace_nd(V(in), '{2000.0}, '{2000.0, 3.0})", model);
    }
}
