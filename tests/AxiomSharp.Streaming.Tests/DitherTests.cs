using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Streaming.Tests;

public class DitherTests
{
    private static double[] Signal(int n) => [.. Enumerable.Range(0, n).Select(i => 0.9 * Math.Sin(0.017 * i))];

    [Theory]
    [InlineData(SampleFormat.UInt8)]
    [InlineData(SampleFormat.Int16)]
    [InlineData(SampleFormat.Int24)]
    [InlineData(SampleFormat.Int32)]
    public void TheSeedFixesTheNoiseForAnyBlockSize(SampleFormat format)
    {
        var x = Signal(1000);
        int size = SampleConvert.BytesPerSample(format);
        var whole = new byte[size * x.Length];
        SampleConvert.Encode<double>(x, format, whole, new Dither(DitherKind.Triangular, 7));
        var parts = new byte[whole.Length];
        var dither = new Dither(DitherKind.Triangular, 7);
        for (int i = 0, n = 1; i < x.Length; i += n, n++)
        {
            int count = Math.Min(n, x.Length - i);
            SampleConvert.Encode<double>(x.AsSpan(i, count), format, parts.AsSpan(size * i), dither);
        }

        Assert.Equal(whole, parts);
        dither.Reset();
        SampleConvert.Encode<double>(x, format, parts, dither);
        Assert.Equal(whole, parts);
        SampleConvert.Encode<double>(x, format, parts, new Dither(DitherKind.Triangular, 8));
        Assert.NotEqual(whole, parts);
    }

    // For a constant input a fraction f above a level the output is one of the neighbouring levels and, for both dithers,
    // has the mean of the input; the mean square error is f(1-f) (rectangular) and 1/4 (triangular), in steps.
    [Theory]
    [InlineData(DitherKind.Rectangular, 0.1875)]
    [InlineData(DitherKind.Triangular, 0.25)]
    public void TheErrorHasTheExpectedMoments(DitherKind kind, double power)
    {
        var x = new double[200_000];
        Array.Fill(x, 100.25 / 32768);
        var y = new short[x.Length];
        SampleConvert.ToInt16<double>(x, y, new Dither(kind, 1));
        Assert.Equal(100.25, y.Average(v => (double)v), 0.01);
        Assert.Equal(power, y.Average(v => (v - 100.25) * (v - 100.25)), 0.01);
    }

    [Fact]
    public void SaturatesAndRejectsNaN()
    {
        var y = new short[4];
        SampleConvert.ToInt16<float>([5, -5, float.PositiveInfinity, float.NegativeInfinity], y, new Dither(DitherKind.Triangular, 3));
        Assert.Equal([32767, -32768, 32767, -32768], y);
        Assert.Throws<ArgumentException>(() => SampleConvert.ToInt16<float>([float.NaN], y, new Dither(DitherKind.Rectangular, 3)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Dither((DitherKind)9, 0));
    }

    [Fact]
    public void NoDitherAndFloatFormatsAreUnchanged()
    {
        var x = Signal(64);
        var plain = new byte[2 * x.Length];
        var none = new byte[2 * x.Length];
        SampleConvert.Encode<double>(x, SampleFormat.Int16, plain);
        SampleConvert.Encode<double>(x, SampleFormat.Int16, none, new Dither(DitherKind.None, 1));
        Assert.Equal(plain, none);
        var f = new byte[4 * x.Length];
        var g = new byte[4 * x.Length];
        SampleConvert.Encode<double>(x, SampleFormat.Float32, f);
        SampleConvert.Encode<double>(x, SampleFormat.Float32, g, new Dither(DitherKind.Triangular, 1));
        Assert.Equal(f, g);
    }
}
