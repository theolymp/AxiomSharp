using AxiomSharp.Colors;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Color.Tests;

// Reference numbers come from a separate Python script (fractions and floats): the matrix is solved from the chromaticities by
// Gauss elimination, Lab, Oklab and the daylight polynomial are written out again there.
public class ConversionTests
{
    private static Rational Q(int n, int d) => new(n, d);

    private static void Near(double expected, double actual, double tolerance = 1e-12) => Assert.Equal(expected, actual, tolerance);

    private static double D(Rational r) => r.ToDouble();

    private static readonly Srgb<double> Sample = new(0.2, 0.4, 0.6);

    [Fact]
    public void SrgbMatrixIsTheExactRationalOne()
    {
        var m = ColorSpaces.SrgbToXyz;
        Assert.Equal(Q(506752, 1228815), m[0, 0]);
        Assert.Equal(Q(87881, 245763), m[0, 1]);
        Assert.Equal(Q(12673, 70218), m[0, 2]);
        Assert.Equal(Q(87098, 409605), m[1, 0]);
        Assert.Equal(Q(1001167, 1053270), m[2, 2]);
        var white = m.Apply<Rational>(1, 1, 1);
        Assert.Equal(ColorSpaces.White(WhitePoint.D65), (white.X, white.Y, white.Z));
        Assert.Equal(ColorMatrix.FromRows(1, 0, 0, 0, 1, 0, 0, 0, 1), m * ColorSpaces.XyzToSrgb);
    }

    [Fact]
    public void BradfordMapsWhiteOntoWhiteAndBack()
    {
        var m = ColorSpaces.Adaptation(WhitePoint.D65, WhitePoint.D50);
        var (x, y, z) = ColorSpaces.White(WhitePoint.D65);
        var (a, b, c) = m.Apply(x, y, z);
        Assert.Equal(ColorSpaces.White(WhitePoint.D50), (a, b, c));
        var colour = new Xyz<Rational>(Q(1, 5), Q(1, 3), Q(2, 7));
        Assert.Equal(colour, colour.AdaptTo(WhitePoint.D50).AdaptTo(WhitePoint.D65));
    }

    [Fact]
    public void TransferCurve()
    {
        // 0.04 is on the linear segment: 0.04 / 12.92 = 1/323
        Assert.Equal(Q(1, 323), SrgbTransfer.ToLinear(Q(1, 25)));
        Assert.Equal(Q(-1, 323), SrgbTransfer.ToLinear(Q(-1, 25)));
        Assert.Equal((Rational)1, SrgbTransfer.ToLinear((Rational)1));
        // ((c + 0.055)/1.055) = (1/2)^5 gives c = 1.055/32 - 0.055 < 0, so take (9/10)^5: the linear value is (9/10)^12
        var encoded = (Rational)1.055m * Rational.Pow(Q(9, 10), 5) - (Rational)0.055m;
        Assert.True(SrgbTransfer.TryToLinear(encoded, out var linear));
        Assert.Equal(Rational.Pow(Q(9, 10), 12), linear);
        Assert.Equal(linear, SrgbTransfer.ToLinear(encoded));
        Assert.Equal(encoded, SrgbTransfer.FromLinear(linear));
        Assert.False(SrgbTransfer.TryToLinear(Q(1, 2), out _));
        // rounded to the requested digits, checked against the twelfth and fifth powers
        var half = SrgbTransfer.ToLinear(Q(1, 2), 40);
        var power = Rational.Pow((Q(1, 2) + (Rational)0.055m) / (Rational)1.055m, 12);
        Assert.True(Rational.Abs(Rational.Pow(half, 5) - power) < Rational.Pow(10, -39));
        Assert.Equal("Constant", SrgbTransfer.LinearExpression(Q(1, 25)).GetType().Name.Replace("Expression", ""));
        Near(D(half), D(SrgbTransfer.LinearExpression(Q(1, 2)).Evaluate()), 1e-14);
    }

