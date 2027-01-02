using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;
using AxiomSharp.Units.Quantities;
using static AxiomSharp.Circuits.CircuitNode;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/circuits.md.</summary>
public class CircuitsExamples
{
    [Fact]
    public void OperatingPoint()
    {
        #region OperatingPoint
        Circuit.Nodes(out var vin, out var vout);
        var u = Part.VoltageSource(12);
        var r1 = Part.Resistor(1000);
        var r2 = Part.Resistor(2000);
        Circuit divider = [vin & u & Ground, vin & r1 & vout & r2 & Ground];

        var dc = divider.SolveDc();
        var v = dc.Voltage(vout);       // 8
        var i = dc.Current(r1);         // 1/250, from vin to vout
        var p = dc.Power(u);            // -6/125: the source delivers
        #endregion

        #region Plug
        var c = Part.Capacitor(1);
        Circuit filtered = [vin.Plug(u, Ground), vin.Plug(r1, vout, r2 | c, Ground)];
        #endregion

        Assert.Equal(Circuit.Create([vin & u & Ground, vin & r1 & vout & (r2 | c) & Ground]), filtered);

        Assert.Equal("8", v.ToString());
        Assert.Equal(Expression.Constant(new Rational(1, 250)), i);
        Assert.Equal(Expression.Constant(new Rational(-6, 125)), p);
    }

    [Fact]
    public void Strings()
    {
        #region Strings
        Circuit divider =
        [
            new VoltageSource("U", "in", "0", 12),
            new Resistor("R1", "in", "out", 1000),
            new Resistor("R2", "out", "0", 2000),
        ];
        var v = divider.SolveDc().Voltage("out");       // 8
        #endregion

        Assert.Equal("8", v.ToString());
    }

    [Fact]
    public void Blocks()
    {
        #region Blocks
        Circuit.Nodes(out var input, out var mid, out var output);
        var op = Part.IdealOpAmp();
        var r1 = Part.Resistor(1);
        Circuit stage =
        [
            input & r1 & mid & Part.Resistor(1) & op.Plus & Part.Capacitor(new Rational(1, 2)) & Ground,
            mid & Part.Capacitor(2) & output,
            op.Minus & op.Out & output,
        ];

        Circuit.Nodes(out var vin, out var vout);
        var u = Part.VoltageSource(1);
        var s1 = Part.Block(stage, input, output);
        var s2 = Part.Block(stage, input, output);
        Circuit filter = [vin & u & Ground, vin & s1 & s2 & vout];

        var h = filter.TransferFunction(u, vout);       // 1/(s^2 + s + 1)^2
        var first = filter.TransferFunction(u, s1.B);   // 1/(s^2 + s + 1)
        var inner = filter.TransferFunction(u, s2[mid]);
        var across = filter.SolveDc().Voltage(s2[r1]);  // 0: no current flows at DC
        #endregion

        Assert.Equal<Rational>([1, 2, 3, 2, 1], h.Denominator.Coefficients);
        Assert.Equal<Rational>([1, 1, 1], first.Denominator.Coefficients);
        Assert.NotEqual(h, inner);
        Assert.Equal("0", across.ToString());
        Assert.IsType<Resistor>(filter[s2[r1]]);
    }

