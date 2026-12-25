using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class MultirateTests
{
    [Fact]
    public void DownsampleKeepsEveryMthSample()
    {
        // x[2k] of (1, 2, 3, 4, 5) is (1, 3, 5); length floor((5-1)/2) + 1 = 3
        Assert.Equal(Sequence.Of(1, 3, 5), Multirate.Downsample(Sequence.Of(1, 2, 3, 4, 5), 2));
        Assert.Equal(Sequence.Of(1, 4), Multirate.Downsample(Sequence.Of(1, 2, 3, 4), 3));
        Assert.Equal(Sequence.Of(1, 2), Multirate.Downsample(Sequence.Of(1, 2), 1));
    }

    [Fact]
    public void UpsampleInsertsZeros()
    {
        // length 2 * 2 = 4: (1, 0, 2, 0)
        Assert.Equal(Sequence.Of(1, 0, 2, 0), Multirate.Upsample(Sequence.Of(1, 2), 2));
        Assert.Equal(Sequence.Of(1, 0, 0, 2, 0, 0), Multirate.Upsample(Sequence.Of(1, 2), 3));
    }

    [Fact]
    public void DecimateWithMovingAverageAntiAlias()
    {
        // moving average of length 2 on (1, 2, 3, 4, 5, 6): y = (1/2, 3/2, 5/2, 7/2, 9/2, 11/2); keep y[0], y[2], y[4]
        Assert.Equal(Sequence.Of(0.5, 2.5, 4.5), Multirate.Decimate(Sequence.Of(1, 2, 3, 4, 5, 6), 2));
    }

    [Fact]
    public void DecimateWithExplicitFilter()
    {
        // the first difference filter 1 - z^-1 on (1, 4, 9, 16): y = (1, 3, 5, 7); keep y[0], y[3] -> (1, 7)
        var diff = DigitalFilter.Fir(1, -1);
        Assert.Equal(Sequence.Of(1, 7), Multirate.Decimate(Sequence.Of(1, 4, 9, 16), 3, diff));
    }

    [Fact]
    public void InterpolateHoldsValuesWithUnitGainCompensation()
    {
        // zero-stuffed (1, 0, 2, 0) through the default filter (1/2, 1/2), times the gain 2: (1, 1, 2, 2)
        Assert.Equal(Sequence.Of(1, 1, 2, 2), Multirate.Interpolate(Sequence.Of(1, 2), 2));
        // factor 3: the moving average of length 3 with gain 3 holds a constant input: (3, 3) -> (3, 3, 3, 3, 3, 3)
        Assert.Equal(Sequence.Of(3, 3, 3, 3, 3, 3), Multirate.Interpolate(Sequence.Of(3, 3), 3));
    }

    [Fact]
    public void ResampleCompensatesTheDelayOfSymmetricTaps()
    {
        // taps (1/4, 1/2, 1/4) and L = 2 give y[m] = x_up[m]/2 + x_up[m+1] + x_up[m-1]/2 ... centred at m: linear interpolation;
        // past the last sample the missing neighbour counts as zero
        var x = Sequence.Of(1, 2, 3, 4);
        var taps = Sequence.Of(0.25, 0.5, 0.25);
        Assert.Equal(Sequence.Of(1, 1.5, 2, 2.5, 3, 3.5, 4), Multirate.Resample(x, 2, 1, taps, compensateDelay: true));
        Assert.Equal(Sequence.Of(1, 2, 3, 4), Multirate.Resample(x, 2, 2, taps, compensateDelay: true));
        // centred three-point average at rate 1: (0+1+2, 1+2+3, 2+3+0) / 4 weighted (1, 2, 1)
        Assert.Equal(Sequence.Of(1, 2, 2), Multirate.Resample(Sequence.Of(1, 2, 3), 1, 1, taps, compensateDelay: true));
    }

    [Fact]
    public void DecimateCanCompensateTheDelay()
    {
        var x = Sequence.Of(1, 2, 3, 4, 5, 6);
        // M = 3: centred averages (0+1+2)/3 = 1 and (3+4+5)/3 = 4
        Assert.Equal(Sequence.Of(1, 4), Multirate.Decimate(x, 3, compensateDelay: true));
        // M = 2: taps (1/4, 1/2, 1/4): (2*1+2)/4 = 1, (2+2*3+4)/4 = 3, (4+2*5+6)/4 = 5
        Assert.Equal(Sequence.Of(1, 3, 5), Multirate.Decimate(x, 2, compensateDelay: true));
        // explicit taps (-1, 3, -1): y[0] = 3*1 - 2 = 1, y[1] = -x[2] + 3 x[3] - x[4] at index 3 = -3 + 12 - 5 = 4
        Assert.Equal(Sequence.Of(1, 4), Multirate.Decimate(x, 3, DigitalFilter.Fir(-1, 3, -1), compensateDelay: true));
    }

    [Fact]
    public void InterpolateCanCompensateTheDelay()
    {
        // linear interpolation between 3 and 6 in thirds, then towards the zero after the end
        Assert.Equal(Sequence.Of(3, 4, 5, 6, 4, 2), Multirate.Interpolate(Sequence.Of(3, 6), 3, compensateDelay: true));
        Assert.Equal(Sequence.Of(7, 0), Multirate.Interpolate(Sequence.Of(7), 2, DigitalFilter.Fir(Rational.Half), compensateDelay: true));
        var iir = DigitalFilter.Of([1], [2, -1]);
        Assert.Throws<ArgumentException>(() => Multirate.Interpolate(Sequence.Of(1), 2, iir, compensateDelay: true));
        Assert.Throws<ArgumentException>(() => Multirate.Decimate(Sequence.Of(1), 2, DigitalFilter.MovingAverage(2), compensateDelay: true));
    }

    [Fact]
    public void DelayCompensationAcceptsSymmetricTapsWithZeroEnds()
    {
        // (0, 1, 0) is a delay by one sample, which the compensation removes again
        var taps = DigitalFilter.Fir(0, 1, 0);
        Assert.Equal(Sequence.Of(1, 2, 3), Multirate.Interpolate(Sequence.Of(1, 2, 3), 1, taps, compensateDelay: true));
        Assert.Equal(Sequence.Of(1, 3), Multirate.Decimate(Sequence.Of(1, 2, 3, 4), 2, taps, compensateDelay: true));
    }

    [Fact]
    public void DelayCompensationNeedsSymmetricOddTaps()
    {
        var x = Sequence.Of(1, 2);
        Assert.Throws<ArgumentException>(() => Multirate.Resample(x, 1, 1, Sequence.Of(0.5, 0.5), compensateDelay: true));
        Assert.Throws<ArgumentException>(() => Multirate.Resample(x, 1, 1, Sequence.Of(1, 2, 3), compensateDelay: true));
    }

    [Fact]
    public void ResampleUpByTwoWithAverageTaps()
    {
        // upsampled (1,0,2,0,3,0,4), taps (1/2, 1/2), gain 2: y[m] = xu[m] + xu[m-1] = (1, 1, 2, 2, 3, 3, 4), length 3*2 + 1 = 7
        Assert.Equal(Sequence.Of(1, 1, 2, 2, 3, 3, 4), Multirate.Resample(Sequence.Of(1, 2, 3, 4), 2, 1, Sequence.Of(0.5, 0.5)));
    }

    [Fact]
    public void ResampleDownByTwoKeepsFilteredEvenSamples()
    {
        // y = (x[n] + x[n-1])/2 on (1,2,3,4,5) = (1/2, 3/2, 5/2, 7/2, 9/2); keep m = 0, 2, 4 -> (1/2, 5/2, 9/2)
        Assert.Equal(Sequence.Of(0.5, 2.5, 4.5), Multirate.Resample(Sequence.Of(1, 2, 3, 4, 5), 1, 2, Sequence.Of(0.5, 0.5)));
    }

    [Fact]
    public void InvalidFactorsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Multirate.Downsample(Sequence.Of(1), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Multirate.Upsample(Sequence.Of(1), 1025));
        Assert.Throws<ArgumentOutOfRangeException>(() => Multirate.Resample(Sequence.Of(1), 0, 1, Sequence.Of(1)));
        Assert.Throws<ArgumentException>(() => Multirate.Resample(Sequence.Of(1, 2), 1, 1, Sequence.Of()));
    }

    [Fact]
    public void PolyphaseResamplerMatchesTheDefinition()
    {
        // the definition: stuff L - 1 zeros into x and sum every tap, y[m] = L sum_j h[j] x_up[m M + D - j]
        var random = new Random(5);
        for (int trial = 0; trial < 400; trial++)
        {
            int up = random.Next(1, 6), down = random.Next(1, 6), half = random.Next(0, 9);
            bool compensate = random.Next(2) == 0;
            var x = Sequence.From(Enumerable.Range(0, random.Next(1, 9)).Select(_ => new Rational(random.Next(-3, 4), 1 + random.Next(3))).ToArray());
            var h = Enumerable.Range(0, 2 * half + 1).Select(_ => new Rational(random.Next(-3, 4), 4)).ToArray();
            for (int j = 0; compensate && j < half; j++)
            {
                h[h.Length - 1 - j] = h[j];
            }

            int delay = compensate ? half : 0;
            var expected = new Rational[(x.Length - 1) * up / down + 1];
            for (int m = 0; m < expected.Length; m++)
            {
                for (int j = 0; j < h.Length; j++)
                {
                    int n = m * down + delay - j;
                    if (n >= 0 && n % up == 0)
                    {
                        expected[m] += up * h[j] * x[n / up];
                    }
                }
            }

            Assert.Equal(Sequence.From(expected), Multirate.Resample(x, up, down, Sequence.From(h), compensate));
        }
    }

    [Fact]
    public void ResamplerBoundCountsOnlyTheProductsWithSamples()
    {
        // 100 samples, L = 64, 1024 taps: 6337 outputs times 1024 taps is above 2^20, but each sample meets
        // at most 1024 outputs, so there are at most 102400 products
        var ones = Sequence.Step(100);
        var taps = Sequence.From(Enumerable.Repeat(new Rational(1, 1024), 1024).ToArray());
        var y = Multirate.Resample(ones, 64, 1, taps);
        Assert.Equal(99 * 64 + 1, y.Length);
        // from m = 1023 on, 16 taps meet a sample: y = 64 * 16 / 1024 = 1
        Assert.Equal(Rational.One, y[2000]);
        // 3000 nonzero samples times 512 taps is above 2^20 products; zeros cost nothing
        var dense = Sequence.From(Enumerable.Repeat(Rational.One, 3000).ToArray());
        var half = Sequence.From(Enumerable.Repeat(Rational.One, 512).ToArray());
        Assert.Throws<ArgumentException>(() => Multirate.Resample(dense, 1, 1, half));
        Assert.Equal(3000, Multirate.Resample(Sequence.From(new Rational[3000]), 1, 1, half).Length);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(66)]
    [InlineData(100)]
    [InlineData(1024)]
    public void AntiAliasTapsAreSymmetricWithExactBranchSums(int factor)
    {
        var h = Multirate.AntiAliasFilter(factor);
        Assert.Equal(Math.Min(8 * factor + 1, 4095), h.Length);
        for (int j = 0; j < h.Length / 2; j++)
        {
            Assert.Equal(h[j], h[h.Length - 1 - j]);
        }

        // M branches of sum 1/M each, hence DC gain 1; the branch of the centre tap (the middle) has that tap only
        for (int r = 0; r < factor; r++)
        {
            var sum = Rational.Zero;
            for (int j = r; j < h.Length; j += factor)
            {
                sum += h[j];
            }

            Assert.Equal(new Rational(1, factor), sum);
        }

        Assert.Equal(new Rational(1, factor), h[h.Length / 2]);
        Assert.Equal(Rational.Zero, h[h.Length / 2 + factor]);
    }

    [Fact]
    public void AntiAliasFilterSuppressesAboveTheNewNyquistFrequency()
    {
        // for M = 100 the transition runs from 0.3/M to 0.7/M: passband near 1, stopband below the Hamming ripple of about 0.002
        var h = Multirate.AntiAliasFilter(100);
        Assert.True(Rational.Abs(FirDesign.Gain(h, new Rational(1, 1000), 10) - 1) < new Rational(1, 100));
        Assert.True(FirDesign.Gain(h, new Rational(3, 400), 10) < new Rational(1, 100));
        Assert.True(FirDesign.Gain(h, new Rational(3, 200), 10) < new Rational(1, 100));
        // the moving average of 65 taps still passes a third at 3/(4 * 100): sin(65 pi f) / (65 sin(pi f)) = 0.65
        var average = Sequence.From(Enumerable.Repeat(new Rational(1, 65), 65).ToArray());
        Assert.True(FirDesign.Gain(average, new Rational(3, 400), 10) > new Rational(1, 3));
    }

    [Fact]
    public void DefaultFilterAboveSixtyFiveHoldsConstantsAndKeepsSamples()
    {
        // interpolation by 66: 8 * 66 + 1 = 529 taps, delay 264; the samples reappear exactly, constants are held exactly
        var x = Sequence.Of(5, -2, 7, 1, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3);
        var y = Multirate.Interpolate(x, 66);
        Assert.Equal(14 * 66, y.Length);
        for (int n = 0; n < 10; n++)
        {
            Assert.Equal(x[n], y[n * 66 + 264]);
        }

        // outputs from the input times 4 + 8 = 12 on see only the constant tail within their 9 samples
        for (int m = 12 * 66; m < y.Length; m++)
        {
            Assert.Equal(3, y[m]);
        }

        // decimation: once all 529 taps are inside the input (k * 66 >= 528), the DC gain 1 gives the constant
        var z = Multirate.Decimate(Sequence.From(Enumerable.Repeat(new Rational(4), 66 * 12).ToArray()), 66);
        Assert.Equal(12, z.Length);
        Assert.Equal(4, z[8]);
        Assert.Equal(4, z[11]);
    }

    [Fact]
    public void DefaultFilterUpToSixtyFiveIsStillTheMovingAverage()
    {
        var x = Sequence.From(Enumerable.Range(1, 200).Select(n => new Rational(n)).ToArray());
        var filter = DigitalFilter.MovingAverage(65);
        Assert.Equal(Multirate.Downsample(filter.Apply(x), 65), Multirate.Decimate(x, 65));
        Assert.Equal(new Rational(65) * filter.Apply(Multirate.Upsample(Sequence.Of(1, 2), 65)), Multirate.Interpolate(Sequence.Of(1, 2), 65));
    }
}
