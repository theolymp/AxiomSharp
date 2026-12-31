using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;
using AxiomSharp.TestSupport;

namespace AxiomSharp.SignalProcessing.Tests;

public class FftConvolverTests
{
    [Theory]
    [InlineData(1, 2, 7)]
    [InlineData(5, 4, 1)]
    [InlineData(300, 64, 1000)]
    [InlineData(777, 256, 100)]
    public void EqualsDirectConvolution(int taps, int partition, int length)
    {
        var h = SignalGenerator.WhiteNoise<double>(taps, 1);
        var x = SignalGenerator.WhiteNoise<double>(length, 2);
        var y = new FftConvolver<double>(h, partition).Run<double>(x);
        var direct = Signal.Convolve(x, h);
        Assert.Equal(direct.Length, y.Length);
        for (int n = 0; n < y.Length; n++)
        {
            Assert.Equal(direct[n], y[n], 1e-10);
        }
    }

    [Fact]
    public void BlockSizesDoNotChangeTheResult()
    {
        var h = SignalGenerator.WhiteNoise<float>(100, 1);
        var x = SignalGenerator.WhiteNoise<float>(5000, 2);
        var convolver = new FftConvolver<float>(h, 32);
        var whole = convolver.Run<float>(x);
        var random = new Random(3);
        var pieces = new List<float>();
        var block = new float[6000];
        convolver.Reset();
        for (int at = 0; at < x.Length;)
        {
            int size = Math.Min(x.Length - at, random.Next(100));
            int expected = convolver.OutputCount(size);
            Assert.Equal(expected, convolver.Process(x.AsSpan(at, size), block));
            pieces.AddRange(block.AsSpan(0, expected));
            at += size;
        }

        Assert.Equal(131, convolver.FlushCount);
        pieces.AddRange(block.AsSpan(0, convolver.Flush(block)));
        Assert.Equal(whole, pieces);
        Assert.Equal(0, convolver.FlushCount);
    }

    [Fact]
    public void ExactSequencesAndLimits()
    {
        var y = FftConvolver<double>.Of(Sequence.Of(1, 1), 4).Run<double>([1, 2, 3]);
        Assert.Equal(4, y.Length);
        Assert.Equal(5, y[2], 1e-14);
        var convolver = new FftConvolver<double>([1.0, 0.5], 8);
        Assert.Equal((2, 8), (convolver.Length, convolver.Partition));
        Assert.Empty(convolver.Run<double>([]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FftConvolver<double>([1.0], 3));
        Assert.Throws<ArgumentException>(() => new FftConvolver<double>([]));
        Assert.Throws<ArgumentException>(() => new FftConvolver<double>([double.NaN]));
        Assert.Throws<ArgumentException>(() => convolver.Process(new double[20], new double[3]));

        var input = new double[64];
        var output = new double[64];
        convolver.Process(input, output);
        Assert.Equal(0, Allocated.Bytes(() => convolver.Process(input, output)));
    }
}
