using System.Buffers.Binary;
using System.Security.Cryptography;
using AxiomSharp.Colors;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Color.Tests;

public class IccTests
{
    private static readonly DateTime Date = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private static Rational Q(int n, int d) => new(n, d);

    private static IccProfile Srgb(int version = 4) => IccProfile.Create(RgbSpace.Srgb, IccCurve.Srgb, Date, "test sRGB", version);

    // the library computes the checksum itself; these lengths pass every way the last block of 64 bytes can be filled
    [Fact]
    public void ProfileIdIsTheMd5OfEveryLength()
    {
        var sizes = new HashSet<int>();
        for (var n = 0; n < 64; n++)
        {
            var p = IccProfile.CreateGray(IccCurve.Srgb, Date, new string('x', n));
            var bytes = p.Write();
            sizes.Add(bytes.Length % 64);
            Array.Clear(bytes, 44, 4);
            Array.Clear(bytes, 64, 4);
            Array.Clear(bytes, 84, 16);
#pragma warning disable CA5351
            Assert.Equal(Convert.ToHexStringLower(MD5.HashData(bytes)), IccProfile.Read(p.Write()).ProfileId);
#pragma warning restore CA5351
        }

        Assert.Equal(16, sizes.Count); // profiles are padded to multiples of 4 bytes
    }

    public static TheoryData<int> Versions => [2, 4];

    [Theory]
    [MemberData(nameof(Versions))]
    public void WriteThenReadIsEqualAndDeterministic(int version)
    {
        IccProfile[] profiles =
        [
            Srgb(version),
            IccProfile.Create(RgbSpace.DisplayP3, IccCurve.Srgb, Date, "P3", version),
            IccProfile.Create(RgbSpace.AdobeRgb, IccCurve.AdobeRgb, Date, "Adobe", version),
            IccProfile.Create(RgbSpace.Bt2020, IccCurve.Identity, Date, "linear", version),
            IccProfile.CreateGray(new IccTableCurve(0, 1000, 65535), Date, "gray", version),
        ];
        foreach (var p in profiles)
        {
            var bytes = p.Write();
            var read = IccProfile.Read(bytes);
            Assert.Equal(p, read);
            Assert.Equal(bytes, p.Write());
            Assert.Equal(bytes, read.Write());
            Assert.Equal(0, bytes.Length % 4);
            Assert.Equal((uint)bytes.Length, BinaryPrimitives.ReadUInt32BigEndian(bytes));
            Assert.Equal(p, IccProfile.Read(new MemoryStream([.. bytes, 1, 2, 3])));
            Assert.Equal(version, read.Header.Version.Major);
            Assert.Equal(Date, read.Header.Created);
        }
    }

    [Fact]
    public void HeaderTagsAndProfileId()
    {
        var bytes = Srgb().Write();
        var p = IccProfile.Read(bytes);
        Assert.Equal("test sRGB", p.Description);
        Assert.Equal(("mntr", "RGB ", "XYZ "), (p.Header.DeviceClass, p.Header.ColorSpace, p.Header.ConnectionSpace));
        Assert.Equal(IccProfile.ConnectionWhite, p.Header.Illuminant);

        // the three curve tags share one block
        var offsets = Enumerable.Range(0, p.Tags.Length).Where(i => p.Tags[i].Signature.EndsWith("TRC", StringComparison.Ordinal))
            .Select(i => BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(136 + (12 * i)))).Distinct();
        Assert.Single(offsets);