    [Fact]
    public void Letters()
    {
        #region Letters
        var u = Var.New();
        var r = Var.New();
        var c = Var.New();
        Circuit.Nodes(out var vin, out var vout);
        var supply = Part.VoltageSource(u);
        Circuit lowPass = [vin & supply & Ground, vin & Part.Resistor(r) & vout];
        lowPass += vout & Part.Capacitor(c) & Ground;

        var h = lowPass.ParametricTransferFunction(supply, vout);   // 1/(s C R + 1)
        var z = lowPass.InputImpedance(supply);                     // (s C R + 1)/(s C)
        var stability = lowPass.StabilityConditions();              // for the natural mode s = -1/(R C)
        var conditions = lowPass.SolveLaplace().Conditions;         // R != 0 and the determinant != 0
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
        Circuit.Nodes(out var vin, out var mid, out var output);
        var u = Part.VoltageSource(1);
        var ra = Part.Resistor(1);
        var rb = Part.Resistor(1);
        var c1 = Part.Capacitor(2);
        var c2 = Part.Capacitor(new Rational(1, 2));
        var op = Part.IdealOpAmp();
        Circuit sallenKey =
        [
            vin & u & Ground,
            vin & ra & mid & rb & op.Plus & c2 & Ground,
            mid & c1 & output,
            op.Minus & op.Out & output,
        ];

        var g = sallenKey.TransferFunction(u, output);            // 1/(s^2 + s + 1)
        var dcGain = g.Evaluate(0);                               // 1
        #endregion

        Assert.Equal<Rational>([1, 1, 1], g.Denominator.Coefficients);
        Assert.Equal(Rational.One, dcGain);
    }

    [Fact]
    public void Mains()
    {
        #region Mains
        Circuit.Nodes(out var vin, out var vout);
        var u = Part.VoltageSource(230.Volts());
        var r = Part.Resistor(1.Kiloohms());
        var c = Part.Capacitor(10.Microfarads());
        Circuit low = [vin & u & Ground, vin & r & vout & c & Ground];

        var ac = low.SolveAc(50.Hertz(), AmplitudeScale.Rms);
        var v = ac.Voltage(c);              // 230 / (1 + j pi)
        #endregion

        Assert.Equal((100 * Expression.Pi).Simplify(), ac.AngularFrequency);
        // |v|^2 = 230^2 / (1 + pi^2)
        var square = ((v.Real * v.Real) + (v.Imaginary * v.Imaginary)).Evaluate().ToDouble();
        Assert.Equal(52900 / (1 + (Math.PI * Math.PI)), square, 1e-8);
    }

    [Fact]
    public void SiValues()
    {
        #region SiValues
        Si<AngularFrequency> mains = 50.Hertz();    // 100 pi rad/s
        Si<Angle> shift = 45.Degrees();             // pi / 4
        Si<Capacitance> c = 2.5.Nanofarads();       // 1/400000000 F
        Si<Capacitance> plain = 3;                  // 3 F
        #endregion

        Assert.Equal((100 * Expression.Pi).Simplify(), mains.Value);
        Assert.Equal((Expression.Pi / 4).Simplify(), shift.Value);
        Assert.Equal(Expression.Constant(new Rational(1, 400_000_000)), c.Value);
        Assert.Equal(Expression.Constant(new Rational(3)), plain.Value);
    }