    [Fact]
    public void SampleColourAgainstTheIndependentScript()
    {
        var xyz = Sample.ToXyz();
        Near(0.11865530579242774, xyz.X);
        Near(0.12505925609252705, xyz.Y);
        Near(0.31926610717393133, xyz.Z);
        var lab = Sample.ToLab();
        Near(42.00916349448235, lab.L, 1e-10);
        Near(-0.1459377477126822, lab.A, 1e-10);
        Near(-32.845133871508025, lab.B, 1e-10);
        var lch = lab.ToLch();
        Near(32.84545808576113, lch.C, 1e-10);
        Near(269.74542463356465, lch.Hue!.Value, 1e-9);
        var d50 = Sample.ToLab(white: WhitePoint.D50);
        Near(41.52082392740827, d50.L, 1e-9);
        Near(-4.573089932636027, d50.A, 1e-9);
        Near(-33.49419459243895, d50.B, 1e-9);
        var ok = Sample.ToOklab();
        Near(0.49931445292373877, ok.L, 1e-7);
        Near(-0.03304348777696958, ok.A, 1e-7);
        Near(-0.09296657346637617, ok.B, 1e-7);
        Near(250.43305370947127, Sample.ToOklch().Hue!.Value, 1e-4);
    }

    [Fact]
    public void RationalPathAgreesWithDoublePath()
    {
        var exact = new Srgb<Rational>(Q(1, 5), Q(2, 5), Q(3, 5));
        var lch = exact.ToLab(30).ToLch(30);
        Near(32.84545808576113, D(lch.C), 1e-10);
        Near(269.74542463356465, D(lch.Hue!.Value), 1e-9);
        var ok = exact.ToOklch(30);
        Near(Sample.ToOklch().C, D(ok.C));
        Near(Sample.ToOklch().Hue!.Value, D(ok.Hue!.Value), 1e-9);
    }

    [Fact]
    public void RoundTripsThroughEverySpace()
    {
        var c = new Srgb<Rational>(Q(1, 5), Q(2, 5), Q(3, 5));
        Assert.Equal(c, c.ToHsl().ToSrgb());
        Assert.Equal(c, c.ToHsv().ToSrgb());
        Assert.Equal(c, c.ToHwb().ToSrgb());
        Assert.Equal(c, c.ToCmyk().ToSrgb());
        foreach (var standard in Enum.GetValues<YCbCrStandard>())
        {
            Assert.Equal(c, c.ToYCbCr(standard).ToSrgb());
        }

        var linear = new LinearRgb<Rational>(Q(1, 7), Q(2, 7), Q(3, 7));
        Assert.Equal(linear, linear.ToXyz().ToLinearRgb());
        // Lab and Oklab: the way back only needs cubes, so the error is that of the cube roots
        var lab = linear.ToXyz().ToLab(40).ToXyz().ToLinearRgb();
        var ok = linear.ToOklab(40).ToLinearRgb();
        foreach (var (a, b) in new[] { (lab.R, linear.R), (lab.G, linear.G), (lab.B, linear.B), (ok.R, linear.R), (ok.G, linear.G), (ok.B, linear.B) })
        {
            Assert.True(Rational.Abs(a - b) < Rational.Pow(10, -36));
        }

        var back = Sample.ToOklch().ToSrgb();
        Near(0.2, back.R);
        Near(0.6, back.B);
        var viaLch = Sample.ToLab(white: WhitePoint.D50).ToLch().ToSrgb();
        Near(0.4, viaLch.G);
    }

    [Fact]
    public void HslByHand()
    {
        // rebeccapurple #663399: max 0.6, min 0.2, L = 0.4, S = 0.4/0.8, hue 60 (4 + (0.4 - 0.2)/0.4) = 270
        var c = new Srgb<Rational>(Q(2, 5), Q(1, 5), Q(3, 5));
        Assert.Equal(new Hsl<Rational>(270, Q(1, 2), Q(2, 5)), c.ToHsl());
        Assert.Equal(new Hsv<Rational>(270, Q(2, 3), Q(3, 5)), c.ToHsv());
        Assert.Equal(new Hwb<Rational>(270, Q(1, 5), Q(2, 5)), c.ToHwb());
        Assert.Equal(new Cmyk<Rational>(Q(1, 3), Q(2, 3), 0, Q(2, 5)), c.ToCmyk());
        // red has a negative raw hue when blue exceeds green
        Assert.Equal((Rational)330, new Srgb<Rational>(1, 0, Q(1, 2)).ToHsl().Hue);
    }

