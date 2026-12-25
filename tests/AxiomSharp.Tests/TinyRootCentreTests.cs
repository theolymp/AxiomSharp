using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>Certified root centres of tiny roots keep their digits instead of rounding to 0.</summary>
public class TinyRootCentreTests
{
    private static Rational Tiny(int exponent) => new(BigInteger.One, BigInteger.Pow(10, exponent));

    [Fact]
    public void Tiny_real_and_imaginary_roots()
    {
        // x^2 = +-2 * 10^-80: the roots have size sqrt(2) * 10^-40, below the requested absolute 10^-30
        var size = RationalMath.Sqrt(2, 80) * Tiny(40);
        var real = PolynomialRoots.NumericRoots(Polynomial.Of([-2 * Tiny(80), 0, 1]), 30);
        var imaginary = PolynomialRoots.NumericRoots(Polynomial.Of([2 * Tiny(80), 0, 1]), 30);
        Assert.True(Rational.Abs(real[1].Center.Re / size - 1) < Tiny(20), $"{real[1].Center.Re.ToDouble()}");
        Assert.True(Rational.Abs(real[0].Center.Re / size + 1) < Tiny(20));
        Assert.True(Rational.Abs(imaginary[1].Center.Im / size - 1) < Tiny(20));
        Assert.True(imaginary[1].Center.Re.IsZero);
    }

    [Fact]
    public void Zero_parts_stay_zero()
    {
        foreach (var root in PolynomialRoots.NumericRoots(Polynomial.Of([1, 0, 0, 0, 1]), 30))
        {
            Assert.False(root.Center.Re.IsZero);
        }

        Assert.All(PolynomialRoots.NumericRoots(Polynomial.Of([1, 0, 1]), 30), r => Assert.True(r.Center.Re.IsZero));
    }
}
