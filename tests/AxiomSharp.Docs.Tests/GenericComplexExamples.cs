// System.Numerics.Complex<T> (.NET 11) is imported globally here, so the closed generic types get aliases
using AxiomSharp.LinearAlgebra;
namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the generic complex numbers in docs/modules/core.md.</summary>
public class GenericComplexExamples
{
    [Fact]
    public void GenericComplexArithmetic()
    {
        #region GenericComplexArithmetic
        // Explicit form, then the short form with operators and implicit conversions.
        var z1 = new ComplexOf<Rational>(1, 2);    // 1 + 2i
        var z2 = new ComplexOf<Rational>(3, -1);   // 3 - i
        ComplexOf<Rational> i = ComplexOf<Rational>.I;

        ComplexOf<Rational> quotient = z1 / z2;      // (1 + 7i) / 10, exact
        ComplexOf<Rational> shifted = z1 * i + 2;    // i(1 + 2i) + 2 = 0 + i
        ComplexOf<Rational> power = (1 + i).Pow(8);  // ((1 + i)^2)^4 = (2i)^4 = 16
        string text = quotient.ToString();         // "1/10 + 7/10i"
        var parsed = ComplexOf<Rational>.Parse("3 - 4i");
        var abs = new ComplexOf<Real>(3, 4).Abs;     // exactly 5
        #endregion

        Assert.Equal(new ComplexOf<Rational>(new Rational(1, 10), new Rational(7, 10)), quotient);
        Assert.Equal(new ComplexOf<Rational>(new Rational(0), new Rational(1)), shifted);
        Assert.Equal(new ComplexOf<Rational>(new Rational(16)), power);
        Assert.Equal("1/10 + 7/10i", text);
        Assert.Equal(new ComplexOf<Rational>(new Rational(3), new Rational(-4)), parsed);
        Assert.Equal((Real)5, abs);
    }

    [Fact]
    public void GenericComplexFunctions()
    {
        #region GenericComplexFunctions
        ComplexOf<Real> z = new(0, 8);                          // 8i
        ComplexOf<Real>[] cubeRoots = z.Roots(3);               // √3 + i, -√3 + i, -2i, exact
        var w = ComplexOf<Real>.RootsOfUnity(4);                // 1, i, -1, -i
        var euler = ComplexOf<Real>.Exp(new(0, Real.Pi));       // -1
        var root = ComplexOf<Rational>.Sqrt(new(3, 4));         // 2 + i
        var approximate = ComplexOf<double>.Log(new(0, 1));     // 1.5707963267948966i
        #endregion

        var s = Real.Sqrt((Real)3);
        Assert.Equal([new(s, 1), new(-s, 1), new(0, -2)], cubeRoots);
        Assert.Equal([1, ComplexOf<Real>.I, -1, -ComplexOf<Real>.I], w);
        Assert.Equal(-1, euler);
        Assert.Equal(new ComplexOf<Rational>(2, 1), root);
        Assert.Equal(new ComplexOf<double>(0, Math.PI / 2), approximate);
    }

    [Fact]
    public void ComplexDigits()
    {
        #region ComplexDigits
        ComplexOf<Rational> z = new(1, 1);
        var e = ComplexOf<Rational>.Exp(z, 50);                 // e^(1+i), 50 digits
        var back = ComplexOf<Rational>.Log(e, 50);              // 1 + i again
        var square = ComplexOf<Rational>.Pow(z, 2);             // 2i, exact
        #endregion

        var bound = Rational.Pow(10, -48);
        Assert.True(Rational.Abs(back.Re - 1) < bound && Rational.Abs(back.Im - 1) < bound);
        Assert.Equal(new ComplexOf<Rational>(0, 2), square);
        Assert.Equal(1.4686939399158851, e.Re.ToDouble(), 1e-14);   // e cos 1
    }

    [Fact]
    public void GenericComplexMatrix()
    {
        #region GenericComplexMatrix
        // A = [[1, i], [-i, 2]] over the Gaussian rationals: det = 2 - (i)(-i) = 1
        ComplexOf<Rational> i = ComplexOf<Rational>.I;
        var a = Matrix<ComplexOf<Rational>>.FromRows([1, i], [-i, 2]);
        var det = a.Det;
        var inverse = a.Inverse();
        #endregion

        Assert.Equal(ComplexOf<Rational>.One, det);
        Assert.Equal(Matrix<ComplexOf<Rational>>.Identity(2), a * inverse);
    }
}
