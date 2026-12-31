using AxiomSharp.Colors;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Color.Tests;

public class CalculationTests
{
    private static Rational Q(int n, int d) => new(n, d);

    private static readonly Srgb<Rational> Red = new(1, 0, 0);
    private static readonly Srgb<Rational> Blue = new(0, 0, 1);
    private static readonly Srgb<Rational> Black = new(0, 0, 0);
    private static readonly Srgb<Rational> White = new(1, 1, 1);

    [Fact]
    public void MixingInDifferentSpaces()
    {
        Assert.Equal(new Srgb<Rational>(Q(1, 2), Q(1, 2), Q(1, 2)), ColorMix.Mix(Black, White, Q(1, 2), MixSpace.Srgb));
        // half the light encodes to 1.055 * 0.5^(5/12) - 0.055
        var light = ColorMix.Mix(Black, White, Q(1, 2), MixSpace.LinearRgb);
        Assert.Equal(1.055 * Math.Pow(0.5, 1 / 2.4) - 0.055, light.R.ToDouble(), 1e-12);
        // hue 0 and 240: the short way goes through magenta, the long way through green
        Assert.Equal(new Srgb<Rational>(1, 0, 1), ColorMix.Mix(Red, Blue, Q(1, 2), MixSpace.Hsl));
        Assert.Equal(new Srgb<Rational>(0, 1, 0), ColorMix.Mix(Red, Blue, Q(1, 2), MixSpace.Hsl, HuePath.Longer));
        Assert.Equal(new Srgb<Rational>(0, 1, 0), ColorMix.Mix(Red, Blue, Q(1, 2), MixSpace.Hsl, HuePath.Increasing));
        Assert.Equal(new Srgb<Rational>(1, 0, 1), ColorMix.Mix(Red, Blue, Q(1, 2), MixSpace.Hsl, HuePath.Decreasing));
        foreach (var space in Enum.GetValues<MixSpace>())
        {
            Assert.Equal(Red, ColorMix.Mix(Red, Blue, 0, space));
            var grey = ColorMix.Mix(new Srgb<double>(0, 0, 0), new Srgb<double>(1, 1, 1), 0.5, space);
            Assert.Equal(grey.R, grey.G, 1e-9);
            Assert.Equal(grey.R, grey.B, 1e-9);
        }

        // a grey end has no hue and takes the other one
        var pink = ColorMix.Mix(White, Red, Q(1, 2), MixSpace.Hsl);
        Assert.Equal((Rational)0, pink.ToHsl().Hue);
        Assert.Throws<ArgumentOutOfRangeException>(() => ColorMix.Mix(Red, Blue, 2));
    }

    [Fact]
    public void TransparentColoursCarryNoWeight()
    {
        var invisible = new Rgba<Rational>(0, 1, 0, 0);
        var mixed = ColorMix.Mix(new Rgba<Rational>(1, 0, 0, 1), invisible, Q(1, 2), MixSpace.Srgb);
        Assert.Equal(new Rgba<Rational>(1, 0, 0, Q(1, 2)), mixed);
    }

    [Fact]
    public void Gradients()
    {
        var g = new Gradient<Rational>([(0, Black), (Q(1, 4), Red), (1, White)], MixSpace.Srgb);
        Assert.Equal(new Srgb<Rational>(Q(1, 2), 0, 0), g.At(Q(1, 8)));
        Assert.Equal(Red, g.At(Q(1, 4)));
        Assert.Equal(Black, g.At(-1));
        Assert.Equal(White, g.At(2));
        var samples = g.Samples(5);
        Assert.Equal(Red, samples[1]);
        Assert.Equal(new Srgb<Rational>(1, Q(1, 3), Q(1, 3)), samples[2]);
        Assert.Throws<ArgumentException>(() => new Gradient<Rational>([(1, Red), (0, Blue)]));
    }

    [Fact]
    public void PorterDuff()
    {
        var s = new Rgba<Rational>(1, 0, 0, Q(1, 2));
        var d = new Rgba<Rational>(0, 0, 1, Q(1, 4));
        // alpha = 1/2 + 1/4 * 1/2 = 5/8; red = (1/2)/(5/8), blue = (1/8)/(5/8)
        Assert.Equal(new Rgba<Rational>(Q(4, 5), 0, Q(1, 5), Q(5, 8)), Compositing.Composite(s, d));
        Assert.Equal(Compositing.Composite(s, d), Compositing.Composite(d, s, CompositeOperator.DestinationOver));
        Assert.Equal((Rational)0, Compositing.Composite(s, d, CompositeOperator.Clear).A);
        Assert.Equal(new Rgba<Rational>(1, 0, 0, Q(1, 8)), Compositing.Composite(s, d, CompositeOperator.SourceIn));
        Assert.Equal(Q(3, 8), Compositing.Composite(s, d, CompositeOperator.SourceOut).A);
        Assert.Equal(Q(1, 4), Compositing.Composite(s, d, CompositeOperator.SourceAtop).A);
        Assert.Equal(Q(1, 2), Compositing.Composite(s, d, CompositeOperator.Xor).A);
        Assert.Equal(new Rgba<Rational>(Q(2, 3), 0, Q(1, 3), Q(3, 4)), Compositing.Composite(s, d, CompositeOperator.Lighter));
        var full = new Rgba<Rational>(1, 1, 1, 1);
        Assert.Equal(full, Compositing.Composite(full, full, CompositeOperator.Lighter));
    }

