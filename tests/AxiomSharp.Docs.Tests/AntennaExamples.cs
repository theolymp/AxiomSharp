using AxiomSharp.Units.Quantities;
using AxiomSharp.Antennas;
using AxiomSharp.Calculus;
using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/antennas.md.</summary>
public class AntennaExamples
{
    [Fact]
    public void Elements()
    {
        #region Elements
        var theta = Expression.Variable("theta");
        var dipole = Antenna.HalfWaveDipole;

        var pattern = dipole.Pattern(theta);                  // cos(pi/2 cos theta) / sin theta
        var resistance = dipole.InputResistance(2);           // 73.08 ohm
        var directivity = dipole.Directivity(4);              // 1.6409
        var width = dipole.BeamWidth(4);                      // 1.3627 rad

        var monopole = Antenna.QuarterWaveMonopole.InputResistance(2);   // 36.54 ohm
        var loop = Antenna.SmallLoop(new Rational(1, 10)).RadiationResistance(5);
        #endregion

        Assert.Equal("73.08", resistance.ToString("F2"));
        Assert.Equal("1.6409", directivity.ToString("F4"));
        Assert.Equal("1.3627", width.ToString("F4"));
        Assert.Equal("36.54", monopole.ToString("F2"));
        Assert.Equal("0.01973", loop.ToString("F5"));
        Assert.NotNull(pattern);
    }

    [Fact]
    public void Numerical()
    {
        #region Numerical
        var radius = new Rational(1, 500);
        ParallelWire Element(Rational length, Rational x) => new(length, radius) { X = x };
        var yagi = new NumericalWireModel(
        [
            Element(new Rational(495, 1000), new Rational(-1, 5)),               // reflector
            Element(new Rational(47, 100), 0) with { Voltage = 1 },              // driven
            Element(new Rational(43, 100), new Rational(1, 5)),                  // director
        ], 16);

        var (resistance, reactance) = yagi.InputImpedance(1);
        var theta = RationalMath.Pi(20) / 2;
        var forward = yagi.Gain(theta, 0);
        var backward = yagi.Gain(theta, RationalMath.Pi(20));
        var balance = yagi.RadiatedFraction();                                   // close to 1
        #endregion

        Assert.True(resistance > 0 && reactance > -200 && reactance < 200);
        Assert.True(forward > 4 && forward > 3 * backward);
        Assert.True(Rational.Abs(balance - 1) < new Rational(2, 100));
    }

    [Fact]
    public void Link()
    {
        #region Link
        var link = new RadioLink(new Quantity(2_400_000_000, "Hz"), new Quantity(100, "m"))
        {
            TransmitGain = Antenna.HalfWaveDipole.Directivity(10),
            ReceiveGain = Antenna.HalfWaveDipole.Directivity(10),
        };
        var loss = RadioLink.Decibels(link.PowerRatio());        // about -75.75 dB
        var received = link.ReceivedPower(new Quantity(new Rational(1, 10), "W"));

        var line = new TransmissionLine(50, 1);
        var load = new ComplexExpression(100, 50);
        var reflection = line.Reflection(load);                  // 2/5 + j/5
        var accepted = line.AcceptedPowerFraction(load);         // 4/5
        var input = line.InputImpedance(load, new Rational(1, 4)); // 20 - 10j ohms
        var matched = link with { Factor = accepted };
        #endregion

        Assert.True(Rational.Abs(loss - new Rational(-7575, 100)) < new Rational(2, 100), loss.ToString("F6"));
        Assert.True(received.In("nW") > 2 && received.In("nW") < 3, received.In("nW").ToString("F6"));
        Assert.Equal("2/5", reflection.Real.ToString());
        Assert.Equal("20", input.Real.ToString());
        Assert.Equal("-10", input.Imaginary.ToString());
        Assert.NotNull(matched);
    }

    [Fact]
    public void Arrays()
    {
        #region Arrays
        var half = new Rational(1, 2);
        var array = LinearArray.Uniform(4, half);
        var zeros = array.Zeros();                              // cos theta = -1, -1/2, 1/2, 1
        var directivity = array.Directivity();                  // 4

        var steered = array.SteeredTo(half);                    // beam at 60 degrees
        var limit = LinearArray.GratingLimit(half);             // 2/3

        var taper = LinearArray.ChebyshevAt(4, half, new Rational(3, 2));
        var weights = taper.Weights;                            // 27/16, 45/16, 45/16, 27/16
        var ratio = taper.SideLobeRatio;                        // 9
        var withDipoles = array.Directivity(Antenna.HalfWaveDipole, 4);
        #endregion

        Assert.Equal(4, zeros.Length);
        Assert.Equal(new Rational(4), RationalMath.Round(directivity.Evaluate(EvaluationContext.Empty), 10));
        Assert.Equal("2/3", limit.ToString());
        Assert.Equal("27/16", weights[0].ToString());
        Assert.Equal("9", ratio!.ToString());
        Assert.Equal(4, steered.Count);
        Assert.True(withDipoles > 4);
    }

    [Fact]
    public void LengthsWithUnits()
    {
        #region Units
        // a length with a unit needs the wavelength or the frequency; a plain number stays a multiple of the wavelength
        var dipole = Antenna.Dipole(75.Centimeters(), wavelength: 1.5.Meters());
        var same = Antenna.Dipole(new Rational(1, 2));
        Assert.Equal(same.Size, dipole.Size);
        var quarter = Antenna.Monopole(50.Centimeters(), frequency: 149896229.Hertz());
        Assert.Equal(Antenna.QuarterWaveMonopole.Size, quarter.Size);

        var array = LinearArray.Uniform(4, 1.Meters(), wavelength: 2.Meters())
            .WithPhases(0.Degrees(), 90.Degrees(), 180.Degrees(), 270.Degrees());
        var broadside = array.Factor(90.Degrees());
        #endregion
    }
}
