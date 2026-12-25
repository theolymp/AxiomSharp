using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Control.Tests;

// next to a root on (or very close to) the imaginary axis a double cannot tell on which side of it a frequency lies
public class ExactPhaseBranchTests
{
    private const int Digits = 20;

    private static readonly Rational Below = RationalMath.Sqrt(2, 30) - new Rational(1, System.Numerics.BigInteger.Pow(10, 28));
    private static readonly Rational Above = RationalMath.Sqrt(2, 30) + new Rational(1, System.Numerics.BigInteger.Pow(10, 28));

    private static Rational Pi => RationalMath.Pi(40);

    private static void Close(Rational expected, Rational actual)
        => Assert.True(Rational.Abs(expected - actual) < new Rational(1, 10_000_000_000), $"{expected.ToDouble()} != {actual.ToDouble()}");

    // coefficients in descending powers of s
    private static TransferFunction Poly(params Rational[] coefficients) => TransferFunction.Of(coefficients, [1]);

    private static TransferFunction Fourth(Rational damping)
    {
        var factor = Poly(1, damping, 2);
        return factor * factor * factor * factor;
    }

    // every zero pair j sqrt(2) of multiplicity 4 adds 4 pi when the frequency passes it; (s+1)^9 turns by -9 atan(w)
    [Fact]
    public void Zeros_and_poles_on_the_imaginary_axis()
    {
        var one = TransferFunction.Gain(1);
        var lag = one / Poly(1, 1);
        var zeros = Fourth(0) * lag * lag * lag * lag * lag * lag * lag * lag * lag;
        var poles = lag / Fourth(0);

        Close(-9 * RationalMath.Atan(Below, 30), zeros.PhaseRadiansAt(Below, Digits));
        Close(4 * Pi - 9 * RationalMath.Atan(Above, 30), zeros.PhaseRadiansAt(Above, Digits));
        Close(-RationalMath.Atan(Below, 30), poles.PhaseRadiansAt(Below, Digits));
        Close(-4 * Pi - RationalMath.Atan(Above, 30), poles.PhaseRadiansAt(Above, Digits));
    }

    // zeros at a distance of 5e-41 from the axis. Left of it the phase rises from 0 to 4 pi as above. Right of it (unstable)
    // every pair starts at 2 pi (each root has the angle pi at w = 0 on balance) and falls to pi at the resonance.
    [Fact]
    public void Zeros_very_close_to_the_imaginary_axis()
    {
        var tiny = new Rational(1, System.Numerics.BigInteger.Pow(10, 40));

        Close(0, Fourth(tiny).PhaseRadiansAt(Below, Digits));
        Close(4 * Pi, Fourth(tiny).PhaseRadiansAt(Above, Digits));
        Close(8 * Pi, Fourth(-tiny).PhaseRadiansAt(Below, Digits));
        Close(4 * Pi, Fourth(-tiny).PhaseRadiansAt(Above, Digits));
    }

    // the exact branch and the branch of the double method agree away from the axis
    [Theory]
    [InlineData(1, 3)]
    [InlineData(5, 2)]
    [InlineData(40, 1)]
    public void Agrees_with_the_double_phase(int numerator, int denominator)
    {
        var g = -(Poly(1, -1, 3) * Poly(1, 0, -4) * Poly(1, 0, 9) * Poly(1, 0, 0, 0)
            / (Poly(1, 1, 2, 2, 3) * Poly(1, -1) * Poly(1, 2, 5) * Poly(1, 0, 0, 7)));
        var omega = new Rational(numerator, denominator);

        Assert.Equal(g.PhaseRadiansAt(omega.ToDouble()), g.PhaseRadiansAt(omega, Digits).ToDouble(), 6);
    }
}
