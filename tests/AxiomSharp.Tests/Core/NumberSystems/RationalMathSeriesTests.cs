using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.NumberSystems;

/// <summary>
/// The power series of <see cref="RationalMath"/> run in a fixed-point limb kernel. These tests pin the results
/// against published 50-digit values of the constants and against identities at precisions above the kernel's
/// schoolbook limit (32 limbs ≈ 600 digits), where products are delegated to BigInteger.
/// </summary>
public class RationalMathSeriesTests
{
    private static Rational Decimal(string digits)
    {
        // "d.ddd…" -> exact rational
        int dot = digits.IndexOf('.');
        var mantissa = BigInteger.Parse(digits.Remove(dot, 1), System.Globalization.CultureInfo.InvariantCulture);
        return new Rational(mantissa, BigInteger.Pow(10, digits.Length - dot - 1));
    }

    private static void AssertClose(Rational expected, Rational actual, int digits)
        => Assert.True(Rational.Abs(expected - actual) < new Rational(BigInteger.One, BigInteger.Pow(10, digits)),
            $"expected {expected.ToDouble()} got {actual.ToDouble()}");

    // Reference values: the well-known 50-decimal expansions of e, ln 2, π, sin 1, cos 1 (truncated, so the
    // reference itself is within 10^-50 of the true value; the functions are accurate to 10^-50 → tolerance 2·10^-50 ≤ 10^-49).
    [Fact]
    public void Exp_Of_One_And_Minus_One()
    {
        var e = Decimal("2.71828182845904523536028747135266249775724709369995");
        AssertClose(e, RationalMath.Exp(Rational.One, 50), 49);
        AssertClose(e, RationalMath.E(50), 49);
        // e^-1 = 1/e: compare the product with 1 (|e·e^-1 - 1| ≤ e·10^-50 + ...)
        AssertClose(Rational.One, RationalMath.Exp(Rational.One, 60) * RationalMath.Exp(-Rational.One, 60), 58);
    }

    [Fact]
    public void Ln_Of_Two_And_Of_Fractions()
    {
        AssertClose(Decimal("0.69314718055994530941723212145817656807550013436025"), RationalMath.Ln(2, 50), 49);
        // ln(7/5) + ln(5/7) = 0 (argument below 3/4 → negative artanh argument)
        AssertClose(Rational.Zero, RationalMath.Ln(new Rational(7, 5), 50) + RationalMath.Ln(new Rational(5, 7), 50), 49);
    }

    [Fact]
    public void Sin_Cos_Of_One_Match_Reference()
    {
        var (s, c) = RationalMath.SinCos(Rational.One, 50);
        AssertClose(Decimal("0.84147098480789650665250232163029899962256306079837"), s, 49);
        AssertClose(Decimal("0.54030230586813971740093660744297660373231042061792"), c, 49);
    }

    [Fact]
    public void Sin_Is_Odd_And_Cos_Even_Including_Negative_Cosine()
    {
        // x = 22/7 > π/2: cos x < 0 (exercises the sign handling of the double-angle steps)
        var x = new Rational(22, 7);
        var (s1, c1) = RationalMath.SinCos(x, 40);
        var (s2, c2) = RationalMath.SinCos(-x, 40);
        Assert.Equal(-s1, s2);
        Assert.Equal(c1, c2);
        Assert.True(c1.IsNegative);
        AssertClose(Rational.One, s1 * s1 + c1 * c1, 38);
    }

    [Fact]
    public void Pi_Matches_Reference_And_Four_Atan_One()
    {
        var pi = Decimal("3.14159265358979323846264338327950288419716939937510");
        AssertClose(pi, RationalMath.Pi(50), 49);
        AssertClose(pi, 4 * RationalMath.Atan(Rational.One, 50), 48);
    }

    [Fact]
    public void Identities_Above_The_Schoolbook_Limit()
    {
        const int digits = 700; // ≈ 2350 bits = 37 limbs → products go through BigInteger
        AssertClose(RationalMath.Pi(digits), 4 * RationalMath.Atan(Rational.One, digits), digits - 1);
        AssertClose(Rational.One, RationalMath.Exp(new Rational(3, 7), digits) * RationalMath.Exp(new Rational(-3, 7), digits), digits - 2);
        var (s, c) = RationalMath.SinCos(new Rational(7, 5), digits);
        AssertClose(Rational.One, s * s + c * c, digits - 1);
        AssertClose(new Rational(7, 5), RationalMath.Exp(RationalMath.Ln(new Rational(7, 5), digits + 5), digits), digits - 2);
    }

    [Fact]
    public void Exp_Of_Large_Argument_Uses_Enough_Limbs()
    {
        // e^50 ≈ 5.2·10^21 (72 bits above the binary point): e^50 = (e^25)², relative accuracy check
        var e50 = RationalMath.Exp(50, 40);
        var e25 = RationalMath.Exp(25, 60);
        AssertClose(Rational.One, e50 / (e25 * e25), 35);
        AssertClose(50, RationalMath.Ln(e50, 40), 35);
        Assert.Equal(22, Rational.Floor(e50).Numerator.ToString(System.Globalization.CultureInfo.InvariantCulture).Length); // e^50 ≈ 5.18·10^21
    }
}
