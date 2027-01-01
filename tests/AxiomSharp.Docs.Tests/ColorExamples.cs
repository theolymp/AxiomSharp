using System.Collections.Immutable;
using AxiomSharp.Colors;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/color.md.</summary>
public class ColorExamples
{
    [Fact]
    public void Spaces()
    {
        #region Spaces
        var purple = new Srgb<Rational>((Rational)2 / 5, (Rational)1 / 5, (Rational)3 / 5);

        var hsl = purple.ToHsl();                       // 270, 1/2, 2/5 - exact
        var ycc = purple.ToYCbCr(YCbCrStandard.Bt709);  // exact
        var lab = purple.ToLab(20);                     // cube roots to 20 digits
        var oklch = new Srgb<double>(0.4, 0.2, 0.6).ToOklch();
        #endregion

        Assert.Equal(new Hsl<Rational>(270, (Rational)1 / 2, (Rational)2 / 5), hsl);
        Assert.Equal(purple, ycc.ToSrgb());
        Assert.Equal(32.90, lab.L.ToDouble(), 0.01);
        Assert.Equal(303.37, oklch.Hue!.Value, 0.01);
    }

    [Fact]
    public void Transfer()
    {
        #region Transfer
        var dark = SrgbTransfer.ToLinear((Rational)1 / 25);              // 1/323, on the linear segment
        var rational = SrgbTransfer.TryToLinear((Rational)1 / 2, out _);  // false: irrational
        var exact = SrgbTransfer.LinearExpression((Rational)1 / 2);       // (111/211)^(12/5)
        var value = SrgbTransfer.ToLinear((Rational)1 / 2, 40);           // 0.21404114048223...
        #endregion

        Assert.Equal((Rational)1 / 323, dark);
        Assert.False(rational);
        Assert.Equal(value.ToDouble(), exact.Evaluate().ToDouble(), 1e-14);
        Assert.Equal(0.21404114048223255, value.ToDouble(), 1e-15);
    }

    [Fact]
    public void Notations()
    {
        #region Notations
        var purple = CssColor.Parse("#663399");
        var hsl = purple.ToString("hsl");                       // hsl(270 50% 40%)
        var half = CssColor.Parse("rgb(102 51 153 / 50%)");     // Alpha is exactly 1/2
        var oklch = purple.ToString("oklch:4");
        var ok = CssColor.TryParse("#12g", out _);              // false
        #endregion

        Assert.Equal("hsl(270 50% 40%)", hsl);
        Assert.Equal((Rational)1 / 2, half.Alpha);
        Assert.StartsWith("oklch(0.44", oklch);
        Assert.False(ok);
    }

    [Fact]
    public void Pixels()
    {
        #region Pixels
        var half = Quantization.Quantize((Rational)1 / 2, 8);                  // code 128, error 1/510
        var video = Quantization.Quantize(1.0, 10, ColorRange.Limited);        // code 940
        var argb = PixelPacking.Pack(new Rgba32(0x66, 0x33, 0x99), PixelOrder.Argb);   // 0xff663399
        var small = PixelPacking.PackRgb565(0x66, 0x33, 0x99);
        var faint = PremultipliedAlpha.RecoverableLevels(3);                   // 4 of 256
        #endregion

        Assert.Equal((128, (Rational)1 / 510), (half.Code, half.Error));
        Assert.Equal(940, video.Code);
        Assert.Equal(0xff663399u, argb);
        Assert.Equal(0x61b3, small);                       // 12, 13 and 19 of 31, 63 and 31
        Assert.Equal(4, faint);
    }