    [Fact]
    public void AcPower()
    {
        #region AcPower
        Circuit.Nodes(out var vin, out var a);
        var u = Part.VoltageSource(10);
        var r = Part.Resistor(3);
        var l = Part.Inductor(4);
        Circuit coil = [vin & u & Ground, vin & r & a & l & Ground];

        var ac = coil.SolveAc(1, AmplitudeScale.Peak);
        var z = ac.InputImpedance(u);       // 3 + 4i
        var i = ac.Current(r);              // 6/5 - 8i/5
        var p = ac.ActivePower(r);          // 6
        var q = ac.ReactivePower(l);        // 8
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
        Circuit.Nodes(out var a);
        var c1 = Part.Capacitor(1, initialVoltage: 3);
        var c2 = Part.Capacitor(2);
        var r = Part.Resistor(1);
        Circuit sharing = [a & (c1 | c2 | r) & Ground];

        var t = Var.New();
        var response = sharing.SolveTransient(t);
        var v0 = response.InitialVoltage(a);            // 1: the charge 3 is now on 3 F
        var moved = response.CurrentImpulses(c2);       // 2 coulomb as an impulse
        var v = response.Voltage(a);                    // exp(-t/3)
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
        Circuit.Nodes(out var vin, out var vout);
        Circuit divider =
        [
            vin & Part.VoltageSource(12) & Ground,
            vin & Part.Resistor(1000) & vout & Part.Resistor(2000) & Ground,
        ];
        var thevenin = divider.TheveninDc(vout, Ground);  // 8 V behind 2000/3 ohm

        Circuit.Nodes(out var a, out var b, out var m);
        Circuit tee = [a & Part.Resistor(1) & m & Part.Resistor(2) & b, m & Part.Resistor(3) & Ground];
        var two = tee.TwoPort((a, Ground), (b, Ground));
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
        GateNetwork.Nets(out var a, out var b, out var s, out var na, out var nb, out var ns, out var y);
        GateNetwork mux =
        [
            new Gate(ns, !s, 1.Nanoseconds()), new Gate(na, a & ns, 2.Nanoseconds()),
            new Gate(nb, b & s, 2.Nanoseconds()), new Gate(y, na | nb, 2.Nanoseconds()),
        ];
        var run = mux.Simulate((s, Waveform.Pulse(10.Nanoseconds(), 4.Nanoseconds())),
            (a, Waveform.Constant(true)), (b, Waveform.Constant(false)));
        bool level = run[y].At(20.Nanoseconds());          // true: s is low again, y follows a
        var diagram = run.ToSvg(s, y);

        var t = Expression.Variable("t");                  // a delay as a letter
        GateNetwork.Nets(out var p, out var q, out var r);
        GateNetwork ring = [new Gate(p, !r, t), new Gate(q, !p, t), new Gate(r, !q, t)];
        var oscillation = ring.Simulate();                 // oscillation.Period == 6 t
        #endregion

        Assert.True(level);
        Assert.True(run.IsSettled);
        Assert.Contains(">y</text>", diagram);
        Assert.Equal("0", (oscillation.Period! - (6 * t)).Simplify().ToString());
    }

    [Fact]
    public void Latch()
    {
        #region Latch
        GateNetwork.Nets(out var set, out var reset, out var q, out var p);
        GateNetwork latch = [new Gate(q, !(reset | p), 1), new Gate(p, !(set | q), 1)];
        var run = latch.Simulate((set, Waveform.Pulse(10, 4)), (reset, Waveform.Constant(false)));
        bool kept = run[q].At(100);                      // true: the latch keeps the pulse
        #endregion

        Assert.True(kept);
        Assert.True(run.IsSettled);
    }

    [Fact]
    public void GateNames()
    {
        #region GateNames
        // nets from a file or from user input: their names instead of net objects
        GateNetwork read = [new Gate("n", "NOT s", 1), new Gate("y", "a AND n", 2)];
        var run = read.Simulate(("s", Waveform.Constant(false)), ("a", Waveform.Constant(true)));
        bool level = run["y"].At(10);
        #endregion

        Assert.True(level);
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
        GateNetwork.Nets(out var a, out var s, out var slow, out var m, out var late, out var y);
        GateNetwork net =
        [
            new Gate(slow, a, 6.Nanoseconds()), new Gate(m, slow & s | a & !s, 1.Nanoseconds()),
            new Gate(late, m, 6.Nanoseconds()), new Gate(y, m & s | late & !s, 1.Nanoseconds()),
        ];
        var structure = net.AnalyzeTiming(required: 15.Nanoseconds());
        var slack = structure.Slack(a).ToDuration();       // 1 ns, exact
        var real = net.TrueDelay();                        // 8 ns: the two long ways need different values of s
        #endregion

        Assert.Equal(14.Nanoseconds().AsBaseUnit(), structure.Delay.ToDuration().AsBaseUnit().ToDouble(), 1e-18);
        Assert.Equal(new Rational(1, 1_000_000_000), slack.AsBaseUnit());
        Assert.Equal((Expression)new Rational(8, 1_000_000_000), real.Delay);
        Assert.True(real.HasFalsePath);
    }

