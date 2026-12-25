using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Control.Tests;

/// <summary>The sign of the gain at an irrational breakaway point is decided exactly, however small the gain.</summary>
public class BreakawaySignTests
{
    // D = (s^2 - 2)^2 + c and N = 1: dK/ds = 0 at s = 0 and s = +-sqrt 2, with K(0) = -(4 + c) < 0 and K(+-sqrt 2) = -c
    private static RootLocusInfo Locus(Rational c) => TransferFunction.Of([1], [1, 0, -4, 0, 4 + c]).RootLocus();

    [Fact]
    public void Tiny_positive_gain_is_listed()
    {
        var c = new Rational(1, BigInteger.Pow(10, 40));
        var points = Locus(-c).Breakaways;
        Assert.Equal(2, points.Length);
        Assert.Equal(-Math.Sqrt(2), points[0].Value, 14);
        Assert.Equal(Math.Sqrt(2), points[1].Value, 14);
        Assert.All(points, p => Assert.Equal(1, p.Gain / 1e-40, 10));
    }

    [Theory]
    [InlineData(1)]   // K = -10^-40
    [InlineData(0)]   // K = 0
    public void Negative_or_zero_gain_is_not_listed(int sign)
        => Assert.Empty(Locus(new Rational(sign, BigInteger.Pow(10, 40))).Breakaways);
}
