using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Circuits.Tests;

public class TransistorTests
{
    private static double Number(Expression e) => e.Evaluate(40).ToDouble();

    private static readonly SquareLawFactor Factor = SquareLawFactor.MilliamperesPerVoltSquared(2);

    private static (Circuit Circuit, MosfetPart M, TwoTerminal Rd, TwoTerminal Rs, TwoTerminal Vin) CommonSource(Rational gate, int rd = 1000,
        int rs = 0, Rational? early = null, Rational? threshold = null)
    {
        var vdd = Part.VoltageSource(5);
        var vin = Part.VoltageSource(gate);
        var drain = Part.Resistor(rd);
        var source = Part.Resistor(Math.Max(rs, 1));
        var m = early is { } va ? Part.NMosfet(threshold ?? 1, Factor, va) : Part.NMosfet(threshold ?? 1, Factor);
        Circuit c =
        [
            vdd.A & drain & m.Drain, vdd.B & CircuitNode.Ground,
            vin.A & m.Gate, vin.B & CircuitNode.Ground,
            rs == 0 ? m.Source & CircuitNode.Ground : m.Source & source & CircuitNode.Ground,
        ];
        return (c, m, drain, source, vin);
    }

    // the square law and Kirchhoff's laws hold for the values found
    private static void Consistent(MosfetOperatingPoint op, MosfetPart m, TwoTerminal rd, Rational factor, Rational threshold)
    {
        var id = Number(op.DrainCurrent.Value);
        var vgs = Number(op.Voltage(m.Gate).Value) - Number(op.Voltage(m.Source).Value);
        var vds = Number(op.Voltage(m.Drain).Value) - Number(op.Voltage(m.Source).Value);
        var over = vgs - threshold.ToDouble();
        var law = op.Region switch
        {
            MosfetRegion.Saturation => factor.ToDouble() / 2 * over * over,
            MosfetRegion.Triode => factor.ToDouble() * ((over * vds) - (vds * vds / 2)),
            _ => 0,
        };

        Assert.Equal(law, id, 1e-12);
        Assert.Equal(id, Number(op.Current(rd).Value), 1e-12);
        Assert.Equal(vgs, Number(op.GateSourceVoltage.Value), 1e-12);
        Assert.Equal(vds, Number(op.DrainSourceVoltage.Value), 1e-12);
    }

    [Theory]
    [InlineData(2, 1000, 0, MosfetRegion.Saturation)]
    [InlineData(5, 10_000, 0, MosfetRegion.Triode)]
    [InlineData(1, 1000, 0, MosfetRegion.Cutoff)]
    [InlineData(3, 1000, 500, MosfetRegion.Saturation)]
    [InlineData(5, 10_000, 500, MosfetRegion.Triode)]
    public void MosfetRegions(int gate, int rd, int rs, MosfetRegion region)
    {
        var (c, m, drain, _, _) = CommonSource(gate, rd, rs);
        var op = c.OperatingPoint(m);

        Assert.Equal(region, op.Region);
        Consistent(op, m, drain, new Rational(1, 500), 1);
        foreach (var assumed in Enum.GetValues<MosfetRegion>())
        {
            Assert.Equal(assumed == region, c.Check(m, assumed).Holds);
        }
    }

    [Fact]
    public void ExactValues()
    {
        var (c, m, _, _, _) = CommonSource(2);
        var op = c.OperatingPoint(m);

        // I = (2 mA/V^2) / 2 * (1 V)^2
        Assert.Equal(Expression.Constant(new Rational(1, 1000)), op.DrainCurrent.Value);
        Assert.Equal(Expression.Constant(4), op.DrainSourceVoltage.Value);
        // with 500 ohm in the source: I = (u - R I)^2 / 1000 with u = 2 V, R = 500 ohm, so I = (3 - sqrt 5) / 500
        var (d, n, _, _, _) = CommonSource(3, 1000, 500);
        var degenerate = d.OperatingPoint(n);
        Assert.Equal((3 - Math.Sqrt(5)) / 500, Number(degenerate.DrainCurrent.Value), 1e-15);
    }

    [Fact]
    public void PChannelMirrorsNChannel()
    {
        var vdd = Part.VoltageSource(5);
        var vin = Part.VoltageSource(3);
        var load = Part.Resistor(1000);
        var m = Part.PMosfet(1, Factor);
        Circuit c = [vdd.A & m.Source, vdd.B & CircuitNode.Ground, vin.A & m.Gate, vin.B & CircuitNode.Ground, m.Drain & load & CircuitNode.Ground];
        var op = c.OperatingPoint(m);

        Assert.Equal(MosfetRegion.Saturation, op.Region);
        Assert.Equal(Expression.Constant(new Rational(-1, 1000)), op.DrainCurrent.Value);
        Assert.Equal(Expression.Constant(-2), op.GateSourceVoltage.Value);
        Assert.Equal(Expression.Constant(1), op.Voltage(m.Drain).Value);
        Assert.Equal(Expression.Constant(new Rational(1, 1000)), op.Current(load).Value);
    }