    [Fact]
    public void ContrastRatios()
    {
        Assert.Equal((Rational)21, Contrast.Ratio(Black, White));
        Assert.Equal((Rational)1, Contrast.Ratio(Red, Red));
        // red on white: 1.05 / (0.2126 + 0.05)
        Assert.Equal((Rational)1.05m / (Rational)0.2626m, Contrast.Ratio(White, Red));
    }

    // Published reference pairs of the CIEDE2000 test data (Sharma, Wu, Dalal), four decimals.
    [Theory]
    [InlineData("50", "2.6772", "-79.7751", "50", "0", "-82.7485", 2.0425)]
    [InlineData("50", "3.1571", "-77.2803", "50", "0", "-82.7485", 2.8615)]
    [InlineData("50", "2.5", "0", "50", "0", "-2.5", 4.3065)]
    [InlineData("50", "2.5", "0", "73", "25", "-18", 27.1492)]
    [InlineData("60.2574", "-34.0099", "36.2677", "60.4626", "-34.1751", "39.4387", 1.2644)]
    public void Ciede2000(string l1, string a1, string b1, string l2, string a2, string b2, double expected)
    {
        static Lab<Rational> Exact(string l, string a, string b) => new((Rational)decimal.Parse(l, System.Globalization.CultureInfo.InvariantCulture), (Rational)decimal.Parse(a, System.Globalization.CultureInfo.InvariantCulture), (Rational)decimal.Parse(b, System.Globalization.CultureInfo.InvariantCulture));
        static Lab<double> Real(Lab<Rational> c) => new(c.L.ToDouble(), c.A.ToDouble(), c.B.ToDouble());
        var (p, q) = (Exact(l1, a1, b1), Exact(l2, a2, b2));
        Assert.Equal(expected, ColorDifference.Ciede2000(Real(p), Real(q)), 5e-5);
        Assert.Equal(expected, ColorDifference.Ciede2000(Real(q), Real(p)), 5e-5);
        var exact = ColorDifference.Ciede2000(p, q, 20).ToDouble();
        Assert.Equal(ColorDifference.Ciede2000(Real(p), Real(q)), exact, 1e-9);
    }

    [Fact]
    public void OlderDifferences()
    {
        var p = new Lab<Rational>(50, 3, 4);
        var q = new Lab<Rational>(62, 0, 0);
        Assert.Equal((Rational)13, ColorDifference.Cie76(p, q));
        // C1 = 5, C2 = 0, the hue part vanishes: sqrt(12^2 + (5/1.225)^2)
        Assert.Equal(Math.Sqrt(144 + Math.Pow(5 / 1.225, 2)), ColorDifference.Cie94(p, q, 20).ToDouble(), 1e-12);
        Assert.Equal(Math.Sqrt(36 + Math.Pow(5 / 1.24, 2)), ColorDifference.Cie94(p, q, 20, textiles: true).ToDouble(), 1e-12);
        Assert.Equal((Rational)0, ColorDifference.Ciede2000(p, p));
        Assert.Throws<ArgumentException>(() => ColorDifference.Cie76(p, q with { White = WhitePoint.D50 }));
    }

    [Fact]
    public void ChromaReduction()
    {
        var wild = new Oklch<double>(0.7, 0.4, 150);
        Assert.False(wild.ToOklab().ToLinearRgb().IsInGamut());
        var fitted = Gamut.ReduceChroma(wild);
        Assert.True(fitted.ToOklab().ToLinearRgb().IsInGamut());
        Assert.False((fitted with { C = fitted.C + 1e-9 }).ToOklab().ToLinearRgb().IsInGamut());
        Assert.Equal((0.7, 150.0), (fitted.L, fitted.Hue!.Value));
        Assert.Equal(fitted, Gamut.ReduceChroma(fitted));

        var exact = Gamut.ReduceChroma(new Oklch<Rational>(Q(7, 10), Q(2, 5), 150), 20);
        Assert.True(exact.ToOklab(20).ToLinearRgb().IsInGamut());
        Assert.Equal(fitted.C, exact.C.ToDouble(), 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => Gamut.ReduceChroma(new Oklch<double>(1.5, 0.1, 0)));
    }
}
