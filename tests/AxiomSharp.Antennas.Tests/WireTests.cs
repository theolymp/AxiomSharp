using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Antennas.Tests;

public class WireTests
{
    private static readonly Rational Radius = new(1, 100_000);

    private static ParallelWire Dipole(Rational length, Rational radius) => new(length, radius) { Voltage = 1 };

    private static bool Near(Rational expected, Rational actual, Rational tolerance) => Rational.Abs(expected - actual) < tolerance;

    private static void Close(Rational expected, Rational actual, Rational tolerance) =>
        Assert.True(Near(expected, actual, tolerance), $"expected {expected.ToString("F6")}, got {actual.ToString("F6")}");

    [Fact]
    public void TwoSegmentsGiveTheInducedEmfValue()
    {
        // one sinusoidal basis on a half-wave dipole: R = eta Cin(2 pi)/(4 pi), X = eta Si(2 pi)/(4 pi)
        var (r, x) = new NumericalWireModel([Dipole(new Rational(1, 2), Radius)], 2).InputImpedance();
        Close(Antenna.HalfWaveDipole.InputResistance(12), r, new Rational(1, 100));
        Close(new Rational(4251, 100), x, new Rational(5, 100));
    }

    [Fact]
    public void ConvergenceAndEnergyBalance()
    {
        var radius = new Rational(1, 1000);
        NumericalWireModel Model(int n) => new([Dipole(new Rational(1, 2), radius)], n);
        var (a, b, c) = (Model(10).InputImpedance(), Model(20).InputImpedance(), Model(40).InputImpedance());
        Assert.True(Rational.Abs(c.Resistance - b.Resistance) < Rational.Abs(b.Resistance - a.Resistance));
        Close(b.Resistance, c.Resistance, 2);
        Close(b.Reactance, c.Reactance, 3);
        Close(1, Model(20).RadiatedFraction(), new Rational(1, 100));
    }

    [Fact]
    public void ShortDipoleTriangle()
    {
        // a short dipole has a triangular current: R -> eta (pi/6) l^2 and D -> 3/2
        var model = new NumericalWireModel([Dipole(new Rational(1, 20), Radius)], 4);
        var (r, x) = model.InputImpedance();
        Close(Antenna.ShortDipole(new Rational(1, 20)).RadiationResistance(12), r, new Rational(3, 100));
        Assert.True(x < -100);
        Close(new Rational(3, 2), model.Gain(RationalMath.Pi(20) / 2, 0), new Rational(2, 100));
    }

    [Fact]
    public void Reciprocity()
    {
        var one = new ParallelWire(new Rational(1, 2), new Rational(1, 1000));
        var two = new ParallelWire(new Rational(3, 10), new Rational(1, 1000)) { X = new Rational(1, 5), Z = new Rational(1, 10) };
        var forward = new NumericalWireModel([one with { Voltage = 1 }, two], 12).Currents(1)[6];
        var backward = new NumericalWireModel([one, two with { Voltage = 1 }], 12).Currents(0)[6];
        Close(forward.Real, backward.Real, new Rational(1, 1_000_000));
        Close(forward.Imaginary, backward.Imaginary, new Rational(1, 1_000_000));
    }

    [Fact]
    public void YagiLooksForward()
    {
        var radius = new Rational(1, 500);
        ParallelWire Element(Rational length, Rational x) => new(length, radius) { X = x };
        var model = new NumericalWireModel(
        [
            Element(new Rational(495, 1000), new Rational(-1, 5)),
            Element(new Rational(47, 100), 0) with { Voltage = 1 },
            Element(new Rational(43, 100), new Rational(1, 5)),
        ], 16);
        var half = RationalMath.Pi(20) / 2;
        var forward = model.Gain(half, 0);
        var backward = model.Gain(half, RationalMath.Pi(20));
        Assert.True(forward > 4 && forward > 3 * backward, $"{forward.ToString("F3")} {backward.ToString("F3")}");
        Close(1, model.RadiatedFraction(), new Rational(2, 100));
    }

    [Fact]
    public void Limits()
    {
        var w = Dipole(new Rational(1, 2), Radius);
        Assert.Throws<ArgumentException>(() => new NumericalWireModel([w with { Voltage = null }]));
        Assert.Throws<ArgumentException>(() => new NumericalWireModel([w], 3));
        Assert.Throws<ArgumentException>(() => new NumericalWireModel([w with { Radius = new Rational(1, 50) }]));
        Assert.Throws<ArgumentException>(() => new NumericalWireModel([Dipole(2, Radius)], 4));
        Assert.Throws<ArgumentException>(() => new NumericalWireModel([w, w]));
        Assert.Throws<ArgumentException>(() => new NumericalWireModel([w], 700));
        Assert.Equal(21, new NumericalWireModel([w]).Currents().Length);
    }
}
