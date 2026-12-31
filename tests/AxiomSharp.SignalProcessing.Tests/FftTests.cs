using System.Numerics;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

/// <summary>The fast transform against the defining sum, for every kind of length.</summary>
public class FftTests
{
    public static TheoryData<int> Lengths => [.. Enumerable.Range(1, 40), 63, 64, 100, 127, 128, 250, 256, 510, 512];

    private static double[] Noise(int n, int seed)
    {
        var random = new Random(seed);
        return [.. Enumerable.Range(0, n).Select(_ => 2 * random.NextDouble() - 1)];
    }

    // the defining sum; k t is reduced modulo n so that the angles stay small and accurate
    private static Complex[] Sum(Complex[] x) => [.. Enumerable.Range(0, x.Length).Select(k =>
        x.Select((v, t) => v * Complex.FromPolarCoordinates(1, -2 * Math.PI * ((long)k * t % x.Length) / x.Length))
            .Aggregate(Complex.Zero, (a, b) => a + b))];

    private static void Close(Complex[] expected, Complex[] actual, double tolerance)
    {
        Assert.Equal(expected.Length, actual.Length);
        Assert.All(expected.Zip(actual), p => Assert.True((p.First - p.Second).Magnitude <= tolerance, $"{p.First} and {p.Second}"));
    }

    [Theory]
    [MemberData(nameof(Lengths))]
    public void RealAndComplexInputMatchTheDefiningSum(int n)
    {
        double[] re = Noise(n, n), im = Noise(n, n + 1000);
        Complex[] real = [.. re.Select(v => new Complex(v, 0))], complex = [.. re.Zip(im, (a, b) => new Complex(a, b))];
        // the values are at most n in size
        Close(Sum(real), Fft.Transform(re), 1e-13 * n);
        Close(Sum(complex), Fft.Transform(complex), 2e-13 * n);
        Close(complex, Fft.Inverse(Fft.Transform(complex)), 1e-13);
    }

    [Theory]
    [InlineData(65536)]
    [InlineData(48000)]
    [InlineData(44101)]
    public void LongRealInputKeepsItsEnergyAndSymmetry(int n)
    {
        var x = Noise(n, 7);
        var spectrum = Fft.Transform(x);
        // Parseval: the sum of |X|^2 is n times the sum of x^2
        double energy = x.Sum(v => v * v);
        Assert.Equal(1, spectrum.Sum(c => c.Real * c.Real + c.Imaginary * c.Imaginary) / (n * energy), 1e-12);
        Assert.All(Enumerable.Range(1, n - 1), k => Assert.True((spectrum[k] - Complex.Conjugate(spectrum[n - k])).Magnitude < 1e-8));
    }

    [Fact]
    public void LengthsBeyondTheLimitAreRefused()
    {
        Assert.Throws<ArgumentException>(() => Fft.Transform(ReadOnlySpan<double>.Empty));
        // even, but not a power of two and above 2^18: refused although half of it would be allowed
        Assert.Throws<ArgumentException>(() => Fft.Transform(new double[Fft.MaxArbitraryLength + 2]));
    }
}
