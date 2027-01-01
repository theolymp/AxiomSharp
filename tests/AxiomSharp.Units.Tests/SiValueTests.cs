using Xunit;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Units.Tests;

public class SiValueTests
{
    private static Expression Exactly(long numerator, long denominator = 1) => Expression.Constant(new Rational(numerator, denominator));

    private static Expression PiTimes(long numerator, long denominator = 1) => (Exactly(numerator, denominator) * Expression.Pi).Simplify();

    private static Expression Si<TKind>(Si<TKind> value) where TKind : ISiKind => value.Value;

    [Fact]
    public void FrequenciesBecomeAngularFrequenciesWithTwoPi()
    {
        // omega = 2 pi f
        Assert.Equal(PiTimes(100), Si<AngularFrequency>(50.Hertz()));
        Assert.Equal(PiTimes(880), Si<AngularFrequency>(440.Hertz()));
        Assert.Equal(PiTimes(2_000_000_000), Si<AngularFrequency>(1.Gigahertz()));
        Assert.Equal(PiTimes(1), Si<AngularFrequency>(new Rational(1, 2).Hertz()));
        Assert.Equal(Exactly(3000), Si<AngularFrequency>(AngularFrequency<double>.FromKiloradiansPerSecond(3)));
        Assert.Equal(Exactly(50), Si<AngularFrequency>(new Quantity(50, "rad/s")));
        // one turn per second
        Assert.Equal(PiTimes(2), Si<AngularFrequency>(new Quantity(1, "rev/s")));
        Assert.Equal(Exactly(50), Si<Frequency>(50.Hertz()));
    }

    [Fact]
    public void AUnitThatDoesNotSayWhichQuantityIsRefused()
    {
        foreach (var unit in new[] { "Hz", "1/s" })
        {
            var error = Assert.Throws<ArgumentException>(() => Si<AngularFrequency>(new Quantity(50, unit)));
            Assert.Contains("angular frequency", error.Message);
            Assert.Contains("Hertz", error.Message);
        }

        Assert.Throws<ArgumentException>(() => Si<Frequency>(new Quantity(50, "rad/s")));
        Assert.Throws<ArgumentException>(() => Frequency<double>.FromQuantity(new Quantity(50, "rad/s")));
        Assert.Throws<ArgumentException>(() => AngularFrequency<double>.FromQuantity(new Quantity(50, "Hz")));
        var torque = Assert.Throws<ArgumentException>(() => Si<Energy>(new Quantity(2, "N*m")));
        Assert.Contains("torque", torque.Message);
        Assert.Equal(Exactly(2), Si<Energy>(new Quantity(2, "J")));
        Assert.Throws<ArgumentException>(() => Si<Angle>(new Quantity(2, "%")));
        Assert.Throws<ArgumentException>(() => Si<TemperatureInterval>(new Quantity(20, "°C")));
        Assert.Throws<ArgumentException>(() => TemperatureInterval<double>.FromQuantity(new Quantity(20, "°C")));
    }

    [Fact]
    public void AnglesStayExact()
    {
        // 180 degrees = pi
        Assert.Equal(PiTimes(1, 4), Si<Angle>(45.Degrees()));
        Assert.Equal(PiTimes(1, 2), Si<Angle>(new Quantity(90, "°")));
        Assert.Equal(PiTimes(2), Si<Angle>(Angle<Rational>.FromTurns(1)));
        Assert.Equal(Exactly(3, 2), Si<Angle>(1.5.Radians()));
        Assert.Equal(Exactly(0), Si<Angle>(0.Degrees()));
        var right = Angle<Rational>.FromDegrees(90);
        Assert.Equal(PiTimes(1, 2), right.ToRadians());
        Assert.Equal(new Rational(1, 4), right.Turns);
        Assert.Throws<InvalidOperationException>(() => right.Radians);
        Assert.Equal(Math.PI, 180.Degrees().Radians, 1e-15);
        Assert.True(Angle<Rational>.FromDegrees(360) == Angle<Rational>.FromTurns(1));
        Assert.True(Angle<Rational>.FromDegrees(180) > Angle<Rational>.FromRadians(3));
        Assert.Equal(right, Angle<Rational>.FromQuantity(right.ToQuantity()));
        Assert.Throws<ArgumentException>(() => Angle<double>.FromQuantity(new Quantity(1, "%")));
    }

    [Fact]
    public void PlainNumbersMeanTheCoherentUnitAndAreReadAsCoreReadsThem()
    {
        Assert.Equal(Exactly(1, 3), Si<Capacitance>(1.0 / 3));
        Assert.Equal(Exactly(9007199254740993), Si<Length>(9007199254740993L));
        Assert.Throws<ArgumentException>(() => Si<Length>(double.PositiveInfinity));
        Expression? none = null;
        Si<Capacitance> absent = none;
        Assert.Null(absent.ValueOrNull);
        Assert.Throws<InvalidOperationException>(() => absent.Value);
    }

    [Fact]
    public void SmallScalesAreExact()
    {
        // 3 ps = 3 / 10^12 s, 100 nF = 1 / 10^7 F, 10 mH = 1 / 100 H
        Assert.Equal(Exactly(3, 1_000_000_000_000), Si<Duration>(3.Picoseconds()));
        Assert.Equal(new Rational(3, 1_000_000_000_000), new Rational(3).Picoseconds().ToQuantity().SIValue);
        Assert.Equal(Exactly(1, 10_000_000), Si<Capacitance>(100.Nanofarads()));
        Assert.Equal(Exactly(1, 100), Si<Inductance>(10.Millihenries()));
        Assert.Equal(Exactly(47, 10_000_000), Si<Inductance>(4.7m.Microhenries()));
        Assert.Equal(Exactly(4700), Si<ElectricResistance>(4.7.Kiloohms()));
    }
}
