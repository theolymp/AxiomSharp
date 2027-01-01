using AxiomSharp.Calculus;
using AxiomSharp.Circuits;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Circuits.CircuitNode;

namespace AxiomSharp.Circuits.Tests;

public class WiringQueryTests
{
    private static readonly Circuit Strings =
    [
        new VoltageSource("u", "vin", "0", 12),
        new Resistor("r", "vin", "vout", 2),
        new Capacitor("c", "vout", "0", 3),
        new Resistor("load", "vout", "0", 4),
    ];

    private static (Circuit Circuit, CircuitNode Vin, CircuitNode Vout, TwoTerminal U, TwoTerminal R, TwoTerminal C) Objects()
    {
        Circuit.Nodes(out var vin, out var vout);
        var u = Part.VoltageSource(12, "u");
        var r = Part.Resistor(2, "r");
        var c = Part.Capacitor(3, "c");
        var load = Part.Resistor(4, "load");
        return ([vin & u & Ground, vin & r & vout & c & Ground, vout & load & Ground], vin, vout, u, r, c);
    }

    private static void Same(Expression expected, Expression actual) => Assert.Equal("0", (expected - actual).Simplify().ToString());

    private static void Same(ComplexExpression expected, ComplexExpression actual)
    {
        Same(expected.Real, actual.Real);
        Same(expected.Imaginary, actual.Imaginary);
    }

    [Fact]
    public void DcByObjects()
    {
        var (o, vin, vout, u, r, c) = Objects();
        var (dc, s) = (o.SolveDc(), Strings.SolveDc());

        Same(s.Voltage("vout"), dc.Voltage(vout));
        Same(s.Voltage("vout"), dc.Voltage(r.B));
        Same(s.Voltage("vin", "vout"), dc.Voltage(r));
        Same(s.Voltage("vin", "vout"), dc.Voltage(vin, c.A));
        Same(s.Voltage("vin", "vout"), dc.Voltage(vin, vout));
        Same(s.Current("r"), dc.Current(r));
        Same(s.Power("u"), dc.Power(u));
        Assert.Equal(o["r"], o[r]);
        Assert.Throws<ArgumentException>(() => dc.Voltage(Part.Resistor(1)));
        Assert.Throws<ArgumentException>(() => Strings.SolveDc().Current(r));
    }

    [Fact]
    public void LaplaceTransferFunctionsAndImpedancesByObjects()
    {
        var (o, _, vout, u, r, c) = Objects();

        Same(Strings.SolveLaplace().Voltage("vout"), o.SolveLaplace().Voltage(c));
        Same(Strings.SolveLaplace().Current("c"), o.SolveLaplace().Current(c));
        Same(Strings.InputImpedance("u"), o.InputImpedance(u));
        var h = Strings.TransferFunction("u", "vout");
        Assert.Equal(h, o.TransferFunction(u, vout));
        Assert.Equal(h, o.TransferFunction(u, c.A));
        Assert.Equal(h, o.TransferFunction("u", r.B));
        Assert.Equal(Strings.TransferFunction("u", Strings["c"]), o.TransferFunction(u, c));
        Assert.Equal(Strings.TransferFunction("u", Strings["c"]), o.TransferFunction("u", c));
        Assert.Equal(Strings.ParametricTransferFunction("u", "vout"), o.ParametricTransferFunction(u, vout));
        Assert.Equal(Strings.ParametricTransferFunction("u", "vout"), o.ParametricTransferFunction(u, c.A));
        Assert.Equal(Strings.ParametricTransferFunction("u", Strings["r"]), o.ParametricTransferFunction(u, r));
    }

    [Fact]
    public void AcByObjects()
    {
        var (o, _, vout, u, r, c) = Objects();
        var (ac, s) = (o.SolveAc(5, AmplitudeScale.Rms), Strings.SolveAc(5, AmplitudeScale.Rms));
        var t = Expression.Variable("t");

        Same(s.Voltage("vout"), ac.Voltage(c));
        Same(s.Voltage("vout"), ac.Voltage(c.A));
        Same(s.Voltage("vin", "vout"), ac.Voltage(u.A, c.A));
        Same(s.Current("r"), ac.Current(r));
        Same(s.Impedance("c"), ac.Impedance(c));
        Same(s.InputImpedance("u"), ac.InputImpedance(u));
        Same(s.ComplexPower("r"), ac.ComplexPower(r));
        Same(s.ActivePower("r"), ac.ActivePower(r));
        Same(s.ReactivePower("c"), ac.ReactivePower(c));
        Same(s.ApparentPower("c"), ac.ApparentPower(c));
        Same(s.PowerFactor("u"), ac.PowerFactor(u));
        Same(s.VoltageAt("vout", t), ac.VoltageAt(vout, t));
        Same(s.VoltageAt("vout", t), ac.VoltageAt(c, t));
        Same(s.VoltageAt("vout", t), ac.VoltageAt(c.A, t));
        Same(s.CurrentAt("r", t), ac.CurrentAt(r, t));
    }

    [Fact]
    public void SuperpositionByObjects()
    {
        Circuit.Nodes(out var a);
        var u = Part.VoltageSource(1, null, 2, "u");
        var r = Part.Resistor(3, "r");
        Circuit o = [a & u & Ground, a & r & Ground];
        Circuit s = [new VoltageSource("u", "a", "0", 1) { AngularFrequency = 2 }, new Resistor("r", "a", "0", 3)];
        var (x, y) = (o.SolveAc(AmplitudeScale.Peak), s.SolveAc(AmplitudeScale.Peak));
        var t = Expression.Variable("t");

        Same(y.VoltageAt("a", t), x.VoltageAt(r, t));
        Same(y.VoltageAt("a", t), x.VoltageAt(r.A, t));
        Same(y.CurrentAt("r", t), x.CurrentAt(r, t));
        Same(y.ActivePower("r"), x.ActivePower(r));
    }