    [Fact]
    public void Calculation()
    {
        #region Calculation
        Srgb<Rational> red = new(1, 0, 0), blue = new(0, 0, 1), white = new(1, 1, 1);
        var half = (Rational)1 / 2;
        var magenta = ColorMix.Mix(red, blue, half, MixSpace.Hsl);                  // short way round
        var green = ColorMix.Mix(red, blue, half, MixSpace.Hsl, HuePath.Longer);    // long way round
        var steps = new Gradient<Rational>(red, white, MixSpace.Srgb).Samples(3);
        var over = Compositing.Composite(new Rgba<Rational>(1, 0, 0, half), new Rgba<Rational>(0, 0, 1, 1));
        var ratio = Contrast.Ratio(white, red);                                     // 1.05 / 0.2626
        var difference = ColorDifference.Ciede2000(red.ToLab(), blue.ToLab(), 10);
        var fitted = Gamut.ReduceChroma(new Oklch<double>(0.7, 0.4, 150));
        #endregion

        Assert.Equal(new Srgb<Rational>(1, 0, 1), magenta);
        Assert.Equal(new Srgb<Rational>(0, 1, 0), green);
        Assert.Equal(new Srgb<Rational>(1, half, half), steps[1]);
        Assert.Equal(new Rgba<Rational>(half, 0, half, 1), over);
        Assert.Equal((Rational)5250 / 1313, ratio);
        Assert.True(difference > 30 && difference < 80);
        Assert.InRange(fitted.C, 0.1, 0.4);
    }

    [Fact]
    public void Blocks()
    {
        #region Blocks
        uint[] rgba = [0x663399ff, 0xff000080];
        var argb = new uint[rgba.Length];
        ColorBlocks.Reorder(rgba, PixelOrder.Rgba, argb, PixelOrder.Argb);

        byte[] encoded = [0, 128, 255];
        Span<float> linear = stackalloc float[3];
        ColorBlocks.SrgbToLinear(encoded, linear);     // 0, 0.2158605, 1
        var back = new byte[3];
        ColorBlocks.LinearToSrgb(linear, back);        // the same three bytes
        #endregion

        Assert.Equal([0xff663399u, 0x80ff0000u], argb);
        Assert.Equal(0.2158605f, linear[1], 1e-6f);
        Assert.Equal(encoded, back);
    }

    [Fact]
    public void WorkedSteps()
    {
        #region Steps
        var worked = Steps.Capture(() => new Srgb<double>(0.2, 0.4, 0.6).ToLab());
        var text = string.Join(Environment.NewLine, worked.Steps);
        #endregion

        Assert.Contains("transfer curve", text);
        Assert.Contains("CIE Lab", text);
    }

    [Fact]
    public void IccWriteAndRead()
    {
        #region IccWriteAndRead
        var date = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        byte[] file = IccProfile.Create(RgbSpace.DisplayP3, IccCurve.Srgb, date, "Display P3").Write();

        var profile = IccProfile.Read(file);                              // or a stream
        var header = profile.Header;                                      // 4.4, "mntr", "RGB ", "XYZ "
        var names = profile.Tags.Select(tag => tag.Signature);            // desc, cprt, wtpt, chad, rXYZ, ...
        var red = (IccXyzData?)profile.Find("rXYZ");                  // s15Fixed16 as exact rationals
        var curve = profile.ToDevice().Curves[0];                         // the red transfer curve
        var half = curve.Evaluate((Rational)1 / 2, 30);                   // linear light, 30 digits
        #endregion

        Assert.Equal(("mntr", "RGB ", "XYZ ", 4), (header.DeviceClass, header.ColorSpace, header.ConnectionSpace, header.Version.Major));
        Assert.Equal("Display P3", profile.Description);
        Assert.Equal(["desc", "cprt", "wtpt", "chad", "rXYZ", "gXYZ", "bXYZ", "rTRC", "gTRC", "bTRC"], names);
        Assert.NotNull(red);
        Assert.Equal(0.2140452, half.ToDouble(), 1e-7);                   // sRGB has 0.2140411; the file rounds the constants
    }

    [Fact]
    public void IccConvert()
    {
        #region IccConvert
        var toSrgb = IccDevice.DisplayP3.To(IccDevice.Srgb);              // relative colorimetric

        var red = toSrgb.ToLinear((Rational)1, 0, 0);                     // outside sRGB: G and B negative
        bool inside = toSrgb.IsInGamut((Rational)1, 0, 0);                // false
        var clipped = toSrgb.Convert((Rational)1, 0, 0);                  // (1, 0, 0)
        var xyz = IccDevice.DisplayP3.ToXyz(1.0, 0.0, 0.0);               // D65, like the typed colours

        byte[] pixels = [255, 0, 0, 51, 102, 153];
        var converted = new byte[pixels.Length];
        toSrgb.Convert(pixels, converted);                                // interleaved, no allocation per pixel
        #endregion

        Assert.True(red.R > 1 && red.G < 0 && red.B < 0);
        Assert.False(inside);
        Assert.Equal(((Rational)1, (Rational)0, (Rational)0), clipped);
        Assert.Equal(0.4866, xyz.X, 1e-4);
        Assert.Equal([255, 0, 0, 27, 104, 157], converted);
    }

