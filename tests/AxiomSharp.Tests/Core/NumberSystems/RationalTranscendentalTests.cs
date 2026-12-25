using System.Numerics;
using AxiomSharp.Core.Extensions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.NumberSystems;

public class RationalTranscendentalTests
{
    // Reference digits are the standard decimal expansions (truncated after 36 decimals).
    private static Rational Decimal36(string digits) => new(BigInteger.Parse(digits), BigInteger.Pow(10, 36));

    private static void AssertClose(Rational expected, Rational actual, int digits = 29) =>
        Assert.True(Rational.Abs(actual - expected) < new Rational(1, BigInteger.Pow(10, digits)), $"{actual.ToDouble():R} differs from {expected.ToDouble():R}");

    [Fact]
    public void Members_AreAccurateToDefaultDigits_NotOnlyToDouble()
    {
        AssertClose(Decimal36("2718281828459045235360287471352662497"), Rational.Exp(1));
        AssertClose(Decimal36("693147180559945309417232121458176568"), Rational.Log(2));
        AssertClose(Decimal36("841470984807896506652502321630298999"), Rational.Sin(1));
        AssertClose(Decimal36("540302305868139717400936607442976603"), Rational.Cos(1));
        AssertClose(Decimal36("1557407724654902230506974807458360173"), Rational.Tan(1));
        AssertClose(Decimal36("1414213562373095048801688724209698078"), RationalExtensions.Sqrt(2));
    }

    [Fact]
    public void Members_AreExactAtRationalPoints()
    {
        Assert.Equal(Rational.One, Rational.Exp(0));
        Assert.Equal(Rational.Zero, Rational.Log(1));
        Assert.Equal(Rational.Zero, Rational.Sin(0));
        Assert.Equal(Rational.One, Rational.Cos(0));
        Assert.Equal(Rational.Zero, Rational.Tan(0));
        Assert.Equal(new Rational(3, 7), RationalExtensions.Sqrt(new Rational(9, 49)));
    }

    [Fact]
    public void Members_AcceptArgumentsBeyondTheRangeOfDouble()
    {
        var huge = (Rational)BigInteger.Pow(10, 400);

        // ln(10^400) = 400 ln 10
        AssertClose(400 * RationalMath.Ln(10, 40), Rational.Log(huge));
        AssertClose(-400 * RationalMath.Ln(10, 40), Rational.Log(1 / huge));

        // ln(e^1000) = 1000 although e^1000 does not fit into a double
        AssertClose(1000, Rational.Log(Rational.Exp(1000)));

        // e^(-10^400) is below every representable error bound
        Assert.Equal(Rational.Zero, Rational.Exp(-huge));
        Assert.Throws<OverflowException>(() => Rational.Exp(huge));

        // sin² + cos² = 1 after reducing 10^400 modulo 2π
        var (s, c) = (Rational.Sin(huge), Rational.Cos(huge));
        AssertClose(Rational.One, s * s + c * c, 28);
        AssertClose(RationalMath.Sin(huge, 60), s);
    }

    [Fact]
    public void Members_RejectArgumentsOutsideTheDomain()
    {
        Assert.Throws<ArgumentException>(() => Rational.Log(0));
        Assert.Throws<ArgumentException>(() => Rational.Log(-1));
        Assert.Throws<ArgumentException>(() => RationalExtensions.Sqrt(-1));
    }
}
