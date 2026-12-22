using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class BiorthogonalWaveletTests
{
    private static Rational R(int n) => new(n);

    [Fact]
    public void Cdf53OfConstantHasZeroDetailsAndKeepsTheConstant()
    {
        // constant 2, N = 8: every predict term is 2 - (2 + 2)/2 = 0, and every update is 2 + 0
        var x = Enumerable.Repeat(R(2), 8).ToArray();
        var (s, d) = BiorthogonalWavelets.Cdf53Forward(x);
        Assert.All(d, v => Assert.True(v.IsZero));
        Assert.All(s, v => Assert.Equal(R(2), v));
    }

    [Fact]
    public void Cdf53OfLinearRampHasZeroDetailsExceptAtTheWrap()
    {
        // x_n = n, N = 8: for k = 0..2, d_k = (2k+1) - (2k + (2k+2))/2 = 0; at k = 3 the neighbour wraps to x_0 = 0,
        // so d_3 = 7 - (6 + 0)/2 = 4. The approximation is the even samples plus the mean of the neighbouring details.
        var x = Enumerable.Range(0, 8).Select(i => R(i)).ToArray();
        var (s, d) = BiorthogonalWavelets.Cdf53Forward(x);
        Assert.Equal(new[] { R(0), R(0), R(0), R(4) }, d);
        // s_k = 2k + (d_{k-1} + d_k)/4: s_0 = 0 + (4 + 0)/4 = 1, s_1 = 2, s_2 = 4, s_3 = 6 + (0 + 4)/4 = 7
        Assert.Equal(new[] { R(1), R(2), R(4), R(7) }, s);
    }

    [Fact]
    public void Cdf53OfQuadraticHasConstantDetailAwayFromTheWrap()
    {
        // x_n = n^2, N = 8: d_k = (2k+1)^2 - ((2k)^2 + (2k+2)^2)/2 = -1 for k = 0..2
        var x = Enumerable.Range(0, 8).Select(i => R(i * i)).ToArray();
        var (_, d) = BiorthogonalWavelets.Cdf53Forward(x);
        Assert.Equal(R(-1), d[0]);
        Assert.Equal(R(-1), d[1]);
        Assert.Equal(R(-1), d[2]);
    }

    [Fact]
    public void Cdf53RoundTripIsExactForRationalSignals()
    {
        var x = Enumerable.Range(1, 12).Select(i => new Rational(7 * i * i - 3 * i + 5, i + 2)).ToArray();
        var (s, d) = BiorthogonalWavelets.Cdf53Forward(x);
        Assert.Equal(x, BiorthogonalWavelets.Cdf53Inverse(s, d));
    }

    [Fact]
    public void Cdf53ValidatesLengths()
    {
        Assert.Throws<ArgumentException>(() => BiorthogonalWavelets.Cdf53Forward(new Rational[3]));
        Assert.Throws<ArgumentException>(() => BiorthogonalWavelets.Cdf53Forward(ReadOnlySpan<Rational>.Empty));
        Assert.Throws<ArgumentException>(() => BiorthogonalWavelets.Cdf53Inverse(new Rational[2], new Rational[3]));
    }
}
