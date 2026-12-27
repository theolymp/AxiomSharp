using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Calculus.Tests;

public class ComplexArgumentHypergeometricTests
{
    private static readonly CQ A = Close.Z(1, 3, 1, 2), B = Close.Z(5, 4, -2, 3), C = Close.Z(9, 5, 1, 7);

    private static CQ F(CQ a, CQ b, CQ c, CQ z, int digits = 35) => RationalSpecialFunctions.GaussHypergeometric2F1(a, b, c, z, digits);

    private static CQ M(CQ a, CQ b, CQ z, int digits = 35) => RationalSpecialFunctions.ConfluentHypergeometric1F1(a, b, z, digits);

    private static CQ U(CQ a, CQ b, CQ z, int digits = 35) => RationalSpecialFunctions.TricomiU(a, b, z, digits);

    // points served by each transformation, the two points exp(+-i pi/3) and both sides of the cut (in tenths)
    public static TheoryData<int, int> Points => new()
    {
        { 3, 4 }, { -40, 7 }, { 11, 2 }, { 90, -60 }, { 30, 2 }, { 12, 9 }, { 5, 9 }, { 5, -9 }, { 20, 0 }, { 11, 0 }, { -200, 0 },
    };

    // Gauss's contiguous relation in c:
    // c(c-1)(z-1) F(c-1) + c[c-1-(2c-a-b-1)z] F(c) + (c-a)(c-b) z F(c+1) = 0.
    [Theory]
    [MemberData(nameof(Points))]
    public void ContiguousRelation(int re, int im)
    {
        CQ z = Close.Z(re, 10, im, 10);
        CQ sum = C * (C - 1) * (z - 1) * F(A, B, C - 1, z) + C * (C - 1 - (2 * C - A - B - 1) * z) * F(A, B, C, z)
                 + (C - A) * (C - B) * z * F(A, B, C + 1, z);
        Close.Equal(CQ.Zero, sum, 29);
    }

    // The same relation where c - a - b and b - a are integers (the logarithmic cases of the transformations).
    [Theory]
    [MemberData(nameof(Points))]
    public void ContiguousRelationInDegenerateCases(int re, int im)
    {
        CQ z = Close.Z(re, 10, im, 10);
        CQ a = A, b = A + 2, c = 2 * A + 3;
        CQ sum = c * (c - 1) * (z - 1) * F(a, b, c - 1, z) + c * (c - 1 - (2 * c - a - b - 1) * z) * F(a, b, c, z)
                 + (c - a) * (c - b) * z * F(a, b, c + 1, z);
        Close.Equal(CQ.Zero, sum, 27);
    }

    // 2F1(1,1;2;z) = -ln(1-z)/z, so exp(-z F) = 1 - z. This determines F up to multiples of 2 pi i/z.
    [Theory]
    [MemberData(nameof(Points))]
    public void LogarithmClosedForm(int re, int im)
    {
        CQ z = Close.Z(re, 10, im, 10);
        var value = F(1, 1, 2, z);
        var log = -(z * value);
        var w = Close.Exp(log) - (1 - z);
        Close.Equal(CQ.Zero, w, 28);
        // the principal branch: |Im ln(1-z)| <= pi
        Assert.True(Rational.Abs(log.Im) < new Rational(31416, 10000));
    }

    // Approaching the cut: 2F1(1,1;2;2) = -ln(-1)/2 with 1 - z = -1 + i0 for Im z -> 0 from below, i.e. -i pi/2.
    [Fact]
    public void ValueOnTheCutComesFromBelow()
    {
        var expected = new CQ(Rational.Zero, -RationalMath.Pi(50) / 2);
        Close.Equal(expected, F(1, 1, 2, 2), 34);
        var tiny = new CQ(Rational.Zero, Close.Tolerance(60));
        Close.Equal(expected, F(1, 1, 2, 2 - tiny), 34);
        Close.Equal(-expected, F(1, 1, 2, 2 + tiny), 34);
    }

    // Gauss: F(a,b;c;1) for a = -2: the polynomial is (c-b)(c-b+1)/(c(c+1)) (Vandermonde);
    // for b = -a = 1/2, c = 1: Gamma(1)^2/(Gamma(1/2) Gamma(3/2)) = 2/pi.
    [Fact]
    public void ValuesAtOne()
    {
        Close.Equal((C - B) * (C - B + 1) / (C * (C + 1)), F(-2, B, C, 1), 34);
        Close.Equal((CQ)(2 / RationalMath.Pi(50)), F((CQ)new Rational(-1, 2), (CQ)new Rational(1, 2), 1, 1), 34);
        Assert.Throws<ArgumentException>(() => F(1, 1, 1, 1));
        Assert.Throws<ArgumentException>(() => F(1, 1, -2, Close.Z(1, 2, 0, 1)));
    }

