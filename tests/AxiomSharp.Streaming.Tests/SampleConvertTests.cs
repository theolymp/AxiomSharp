using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Streaming.Tests;

public class SampleConvertTests
{
    // floor(x * 2^(b-1) + 1/2), saturated: the reference in exact arithmetic
    private static long Exact(double x, int bits)
    {
        var scale = Rational.Pow(2, bits - 1);
        var y = Rational.Floor(Rational.FromDouble(x, 0) * scale + new Rational(1, 2));
        y = y < -scale ? -scale : y > scale - 1 ? scale - 1 : y;
        return (long)y.Numerator;
    }

    private static double[] Edges(int bits)
    {
        double lsb = Math.ScaleB(1, 1 - bits);
        return
        [
            0, -0.0, 1, -1, 1 - lsb, 2, -2, double.PositiveInfinity, double.NegativeInfinity, double.Epsilon, -double.Epsilon,
            lsb / 2, -lsb / 2, 3 * lsb / 2, -3 * lsb / 2, Math.BitDecrement(lsb / 2), Math.BitIncrement(-lsb / 2),
            Math.BitDecrement(-lsb / 2), 1 - lsb / 2, -1 - lsb / 2, 0.3, -0.7,
        ];
    }

    [Fact]
    public void TiesGoUpwardsAndFullScaleSaturates()
    {
        // 1/65536 is half a step of 16 bits: +0.5 -> 1, -0.5 -> 0, -1.5 -> -1
        double[] x = [1.0 / 65536, -1.0 / 65536, -3.0 / 65536, 1, -1, 5];
        var y = new short[x.Length];
        SampleConvert.ToInt16<double>(x, y);
        Assert.Equal([1, 0, -1, 32767, -32768, 32767], y);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(32)]
    public void EveryDepthFollowsTheExactQuantiser(int bits)
    {
        var random = new Random(bits);
        double[] x = [.. Edges(bits), .. Enumerable.Range(0, 500).Select(_ => 2.4 * random.NextDouble() - 1.2)];
        var format = bits switch { 8 => SampleFormat.UInt8, 16 => SampleFormat.Int16, 24 => SampleFormat.Int24, _ => SampleFormat.Int32 };
        var bytes = new byte[x.Length * bits / 8];
        SampleConvert.Encode<double>(x, format, bytes);
        var values = new int[x.Length];
        SampleConvert.DecodeIntegers(bytes, format, values);
        long max = (1L << (bits - 1)) - 1;
        for (int i = 0; i < x.Length; i++)
        {
            long expected = double.IsInfinity(x[i]) ? x[i] > 0 ? max : -max - 1 : Exact(x[i], bits);
            Assert.True(expected == values[i], $"{x[i]:R} at {bits} bits: {values[i]} instead of {expected}");
        }
    }

    [Fact]
    public void VectorisedFloatPathAgreesWithTheExactRule()
    {
        var random = new Random(1);
        float[] x = [.. Edges(16).Where(double.IsFinite).Select(v => (float)v), MathF.BitDecrement(1f / 65536),
            .. Enumerable.Range(0, 2001).Select(_ => (float)(2.4 * random.NextDouble() - 1.2))];
        var y = new short[x.Length];
        SampleConvert.ToInt16<float>(x, y);
        for (int i = 0; i < x.Length; i++)
        {
            Assert.Equal(Exact(x[i], 16), y[i]);
        }
    }

    [Theory]
    [InlineData(SampleFormat.UInt8)]
    [InlineData(SampleFormat.Int16)]
    [InlineData(SampleFormat.Int24)]
    [InlineData(SampleFormat.Int32)]
    public void IntegersSurviveTheWayThroughDouble(SampleFormat format)
    {
        int bits = 8 * SampleConvert.BytesPerSample(format);
        long max = (1L << (bits - 1)) - 1;
        var random = new Random(3);
        int[] values = [(int)max, (int)(-max - 1), 0, 1, -1, .. Enumerable.Range(0, 300).Select(_ => (int)random.NextInt64(-max - 1, max + 1))];
        var bytes = new byte[values.Length * bits / 8];
        SampleConvert.EncodeIntegers(values, format, bytes);
        var floating = new double[values.Length];
        SampleConvert.Decode<double>(bytes, format, floating);
        for (int i = 0; i < values.Length; i++)
        {
            Assert.Equal(values[i] / (double)(max + 1), floating[i]);
        }

        var again = new byte[bytes.Length];
        SampleConvert.Encode<double>(floating, format, again);
        Assert.Equal(bytes, again);
    }

