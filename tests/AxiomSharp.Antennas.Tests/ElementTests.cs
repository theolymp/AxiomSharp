using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Antennas.Tests;

public class ElementTests
{
    private static readonly Rational Tiny = new(1, 1_000_000_000);
    private static readonly Rational Eta = new(376_730_313_412, 1_000_000_000);

    private static void Close(Rational expected, Rational actual, Rational? tolerance = null) =>
        Assert.True(Rational.Abs(actual - expected) < (tolerance ?? Tiny), $"expected {expected.ToString("F20")}, got {actual.ToString("F20")}");

    // second route to Q: quadrature of F^2 sin(theta) over 0..pi
    private static Rational Integral(Antenna element, int digits)
    {
        var t = Expression.Variable("t");
        var f = element.Pattern(t);
        return ImproperIntegrals.Quadrature(f * f * Fn.Sin(t), t, 0, RationalMath.Pi(digits + 10), digits);
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(1, 2)]
    [InlineData(1, 1)]
    [InlineData(5, 4)]
    [InlineData(5, 2)]
    public void RadiationResistanceAgainstQuadrature(int n, int d)
    {
        var dipole = Antenna.Dipole(Expression.Constant(new Rational(n, d)));
        var expected = Eta * Integral(dipole, 20) / (2 * RationalMath.Pi(40));
        Close(expected, dipole.RadiationResistance(15), new Rational(1, 1_000_000_000_000));
    }

    [Fact]
    public void ExpressionAndNumberAgree()
    {
        var dipole = Antenna.Dipole(Expression.Constant(new Rational(3, 4)));
        var value = dipole.RadiationResistance().Evaluate(EvaluationContext.Empty.WithDigits(30));
        Close(dipole.RadiationResistance(20), value);
    }

    [Fact]
    public void HalfWaveDipole()
    {
        // R = eta Cin(2 pi) / (4 pi) and D = 4 / Cin(2 pi)
        var cin = RationalSpecialFunctions.EntireCosineIntegral(2 * RationalMath.Pi(40), 30);
        var half = Antenna.HalfWaveDipole;
        Close(Eta * cin / (4 * RationalMath.Pi(40)), half.RadiationResistance(20));
        Close(half.RadiationResistance(20), half.InputResistance(20));
        Close(4 / cin, half.Directivity(20));
        Close(half.Directivity(20), half.Directivity().Evaluate(EvaluationContext.Empty.WithDigits(30)));
    }

    [Fact]
    public void HalfPowerAtTheBeamEdge()
    {
        // substitution back: F^2 at pi/2 - w/2 is half of F^2 = 1 at broadside
        var half = Antenna.HalfWaveDipole;
        var t = Expression.Variable("t");
        var f = half.Pattern(t);
        var edge = (RationalMath.Pi(30) - half.BeamWidth(20)) / 2;
        var value = f.Evaluate(EvaluationContext.Of(("t", edge)).WithDigits(30));
        Close(new Rational(1, 2), value * value);
    }

    [Fact]
    public void Monopole()
    {
        var m = Antenna.QuarterWaveMonopole;
        Close(Antenna.HalfWaveDipole.RadiationResistance(20) / 2, m.RadiationResistance(20));
        Close(Antenna.HalfWaveDipole.InputResistance(20) / 2, m.InputResistance(20));
        Close(Antenna.HalfWaveDipole.Directivity(20) * 2, m.Directivity(20));
        Close(Antenna.HalfWaveDipole.BeamWidth(20) / 2, m.BeamWidth(20));
    }

    [Fact]
    public void ShortLengthLimit()
    {
        // length to 0: the sinusoidal model turns into the triangular current
        var l = new Rational(1, 100_000);
        var dipole = Antenna.Dipole(Expression.Constant(l));
        var small = Antenna.ShortDipole(Expression.Constant(l));
        Close(Rational.One, dipole.InputResistance(30) / small.RadiationResistance(30), new Rational(1, 100_000_000));
        Close(new Rational(3, 2), dipole.Directivity(20));
        Close(RationalMath.Pi(30) / 2, dipole.BeamWidth(20));
        // triangular current: a quarter of the uniform one
        Close(Antenna.Hertzian(Expression.Constant(l)).RadiationResistance(30), 4 * small.RadiationResistance(30));
    }

    [Fact]
    public void LongerDipoleMaximumAndErrors()
    {
        // at 3/2 wavelengths the largest lobe is not broadside: D exceeds 2 F(90)^2 / Q with F(90) = 1
        var dipole = Antenna.Dipole(Expression.Constant(new Rational(3, 2)));
        var q = Integral(dipole, 20);
        Assert.True(dipole.Directivity(10) > 2 / q + Rational.One / 2);
        Assert.Throws<InvalidOperationException>(() => dipole.Directivity());
        Assert.Throws<NotSupportedException>(() => dipole.BeamWidth(5));
        Assert.Throws<InvalidOperationException>(() => Antenna.Dipole(1).InputResistance());
        Assert.Throws<ArgumentOutOfRangeException>(() => Antenna.Dipole(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Antenna.Dipole(1).RadiationResistance(501));
        Assert.Throws<InvalidOperationException>(() => Antenna.Dipole(Expression.Variable("l")).RadiationResistance(5));
    }

    [Fact]
    public void LargestDigits()
    {
        var tiny = Antenna.Dipole(Expression.Constant(new Rational(1, 1000)));
        Assert.True(tiny.InputResistance(Antenna.MaxDigits).IsPositive);
    }

    [Fact]
    public void Letters()
    {
        var l = Expression.Variable("l");
        var dipole = Antenna.Dipole(l);
        Assert.Equal(2, dipole.Conditions.Length);
        var value = dipole.Directivity().Evaluate(EvaluationContext.Of(("l", new Rational(1, 2))).WithDigits(30));
        Close(Antenna.HalfWaveDipole.Directivity(20), value);
    }
}