    // Nearly degenerate parameters: F depends continuously on b.
    [Fact]
    public void ParametersNextToADegenerateCase()
    {
        var shift = (CQ)Close.Tolerance(300);
        CQ z = Close.Z(30, 10, 2, 10);
        Close.Equal(F(A, A + 1, C, z, 30), F(A, A + 1 + shift, C, z, 30), 29);
    }

    // M(a,b,z): b(b-1) M(a,b-1) + b(1-b-z) M(a,b) + z(b-a) M(a,b+1) = 0 (contiguous relation in b).
    [Theory]
    [InlineData(2, 1)]
    [InlineData(-30, 12)]
    [InlineData(5, -200)]
    [InlineData(150, 40)]
    public void KummerContiguousRelation(int re, int im)
    {
        CQ z = Close.Z(re, 1, im, 1);
        CQ sum = B * (B - 1) * M(A, B - 1, z) + B * (1 - B - z) * M(A, B, z) + z * (B - A) * M(A, B + 1, z);
        // |M| grows like e^{Re z}; the absolute error of each term is small, the factors are moderate
        Close.Equal(CQ.Zero, sum, 29);
    }

    // M(1,2,z) = (e^z - 1)/z.
    [Fact]
    public void KummerClosedForm()
    {
        CQ z = Close.Z(-7, 2, 9, 2);
        Close.Equal((Close.Exp(z) - 1) / z, M(1, 2, z), 34);
    }

    // Wronskian of Kummer's equation: M(a,b,z) U'(a,b,z) - M'(a,b,z) U(a,b,z) = -Gamma(b) z^{-b} e^z / Gamma(a)
    // with M' = (a/b) M(a+1,b+1) and U' = -a U(a+1,b+1). For a = 2, b = 3 the right side is -2 e^z/z^3.
    [Theory]
    [InlineData(3, 4)]
    [InlineData(-25, 1)]
    [InlineData(-25, -1)]
    [InlineData(60, 30)]
    public void TricomiWronskian(int re, int im)
    {
        CQ z = Close.Z(re, 4, im, 4);
        CQ a = 2, b = 3;
        CQ left = M(a, b, z, 50) * (-a * U(a + 1, b + 1, z, 50)) - a / b * M(a + 1, b + 1, z, 50) * U(a, b, z, 50);
        Close.Equal(-2 * Close.Exp(z) / (z * z * z), left, 30);
    }

    // U(a, a+1, z) = z^{-a}; with a = 1/2 the principal branch of the square root (value from above on the cut).
    [Fact]
    public void TricomiPowerCase()
    {
        var half = (CQ)new Rational(1, 2);
        var value = U(half, half + 1, -4);
        Close.Equal(-CQ.I / 2, value, 34);
        var other = U(half, half + 1, Close.Z(-3, 1, 4, 1));
        Close.Equal((CQ)1 / Close.Z(1, 1, 2, 1), other, 34);
    }

    // sinh is odd and cosh even, and cosh^2 - sinh^2 = 1: large negative arguments need the large exponential.
    [Theory]
    [InlineData(-30)]
    [InlineData(-500)]
    public void HyperbolicFunctionsOfLargeNegativeArguments(int x)
    {
        Assert.Equal(-RationalMath.Sinh(-x, 30), RationalMath.Sinh(x, 30));
        Assert.Equal(RationalMath.Cosh(-x, 30), RationalMath.Cosh(x, 30));
        var e = RationalMath.Exp(-x, 40);
        Assert.True(Rational.Abs(2 * RationalMath.Sinh(x, 30) + e) < Close.Tolerance(9));
    }

    // large imaginary parameter differences make sin(pi (b - a)) huge
    [Fact]
    public void LargeImaginaryParameters()
    {
        var i = CQ.I;
        CQ a = 120 * i, b = -120 * i, c = (CQ)new Rational(1, 2);
        CQ sum = c * (c - 1) * 2 * F(a, b, c - 1, 3, 20) + c * (c - 1 - (2 * c - a - b - 1) * 3) * F(a, b, c, 3, 20)
                 + (c - a) * (c - b) * 3 * F(a, b, c + 1, 3, 20);
        // the values are of the size 10^150, the absolute errors of the terms stay below 10^-20
        Close.Equal(CQ.Zero, sum, 12);
    }

    [Fact]
    public void MoreDigitsAgree()
    {
        CQ z = Close.Z(13, 3, -22, 7);
        Close.Equal(F(A, B, C, z, 60), F(A, B, C, z, 30), 30);
        Close.Equal(M(A, B, z, 60), M(A, B, z, 30), 30);
        Close.Equal(U(A, B, z, 60), U(A, B, z, 30), 30);
    }
}