    [Fact]
    public void TransientByObjects()
    {
        var (o, _, vout, _, r, c) = Objects();
        var t = Expression.Variable("t");
        var (x, s) = (o.SolveTransient(t), Strings.SolveTransient(t));

        Same(s.Voltage("vout"), x.Voltage(c));
        Same(s.Voltage("vout"), x.Voltage(c.A));
        Same(s.VoltageTransform("vout"), x.VoltageTransform(c));
        Same(s.VoltageTransform("vout"), x.VoltageTransform(c.A));
        Same(s.InitialVoltage("vout"), x.InitialVoltage(c));
        Same(s.InitialVoltage("vout"), x.InitialVoltage(c.A));
        Assert.Equal(s.VoltageImpulses("vout"), x.VoltageImpulses(c));
        Assert.Equal(s.VoltageImpulses("vout"), x.VoltageImpulses(c.A));
        Same(s.VoltageCases("vout")[0].Value, x.VoltageCases(c)[0].Value);
        Same(s.VoltageCases("vout")[0].Value, x.VoltageCases(c.A)[0].Value);
        Same(s.Current("r"), x.Current(r));
        Same(s.CurrentTransform("r"), x.CurrentTransform(r));
        Same(s.CurrentCases("r")[0].Value, x.CurrentCases(r)[0].Value);
        Same(s.InitialCurrent("r"), x.InitialCurrent(r));
        Assert.Equal(s.CurrentImpulses("r"), x.CurrentImpulses(r));
        Same(s.TimeToReach("vout", 4).Time, x.TimeToReach(vout, 4).Time);
        Same(s.TimeToReach("vout", 4).Time, x.TimeToReach(c, 4).Time);
        Same(s.TimeToReach("vout", 4).Time, x.TimeToReach(c.A, 4).Time);
        Same(s.RiseTime("vout").Time, x.RiseTime(c).Time);
        Same(s.RiseTime("vout").Time, x.RiseTime(c.A).Time);
    }

    [Fact]
    public void EquivalentsTwoPortAndStateSpaceByObjects()
    {
        var (o, vin, vout, u, _, c) = Objects();

        Same(Strings.Thevenin("vout", "0").Voltage, o.Thevenin(vout, Ground).Voltage);
        Same(Strings.Thevenin("vout", "0").Impedance, o.Thevenin(c.A, c.B).Impedance);
        Same(Strings.TheveninDc("vout", "0").Voltage, o.TheveninDc(c.A, Ground).Voltage);
        Same(Strings.Norton("vout", "0").Current, o.Norton(c.A, c.B).Current);
        Same(Strings.NortonDc("vout", "0").Admittance, o.NortonDc(c.A, c.B).Admittance);
        var expected = Strings.TwoPort(("vin", "0"), ("vout", "0")).Z();
        // the source across port 1 is switched off, so both forms see the same short there
        Same(expected[1, 1], o.TwoPort((vin, Ground), (vout, Ground)).Z()[1, 1]);
        Same(expected[1, 1], o.TwoPort((vin, Ground), (c.A, c.B)).Z()[1, 1]);

        var (x, s) = (o.ToStateSpace([c.A], [c]), Strings.ToStateSpace(["vout"], ["c"]));
        Assert.Equal(s.ToString(), x.ToString());
        Assert.Equal(s.ToString(), o.ToStateSpace([vout], ["c"]).ToString());
        Assert.Equal((0, 0), (x.State(c), x.Input(u)));
        Assert.Throws<ArgumentException>(() => x.State(u));
    }

    [Fact]
    public void CascadeIsTheProductOnlyWhereTheStagesAreDecoupled()
    {
        Circuit.Nodes(out var vin, out var m, out var vout);
        var u = Part.VoltageSource(1, "u");
        var (r1, r2) = (Part.Resistor(1), Part.Resistor(1));
        var (c1, c2) = (Part.Capacitor(1), Part.Capacitor(1));
        Circuit loaded = [vin & u & Ground, vin & r1 & m & c1 & Ground, m & r2 & vout & c2 & Ground];

        var op = Part.IdealOpAmp();
        var (r3, r4) = (Part.Resistor(1), Part.Resistor(1));
        var (c3, c4) = (Part.Capacitor(1), Part.Capacitor(1));
        Circuit buffered =
        [
            vin & u & Ground, vin & r3 & op.Plus & c3 & Ground, op.Minus & op.Out & m, m & r4 & vout & c4 & Ground,
        ];

        // one stage is 1/(s + 1); decoupled: 1/(s^2 + 2 s + 1)
        Assert.Equal<Rational>([1, 2, 1], buffered.TransferFunction(u, vout).Denominator.Coefficients);
        // loaded, by the node equations: (1 - v_m) = s v_m + (v_m - v) and v_m - v = s v give 1/(s^2 + 3 s + 1)
        Assert.Equal<Rational>([1, 3, 1], loaded.TransferFunction(u, vout).Denominator.Coefficients);
        Assert.Equal<Rational>([1], loaded.TransferFunction(u, vout).Numerator.Coefficients);
    }
}