    [Fact]
    public void IccIntents()
    {
        #region IccIntents
        var date = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var profile = IccProfile.CreateGray(IccCurve.Identity, date, "paper");

        // a medium whose white reflects half of the light
        var white = IccProfile.ConnectionWhite;
        var paper = profile with
        {
            Header = profile.Header with { DeviceClass = "scnr" },
            Tags = [.. profile.Tags.Where(t => t.Signature != "wtpt"),
                new("wtpt", new IccXyzData(new IccXyz(white.X / 2, (Rational)1 / 2, white.Z / 2)))],
        };
        var screen = IccDevice.Gray(IccCurve.Identity);

        var relative = paper.To(screen).Convert((Rational)1).R;                                  // 1
        var absolute = paper.To(screen, IccIntent.AbsoluteColorimetric).Convert((Rational)1).R;  // 1/2
        #endregion

        Assert.Equal((Rational)1, relative);
        Assert.Equal((Rational)1 / 2, absolute);
    }

    [Fact]
    public void IccPrinter()
    {
        #region IccPrinter
        // A made-up press for the example, with two grid points per ink: X = 1 - C, Y = 1 - M, Z = 1 - Y in the XYZ
        // encoding n / 32768. A real profile is loaded with IccProfile.Read(File.OpenRead(path)).
        static IccColorTable Table(int inputs, int outputs, Func<int, int, int> node) => new(
            [.. Enumerable.Repeat(2, inputs)], outputs,
            [.. from n in Enumerable.Range(0, 1 << inputs) from o in Enumerable.Range(0, outputs) select (ushort)node(n, o)]);
        static int Bit(int node, int input, int inputs) => (node >> (inputs - 1 - input)) & 1;
        ImmutableArray<IccCurve> Straight(int count)
            => [.. Enumerable.Repeat<IccCurve>(new IccTableCurve(0, 65535), count)];

        var f = new Rational(-65535, 32768); // undoes the encoding of XYZ in the matrix of the way back
        var press = new IccProfile
        {
            Header = new IccHeader { DeviceClass = "prtr", ColorSpace = "CMYK", ConnectionSpace = "XYZ " },
            Tags =
            [
                new("A2B0", new IccLutAToBData(Straight(3), Table(4, 3, (n, o) => 32768 * (1 - Bit(n, o, 4))), Straight(4))),
                new("B2A0", new IccLutBToAData(
                    Straight(3), Table(3, 4, (n, o) => o < 3 ? 65535 * Bit(n, o, 3) : 0), Straight(4),
                    new IccTableMatrix(ColorMatrix.FromRows(f, 0, 0, 0, f, 0, 0, 0, f), (1, 1, 1)), Straight(3))),
            ],
        }.ToDevice();

        var separation = IccDevice.Srgb.To(press);
        var ink = separation.ToCmyk(new Srgb<double>(0.8, 0.5, 0.2));
        var total = ink.TotalInk();              // about 2.3, that is 230 %
        var printable = ink.IsWithinInkLimit(3.3);

        var shown = IccDevice.Srgb.Proof(press).Convert(new Srgb<double>(0.8, 0.5, 0.2)); // what the print looks like
        var paper = press.ToConnection(new Cmyk<Rational>(0, 0, 0, 0));                   // (1, 1, 1), exact

        var pixels = new byte[] { 0, 0, 0, 255, 255, 255 };
        var plates = new byte[8];
        separation.Convert(pixels, plates);      // black is C, M, Y = 255
        #endregion

        Assert.Equal(ink.C + ink.M + ink.Y + ink.K, total);
        Assert.InRange(total, 2.25, 2.35);
        Assert.True(printable);
        Assert.Equal(0.8, shown.R, 4);
        Assert.Equal(0.2, shown.B, 4);
        Assert.Equal(((Rational)1, (Rational)1, (Rational)1), paper);
        Assert.Equal([255, 255, 255, 0], plates[..4]);
    }
}
