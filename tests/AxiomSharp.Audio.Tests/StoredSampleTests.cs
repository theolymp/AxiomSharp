using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Audio.Tests;

// The numbers were recorded from ToneGenerator and ConvolutionReverb before their kernels moved to SignalProcessing.
// Waves made of plain arithmetic are compared bit by bit; those that call the sine or cosine of the platform with a tolerance.
public class StoredSampleTests
{
    private static readonly Rational Fs = 48000;

    private static readonly Rational Big = new(BigInteger.Parse("100000000000000000000001"), BigInteger.Parse("100000000000000000000"));

    private static string Hash(ReadOnlySpan<double> x) => Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(x)))[..32];

    private static void Stored(ReadOnlySpan<double> x, double sum, double second, double eighth, double last, double tolerance = 1e-12)
    {
        double total = 0;
        foreach (var v in x)
        {
            total += v;
        }

        Assert.Equal(sum, total, 1000 * tolerance);
        Assert.Equal(second, x[1], tolerance);
        Assert.Equal(eighth, x[7], tolerance);
        Assert.Equal(last, x[^1], tolerance);
    }

    [Fact]
    public void ArithmeticWavesAreBitIdentical()
    {
        Assert.Equal("59DFA1B598A25A0AE5755126C8032CAC", Hash(ToneGenerator.Sawtooth(Fs, 4096, 5000, 0.7)[0]));
        Assert.Equal("E94A55C147637587296E2D940A1865F7", Hash(ToneGenerator.Sawtooth(Fs, 4096, Big, 0.7)[0]));
        Assert.Equal("8DF6D3B37C96E734106176B8E711E09F", Hash(ToneGenerator.Square(Fs, 4096, 5000, 0.9)[0]));
        Assert.Equal("6608D462547E404CA28E4AA875427851", Hash(ToneGenerator.WhiteNoise(Fs, 4096, 42, 0.5)[0]));
    }

    [Fact]
    public void SinesSweepsAndPinkNoiseKeepTheirValues()
    {
        Stored(ToneGenerator.Sine(Fs, 4096, 997, 0.5, 0.3)[0], 0.8480422373388208, 0.20866579487858247, 0.46843147993493955, 0.3047353008229046);
        Stored(ToneGenerator.Sine(Fs, 4096, Big, 0.5)[0], 5.50488803215338, 0.06526309611002579, 0.3966766701456175, 0.46193976625564337);
        Stored(ToneGenerator.LinearSweep(Fs, 4096, 100, 5000, 0.5)[0], 27.292123437751847, 0.0065839428796510115, 0.04766069557117284, 0.013049339061106372);
        Stored(ToneGenerator.ExponentialSweep(Fs, 4096, 100, 5000, 0.5)[0], 37.42980320137989, 0.006547924017201728, 0.0459036548425397, -0.49111215447369744);
        Stored(ToneGenerator.ExponentialSweep(Fs, 4096, 100, 100, 0.5)[0], 75.61057152479367, 0.00654479778567222, 0.04575080933170119, -0.09754516100806418);
        Stored(ToneGenerator.PinkNoise(Fs, 4096, 3, 0.5)[0], -496.0336951299196, 0.04235897048103704, 0.05832901312551955, 0.1001890369390206, 1e-11);
    }

    [Theory]
    [InlineData(2, -53.65075917774574, -0.3934883402489341, 2.7577336589492587)]
    [InlineData(64, -81.6085031597722, 0, -2.7474255880028258)]
    [InlineData(256, -111.62966710417359, 0, 7.7992738694805315)]
    public void ConvolutionReverbKeepsItsValues(int partition, double sum, double eighth, double last)
    {
        var h = ToneGenerator.WhiteNoise(Fs, 300, 5)[0].ToArray();
        var x = ToneGenerator.WhiteNoise(Fs, 2000, 9)[0].ToArray();
        var reverb = new ConvolutionReverb<double>(Fs, h, partition);
        var y = new double[x.Length];
        for (int at = 0; at < x.Length; at += 137)
        {
            int n = Math.Min(137, x.Length - at);
            reverb.Process(x.AsSpan(at, n), y.AsSpan(at, n));
        }

        Stored(y, sum, 0, eighth, last, 1e-11);
    }
}
