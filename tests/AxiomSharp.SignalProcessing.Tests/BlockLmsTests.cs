using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class BlockLmsTests
{
    private static Sequence Signal(int length, int step, int modulus)
        => Sequence.From(Enumerable.Range(0, length).Select(n => new Rational(n * step % modulus - modulus / 2, modulus)));

    // the definition, sample by sample: fixed weights over a block, then one update with the summed gradient
    private static (Rational[] W, Rational[] Y) Direct(Sequence x, Sequence d, int taps, int block, Rational mu)
    {
        var w = new Rational[taps];
        var gradient = new Rational[taps];
        var y = new Rational[x.Length];
        for (int n = 0; n < x.Length; n++)
        {
            for (int i = 0; i < taps && i <= n; i++)
            {
                y[n] += w[i] * x[n - i];
            }

            for (int i = 0; i < taps && i <= n; i++)
            {
                gradient[i] += (d[n] - y[n]) * x[n - i];
            }

            if ((n + 1) % block == 0 || n == x.Length - 1)
            {
                for (int i = 0; i < taps; i++)
                {
                    w[i] += mu * gradient[i];
                    gradient[i] = 0;
                }
            }
        }

        return (w, y);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 4)]
    [InlineData(5, 3)]   // a block shorter than the filter
    [InlineData(4, 64)]  // one block, longer than the signal
    public void ExactBlockLmsEqualsTheDirectLoop(int taps, int block)
    {
        var x = Signal(23, 5, 11);
        var d = Signal(23, 3, 7);
        var mu = new Rational(1, 8);
        var (w, y) = Direct(x, d, taps, block, mu);
        var result = AdaptiveFilter.BlockLms(x, d, taps, block, mu);
        Assert.Equal(w, result.Weights.Values.ToArray());
        Assert.Equal(y, result.Output.Values.ToArray());
        Assert.Equal(y.Select((v, n) => d[n] - v), result.Error.Values.ToArray());
    }

    [Fact]
    public void BlocksOfOneSampleAreLms()
    {
        var x = Signal(20, 5, 11);
        var d = Signal(20, 3, 7);
        var lms = AdaptiveFilter.Lms(x, d, 3, new Rational(1, 4));
        var block = AdaptiveFilter.BlockLms(x, d, 3, 1, new Rational(1, 4));
        Assert.Equal(lms.Weights.Values.ToArray(), block.Weights.Values.ToArray());
        Assert.Equal(lms.Output.Values.ToArray(), block.Output.Values.ToArray());
    }

    [Theory]
    [InlineData(1, 8)]   // mu tr R <= 2: the error bound grows linearly
    [InlineData(1, 1)]   // beyond it: geometric growth of the bound
    public void DigitsStayWithinTheBound(int numerator, int denominator)
    {
        var x = Signal(48, 5, 11);
        var d = Signal(48, 3, 7);
        var mu = new Rational(numerator, denominator);
        var (w, y) = Direct(x, d, 4, 8, mu);
        var result = AdaptiveFilter.BlockLms(x, d, 4, 8, mu, digits: 12);
        var tolerance = Rational.Pow(10, -12);
        Assert.All(w.Zip(result.Weights.Values.ToArray()), p => Assert.True(Rational.Abs(p.First - p.Second) <= tolerance));
        Assert.All(y.Zip(result.Output.Values.ToArray()), p => Assert.True(Rational.Abs(p.First - p.Second) <= tolerance));
    }

    [Fact]
    public void DigitsAcceptLongSignalsAndFindTheSystem()
    {
        // d = x filtered by (1/2, -1/4), no noise: the weights converge to that system
        var x = Signal(4000, 37, 101);
        var d = Sequence.From(Enumerable.Range(0, x.Length).Select(n => x[n] / 2 - (n > 0 ? x[n - 1] / 4 : Rational.Zero)));
        Assert.Throws<ArgumentException>(() => AdaptiveFilter.BlockLms(x, d, 2, 8, new Rational(1, 4)));
        var result = AdaptiveFilter.BlockLms(x, d, 2, 8, new Rational(1, 4), digits: 20);
        Assert.True(Rational.Abs(result.Weights[0] - new Rational(1, 2)) < Rational.Pow(10, -9));
        Assert.True(Rational.Abs(result.Weights[1] + new Rational(1, 4)) < Rational.Pow(10, -9));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 3)]
    [InlineData(7, 32)]
    public void TheFrequencyDomainFormAgreesWithTheExactOne(int taps, int block)
    {
        var x = Signal(90, 5, 11);
        var d = Signal(90, 3, 7);
        var exact = AdaptiveFilter.BlockLms(x, d, taps, block, new Rational(1, 16), digits: 20);
        var fast = AdaptiveFilter.BlockLms(x.Values.ToArray().Select(v => v.ToDouble()).ToArray(),
            d.Values.ToArray().Select(v => v.ToDouble()).ToArray(), taps, block, 1.0 / 16);
        for (int i = 0; i < taps; i++)
        {
            Assert.Equal(exact.Weights[i].ToDouble(), fast.Weights[i], 10);
        }

        for (int n = 0; n < x.Length; n++)
        {
            Assert.Equal(exact.Output[n].ToDouble(), fast.Output[n], 10);
        }
    }

    [Fact]
    public void ArgumentsAreChecked()
    {
        var x = Sequence.Of(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.BlockLms(x, x, 1, 0, Rational.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.BlockLms(x, x, 1, 2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.BlockLms(x, x, 1, 2, Rational.One, digits: 0));
        var large = Sequence.From(Enumerable.Repeat(new Rational(1000), 2000));
        Assert.Throws<ArgumentException>(() => AdaptiveFilter.BlockLms(large, large, 1, 1, Rational.One, digits: 5));
    }
}