    [Fact]
    public void EveryInt16AndByteValueRoundTripsThroughFloat()
    {
        var all = Enumerable.Range(short.MinValue, 65536).Select(v => (short)v).ToArray();
        var floats = new float[all.Length];
        var back = new short[all.Length];
        SampleConvert.FromInt16<float>(all, floats);
        SampleConvert.ToInt16<float>(floats, back);
        Assert.Equal(all, back);

        var bytes = Enumerable.Range(0, 256).Select(v => (byte)v).ToArray();
        var small = new float[256];
        var again = new byte[256];
        SampleConvert.FromUInt8<float>(bytes, small);
        SampleConvert.ToUInt8<float>(small, again);
        Assert.Equal(bytes, again);
        Assert.Equal(-1f, small[0]);
        Assert.Equal(0f, small[128]);
    }

    [Fact]
    public void PackedTwentyFourBitIsLittleEndianTwosComplement()
    {
        var bytes = new byte[9];
        SampleConvert.EncodeIntegers([1, -2, -8388608], SampleFormat.Int24, bytes);
        Assert.Equal([1, 0, 0, 0xFE, 0xFF, 0xFF, 0, 0, 0x80], bytes);
        var values = new int[3];
        SampleConvert.DecodeIntegers(bytes, SampleFormat.Int24, values);
        Assert.Equal([1, -2, -8388608], values);
        SampleConvert.DecodeIntegers([0x80, 0, 0], SampleFormat.Int24, values, bigEndian: true);
        Assert.Equal(-8388608, values[0]);
    }

    [Fact]
    public void NaNHasNoIntegerValueButPassesThroughFloatingFormats()
    {
        float[] x = [.. Enumerable.Repeat(0f, 40), float.NaN];
        Assert.Throws<ArgumentException>(() => SampleConvert.ToInt16<float>(x, new short[41]));
        Assert.Throws<ArgumentException>(() => SampleConvert.ToInt16<float>([float.NaN, .. new float[40]], new short[41]));
        Assert.Throws<ArgumentException>(() => SampleConvert.ToInt32<double>([double.NaN], new int[1]));
        var y = new double[1];
        SampleConvert.FromSingle<double>([float.NaN], y);
        Assert.True(double.IsNaN(y[0]));
    }

    [Fact]
    public void FloatingFormatsAreNotClipped()
    {
        var bytes = new byte[8];
        SampleConvert.Encode<float>([3.5f, -7f], SampleFormat.Float32, bytes);
        var y = new float[2];
        SampleConvert.Decode<float>(bytes, SampleFormat.Float32, y);
        Assert.Equal([3.5f, -7f], y);
        SampleConvert.Decode<float>([0x40, 0x60, 0, 0, 0xC0, 0xE0, 0, 0], SampleFormat.Float32, y, bigEndian: true);
        Assert.Equal([3.5f, -7f], y);
    }

    [Fact]
    public void ShortDestinationsAndPartialSamplesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => SampleConvert.ToInt16<float>(new float[3], new short[2]));
        Assert.Throws<ArgumentException>(() => SampleConvert.Decode<float>(new byte[5], SampleFormat.Int24, new float[2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => SampleConvert.EncodeIntegers([32768], SampleFormat.Int16, new byte[2]));
        Assert.Throws<ArgumentException>(() => SampleConvert.DecodeIntegers(new byte[4], SampleFormat.Float32, new int[1]));
    }

    [Fact]
    public void ConversionDoesNotAllocate()
    {
        var x = new float[1000];
        var shorts = new short[1000];
        var bytes = new byte[3000];
        for (int warm = 0; warm < 3; warm++)
        {
            Run();
        }

        Assert.Equal(0, Allocated.Bytes(Run));

        void Run()
        {
            SampleConvert.ToInt16<float>(x, shorts);
            SampleConvert.FromInt16<float>(shorts, x);
            SampleConvert.Encode<float>(x, SampleFormat.Int24, bytes);
            SampleConvert.Decode<float>(bytes, SampleFormat.Int24, x);
        }
    }
}
