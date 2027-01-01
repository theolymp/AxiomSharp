using System.Collections.Immutable;

using AxiomSharp.Colors;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;
using Xunit;

namespace AxiomSharp.Color.Tests;

/// <summary>
/// Synthetic table profiles with affine tables, so every expected value follows by hand: interpolation of an affine function
/// is exact for both methods.
/// </summary>
public class IccPrinterTests
{
    private static Rational Q(long n, long d = 1) => new(n, d);

    private static IccTableCurve Line() => new(0, 65535);

    private static IccTableCurve Fine() => new(0, 16384, 32768, 49151, 65535);

    private static ImmutableArray<IccCurve> Lines(int count) => [.. Enumerable.Repeat<IccCurve>(Line(), count)];

    private static IccColorTable Table(int inputs, int outputs, Func<int[], int, int> node)
    {
        var values = new List<ushort>();
        var at = new int[inputs];
        for (var n = 0; n < 1 << inputs; n++)
        {
            for (var i = 0; i < inputs; i++)
            {
                at[i] = (n >> (inputs - 1 - i)) & 1; // the first input varies slowest
            }

            for (var o = 0; o < outputs; o++)
            {
                values.Add((ushort)node(at, o));
            }
        }

        return new([.. Enumerable.Repeat(2, inputs)], outputs, [.. values]);
    }

    private static IccLut16Data Lut16(IccColorTable table, params IccTableCurve[] input)
        => new(
            input.Length > 0 ? [.. input] : [.. Enumerable.Repeat(Line(), table.GridPoints.Length)], table,
            [.. Enumerable.Repeat(Line(), table.Outputs)]);

    // the connection space is XYZ, encoded as n / 32768: X = 1 - C, Y = 1 - M, Z = 1 - Y, black is ignored
    private static IccLut16Data Forward()
        => Lut16(Table(4, 3, (at, o) => 32768 * (1 - at[o])));

    // C = 1 - X, M = 1 - Y, Y = 1 - Z, K = 0: the matrix undoes the encoding e = X * 32768 / 65535
    private static IccLutBToAData Backward()
    {
        var f = Q(-65535, 32768);
        return new(
            Lines(3), Table(3, 4, (at, o) => o < 3 ? 65535 * at[o] : 0), Lines(4),
            new IccTableMatrix(ColorMatrix.FromRows(f, 0, 0, 0, f, 0, 0, 0, f), (1, 1, 1)), Lines(3));
    }

    // zero (inside) up to e = 1/4, that is X = 0.5
    private static IccLut16Data Gamut()
        => Lut16(Table(3, 1, (at, _) => 65535 * at[0]), new IccTableCurve(0, 0, 21845, 43690, 65535), Fine(), Fine());

    private static IccProfile Printer(string pcs = "XYZ ", IccXyz? paper = null, params IccTag[] tags)
        => new()
        {
            Header = new IccHeader { DeviceClass = "prtr", ColorSpace = "CMYK", ConnectionSpace = pcs },
            Tags = paper is { } w ? [new("wtpt", new IccXyzData(w)), .. tags] : [.. tags],
        };

    private static IccProfile Xyz(IccXyz? paper = null)
        => Printer("XYZ ", paper, new("A2B0", Forward()), new("B2A0", Backward()), new("gamt", Gamut()));

    // legacy Lab: L = 100 is 0xFF00, a = b = 0 is 0x8000; lightness 100 (1 - K)
    private static IccProfile Lab()
        => Printer(
            "Lab ", null,
            new IccTag("A2B0", Lut16(Table(4, 3, (at, o) => o == 0 ? 65280 * (1 - at[3]) : 32768))),
            new IccTag("B2A0", Lut16(Table(3, 4, (at, o) => o == 3 ? 65535 * (1 - at[0]) : 0))));

    private static IccDevice Device(IccProfile profile) => IccProfile.Read(profile.Write()).ToDevice();

    [Fact]
    public void DeviceOfACmykProfile()
    {
        var printer = Device(Xyz());
        Assert.Equal((IccColorSpace.Cmyk, 4, true), (printer.ColorSpace, printer.Channels, printer.HasTables));
        Assert.Null(IccDevice.Refusal(Xyz()));
        Assert.False(IccDevice.Srgb.HasTables);
        Assert.Equal(IccColorSpace.Rgb, IccDevice.Srgb.ColorSpace);
        Assert.Throws<NotSupportedException>(() => printer.Matrix);
        Assert.Throws<NotSupportedException>(() => printer.Curves);
        Assert.Throws<NotSupportedException>(() => printer.ToRgbSpace());
        Assert.Throws<NotSupportedException>(() => printer.ToConnection(0.0, 0.0, 0.0));
    }