    [Fact]
    public void YCbCrExtremes()
    {
        var red = new Srgb<Rational>(1, 0, 0).ToYCbCr(YCbCrStandard.Bt709);
        Assert.Equal((Rational)0.2126m, red.Y);
        Assert.Equal(Q(1, 2), red.Cr);
        Assert.Equal((Rational)0.5m, new Srgb<Rational>(0, 0, 1).ToYCbCr().Cb);
    }

    [Fact]
    public void GreyWhiteBlack()
    {
        foreach (var g in new Rational[] { 0, Q(1, 2), 1 })
        {
            var c = new Srgb<Rational>(g, g, g);
            Assert.Null(c.ToHsl().Hue);
            Assert.Equal((Rational)0, c.ToHsl().S);
            Assert.Equal(c, c.ToHsl().ToSrgb());
            var ok = c.ToOklab(20);
            Assert.Equal(((Rational)0, (Rational)0), (ok.A, ok.B));
            Assert.Null(c.ToOklch(20).Hue);
            var lab = c.ToLab(20, WhitePoint.D50);
            Assert.Equal(((Rational)0, (Rational)0), (lab.A, lab.B));
        }

        Assert.Equal(new Oklab<Rational>(1, 0, 0), new Srgb<Rational>(1, 1, 1).ToOklab());
        Assert.Equal((Rational)100, new Srgb<Rational>(1, 1, 1).ToLab().L);
        Assert.Null(new Srgb<double>(0.3, 0.3, 0.3).ToOklch().Hue);
        Assert.Null(new Srgb<float>(0.3f, 0.3f, 0.3f).ToLab().ToLch().Hue);
        Assert.Equal(new Cmyk<double>(0, 0, 0, 1), new Srgb<double>(0, 0, 0).ToCmyk());
        // whiteness and blackness above 1 in total give the grey W/(W+B)
        Assert.Equal(new Srgb<Rational>(Q(3, 4), Q(3, 4), Q(3, 4)), new Hwb<Rational>(10, Q(9, 10), Q(3, 10)).ToSrgb());
    }

    [Fact]
    public void RightAnglesAreExact()
    {
        var lab = new Lch<Rational>(50, 20, 90).ToLab();
        Assert.Equal(((Rational)0, (Rational)20), (lab.A, lab.B));
        var ok = new Oklch<Rational>(Q(1, 2), Q(1, 10), 240).ToOklab();
        Assert.Equal(Q(-1, 20), ok.A);
        Assert.True(Rational.Abs(ok.B * ok.B - Q(3, 400)) < Rational.Pow(10, -30));
    }

    [Fact]
    public void WrongInputThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Srgb<double>(double.NaN, 0, 0).ToLinear());
        Assert.Throws<ArgumentOutOfRangeException>(() => new Srgb<double>(1.2, 0, 0).ToHsl());
        Assert.Throws<ArgumentOutOfRangeException>(() => new Srgb<Rational>(1, 1, 1).ToOklab(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Srgb<Rational>(1, 1, 1).ToOklab(1001));
        Assert.Throws<ArgumentException>(() => new Oklch<double>(0.5, 0.1, null).ToOklab());
        Assert.Throws<NotSupportedException>(() => new Srgb<int>(1, 0, 0).ToHsl());
        Assert.NotEqual((Rational)0, new Srgb<Rational>(Q(1, 2), 0, 0).ToOklab(1000).L);
    }

    [Fact]
    public void StepsAreRecorded()
    {
        var worked = Steps.Capture(() => Sample.ToLab());
        Assert.Contains(worked.Steps, s => s.Description == "Remove the sRGB transfer curve");
        Assert.Contains(worked.Steps, s => s.Description == "CIE Lab");
    }

    [Theory]
    [InlineData(5000, 0.34574099999999997, 0.358666152757)]
    [InlineData(6504, 0.31271405688264753, 0.3291190991371872)]
    [InlineData(10000, 0.2787996, 0.29196720111952)]
    public void DaylightLocusValues(int kelvin, double x, double y)
    {
        var c = DaylightLocus.Chromaticity(kelvin);
        Near(x, D(c.X), 1e-12);
        Near(y, D(c.Y), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => DaylightLocus.Chromaticity(3999));
    }
}