        // ID: MD5 with flags, intent and ID zeroed
        var copy = (byte[])bytes.Clone();
        Array.Clear(copy, 44, 4);
        Array.Clear(copy, 64, 4);
        Array.Clear(copy, 84, 16);
#pragma warning disable CA5351
        Assert.Equal(Convert.ToHexStringLower(MD5.HashData(copy)), p.ProfileId);
#pragma warning restore CA5351
        Assert.Equal("", IccProfile.Read(Srgb(2).Write()).ProfileId);
    }

    [Fact]
    public void WhiteStaysExactAfterRounding()
    {
        foreach (var space in new[] { RgbSpace.Srgb, RgbSpace.DisplayP3, RgbSpace.AdobeRgb, RgbSpace.Bt2020 })
        {
            var device = IccProfile.Create(space, IccCurve.Identity, Date, "w").ToDevice();
            var w = IccProfile.ConnectionWhite;
            Assert.Equal((w.X, w.Y, w.Z), device.ToConnection((Rational)1, 1, 1));
        }
    }

    [Fact]
    public void SrgbDeviceIsTheModuleExactly()
    {
        // the parametric curve with the module's constants is the module's curve, on both sides of the knee
        foreach (var v in new[] { Q(0, 1), Q(1, 100), Q(4046, 100000), Q(1, 2), Q(9, 10), Q(1, 1) })
        {
            Assert.Equal(SrgbTransfer.ToLinear(v, 30).ToDouble(), IccCurve.Srgb.Evaluate(v, 30).ToDouble(), 1e-28);
        }

        // at the knee itself the profile format takes the power branch and sRGB the linear one; they differ by 2.3e-9
        var knee = Q(4045, 100000);
        Assert.Equal(2.3e-9, IccCurve.Srgb.Evaluate(knee, 30).ToDouble() - SrgbTransfer.ToLinear(knee, 30).ToDouble(), 1e-10);

        // white maps to the white of the module exactly, and D65 XYZ is that of Srgb<T>
        var white = IccDevice.Srgb.ToXyz((Rational)1, 1, 1);
        Assert.Equal(ColorSpaces.White(WhitePoint.D65), (white.X, white.Y, white.Z));
        var xyz = IccDevice.Srgb.ToXyz(0.2, 0.4, 0.6);
        var module = new Srgb<double>(0.2, 0.4, 0.6).ToXyz();

        // the adaptation to D50 and back leaves the matrix unchanged because the whites map onto each other
        Assert.Equal(module.X, xyz.X, 1e-12);
        Assert.Equal(module.Y, xyz.Y, 1e-12);
        Assert.Equal(module.Z, xyz.Z, 1e-12);
        Assert.Equal(RgbSpace.Srgb, IccDevice.Srgb.ToRgbSpace());
        Assert.Equal(RgbSpace.DisplayP3, IccDevice.DisplayP3.ToRgbSpace());
    }

    [Fact]
    public void SameDeviceIsTheIdentity()
    {
        var t = IccDevice.Srgb.To(IccDevice.Srgb);
        Assert.Equal(ColorMatrix.FromRows(1, 0, 0, 0, 1, 0, 0, 0, 1), t.Matrix);
        var (r, g, b) = t.Convert(Q(1, 3), Q(1, 100), Q(0, 1), 40);
        Assert.Equal(1.0 / 3, r.ToDouble(), 1e-15);
        Assert.True(Rational.Abs(r - Q(1, 3)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 39)));
        Assert.True(Rational.Abs(g - Q(1, 100)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 39)));
        Assert.Equal(Rational.Zero, b);
    }

    [Fact]
    public void LargestDigits()
    {
        var (r, _, _) = IccDevice.AdobeRgb.To(IccDevice.AdobeRgb).Convert(Q(1, 3), Q(1, 3), Q(1, 3), 200);
        Assert.True(Rational.Abs(r - Q(1, 3)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 199)));
        var (s, _, _) = IccDevice.Srgb.To(IccDevice.Srgb).Convert(Q(1, 3), Q(1, 3), Q(1, 3), 1000);
        Assert.True(Rational.Abs(s - Q(1, 3)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 999)));
        Assert.Throws<ArgumentOutOfRangeException>(() => IccDevice.Srgb.To(IccDevice.Srgb).Convert(Q(1, 3), Q(1, 3), Q(1, 3), 1001));
    }

    [Fact]
    public void RationalCurvesStayExact()
    {
        // gamma 2 to linear light and gray: all rational
        var square = IccDevice.Gray(new IccGammaCurve(2));
        var linear = IccDevice.Gray(IccCurve.Identity);
        Assert.Equal((Q(1, 9), Q(1, 9), Q(1, 9)), square.To(linear).Convert(Q(1, 3)));
        Assert.Equal((Q(1, 3), Q(1, 3), Q(1, 3)), linear.To(square).Convert(Q(1, 9)));

        // a table is interpolated exactly: between 0 and 1/2 at x = 1/4
        var table = new IccTableCurve(0, 13107, 65535);
        Assert.Equal(Q(1, 10), table.Evaluate(Q(1, 4)));
        Assert.Equal(Q(1, 4), table.Invert(Q(1, 10)));
        Assert.Equal(0.1, table.Evaluate(0.25), 1e-15);
        Assert.Equal(Q(3, 4), IccCurve.Identity.Evaluate(Q(3, 4)));
    }

    [Fact]
    public void InverseOfFlatParts()
    {
        // entries 0 0 1/2 1/2 1 1: black gives 0, white gives 1, the inner flat its left end
        var t = new IccTableCurve(0, 0, 32768, 32768, 65535, 65535);
        Assert.Equal((Rational)0, t.Invert((Rational)0));
        Assert.Equal((Rational)1, t.Invert((Rational)1));
        Assert.Equal(Q(2, 5), t.Invert(Q(32768, 65535)));
        Assert.Equal(0.4, t.Invert(32768.0 / 65535), 1e-15);
    }

    [Fact]
    public void CurvesWithoutInverseAreRefused()
    {
        IccCurve[] curves =
        [
            new IccTableCurve(0, 40000, 30000, 65535),
            new IccTableCurve(65535, 0),
            new IccTableCurve(5, 5),
            new IccGammaCurve(0),
            IccParametricCurve.Create(3, 1, 1, 0, -1, Q(1, 2)),
            IccParametricCurve.Create(4, 1, 1, 0, 1, Q(1, 2), Q(-1, 4), 0),       // steps from 1/2 down to 1/4
            IccParametricCurve.Create(1, 2, -1, 0),
        ];
        foreach (var curve in curves)
        {
            Assert.Throws<NotSupportedException>(() => curve.Invert((Rational)0));
            Assert.Throws<NotSupportedException>(() => IccDevice.Srgb.To(IccDevice.Gray(curve)));
        }

        // forward they are fine
        Assert.Equal(Q(1, 2), new IccTableCurve(65535, 0).Evaluate(Q(1, 2)));
        Assert.Throws<NotSupportedException>(() => new IccGammaCurve(1000).Evaluate(Q(1, 2)));
    }

    [Fact]
    public void ParametricFunctions()
    {
        // 0: x^2;  1: (2x - 1)^2 above 1/2;  2: the same plus 1/4;  3: x^2 above 1/2, x/2 below;  4: x^2 + 1/8 and x/4 + 1/16
        Assert.Equal(Q(9, 16), IccParametricCurve.Create(0, 2).Evaluate(Q(3, 4)));
        var one = IccParametricCurve.Create(1, 2, 2, -1);
        Assert.Equal((Q(1, 4), (Rational)0), (one.Evaluate(Q(3, 4)), one.Evaluate(Q(1, 4))));
        var two = IccParametricCurve.Create(2, 2, 2, -1, Q(1, 4));
        Assert.Equal((Q(1, 2), Q(1, 4)), (two.Evaluate(Q(3, 4)), two.Evaluate(Q(1, 4))));
        var three = IccParametricCurve.Create(3, 2, 1, 0, Q(1, 2), Q(1, 2));
        Assert.Equal((Q(9, 16), Q(1, 8)), (three.Evaluate(Q(3, 4)), three.Evaluate(Q(1, 4))));
        var four = IccParametricCurve.Create(4, 2, 1, 0, Q(1, 4), Q(1, 2), Q(1, 8), Q(1, 16));
        Assert.Equal((Q(11, 16), Q(1, 8)), (four.Evaluate(Q(3, 4)), four.Evaluate(Q(1, 4))));
        foreach (var curve in new IccCurve[] { one, two, three, four, IccCurve.Srgb })
        {
            foreach (var x in new[] { Q(3, 5), Q(3, 4), Q(9, 10) })
            {
                Assert.Equal(x.ToDouble(), curve.Invert(curve.Evaluate(x, 40), 40).ToDouble(), 1e-15);
                Assert.Equal(x.ToDouble(), curve.Invert(curve.Evaluate(x.ToDouble())), 1e-12);
            }
        }

        // in the step of curve 3 (from 1/4 up to 1/4) and of curve 4 (3/16 to 3/8) the inverse is the break point
        Assert.Equal(Q(1, 2), four.Invert(Q(1, 4)));
    }

    [Fact]
    public void GrayWithLabConnectionSpace()
    {
        var gray = IccProfile.CreateGray(IccCurve.Identity, Date, "L*");
        var lab = gray with { Header = gray.Header with { ConnectionSpace = "Lab " } };
        lab = IccProfile.Read(lab.Write());

        // L* = 100 v: v = 1/2 is Y = (66/116)^3, v = 1/100 is Y = 27/24389
        var device = lab.ToDevice();
        Assert.Equal(Rational.Pow(Q(66, 116), 3), device.ToConnection(Q(1, 2), 0, 0).Y);
        Assert.Equal(Q(27, 24389), device.ToConnection(Q(1, 100), 0, 0).Y);
        var back = IccDevice.Gray(IccCurve.Identity).To(device).Convert(Rational.Pow(Q(66, 116), 3));
        Assert.Equal(Q(1, 2), back.R);
        Assert.Equal(0.5, IccDevice.Gray(IccCurve.Identity).To(device).Convert(Math.Pow(66.0 / 116, 3)).R, 1e-12);
        Assert.Equal(0.01, device.To(device).Convert(0.01).R, 1e-12);
    }

    [Fact]
    public void AbsoluteIntentKeepsTheMediaWhite()
    {
        // a medium whose white has 9/10 of the luminance of the connection white
        var gray = IccProfile.CreateGray(IccCurve.Identity, Date, "paper");
        var w = IccProfile.ConnectionWhite;
        var paper = gray with
        {
            Header = gray.Header with { DeviceClass = "scnr" },
            Tags = [.. gray.Tags.Where(t => t.Signature != "wtpt"), new("wtpt", new IccXyzData(new IccXyz(w.X / 2, Q(1, 2), w.Z / 2)))],
        };
        var linear = IccDevice.Gray(IccCurve.Identity);
        Assert.Equal((Rational)1, paper.To(linear).Convert((Rational)1).R);
        Assert.Equal(Q(1, 2), paper.To(linear, IccIntent.AbsoluteColorimetric).Convert((Rational)1).R);
        Assert.Equal(paper.To(linear).Matrix, paper.To(linear, IccIntent.Perceptual).Matrix);
        Assert.Equal(paper.To(linear).Matrix, paper.To(linear, IccIntent.Saturation).Matrix);

        // a version 2 display profile has the connection white as media white
        var display = paper with { Header = paper.Header with { DeviceClass = "mntr", Version = new(2, 4, 0) } };
        Assert.Equal(w, display.ToDevice().MediaWhite);
    }

    [Fact]
    public void BlackPointCompensation()
    {
        // source black has luminance 1/10, destination black 0: black goes to black, white stays
        var raised = IccDevice.Gray(IccParametricCurve.Create(2, 1, Q(9, 10), 0, Q(1, 10)));
        var linear = IccDevice.Gray(IccCurve.Identity);
        Assert.Equal(Q(1, 10), raised.To(linear).Convert((Rational)0).R);
        var t = raised.To(linear, blackPointCompensation: true);
        Assert.Equal((Rational)0, t.Convert((Rational)0).R);
        Assert.Equal((Rational)1, t.Convert((Rational)1).R);
        Assert.Equal(Q(1, 2), t.Convert(Q(1, 2)).R);

        // and into the raised black the other way round
        Assert.Equal((Rational)0, linear.To(raised, blackPointCompensation: true).Convert((Rational)0).R);
        Assert.Equal(0.0, t.Convert(0.0).R, 1e-15);

        // no effect with the absolute intent
        Assert.Equal(Q(1, 10), raised.To(linear, IccIntent.AbsoluteColorimetric, true).Convert((Rational)0).R);
    }

    [Fact]
    public void GamutAndClipping()
    {
        var t = IccDevice.DisplayP3.To(IccDevice.Srgb);
        Assert.False(t.IsInGamut((Rational)1, 0, 0));
        Assert.True(t.IsInGamut((Rational)1, 1, 1));
        Assert.True(t.IsInGamut(0.5, 0.5, 0.5));
        Assert.True(t.ToLinear((Rational)1, 0, 0).G < 0);
        Assert.Equal(((Rational)1, (Rational)0, (Rational)0), t.Convert((Rational)1, 0, 0));
        Assert.True(IccDevice.Srgb.To(IccDevice.DisplayP3).IsInGamut((Rational)1, 0, 0));
        Assert.Throws<NotSupportedException>(() => t.Convert((Rational)1));
    }

    private static (IccDevice, IccDevice)[] Pairs() =>
    [
        (IccDevice.Srgb, IccDevice.DisplayP3),
        (IccDevice.DisplayP3, IccDevice.Srgb),
        (IccDevice.AdobeRgb, Srgb(2).ToDevice()),
        (Srgb(4).ToDevice(), IccDevice.AdobeRgb),
    ];

    [Fact]
    public void PixelSpansMatchTheExactPath()
    {
        var random = new Random(7);
        var source = new byte[3 * 120];
        random.NextBytes(source);
        source.AsSpan(0, 3).Clear();
        source.AsSpan(3, 3).Fill(255);
        var (worst8, worst16, worstSingle, worstDouble) = (0, 0, 0.0, 0.0);
        foreach (var (from, to) in Pairs())
        {
            var t = from.To(to);
            var b = new byte[source.Length];
            t.Convert(source, b);
            var words = Array.ConvertAll(source, v => (ushort)(v * 257));
            var w = new ushort[source.Length];
            t.Convert(words, w);
            var floats = Array.ConvertAll(source, v => v / 255f);
            var f = new float[source.Length];
            t.Convert(floats, f);
            var doubles = Array.ConvertAll(source, v => v / 255.0);
            var d = new double[source.Length];
            t.Convert(doubles, d);
            for (var i = 0; i < source.Length; i += 3)
            {
                var (r, g, bl) = t.Convert(Q(source[i], 255), Q(source[i + 1], 255), Q(source[i + 2], 255), 20);
                Rational[] exact = [r, g, bl];
                for (var c = 0; c < 3; c++)
                {
                    var e = exact[c].ToDouble();
                    worst8 = Math.Max(worst8, Math.Abs(b[i + c] - (int)Math.Floor((e * 255) + 0.5)));
                    worst16 = Math.Max(worst16, Math.Abs(w[i + c] - (int)Math.Floor((e * 65535) + 0.5)));
                    worstSingle = Math.Max(worstSingle, Math.Abs(f[i + c] - e));
                    worstDouble = Math.Max(worstDouble, Math.Abs(d[i + c] - e));
                }
            }
        }

        // the bounds quoted on the module page
        Assert.Equal(0, worst8);
        Assert.True(worst16 <= 0, $"16 bit: {worst16}");
        Assert.True(worstSingle < 1e-6, $"float: {worstSingle}");
        Assert.True(worstDouble < 1e-12, $"double: {worstDouble}");
    }

    [Fact]
    public void GraySpans()
    {
        var gray = IccDevice.Gray(new IccGammaCurve(2));
        var rgb = new byte[6];
        gray.To(IccDevice.Srgb).Convert([0, 255], rgb);
        Assert.Equal([0, 0, 0, 255, 255, 255], rgb);
        var back = new byte[2];
        IccDevice.Srgb.To(gray).Convert(rgb, back);
        Assert.Equal([0, 255], back);
        Assert.Throws<ArgumentException>(() => gray.To(IccDevice.Srgb).Convert(new byte[2], new byte[5]));
        Assert.Throws<ArgumentException>(() => IccDevice.Srgb.To(gray).Convert(new byte[4], new byte[1]));
        Assert.Throws<ArgumentException>(() => gray.To(gray).Convert([double.NaN], new double[1]));
    }

    [Fact]
    public void SpansDoNotAllocatePerPixel()
    {
        var t = IccDevice.Srgb.To(IccDevice.DisplayP3);
        var b = new byte[3000];
        var w = new ushort[3000];
        var f = new float[3000];
        var d = new double[3000];
        t.Convert(b, b.ToArray());
        t.Convert(w, w.ToArray());
        t.Convert(f, f.ToArray());
        t.Convert(d, d.ToArray());
        var (b2, w2, f2, d2) = (new byte[3000], new ushort[3000], new float[3000], new double[3000]);
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            t.Convert(b, b2);
            t.Convert(w, w2);
            t.Convert(f, f2);
            t.Convert(d, d2);
        }));
    }

    [Fact]
    public void TableProfilesAreListedAndRefused()
    {
        var table = new IccLut16Data(
            [new IccTableCurve(0, 65535)], new IccColorTable([2], 1, [0, 65535]), [new IccTableCurve(0, 65535)]);
        var printer = new IccProfile
        {
            Header = new IccHeader { DeviceClass = "prtr", ColorSpace = "CMYK", ConnectionSpace = "Lab " },
            Tags = [new("A2B0", table), new("B2A0", table)],
        };
        var read = IccProfile.Read(printer.Write());
        Assert.Equal(printer, read);
        Assert.Equal(["mft2", "mft2"], read.Tags.Select(t => t.Data.TypeSignature));
        Assert.Contains("'A2B0' converts 1 to 1 channels", IccDevice.Refusal(read));
        Assert.Contains("channels", Assert.Throws<NotSupportedException>(() => read.ToDevice()).Message);

        // tables win over a matrix, so a profile with both is refused too
        var both = Srgb() with { Tags = [.. Srgb().Tags, new("A2B0", table)] };
        Assert.NotNull(IccDevice.Refusal(both));
        Assert.Contains("CMYK", IccDevice.Refusal(printer with { Tags = [] }));
        Assert.Contains("rXYZ", IccDevice.Refusal(Srgb() with { Tags = [] }));
    }

    [Fact]
    public void ErrorsNameTagAndOffset()
    {
        var bytes = Srgb().Write();
        var tags = IccProfile.Read(bytes).Tags;
        var index = tags.IndexOf(tags.First(t => t.Signature == "rTRC"));
        var entry = 132 + (12 * index);
        var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(entry + 4));
        var broken = (byte[])bytes.Clone();
        broken[offset + 9] = 9;                                  // function type 9
        var e = Assert.Throws<IccFormatException>(() => IccProfile.Read(broken));
        Assert.Equal(("rTRC", offset + 8L), (e.Tag, e.Offset));
        broken = (byte[])bytes.Clone();
        BinaryPrimitives.WriteUInt32BigEndian(broken.AsSpan(entry + 8), uint.MaxValue);
        e = Assert.Throws<IccFormatException>(() => IccProfile.Read(broken));
        Assert.Equal(("rTRC", entry + 4L), (e.Tag, e.Offset));
        Assert.Throws<IccFormatException>(() => IccProfile.Read(new byte[10]));
        Assert.Throws<IccFormatException>(() => IccProfile.Read(new MemoryStream(bytes[..200])));
    }

    [Theory]
    [MemberData(nameof(Versions))]
    public void HostileInputOnlyThrowsTheFormatException(int version)
    {
        var good = IccProfile.Create(RgbSpace.Srgb, new IccGammaCurve(2), Date, "fuzz", version).Write();
        var random = new Random(version);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var inputs = 0;

        void Try(byte[] data, bool stream)
        {
            inputs++;
            try
            {
                var p = stream ? IccProfile.Read(new MemoryStream(data)) : IccProfile.Read(data);
                if (IccDevice.Refusal(p) is null)
                {
                    try
                    {
                        p.To(IccDevice.Srgb).Convert(0.5, 0.5, 0.5);
                    }
                    catch (Exception e) when (e is NotSupportedException or InvalidOperationException)
                    {
                        // a matrix or curve the conversion refuses
                    }
                }
            }
            catch (IccFormatException)
            {
            }
        }

        for (var length = 0; length < good.Length; length++)
        {
            Try(good[..length], false);
            var shortened = good[..length];
            if (length >= 4)
            {
                BinaryPrimitives.WriteUInt32BigEndian(shortened, (uint)length);
                Try(shortened, true);
            }
        }

        for (var bit = 0; bit < 8 * good.Length; bit++)
        {
            var flipped = (byte[])good.Clone();
            flipped[bit / 8] ^= (byte)(1 << (bit % 8));
            Try(flipped, bit % 7 == 0);
        }

        for (var i = 0; i < 3000; i++)
        {
            var noisy = (byte[])good.Clone();
            for (var k = random.Next(1, 12); k > 0; k--)
            {
                var at = random.Next(128, good.Length - 4);
                BinaryPrimitives.WriteUInt32BigEndian(noisy.AsSpan(at), random.Next(3) == 0 ? uint.MaxValue : (uint)random.Next());
            }

            Try(noisy, false);
        }

        // no large allocation from a claimed size or count, no hang
        Assert.True((GC.GetAllocatedBytesForCurrentThread() - before) / inputs < 400_000);
        Assert.True(clock.Elapsed < TimeSpan.FromMinutes(2));
    }

    [Fact]
    public void SharedBlocksAreReadOnceAndOverlapsRefused()
    {
        // 1000 tags on one block of 100000 bytes: one object, not 100 MB
        var raw = new IccRawData([.. "junk"u8.ToArray(), .. new byte[100_000]]);
        var many = new IccProfile { Header = new IccHeader(), Tags = [.. Enumerable.Range(0, 1000).Select(i => new IccTag($"{i:D4}", raw))] };
        var bytes = many.Write();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var read = IccProfile.Read(bytes);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 2_000_000);
        Assert.Same(read.Tags[0].Data, read.Tags[999].Data);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(132 + 8), 100);       // same offset, other size
        Assert.Throws<IccFormatException>(() => IccProfile.Read(bytes));
    }

    [Fact]
    public void Version2TextTypes()
    {
        var p = Srgb(2) with
        {
            Tags = [new("desc", new IccDescriptionData("plain", 0x656E5553, "wide Ω")), new("cprt", new IccTextData("c"))],
        };
        Assert.Equal(p, IccProfile.Read(p.Write()));
        Assert.Throws<ArgumentException>(() => (p with { Tags = [new("cprt", new IccTextData("Ω"))] }).Write());
        Assert.Throws<ArgumentException>(() => (p with { Tags = [new("chad", new IccFixedArrayData(Q(1, 3)))] }).Write());
    }

    // a "desc" block: type (4), reserved (4), ASCII count (4), text with zero, language (4), number of UTF-16 units (4)
    [Fact]
    public void ADamagedUnicodeNameDoesNotRefuseTheProfile()
    {
        var profile = new IccProfile
        {
            Header = IccProfile.Create(RgbSpace.Srgb, IccCurve.Identity, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), "x").Header with { Version = new Version(2, 4, 0) },
            Tags = [new("desc", new IccDescriptionData("plain", 0x656E5553, "wide"))],
        };
        var bytes = profile.Write();
        var count = bytes.AsSpan().IndexOf("enUS"u8) + 4;
        bytes.AsSpan(count, 4).Fill(0xFF);
        Assert.Equal(new IccDescriptionData("plain"), IccProfile.Read(bytes).Tags[0].Data);
    }
}