    [Fact]
    public void CmykToTheConnectionSpaceIsExact()
    {
        var printer = Device(Xyz());
        Assert.Equal((Q(3, 4), Q(1, 3), Q(0)), printer.ToConnection(new Cmyk<Rational>(Q(1, 4), Q(2, 3), 1, Q(1, 2))));
        var (x, y, z) = printer.ToConnection(new Cmyk<double>(0.25, 0.5, 1, 0));
        Assert.Equal(0.75, x, 12);
        Assert.Equal(0.5, y, 12);
        Assert.Equal(0, z, 12);
        Assert.Equal(printer.ToConnection(new Cmyk<Rational>(0, 0, 0, 0)), printer.ToConnection(new Cmyk<Rational>(0, 0, 0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => printer.ToConnection(new Cmyk<double>(1.5, 0, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => printer.ToConnection(new Cmyk<double>(double.NaN, 0, 0, 0)));
    }

    [Fact]
    public void LegacyLabTables()
    {
        var printer = Device(Lab());
        var white = IccProfile.ConnectionWhite;
        var paper = printer.ToConnection(new Cmyk<Rational>(0, 0, 0, 0));
        AssertClose(white.X, paper.X);
        AssertClose(1, paper.Y);
        AssertClose(white.Z, paper.Z);
        // L = 50 has Y = (66 / 116)^3
        AssertClose(Q(33, 58) * Q(33, 58) * Q(33, 58), printer.ToConnection(new Cmyk<Rational>(0, 0, 0, Q(1, 2))).Y);
        AssertClose(0, printer.ToConnection(new Cmyk<Rational>(0, 0, 0, 1)).Y);
        var back = printer.To(printer).ToCmyk(new Cmyk<double>(0, 0, 0, 0.25));
        // the table inverts the encoded lightness, and L = 100 is encoded as 65280 of 65535
        Assert.Equal(1 - (0.75 * 65280 / 65535), back.K, 9);
        Assert.Equal(0, back.C, 9);
    }

    [Fact]
    public void RoundTripThroughBothTables()
    {
        var t = Device(Xyz()).To(Device(Xyz()));
        Assert.Equal(new Cmyk<Rational>(Q(1, 4), Q(2, 3), Q(1, 5), 0), t.ToCmyk(new Cmyk<Rational>(Q(1, 4), Q(2, 3), Q(1, 5), Q(1, 2))));
        var c = t.ToCmyk(new Cmyk<double>(0.1, 0.2, 0.3, 0.4));
        Assert.Equal(0.1, c.C, 12);
        Assert.Equal(0.2, c.M, 12);
        Assert.Equal(0.3, c.Y, 12);
        Assert.Equal(0, c.K, 12);
    }

    [Fact]
    public void SrgbToCmykAndBack()
    {
        var printer = Device(Xyz());
        var separate = IccDevice.Srgb.To(printer);
        // black is (0, 0, 0) in the connection space
        Assert.Equal(new Cmyk<Rational>(1, 1, 1, 0), separate.ToCmyk(new Srgb<Rational>(0, 0, 0)));
        var white = separate.ToCmyk(1.0, 1.0, 1.0);
        var pcs = IccDevice.Srgb.ToConnection(1.0, 1.0, 1.0);
        Assert.Equal(1 - pcs.X, white.C, 9);
        Assert.Equal(1 - pcs.Z, white.Y, 9);
        var back = printer.To(IccDevice.Srgb).ToSrgb(separate.ToCmyk(0.8, 0.5, 0.2));
        Assert.Equal(0.8, back.R, 4);
        Assert.Equal(0.5, back.G, 4);
        Assert.Equal(0.2, back.B, 4);
        var exact = printer.To(IccDevice.Srgb).ToRgb(new Cmyk<Rational>(1, 1, 1, 0));
        Assert.Equal((Q(0), Q(0), Q(0)), exact);
    }

    [Fact]
    public void XyzToCmykAdaptsTheWhite()
    {
        var printer = Device(Xyz());
        var viaXyz = printer.ToCmyk(IccDevice.Srgb.ToXyz(0.25, 0.5, 0.75));
        var direct = IccDevice.Srgb.To(printer).ToCmyk(0.25, 0.5, 0.75);
        Assert.Equal(direct.C, viaXyz.C, 9);
        Assert.Equal(direct.M, viaXyz.M, 9);
        Assert.Equal(direct.Y, viaXyz.Y, 9);
    }

    [Fact]
    public void AbsoluteIntentScalesByThePaper()
    {
        var d50 = IccProfile.ConnectionWhite;
        var printer = Device(Xyz(new IccXyz(d50.X / 2, Q(1, 2), Q(1, 2))));
        var relative = printer.ToConnection(new Cmyk<Rational>(0, 0, 0, 0));
        var absolute = printer.ToConnection(new Cmyk<Rational>(0, 0, 0, 0), IccIntent.AbsoluteColorimetric);
        Assert.Equal((relative.X / 2, relative.Y / 2), (absolute.X, absolute.Y));
        var t = printer.To(Device(Xyz()), IccIntent.AbsoluteColorimetric);
        // Y = 1 - M on paper of half the luminance: 1/2 (1 - 1/2) = 1/4 on white paper
        Assert.Equal(Q(3, 4), t.ToCmyk(new Cmyk<Rational>(0, Q(1, 2), 0, 0)).M);
    }

    [Fact]
    public void MissingIntentTablesFallBackToThePerceptualOne()
    {
        var zero = Lut16(Table(4, 3, (_, _) => 0));
        var printer = Device(Printer("XYZ ", null, new("A2B0", Forward()), new("A2B2", zero)));
        var color = new Cmyk<Rational>(0, 0, 0, 0);
        Assert.Equal((Q(1), Q(1), Q(1)), printer.ToConnection(color));
        Assert.Equal((Q(1), Q(1), Q(1)), printer.ToConnection(color, IccIntent.Perceptual));
        Assert.Equal((Q(0), Q(0), Q(0)), printer.ToConnection(color, IccIntent.Saturation));
        // no way back: only a source
        Assert.Contains("from the connection space", Assert.Throws<NotSupportedException>(() => IccDevice.Srgb.To(printer)).Message);
        var saturationOnly = Device(Printer("XYZ ", null, new IccTag("A2B2", zero)));
        Assert.Throws<NotSupportedException>(() => saturationOnly.ToConnection(color));
    }

    [Fact]
    public void GamutTableAndInkLimit()
    {
        var printer = Device(Xyz());
        var t = IccDevice.Srgb.To(printer);
        Assert.True(t.IsInGamut(new Srgb<Rational>(0, 0, 0)));
        Assert.False(t.IsInGamut(1.0, 1.0, 1.0));
        var proof = printer.To(printer);
        Assert.True(proof.IsInGamut(new Cmyk<double>(0.51, 0, 0, 0)));
        Assert.False(proof.IsInGamut(new Cmyk<double>(0.25, 0, 0, 0)));
        var withoutGamt = Device(Printer("XYZ ", null, new("A2B0", Forward()), new("B2A0", Backward())));
        Assert.Contains("gamt", Assert.Throws<NotSupportedException>(() => IccDevice.Srgb.To(withoutGamt).IsInGamut(0.0, 0.0, 0.0)).Message);
        // a matrix destination needs no table
        Assert.True(printer.To(IccDevice.Srgb).IsInGamut(new Cmyk<double>(1, 1, 1, 0)));
        Assert.False(printer.To(IccDevice.Srgb).IsInGamut(new Cmyk<double>(1, 0, 0, 0)));

        var color = new Cmyk<Rational>(Q(9, 10), Q(8, 10), Q(8, 10), Q(8, 10));
        Assert.Equal(Q(33, 10), color.TotalInk());
        Assert.True(color.IsWithinInkLimit(Q(33, 10)));
        Assert.False(color.IsWithinInkLimit(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => color.IsWithinInkLimit(300));
        Assert.Throws<ArgumentOutOfRangeException>(() => color.IsWithinInkLimit(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Cmyk<double>(2, 0, 0, 0).TotalInk());
    }

    [Fact]
    public void SoftProof()
    {
        var printer = Device(Xyz());
        var proof = IccDevice.Srgb.Proof(printer);
        var shown = proof.Convert(new Srgb<double>(0.8, 0.5, 0.2));
        Assert.Equal(0.8, shown.R, 4);
        Assert.Equal(0.2, shown.B, 4);
        Assert.Equal((Q(0), Q(0), Q(0)), proof.Convert(Q(0), Q(0), Q(0)));
        var pixels = new byte[] { 204, 128, 51, 0, 0, 0 };
        var result = new byte[6];
        proof.Convert(pixels, result);
        Assert.Equal(pixels, result);
        var f = new float[6];
        proof.Convert([0.5f, 0.5f, 0.5f, 0, 0, 0], f);
        Assert.Equal(0.5f, f[0], 0.001f);
        Assert.Throws<ArgumentException>(() => proof.Convert(new byte[4], new byte[4]));
        // a matrix "printer" uses the same type
        var p3 = IccDevice.DisplayP3.Proof(IccDevice.Srgb).Convert(Q(0), Q(0), Q(0));
        Assert.Equal((Q(0), Q(0), Q(0)), p3);
    }

    [Fact]
    public void BlocksOfPixelsDoNotAllocate()
    {
        var printer = Device(Xyz());
        var separate = IccDevice.Srgb.To(printer);
        var join = printer.To(IccDevice.Srgb);
        var rgb = new byte[] { 0, 0, 0, 204, 128, 51 };
        var cmyk = new byte[8];
        var words = new ushort[6];
        var doubles = new double[] { 0, 0, 0, 0.8, 0.5, 0.2 };
        var floats = new float[] { 0, 0, 0, 0.8f, 0.5f, 0.2f };
        var (d, f, w) = (new double[8], new float[8], new ushort[8]);
        separate.Convert(rgb, cmyk);
        separate.Convert(words, w);
        separate.Convert(floats, f);
        separate.Convert(doubles, d);
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            separate.Convert(rgb, cmyk);
            separate.Convert(words, w);
            separate.Convert(floats, f);
            separate.Convert(doubles, d);
        }));
        Assert.Equal([255, 255, 255, 0], cmyk[..4]);
        var one = separate.ToCmyk(0.8, 0.5, 0.2);
        Assert.Equal(one.C, d[4]);
        Assert.Equal((float)one.M, f[5]);
        var back = new byte[6];
        join.Convert(cmyk, back);
        Assert.Equal([0, 0, 0], back[..3]);
        Assert.InRange(back[3], 203, 205);
        Assert.Throws<ArgumentException>(() => separate.Convert(rgb, new byte[6]));
        Assert.Throws<ArgumentException>(() => separate.Convert([double.NaN, 0, 0], new double[4]));
    }

    [Fact]
    public void CmykSidesNeedTypedColours()
    {
        var printer = Device(Xyz());
        var separate = IccDevice.Srgb.To(printer);
        var join = printer.To(IccDevice.Srgb);
        Assert.Throws<NotSupportedException>(() => separate.Convert(0.0, 0.0, 0.0));
        Assert.Throws<NotSupportedException>(() => join.Convert(0.0, 0.0, 0.0));
        Assert.Throws<NotSupportedException>(() => join.IsInGamut(0.0, 0.0, 0.0));
        Assert.Throws<NotSupportedException>(() => separate.Matrix);
        Assert.Throws<NotSupportedException>(() => separate.Offset);
        Assert.Throws<NotSupportedException>(() => separate.ToLinear(0.0, 0.0, 0.0));
        Assert.Throws<NotSupportedException>(() => join.ToCmyk(0.0, 0.0, 0.0));
        Assert.Throws<NotSupportedException>(() => IccDevice.DisplayP3.To(printer).ToCmyk(new Srgb<double>(0, 0, 0)));
        Assert.Throws<NotSupportedException>(() => printer.To(IccDevice.DisplayP3).ToSrgb(new Cmyk<double>(0, 0, 0, 0)));
        Assert.Throws<NotSupportedException>(() => IccDevice.Srgb.To(printer, IccIntent.Perceptual, true));
        Assert.Throws<NotSupportedException>(() => IccDevice.Srgb.ToConnection(new Cmyk<double>(0, 0, 0, 0)));
    }

    [Fact]
    public void WrongTablesAreRefusedWithTheReason()
    {
        var wrongSize = Printer("XYZ ", null, new IccTag("A2B0", Lut16(Table(3, 3, (_, _) => 0))));
        Assert.Contains("3 to 3 channels, not 4 to 3", IccDevice.Refusal(wrongSize));
        var wrongType = Printer("XYZ ", null, new IccTag("A2B0", Backward()));
        Assert.Contains("wrong type", IccDevice.Refusal(wrongType));
        Assert.Contains("no A2B or B2A", IccDevice.Refusal(Printer("XYZ ", null, new IccTag("D2B0", new IccRawData([.. "mpet"u8.ToArray(), 0, 0, 0, 0])))));
        Assert.Contains("Only gray, RGB and CMYK", IccDevice.Refusal(Xyz() with { Header = Xyz().Header with { ColorSpace = "6CLR" } }));
    }

    // LittleCMS 2.16 through Pillow on the two profiles of this test written to disk:
    //   t = ImageCms.buildTransform("rgb16.icc", "cmyk16.icc", "RGB", "CMYK",
    //       renderingIntent=ImageCms.Intent.RELATIVE_COLORIMETRIC, flags=ImageCms.Flags.NOOPTIMIZE)
    //   ImageCms.applyTransform(Image.new("RGB", (1, 1), pixel), t).getpixel((0, 0))
    // LittleCMS interpolates a B2A table with a Lab connection space multilinearly, so that is the method compared here;
    // tolerance 1 of 255, because LittleCMS rounds to 16 bits between the stages. Over 4000 random pixels the largest
    // difference was 1 with multilinear interpolation and 4 with the default, tetrahedral.
    [Theory]
    [InlineData(51, 102, 204, 93, 150, 140, 150)]
    [InlineData(230, 40, 90, 130, 99, 171, 149)]
    [InlineData(128, 128, 128, 94, 117, 141, 119)]
    public void AgreesWithLittleCms(int r, int g, int b, int c, int m, int y, int k)
    {
        static double ToLab(double[] d, int o) => o == 0 ? 0.1 + (0.8 * d[0] * d[1]) + (0.1 * d[2] * d[2])
            : o == 1 ? 0.5 + (0.2 * (d[0] - (d[1] * d[2]))) : 0.5 + (0.2 * (d[2] - (d[0] * d[0])));
        static double ToInk(double[] p, int o)
            => o == 3 ? (1 - p[0]) * (1 - p[0]) : ((1 - p[0]) * p[(o % 2) + 1]) + (0.3 * p[1] * p[2] * o);
        var scanner = Device(new IccProfile
        {
            Header = new IccHeader { DeviceClass = "scnr", ColorSpace = "RGB ", ConnectionSpace = "Lab " },
            Tags = [new("A2B0", Lut16(Smooth(3, 3, ToLab)))],
        });
        var printer = Device(new IccProfile
        {
            Header = new IccHeader { DeviceClass = "prtr", ColorSpace = "CMYK", ConnectionSpace = "Lab " },
            Tags = [new("B2A0", Lut16(Smooth(3, 4, ToInk)))],
        });
        // as LittleCMS does it: the source table tetrahedrally, the Lab to device table multilinearly
        var t = scanner.To(printer, interpolation: IccInterpolation.Multilinear, sourceInterpolation: IccInterpolation.Tetrahedral);
        Assert.Equal((IccInterpolation.Multilinear, IccInterpolation.Tetrahedral), (t.Interpolation, t.SourceInterpolation));

        var ink = t.ToCmyk(r / 255.0, g / 255.0, b / 255.0);
        var plates = new byte[4];
        t.Convert(new[] { (byte)r, (byte)g, (byte)b }, plates);
        var exact = t.ToCmyk(Q(r, 255), Q(g, 255), Q(b, 255), 20);

        int[] expected = [c, m, y, k];
        double[] values = [ink.C, ink.M, ink.Y, ink.K];
        Rational[] rationals = [exact.C, exact.M, exact.Y, exact.K];
        for (var i = 0; i < 4; i++)
        {
            Assert.InRange(plates[i], expected[i] - 1, expected[i] + 1);
            Assert.Equal(plates[i], Math.Round(values[i] * 255));
            Assert.Equal(values[i], rationals[i].ToDouble(), 9);
        }
    }

    [Fact]
    public void OneMethodForBothTablesUnlessTheSourceHasItsOwn()
    {
        var printer = Device(Xyz());
        var both = printer.To(printer, interpolation: IccInterpolation.Multilinear);
        Assert.Equal((IccInterpolation.Multilinear, IccInterpolation.Multilinear), (both.Interpolation, both.SourceInterpolation));
        Assert.Throws<NotSupportedException>(
            () => IccDevice.Srgb.To(printer, sourceInterpolation: IccInterpolation.Tetrahedral));
    }

    [Fact]
    public void InterpolationIsAChoiceOfTheTransform()
    {
        var printer = Device(Xyz());
        Assert.Equal(IccInterpolation.Automatic, IccDevice.Srgb.To(printer).Interpolation);
        // affine tables: both methods give the same, exactly
        var multi = IccDevice.Srgb.To(printer, interpolation: IccInterpolation.Multilinear);
        Assert.Equal(IccDevice.Srgb.To(printer).ToCmyk(Q(1, 5), Q(1, 2), Q(4, 5)), multi.ToCmyk(Q(1, 5), Q(1, 2), Q(4, 5)));
        Assert.Equal(
            printer.ToConnection(new Cmyk<Rational>(Q(1, 4), 0, 0, 0)),
            printer.ToConnection(new Cmyk<Rational>(Q(1, 4), 0, 0, 0), interpolation: IccInterpolation.Tetrahedral));
        var proof = IccDevice.Srgb.Proof(printer, interpolation: IccInterpolation.Multilinear);
        Assert.Equal(IccInterpolation.Multilinear, proof.ToPrinter.Interpolation);
        Assert.Equal(IccInterpolation.Multilinear, proof.ToScreen.Interpolation);

        // matrix devices have nothing to choose
        var plain = IccDevice.DisplayP3.To(IccDevice.Srgb);
        Assert.Equal(
            plain.Convert(Q(1, 2), Q(1, 3), Q(1, 4)),
            IccDevice.DisplayP3.To(IccDevice.Srgb, interpolation: IccInterpolation.Multilinear).Convert(Q(1, 2), Q(1, 3), Q(1, 4)));
        Assert.Throws<NotSupportedException>(() => IccDevice.DisplayP3.To(IccDevice.Srgb, interpolation: IccInterpolation.Tetrahedral));
        Assert.Throws<NotSupportedException>(
            () => IccDevice.Srgb.ToConnection(0.0, 0.0, 0.0, interpolation: IccInterpolation.Tetrahedral));
        Assert.Throws<ArgumentOutOfRangeException>(() => IccDevice.Srgb.To(printer, interpolation: (IccInterpolation)9));
    }

    [Fact]
    public void MethodReachesEveryPathAndTheGamutTable()
    {
        // one node of eight is set: 1 at (1, 1, 1), so at the centre tetrahedral gives 1/2 and multilinear 1/8
        var corner = Lut16(Table(3, 1, (at, _) => 65535 * at[0] * at[1] * at[2]));
        var out4 = Lut16(Table(3, 4, (at, o) => o == 0 ? 65535 * at[0] * at[1] * at[2] : 0));
        var printer = Device(Printer(
            "XYZ ", null, new("A2B0", Forward()), new("B2A0", out4), new("gamt", corner)));
        // e = X * 32768 / 65535 = 1/2 in all three: this CMY gives X = Y = Z = 65535 / 65536
        var color = new Cmyk<Rational>(Q(1, 65536), Q(1, 65536), Q(1, 65536), 0);
        var tetra = printer.To(printer);
        var multi = printer.To(printer, interpolation: IccInterpolation.Multilinear);
        Assert.Equal(Q(1, 2), tetra.ToCmyk(color).C);
        Assert.Equal(Q(1, 8), multi.ToCmyk(color).C);
        var pixels = new double[4];
        multi.Convert([1.0 / 65536, 1.0 / 65536, 1.0 / 65536, 0], pixels);
        Assert.Equal(0.125, pixels[0], 12);
        Assert.False(multi.IsInGamut(color));
        Assert.False(tetra.IsInGamut(color));
        // one input of the gray table is linear whatever is chosen; the table behind it takes the method
        var gray = Device(Xyz());
        Assert.Equal(IccInterpolation.Tetrahedral, IccDevice.Gray(IccCurve.Identity).To(gray, interpolation: IccInterpolation.Tetrahedral).Interpolation);
    }

    // five grid points per input, filled from a function of the grid position in [0, 1]
    private static IccColorTable Smooth(int inputs, int outputs, Func<double[], int, double> f)
    {
        var values = new List<ushort>();
        var at = new double[inputs];
        for (var n = 0; n < (int)Math.Pow(5, inputs); n++)
        {
            for (int i = inputs - 1, rest = n; i >= 0; i--, rest /= 5)
            {
                at[i] = (rest % 5) / 4.0;
            }

            for (var o = 0; o < outputs; o++)
            {
                values.Add((ushort)Math.Round(Math.Clamp(f(at, o), 0, 1) * 65535));
            }
        }

        return new([.. Enumerable.Repeat(5, inputs)], outputs, [.. values]);
    }

    private static void AssertClose(Rational expected, Rational actual)
        => Assert.True(Rational.Abs(expected - actual) < Q(1, 1_000_000_000_000), $"{expected} / {actual}");
}
