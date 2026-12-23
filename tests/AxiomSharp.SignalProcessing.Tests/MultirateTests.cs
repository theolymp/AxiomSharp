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
}