    [Fact]
    public void Clock()
    {
        #region Clock
        GateNetwork.Nets(out var q, out var d);
        GateNetwork logic = [new Gate(d, !q, new DelayRange(2.Nanoseconds(), 4.Nanoseconds()))];
        var register = new Register("r", d, q) { ClockToOutput = 2.Nanoseconds() }
            .WithTiming(setup: 1.Nanoseconds(), hold: 1.Nanoseconds());
        var clock = logic.AnalyzeClock(register);          // period >= 2 + 4 + 1 = 7 ns
        #endregion

        Assert.Equal(new Rational(7, 1_000_000_000), clock.MinimumPeriod.ToDuration().AsBaseUnit());
        Assert.Equal("1000000000/7", clock.MaximumFrequency!.ToString());
        Assert.Empty(clock.HoldViolations);
    }

    [Fact]
    public void Threshold()
    {
        #region Threshold
        var (u, r, c, t) = (Expression.Variable("U"), Expression.Variable("R"), Expression.Variable("C"), Expression.Variable("t"));
        Circuit.Nodes(out var vin, out var vout);
        Circuit lowPass = [vin & Part.VoltageSource(u) & Ground, vin & Part.Resistor(r) & vout & Part.Capacitor(c) & Ground];
        var half = lowPass.SolveTransient(t).TimeToReach(vout, u / 2);    // R C ln 2

        Circuit.Nodes(out var source, out var a, out var b);
        RcTree wire = [new(a, source, r, c), new(b, a, r, c)];
        var elmore = wire.ElmoreDelay(b);                                // 3 R C, an estimate

        RcTree board =
        [
            new(a, source, 1.Kiloohms(), 2.Picofarads()), new(b, a, 1.Kiloohms(), 2.Picofarads()),
        ];
        var estimate = board.ElmoreDelay(b);                             // 6 ns, exact
        var exact = board.HalfTime(b, digits: 10);                       // seconds, about 4.45 ns
        #endregion

        Assert.Equal("0", (half.Time - (r * c * Expression.Log(2))).Simplify().ToString());
        Assert.Equal("0", (elmore - (3 * r * c)).Simplify().ToString());
        Assert.Equal((Expression)new Rational(6, 1_000_000_000), estimate);
        Assert.InRange(exact.ToDouble(), 4.448e-9, 4.452e-9);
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
        GateNetwork.Nets(out var a, out var b, out var s, out var n, out var u, out var v, out var y);
        GateNetwork mux =
        [
            new Gate(n, !s, 1.Nanoseconds()), new Gate(u, a & s, 2.Nanoseconds()),
            new Gate(v, b & n, 2.Nanoseconds()), new Gate(y, u | v, 1.Nanoseconds()),
        ];
        var options = new HdlOptions { ModuleName = "mux", Delays = true };       // omit Delays for synthesis

        var design = mux.ToVerilog(options);                                      // assign #2 u = a & s; ...
        var bench = mux.ToTestBench(HdlLanguage.Verilog, options,                 // expected values from Simulate
            (a, Waveform.Constant(true)), (b, Waveform.Constant(true)),
            (s, Waveform.Toggle(true, 10.Nanoseconds(), 20.Nanoseconds())));

        BooleanExpression f = a & !b;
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
        GateNetwork.Nets(out var en, out var q0, out var q1, out var d0, out var d1);
        GateNetwork next = [new Gate(d0, q0 ^ en, 1), new Gate(d1, q1 ^ (q0 & en), 2)];
        var options = new HdlOptions
        {
            ModuleName = "counter",
            Registers = [new Register("r0", d0, q0), new Register("r1", d1, q1)],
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
        Circuit.Nodes(out var vin, out var vout);
        var v1 = Part.VoltageSource(5);
        var r1 = Part.Resistor(1500);
        var c1 = Part.Capacitor(new Rational(1, 1000000));
        Circuit lowPass = [vin & v1 & Ground, vin & r1 & vout & c1 & Ground];
        var netlist = lowPass.ToSpice(new() { Analyses = [".ac dec 10 1 100k", ".print ac v(vout)"] }).Code;

        var model = lowPass.TransferFunction(v1, vout).ToVerilogA("lowpass");
        #endregion

        Assert.Contains("r1 vin vout 1500\nc1 vout 0 0.000001\n", netlist);
        Assert.Contains("laplace_nd(V(in), '{2000.0}, '{2000.0, 3.0})", model);
    }

    [Fact]
    public void ThreePhaseStar()
    {
        #region ThreePhaseStar
        var supply = ThreePhaseSource.Delta(400.Volts());
        var solved = supply.Feed(ThreePhaseLoad.Star(ComplexImpedance.Of(8, 6)));

        var active = solved.TotalPower.Active;        // 12800 W
        var reactive = solved.TotalPower.Reactive;    // 9600 var
        var meters = solved.TwoWattmeters();          // their sum is 12800 W
        var bank = solved.Compensate(50.Hertz(), new Rational(95, 100), PhaseConnection.Delta);
        #endregion

        Assert.Equal((Expression)12800, active);
        Assert.Equal((Expression)9600, reactive);
        Assert.Equal((Expression)12800, meters.Total);
        Assert.Equal(CompensationStatus.Found, bank.Status);

        // C = (9600 - 12800 tan(acos 0.95)) / (3 * 2 pi 50 * 400^2)
        var expected = (9600 - (12800 * Math.Tan(Math.Acos(0.95)))) / (3 * 100 * Math.PI * 160000);
        Assert.Equal(expected, Real.FromExpression(bank.Capacitance!).ToDouble(), 1e-12);
    }

    [Fact]
    public void BusFaults()
    {
        #region BusFaults
        var j = (int x) => ComplexImpedance.Of(0, x);
        var bus = new SequenceNetwork(100.Volts(), j(2), j(2), j(1));

        var ground = bus.Fault(FaultKind.LineToGround).GroundCurrent;   // -60j A
        var three = bus.Fault(FaultKind.ThreePhase).Currents[0];        // -50j A
        var turned = Clarke.Transform(10, -5, -5, ClarkeScaling.AmplitudeInvariant);   // alpha = 10
        #endregion

        Assert.Equal((Expression)(-60), ground.Imaginary);
        Assert.Equal((Expression)(-50), three.Imaginary);
        Assert.Equal((Expression)10, turned.Alpha);
    }

    [Fact]
    public void ScatteringOfAPad()
    {
        #region ScatteringOfAPad
        CircuitNode a = new("a"), m = new("m"), b = new("b");
        Circuit pad =
        [
            new Resistor("r1", a, m, new Rational(50, 3)),
            new Resistor("r2", m, Ground, new Rational(200, 3)),
            new Resistor("r3", m, b, new Rational(50, 3)),
        ];
        var s = pad.Scattering(50.Hertz(), 50.Ohms(), (a, Ground), (b, Ground));

        var transmitted = s.S21.Real;      // 1/2: a 6 dB pad
        var loss = s.InsertionLoss;        // 20 log10 2
        var passive = s.IsPassive;         // Yes
        var z = s.ToImpedance()[0, 1];     // 200/3
        #endregion

        Assert.Equal((Expression)new Rational(1, 2), transmitted);
        Assert.Equal(20 * Math.Log10(2), Real.FromExpression(loss!).ToDouble(), 1e-9);
        Assert.Equal(PropertyVerdict.Yes, passive);
        Assert.Equal((Expression)new Rational(200, 3), z.Real);
    }

    [Fact]
    public void MatchingAnAntenna()
    {
        #region MatchingAnAntenna
        var load = ComplexImpedance.Of(10, 0);
        var match = Matching.LSections(2 * Fn.Pi * 1000000, load, 50.Ohms());
        var first = match.Solutions[0];
        var remaining = first.Reflection.SquaredMagnitude;   // 0, from the element values
        var stub = Matching.SingleStub(load, 50.Ohms(), StubEnd.Open).Solutions[0];

        var chart = new SmithChart(50.Ohms()).AddMatching(first, "L-section");
        string svg = chart.ToSvg();
        #endregion

        Assert.Equal(MatchingStatus.Found, match.Status);
        Assert.Equal((Expression)0, remaining);
        Assert.Equal((Expression)0, stub.Reflection.SquaredMagnitude);
        Assert.Contains("L-section", svg, StringComparison.Ordinal);
    }
}
