using AxiomSharp.Calculus;
using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Antennas.Tests;

public class LinkTests
{
    private static readonly EvaluationContext Fine = EvaluationContext.Empty.WithDigits(30);

    private static Expression Q(int n, int d = 1) => Expression.Constant(new Rational(n, d));

    private static ComplexExpression Z(int re, int im = 0) => new(Q(re), Q(im));

    private static readonly TransmissionLine Line = new(Q(50), Q(1));

    [Fact]
    public void ReflectionAndStandingWaves()
    {
        // (50 + 50j)/(150 + 50j) = 0.4 + 0.2j
        var g = Line.Reflection(Z(100, 50));
        Assert.Equal("2/5", g.Real.ToString());
        Assert.Equal("1/5", g.Imaginary.ToString());
        Assert.Equal("4/5", Line.AcceptedPowerFraction(Z(100, 50)).ToString());
        Assert.Equal("2", Line.StandingWaveRatio(Z(100)).ToString());
        Assert.Throws<InvalidOperationException>(() => Line.StandingWaveRatio(Z(0, 5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Line.Reflection(Z(-1)));
    }

    [Fact]
    public void QuarterAndHalfWaveLine()
    {
        // quarter wave: Z0^2/Z
        var quarter = Line.InputImpedance(Z(100), Q(1, 4));
        Assert.Equal(new Rational(25), quarter.Real.Evaluate(Fine));
        Assert.Equal(Rational.Zero, quarter.Imaginary.Evaluate(Fine));
        var half = Line.InputImpedance(Z(100, 50), Q(1, 2));
        Assert.Equal(new Rational(100), half.Real.Evaluate(Fine));
        Assert.Equal(new Rational(50), half.Imaginary.Evaluate(Fine));
        Assert.Throws<InvalidOperationException>(() => Line.InputImpedance(Z(0), Q(1, 4)));
        // the line turns the reflection factor: |Gamma| stays
        var turned = Line.InputImpedance(Z(100, 50), Q(1, 8));
        var fraction = Line.AcceptedPowerFraction(turned).Evaluate(Fine);
        Assert.True(Rational.Abs(fraction - new Rational(4, 5)) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void FriisAndEffectiveArea()
    {
        var link = new RadioLink(new Quantity(RadioLink.SpeedOfLight, "Hz"), new Quantity(100, "m"));
        Assert.Equal(Rational.One, link.Wavelength.In("m"));
        // (1/(400 pi))^2
        var pi = RationalMath.Pi(40);
        var expected = 1 / (160000 * pi * pi);
        Assert.True(Rational.Abs(link.ReceivedPower(new Quantity(1, "W")).In("W") - expected) < new Rational(1, 1_000_000_000) / 1_000_000_000);
        // second route: power density times effective area of the receiver
        var density = Q(1) / (4 * Fn.Pi * 10000);
        var area = RadioLink.EffectiveArea(Q(1), link.Frequency);
        var difference = (density * area).Evaluate(Fine) - link.PowerRatio().Evaluate(Fine);
        Assert.True(Rational.Abs(difference) < new Rational(1, 1_000_000_000) / 1_000_000_000);
        // 20 lg(400 pi) = 61.98...
        Assert.True(Rational.Abs(RadioLink.Decibels(link.PowerRatio()) - new Rational(-6198, 100)) < new Rational(1, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => link with { TransmitGain = Q(-1) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new RadioLink(new Quantity(0, "Hz"), new Quantity(1, "m")));
    }

    [Fact]
    public void Polarisation()
    {
        var one = Z(1);
        var j = Z(0, 1);
        var zero = Z(0);
        Assert.Equal("1", RadioLink.PolarisationFactor(one, j, one, Z(0, -1)).ToString());
        Assert.Equal("0", RadioLink.PolarisationFactor(one, j, one, j).ToString());
        Assert.Equal("1/2", RadioLink.PolarisationFactor(one, j, one, zero).ToString());
        Assert.Throws<ArgumentException>(() => RadioLink.PolarisationFactor(zero, zero, one, zero));
    }
}