    // gm = k V_ov = 2 mS, r_o = V_A / I = 50 kOhm: gain = -gm (R_D || r_o)
    [Fact]
    public void CommonSourceGain()
    {
        var (c, m, _, _, vin) = CommonSource(2, early: 50);
        var op = c.OperatingPoint(m);

        Assert.Equal(Expression.Constant(new Rational(1, 500)), op.Transconductance.Value);
        Assert.Equal(Expression.Constant(50_000), op.OutputResistance!.Value);
        Assert.Equal(new Rational(-100, 51), op.Gain(vin, m.Drain).Numerator.Coefficients[0]);
        var (d, n, _, _, source) = CommonSource(2);
        var plain = d.OperatingPoint(n);
        Assert.Null(plain.OutputResistance);
        Assert.Equal(new Rational(-2), plain.Gain(source, n.Drain).Numerator.Coefficients[0]);
    }

    // source degeneration: v_d / v_in = -g_m R_D / (1 + g_m R_S), here with a root in g_m
    [Fact]
    public void DegeneratedGainWithARoot()
    {
        var (c, m, _, _, vin) = CommonSource(3, 1000, 500);
        var op = c.OperatingPoint(m);
        var gm = Number(op.Transconductance.Value);

        Assert.Equal((Math.Sqrt(5) - 1) / 500, gm, 1e-15);
        Assert.Equal(-gm * 1000 / (1 + (gm * 500)), Number(op.DcGain(vin, m.Drain)), 1e-14);
        Assert.Throws<NotSupportedException>(() => op.Gain(vin, m.Drain));
        var (d, n, load, _, source) = CommonSource(2, early: 50);
        Assert.Equal(Expression.Constant(new Rational(-100, 51)), d.OperatingPoint(n).DcGain(source, n.Drain));
        Assert.Throws<ArgumentException>(() => d.OperatingPoint(n).DcGain(load, n.Drain));
    }

    private static (Circuit Circuit, BipolarPart Q, TwoTerminal Rb, TwoTerminal Rc, TwoTerminal Re, TwoTerminal Vin) CommonEmitter(
        Rational vin, int rb, int re = 0)
    {
        var vcc = Part.VoltageSource(10);
        var input = Part.VoltageSource(vin);
        var b = Part.Resistor(rb);
        var rc = Part.Resistor(1000);
        var e = Part.Resistor(Math.Max(re, 1));
        var q = Part.Npn(new Rational(7, 10), 100, new Rational(1, 5));
        Circuit c =
        [
            vcc.A & rc & q.Collector, vcc.B & CircuitNode.Ground,
            input.A & b & q.Base, input.B & CircuitNode.Ground,
            re == 0 ? q.Emitter & CircuitNode.Ground : q.Emitter & e & CircuitNode.Ground,
        ];
        return (c, q, b, rc, e, input);
    }

    [Theory]
    [InlineData(27, 100_000, 0, BipolarRegion.Active)]
    [InlineData(27, 10_000, 0, BipolarRegion.Saturation)]
    [InlineData(5, 100_000, 0, BipolarRegion.Cutoff)]
    [InlineData(27, 10_000, 500, BipolarRegion.Active)]
    public void BipolarRegions(int vin, int rb, int re, BipolarRegion region)
    {
        var (c, q, b, rc, e, _) = CommonEmitter(new Rational(vin, 10), rb, re);
        var op = c.OperatingPoint(q);

        Assert.Equal(region, op.Region);
        var (ib, ic) = (Number(op.BaseCurrent.Value), Number(op.CollectorCurrent.Value));
        Assert.Equal(ib, Number(op.Current(b).Value), 1e-15);
        Assert.Equal(ic, Number(op.Current(rc).Value), 1e-15);
        if (re > 0)
        {
            Assert.Equal(ib + ic, Number(op.Current(e).Value), 1e-15);
        }

        if (region == BipolarRegion.Active)
        {
            Assert.Equal(100 * ib, ic, 1e-15);
        }

        foreach (var assumed in Enum.GetValues<BipolarRegion>())
        {
            Assert.Equal(assumed == region, c.Check(q, assumed).Holds);
        }
    }

