using AxiomSharp.Circuits;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/circuits.md (transistor operating points).</summary>
public class TransistorExamples
{
    [Fact]
    public void MosfetStage()
    {
        #region Mosfet
        var supply = Part.VoltageSource(5);
        var input = Part.VoltageSource(3);
        var drain = Part.Resistor(1000);
        var source = Part.Resistor(500);
        var m = Part.NMosfet(1, SquareLawFactor.MilliamperesPerVoltSquared(2));
        Circuit stage = [supply.A & drain & m.Drain, supply.B & CircuitNode.Ground, input.A & m.Gate, input.B & CircuitNode.Ground,
            m.Source & source & CircuitNode.Ground];

        var point = stage.OperatingPoint(m);
        var region = point.Region;                                // Saturation, checked
        var current = point.DrainCurrent;                         // (3 − √5)/500 A, exact
        var gm = point.Transconductance;                          // (√5 − 1)/500 S
        var gain = point.DcGain(input, m.Drain);                  // −gm R_D / (1 + gm R_S)
        var triode = stage.Check(m, MosfetRegion.Triode);         // Holds = false, with the reason
        #endregion

        Assert.Equal(MosfetRegion.Saturation, region);
        Assert.Equal((3 - Math.Sqrt(5)) / 500, current.Value.Evaluate(30).ToDouble(), 1e-15);
        Assert.Equal((Math.Sqrt(5) - 1) / 500, gm.Value.Evaluate(30).ToDouble(), 1e-15);
        var g = (Math.Sqrt(5) - 1) / 500;
        Assert.Equal(-g * 1000 / (1 + (g * 500)), gain.Evaluate(30).ToDouble(), 1e-12);
        Assert.False(triode.Holds);
    }

    [Fact]
    public void CommonEmitter()
    {
        #region Bipolar
        var supply = Part.VoltageSource(10);
        var input = Part.VoltageSource(new Rational(27, 10));
        var bias = Part.Resistor(100_000);
        var load = Part.Resistor(1000);
        var q = Part.Npn(new Rational(7, 10), currentGain: 100, new Rational(1, 5));
        Circuit stage = [supply.A & load & q.Collector, supply.B & CircuitNode.Ground, input.A & bias & q.Base,
            input.B & CircuitNode.Ground, q.Emitter & CircuitNode.Ground];

        var point = stage.OperatingPoint(q);
        var collector = point.CollectorCurrent;                   // 2 mA
        var voltage = point.CollectorEmitterVoltage;              // 8 V
        var rpi = point.InputResistance(300);                 // 300 K: β kT / (e I_C)
        var gain = point.Gain(input, q.Collector, 300); // transfer function of the small-signal circuit
        #endregion

        Assert.Equal(new Rational(1, 500), collector.Value.Evaluate(30));
        Assert.Equal(8, voltage.Value.Evaluate(30));
        Assert.Equal(100 * 1.380649e-23 * 300 / 1.602176634e-19 / 0.002, rpi.Value.Evaluate(30).ToDouble(), 1e-9);
        Assert.True(gain.Numerator.Coefficients[0].IsNegative);
    }
}
