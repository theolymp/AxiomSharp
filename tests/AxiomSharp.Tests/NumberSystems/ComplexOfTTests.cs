using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.NumberSystems;

/// <summary>Generic complex numbers: reference values are derived by hand from (a+bi)(c+di) = (ac-bd)+(ad+bc)i.</summary>
public class ComplexOfTTests
{
    private static Rational R(long n, long d = 1) => new(n, d);
    private static ComplexOf<Rational> Z(long a, long b) => new(R(a), R(b));

    [Fact]
    public void FieldOperationsAreExact()
    {
        var z1 = Z(1, 2); var z2 = Z(3, -1);
        Assert.Equal(Z(5, 5), z1 * z2);                                    // (3+2) + (-1+6)i
        Assert.Equal(new ComplexOf<Rational>(R(1, 10), R(7, 10)), z1 / z2);  // (1+2i)(3+i)/10 = (1+7i)/10
        Assert.Equal(Z(4, 1), z1 + z2);
        Assert.Equal(Z(-2, 3), z1 - z2);
        Assert.Equal(Z(-1, -2), -z1);
        Assert.Equal(Z(-1, 0), ComplexOf<Rational>.I * ComplexOf<Rational>.I);
        Assert.Equal(Z(1, -2), z1.Conjugate());
        Assert.Equal(R(5), z1.NormSquared);                                // 1 + 4
    }

    [Fact]
    public void ImplicitConversionsAndMixedOperators()
    {
        ComplexOf<Rational> z = Z(1, 1);
        Assert.Equal(Z(3, 1), z + 2);                  // int converts
        Assert.Equal(Z(2, 2), R(2) * z);               // Rational converts
        Assert.Equal(Z(2, 0), (ComplexOf<Rational>)2);
    }

    [Fact]
    public void PowBySquaring()
    {
        var z = Z(1, 1);
        Assert.Equal(Z(0, 2), z.Pow(2));               // (1+i)^2 = 2i
        Assert.Equal(Z(-4, 0), z.Pow(4));              // (2i)^2
        Assert.Equal(Z(1, 0), z.Pow(0));
        Assert.Equal(new ComplexOf<Rational>(R(0), R(-1, 2)), z.Pow(-2));   // 1/(2i) = -i/2
        Assert.Equal(ComplexOf<Rational>.One, ComplexOf<Rational>.I.Pow(8));
    }

    [Fact]
    public void FormattingAndParsing()
    {
        Assert.Equal("3 + 4i", Z(3, 4).ToString());
        Assert.Equal("3 - 4i", Z(3, -4).ToString());
        Assert.Equal("-i", Z(0, -1).ToString());
        Assert.Equal("i", ComplexOf<Rational>.I.ToString());
        Assert.Equal("5", Z(5, 0).ToString());
        Assert.Equal(@"\frac{1}{2} - \frac{3}{4}i", new ComplexOf<Rational>(R(1, 2), R(-3, 4)).ToLatex());
        Assert.Equal(Z(3, -4), ComplexOf<Rational>.Parse("3 - 4i"));
        Assert.Equal(Z(0, 1), ComplexOf<Rational>.Parse("i"));
        Assert.Equal(Z(-2, 0), ComplexOf<Rational>.Parse("-2"));
        Assert.Equal(new ComplexOf<Rational>(R(1, 2), R(3, 4)), ComplexOf<Rational>.Parse("1/2+3/4i"));
        Assert.False(ComplexOf<Rational>.TryParse("x+yi", null, out _));
    }

    [Fact]
    public void DoubleComponentsMultiply()
    {
        // (1+2i)(0.5+0.5i) = (0.5-1) + (0.5+1)i
        Assert.Equal(new ComplexOf<double>(-0.5, 1.5), new ComplexOf<double>(1, 2) * new ComplexOf<double>(0.5, 0.5));
    }