    [Fact]
    public void BipolarValuesAndGain()
    {
        var (c, q, _, _, _, vin) = CommonEmitter(new Rational(27, 10), 100_000);
        var op = c.OperatingPoint(q);

        // I_B = 2 V / 100 kOhm, I_C = 2 mA, V_CE = 8 V
        Assert.Equal(Expression.Constant(new Rational(1, 500)), op.CollectorCurrent.Value);
        Assert.Equal(Expression.Constant(8), op.CollectorEmitterVoltage.Value);
        var vt = 1.380649e-23 * 300 / 1.602176634e-19;
        var gm = 0.002 / vt;
        var pi = 100 / gm;
        Assert.Equal(gm, Number(op.Transconductance(300).Value), 1e-12);
        Assert.Equal(pi, Number(op.InputResistance(300).Value), 1e-9);
        var gain = op.Gain(vin, q.Collector, 300);
        Assert.Equal(-gm * 1000 * pi / (pi + 100_000), gain.Numerator.Coefficients[0].ToDouble() / gain.Denominator.Coefficients[0].ToDouble(), 1e-12);
        Assert.Throws<ArgumentException>(() => op.SmallSignal());
        var (saturated, s, _, _, _, _) = CommonEmitter(new Rational(27, 10), 10_000);
        Assert.Throws<InvalidOperationException>(() => saturated.OperatingPoint(s).Transconductance(300));
    }

    [Fact]
    public void PnpFollower()
    {
        var vee = Part.VoltageSource(10);
        var vin = Part.VoltageSource(5);
        var re = Part.Resistor(1000);
        var q = Part.Pnp(new Rational(7, 10), 99, new Rational(1, 5));
        Circuit c = [vee.A & re & q.Emitter, vee.B & CircuitNode.Ground, vin.A & q.Base, vin.B & CircuitNode.Ground, q.Collector & CircuitNode.Ground];
        var op = c.OperatingPoint(q);

        // V_E = 5.7 V, I_E = 4.3 mA = 100 times the base current
        Assert.Equal(BipolarRegion.Active, op.Region);
        Assert.Equal(Expression.Constant(new Rational(-43, 1_000_000)), op.BaseCurrent.Value);
        Assert.Equal(Expression.Constant(new Rational(57, 10)), op.Voltage(q.Emitter).Value);
    }

    [Fact]
    public void Misuse()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SquareLawFactor(0));
        Assert.Throws<InvalidOperationException>(() => default(SquareLawFactor).Value);
        Assert.Throws<InvalidOperationException>(() => Part.NMosfet(1, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => Part.Npn(new Rational(7, 10), 0, new Rational(1, 5)));
        Assert.Throws<ArgumentException>(() => Part.NMosfet(Expression.Variable("v"), Factor));
        Assert.Equal(new Rational(1, 500), SquareLawFactor.FromPoint(new Rational(1, 1000), 1).Value);
        var (c, m, _, _, _) = CommonSource(2);
        Assert.Throws<InvalidOperationException>(() => c.SolveDc());
        Assert.Throws<ArgumentOutOfRangeException>(() => c.Check(m, default));
        Assert.Throws<ArgumentException>(() => c.OperatingPoint(Part.NMosfet(1, Factor)));
        var second = Part.NMosfet(1, Factor);
        var two = c + (second.Drain & CircuitNode.Ground) + (second.Gate & CircuitNode.Ground) + (second.Source & CircuitNode.Ground);
        Assert.Throws<NotSupportedException>(() => two.OperatingPoint(m));
        var symbolic = Part.Resistor(Expression.Variable("R"));
        var source = Part.VoltageSource(5);
        var gate = Part.NMosfet(1, Factor);
        Circuit letters = [source.A & symbolic & gate.Drain, source.B & CircuitNode.Ground, gate.Gate & source.A, gate.Source & CircuitNode.Ground];
        Assert.Throws<ArgumentException>(() => letters.OperatingPoint(gate));
    }

    // drain below source: the model has no reverse operation
    [Fact]
    public void ReverseOperationIsRefused()
    {
        var supply = Part.VoltageSource(-5);
        var vin = Part.VoltageSource(3);
        var load = Part.Resistor(1000);
        var m = Part.NMosfet(1, Factor);
        Circuit c = [supply.A & load & m.Drain, supply.B & CircuitNode.Ground, vin.A & m.Gate, vin.B & CircuitNode.Ground, m.Source & CircuitNode.Ground];

        var error = Assert.Throws<InvalidOperationException>(() => c.OperatingPoint(m));
        Assert.Contains("reverse", error.Message);
    }
}
