using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the "Real numbers" section of docs/modules/core.md.</summary>
public class RealExamples
{
    [Fact]
    public void RealExactAlgebra()
    {
        #region RealExactAlgebra
        // using AxiomSharp.Core.NumberSystems;

        // Explicit: wrap every operand.   Short: ints, Integer and Rational convert implicitly.
        Real root2 = Real.Sqrt(Real.Of(2));
        Real short2 = Real.Sqrt(2);

        // Square roots are exact: sqrt2 * sqrt2 is the rational 2, not 1.9999...
        Assert.True(root2 * root2 == 2);
        Assert.True((short2 * short2).IsRational);

        // sqrt8 = 2 sqrt2, sqrt(1/2) = sqrt2 / 2, 1/(1+sqrt2) = sqrt2 - 1 (all exact surd arithmetic)
        Assert.True(Real.Sqrt(8) == 2 * Real.Sqrt(2));
        Assert.True(Real.Sqrt(1.Over(2)) == Real.Sqrt(2) / 2);
        Assert.True(1 / (1 + Real.Sqrt(2)) == Real.Sqrt(2) - 1);

        // nested roots denest: sqrt(3 + 2 sqrt2) = 1 + sqrt2
        Assert.True(Real.Sqrt(3 + 2 * Real.Sqrt(2)) == 1 + Real.Sqrt(2));

        // roots of higher index: perfect powers leave the root, cube roots of a + b sqrt d denest
        Assert.Equal("2*root(2, 3)", Real.Cbrt(16).ToString());
        Assert.True(Real.Root(4, 4) == Real.Sqrt(2));
        Assert.Equal("1 + sqrt(2)", Real.Cbrt(7 + 5 * Real.Sqrt(2)).ToString());

        // special values of pi, e, exp, ln, sin, cos, atan stay exact
        Assert.True(Real.Sin(Real.Pi / 6) == 1.Over(2));
        Assert.True(Real.Cos(Real.Pi / 4) == Real.Sqrt(2) / 2);
        Assert.True(Real.Exp(Real.Ln(5)) == 5);
        Assert.True(Real.Atan(1) == Real.Pi / 4);
        Assert.True(Real.Pow(8, 2.Over(3)) == 4);
        Assert.True(Real.Log(8, 2) == 3);

        Assert.Equal("1 + 3*sqrt(2)", (1 + 3 * Real.Sqrt(2)).ToString());
        #endregion
    }

    [Fact]
    public void RealDigitsAndComparison()
    {
        #region RealDigitsAndComparison
        // Any number of digits on demand (rounded, not truncated)
        Assert.Equal("3.14159265358979323846", Real.Pi.ToString(20));
        Assert.Equal("2.71828182845904523536", Real.E.ToString(20));

        // Explicit: ToDouble().   Short: the explicit cast.
        Assert.Equal(Math.PI, Real.Pi.ToDouble());
        Assert.Equal(Math.Sqrt(2), (double)Real.Sqrt(2));

        // Comparison refines the enclosures until they separate
        Assert.True(Real.Pi > 314159.Over(100000) && Real.Pi < 31416.Over(10000));
        Assert.True(Real.E < Real.Pi);

        // Exact forms are compared exactly: sqrt2 + sqrt3 = sqrt(5 + 2 sqrt6)
        Assert.True(Real.Sqrt(2) + Real.Sqrt(3) == Real.Sqrt(5 + 2 * Real.Sqrt(6)));

        // Provably equal but not detected (sin^2 1 + cos^2 1 = 1): equal at the 1000-digit cut-off,
        // "undecided" for TryCompare
        var one = Real.Sin(1) * Real.Sin(1) + Real.Cos(1) * Real.Cos(1);
        Assert.True(one == 1);
        Assert.False(Real.TryCompare(one, 1, 200, out _));
        #endregion
    }

    [Fact]
    public void RealAlgebraicProof()
    {
        #region RealAlgebraicProof
        var pi = Real.Pi;
        bool cubeRoot = Real.Cbrt(7 + 5 * Real.Sqrt(2)) == 1 + Real.Sqrt(2);                        // true, proven
        bool cosines = Real.Cos(pi / 7) - Real.Cos(2 * pi / 7) + Real.Cos(3 * pi / 7) == 1.Over(2);  // true, proven

        // x³ + 3x - 4 = 0 has the root 1, but Cardano's formula writes it like this:
        Real cardano = Real.Cbrt(2 + Real.Sqrt(5)) + Real.Cbrt(2 - Real.Sqrt(5));
        bool isRational = cardano.TryGetRational(out Rational one);                                  // true, 1
        #endregion

        Assert.True(cubeRoot && cosines && isRational);
        Assert.True(Real.TryCompare(cardano, 1, 50, out int sign) && sign == 0);
        Assert.Equal(Rational.One, one);
    }

    [Fact]
    public void RealGenericMathAndTower()
    {
        #region RealGenericMathAndTower
        // The tower int -> Integer -> Rational -> Real converts implicitly (no precision is lost)
        Real a = 3;
        Real b = (Integer)5;
        Real c = 1.Over(3);
        Assert.True(a + b + c == 25.Over(3));
        Assert.True(2 * Real.Sqrt(3) + 1.Over(2) > 3.9m);   // decimal converts exactly too

        // double converts explicitly: it is the exact binary value, not 0.1
        Assert.True((Real)0.5 == 1.Over(2));
        Assert.True((Real)0.1 != 1.Over(10));

        // Real is an INumber<Real> and IRootFunctions/ITrigonometricFunctions: generic code works
        static T Hypotenuse<T>(T x, T y) where T : IRootFunctions<T> => T.Sqrt(x * x + y * y);
        Assert.True(Hypotenuse<Real>(3, 4) == 5);
        Assert.True(Hypotenuse<Real>(1, 1) == Real.Sqrt(2));
        Assert.Equal(1.0, Hypotenuse<double>(0.6, 0.8), 12);
        #endregion
    }

    [Fact]
    public void RealFromExpression()
    {
        #region RealFromExpression
        // Explicit: Real.FromExpression(e).   Short: e.ToReal().
        var e = Expression.Sqrt(8) + Expression.Sin(Expression.Pi / 6);   // 2 sqrt2 + 1/2
        Real viaCall = Real.FromExpression(e);
        Real viaShort = e.ToReal();

        Assert.True(viaCall == viaShort);
        Assert.True(viaShort == 2 * Real.Sqrt(2) + 1.Over(2));
        Assert.Equal("3.328427124746", viaShort.ToString(12));

        // and back: the exact form as an expression, with LaTeX
        Assert.Equal("\\frac{1}{2} + 2 \\cdot \\sqrt{2}", viaShort.ToLatex());
        Assert.True(viaShort.ToExpression().ToReal() == viaShort);
        #endregion
    }
}