    [Fact]
    public void RealAbsAndArg()
    {
        var z = new ComplexOf<Real>(3, 4);
        Assert.Equal((Real)5, z.Abs);                              // sqrt(25) exactly
        Assert.Equal(Real.Pi / 2, ComplexOf<Real>.I.Arg);
        Assert.Equal(-(Real.Pi / 2), (-ComplexOf<Real>.I).Arg);
        Assert.Equal(Real.Pi, new ComplexOf<Real>(-1, 0).Arg);
        Assert.Equal(new ComplexOf<Real>(0, 2), new ComplexOf<Real>(1, 1).Pow(2));   // (1+i)^2 = 2i
        // |sqrt2 + sqrt2 i|^2 = 2 + 2 = 4, surds stay exact
        var s = Real.Sqrt((Real)2);
        Assert.Equal((Real)4, new ComplexOf<Real>(s, s).NormSquared);
    }

    [Fact]
    public void RootsOfUnityAndRootsAreExactForReal()
    {
        // e^(2 pi i/3) = -1/2 + sqrt(3)/2 i
        var w = ComplexOf<Real>.RootsOfUnity(3);
        Assert.Equal(new ComplexOf<Real>(Real.Of(R(-1, 2)), Real.Sqrt((Real)3) / (Real)2), w[1]);
        Assert.Equal(ComplexOf<Real>.One, w[1] * w[2]);
        Assert.Equal(ComplexOf<Real>.Zero, w[0] + w[1] + w[2]);
        // the square roots of 3 + 4i are 2 + i and -2 - i
        Assert.Equal([new ComplexOf<Real>(2, 1), new ComplexOf<Real>(-2, -1)], new ComplexOf<Real>(3, 4).Roots(2));
        Assert.Equal(ComplexOf<Real>.I, ComplexOf<Real>.Sqrt(-1));
        // the cube roots of 8i: 2 e^(i pi/6) = sqrt 3 + i, and -2i is the third one
        var r = new ComplexOf<Real>(0, 8).Roots(3);
        Assert.Equal(new ComplexOf<Real>(Real.Sqrt((Real)3), 1), r[0]);
        Assert.Equal(new ComplexOf<Real>(0, -2), r[2]);
        // Euler: e^(i pi) = -1
        Assert.Equal(-ComplexOf<Real>.One, ComplexOf<Real>.Exp(new(0, Real.Pi)));
        Assert.Equal(new ComplexOf<Real>(0, Real.Pi), ComplexOf<Real>.Log(-1));
        // the rational version is exact where the result is rational
        Assert.Equal(Z(2, 1), ComplexOf<Rational>.Sqrt(Z(3, 4)));
        Assert.Equal(Z(0, -3), ComplexOf<Rational>.Sqrt(Z(-9, 0)) * -1);
        Assert.Equal(Z(1, -2), ComplexOf<Rational>.Sqrt(Z(-3, -4)));
    }

