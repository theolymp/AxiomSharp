using AxiomSharp.Colors;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Color.Tests;

public class PixelTests
{
    private static Rational Q(int n, int d) => new(n, d);

    [Fact]
    public void FullRange()
    {
        // 1/2 * 255 = 127.5 rounds up; the error is 128/255 - 1/2 = 1/510
        var half = Quantization.Quantize(Q(1, 2), 8);
        Assert.Equal(new Quantized<Rational>(128, Q(128, 255), Q(1, 510)), half);
        Assert.Equal(65535, Quantization.Quantize(1.0, 16).Code);
        Assert.Equal(512, Quantization.Quantize((Rational)0, 10, kind: SampleKind.Chroma).Code);
        Assert.Equal(255, Quantization.Quantize(Q(1, 2), 8, kind: SampleKind.Chroma).Code);
        Assert.Throws<ArgumentOutOfRangeException>(() => Quantization.Quantize(1.01, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => Quantization.Quantize(0.5, 17));
    }

    [Theory]
    [InlineData(8, 16, 235, 128, 240)]
    [InlineData(10, 64, 940, 512, 960)]
    [InlineData(12, 256, 3760, 2048, 3840)]
    public void LimitedRange(int bits, int black, int white, int zero, int top)
    {
        Assert.Equal(black, Quantization.Quantize(0.0, bits, ColorRange.Limited).Code);
        Assert.Equal(white, Quantization.Quantize(1.0, bits, ColorRange.Limited).Code);
        Assert.Equal(zero, Quantization.Quantize(0.0, bits, ColorRange.Limited, SampleKind.Chroma).Code);
        Assert.Equal(top, Quantization.Quantize(0.5, bits, ColorRange.Limited, SampleKind.Chroma).Code);
        Assert.True(Quantization.Dequantize<Rational>(0, bits, ColorRange.Limited) < 0);
    }

    [Fact]
    public void EveryCodeSurvivesTheRoundTrip()
    {
        foreach (var range in Enum.GetValues<ColorRange>())
        {
            for (var code = 0; code < 256; code++)
            {
                var value = Quantization.Dequantize<Rational>(code, 8, range);
                if (value >= 0 && value <= 1)
                {
                    Assert.Equal(code, Quantization.Quantize(value, 8, range).Code);
                }
            }
        }
    }

    [Theory]
    [InlineData(PixelOrder.Rgba, 0x11223344u)]
    [InlineData(PixelOrder.Bgra, 0x33221144u)]
    [InlineData(PixelOrder.Argb, 0x44112233u)]
    [InlineData(PixelOrder.Abgr, 0x44332211u)]
    public void Orders(PixelOrder order, uint packed)
    {
        var p = new Rgba32(0x11, 0x22, 0x33, 0x44);
        Assert.Equal(packed, PixelPacking.Pack(p, order));
        Assert.Equal(p, PixelPacking.Unpack(packed, order));
    }

    [Fact]
    public void SmallAndDeepFormats()
    {
        Assert.Equal(0xF800, PixelPacking.PackRgb565(255, 0, 0));
        Assert.Equal(0x07E0, PixelPacking.PackRgb565(0, 255, 0));
        Assert.Equal(0x7C00, PixelPacking.PackRgb555(255, 0, 0));
        for (var p = 0; p <= ushort.MaxValue; p++)
        {
            var c = PixelPacking.UnpackRgb565((ushort)p);
            Assert.Equal(p, PixelPacking.PackRgb565(c.R, c.G, c.B));
        }

        var deep = PixelPacking.PackRgb10A2(1023, 512, 1, 2);
        Assert.Equal((1023, 512, 1, 2), PixelPacking.UnpackRgb10A2(deep));
        Assert.Throws<ArgumentOutOfRangeException>(() => PixelPacking.PackRgb10A2(1024, 0, 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(51)]
    [InlineData(254)]
    [InlineData(255)]
    public void PremultiplyingLosesLevels(byte alpha)
    {
        var survivors = 0;
        for (var c = 0; c < 256; c++)
        {
            var p = PremultipliedAlpha.Premultiply((byte)c, alpha);
            Assert.Equal((byte)Rational.Round(Q(c * alpha, 255), MidpointRounding.AwayFromZero).Numerator, p);
            Assert.True(PremultipliedAlpha.TryUnpremultiply(p, alpha, out var back));
            survivors += back == c ? 1 : 0;
        }

        Assert.Equal(PremultipliedAlpha.RecoverableLevels(alpha), survivors);
        Assert.False(PremultipliedAlpha.TryUnpremultiply(0, 0, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => PremultipliedAlpha.TryUnpremultiply(2, 1, out _));
    }
}