    [Fact]
    public void FunctionsAgreeWithSystemNumerics()
    {
        // reference: System.Numerics.Complex, in all four quadrants and on the axes
        (Func<ComplexOf<double>, ComplexOf<double>> Own, Func<Complex, Complex> Reference)[] functions =
        [
            (ComplexOf<double>.Sqrt, Complex.Sqrt), (ComplexOf<double>.Exp, Complex.Exp), (ComplexOf<double>.Log, Complex.Log),
            (ComplexOf<double>.Sin, Complex.Sin), (ComplexOf<double>.Cos, Complex.Cos), (ComplexOf<double>.Tan, Complex.Tan),
            (ComplexOf<double>.Sinh, Complex.Sinh), (ComplexOf<double>.Cosh, Complex.Cosh), (ComplexOf<double>.Tanh, Complex.Tanh),
            (ComplexOf<double>.Asin, Complex.Asin), (ComplexOf<double>.Acos, Complex.Acos), (ComplexOf<double>.Atan, Complex.Atan),
            (z => ComplexOf<double>.Pow(z, new(0.5, -1)), z => Complex.Pow(z, new Complex(0.5, -1))),
        ];
        Complex[] points = [new(0.3, 0.4), new(-0.3, 0.4), new(-1.5, -0.7), new(2, -3), new(0.5, 0), new(-0.5, 0), new(0, 0.5), new(0, -2.5)];
        for (int k = 0; k < functions.Length; k++)
        {
            foreach (var p in points)
            {
                var expected = functions[k].Reference(p);
                // on a cut of arcsin and arctan the two one-sided values are both in use
                if (k is 9 or 10 or 11 && (p.Real == 0 || p.Imaginary == 0) && p.Magnitude > 1)
                {
                    continue;
                }

                var actual = functions[k].Own(new(p.Real, p.Imaginary));
                Assert.True(Complex.Abs(new Complex(actual.Re, actual.Im) - expected) < 1e-13 * (1 + expected.Magnitude), $"function {k} at {p}: {actual}, {expected}");
            }
        }
        // cosh(arcosh z) = z and tanh(artanh z) = z
        foreach (var p in points)
        {
            ComplexOf<double> z = new(p.Real, p.Imaginary);
            Assert.True((ComplexOf<double>.Cosh(ComplexOf<double>.Acosh(z)) - z).Abs < 1e-13);
            Assert.True((ComplexOf<double>.Tanh(ComplexOf<double>.Atanh(z)) - z).Abs < 1e-13);
        }
        Assert.Equal(5e200, new ComplexOf<double>(3e200, 4e200).Abs, 1e187);        // the squares would overflow
    }

    [Fact]
    public void ConversionWithRationalComplex()
    {
        ComplexOf<Rational> old = new(R(1), R(2));
        ComplexOf<Rational> g = old;
        Assert.Equal(Z(1, 2), g);
        ComplexOf<Rational> back = g;
        Assert.Equal(old, back);
    }

    [Fact]
    public void IsANumberTypeOfDotNet()
    {
        static T Sum<T>(params T[] x) where T : INumberBase<T> => x.Aggregate(T.Zero, (a, b) => a + b);
        Assert.Equal(Z(4, 6), Sum(Z(1, 2), Z(3, 4)));
        static T Abs<T>(T x) where T : INumberBase<T> => T.Abs(x);
        Assert.Equal(Z(5, 0), Abs(Z(3, 4)));
        Assert.Throws<NotSupportedException>(() => Abs(Z(1, 1)));                   // sqrt 2 is not rational
        static T Max<T>(T x, T y) where T : INumberBase<T> => T.MaxMagnitude(x, y);
        Assert.Equal(Z(0, -3), Max(Z(0, -3), Z(2, 2)));                            // 9 > 8
        static TTo To<TFrom, TTo>(TFrom x) where TFrom : INumberBase<TFrom> where TTo : INumberBase<TTo> => TTo.CreateChecked(x);
        Assert.Equal(new Complex(1, 0.5), To<ComplexOf<Rational>, Complex>(new(R(1), R(1, 2))));
        Assert.Equal(new ComplexOf<Rational>(R(1), R(1, 2)), To<Complex, ComplexOf<Rational>>(new(1, 0.5)));
        Assert.Equal(Z(7, 0), To<int, ComplexOf<Rational>>(7));
        Assert.Equal(7, To<ComplexOf<Rational>, int>(Z(7, 0)));
        Assert.Throws<NotSupportedException>(() => To<ComplexOf<Rational>, int>(Z(7, 1)));
        Assert.Equal(new ComplexOf<double>(0.5, 2), new ComplexOf<Rational>(R(1, 2), R(2)).Convert<double>());
        Assert.Equal("1 + 2i", $"{Z(1, 2)}");
        // default(Complex) is 0 + 0i, because default(Rational) is 0/1
        Assert.Equal(ComplexOf<Rational>.Zero, default(ComplexOf<Rational>));
        Assert.Equal(Z(1, 1), default(ComplexOf<Rational>) + Z(1, 1));
    }
}
