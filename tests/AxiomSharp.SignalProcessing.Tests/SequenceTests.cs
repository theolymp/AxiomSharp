using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class SequenceTests
{
    [Fact]
    public void ConvolutionIsTheProductOfPolynomialsInTheDelay()
    {
        // c0 = 0, c1 = 1*1 = 1, c2 = 1*0.5 + 2*1 = 2.5, c3 = 2*0.5 + 3*1 = 4, c4 = 3*0.5 = 1.5
        var x = Sequence.Of(1, 2, 3);
        var y = Sequence.Of(0, 1, 0.5);
        Assert.Equal(Sequence.Of(0, 1, 2.5, 4, 1.5), x * y);
        Assert.Equal((x.ToPolynomial() * y.ToPolynomial()).Coefficients.ToArray(), (x * y).ToPolynomial().Coefficients.ToArray());
        Assert.Equal(x, Sequence.FromPolynomial(x.ToPolynomial()));
    }

    [Fact]
    public void NumericConvolutionMatchesTheExactOne()
    {
        double[] r = Signal.Convolve([1, 2, 3], [0, 1, 0.5]);
        Assert.Equal([0, 1, 2.5, 4, 1.5], r);
    }

    [Fact]
    public void CorrelationPeaksAtZeroLagForTheAutocorrelation()
    {
        // r[l] = sum x[n+l] x[n]: lags -2..2 of (1,2,3) are 3, 8, 14, 8, 3
        var r = Sequence.Of(1, 2, 3).AutoCorrelate();
        Assert.Equal(Sequence.Of(3, 8, 14, 8, 3), r);
        Assert.Equal(Sequence.Of(1, 2, 3).Energy, r[2]);
        Assert.Equal([3, 8, 14, 8, 3], Signal.Correlate([1, 2, 3], [1, 2, 3]));
    }

    [Fact]
    public void MovingAverageDifferenceAndCumulate()
    {
        var x = Sequence.Of(2, 4, 6, 8);
        // y[n] = (x[n] + x[n-1]) / 2 with x[-1] = 0
        Assert.Equal(Sequence.Of(1, 3, 5, 7), x.MovingAverage(2));
        Assert.Equal(Sequence.Of(2, 2, 2, 2), x.Difference());
        Assert.Equal(x, x.Difference().Cumulate());
        Assert.Equal(Sequence.Of(2, 0, 0, 0), x.Difference(2));
        Assert.Equal([1, 3, 5, 7], Signal.MovingAverage([2, 4, 6, 8], 2));
    }

    [Fact]
    public void ZTransformOfAFiniteSequence()
    {
        var z = Expression.Variable("z");
        var xz = Sequence.Of(1, 2, 3).ZTransform(z);
        // X(2) = 1 + 2/2 + 3/4 = 11/4
        Assert.Equal(new Rational(11, 4), xz.Evaluate(new Dictionary<string, Rational> { ["z"] = 2 }));
    }

    [Fact]
    public void LimitsAreEnforced()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Sequence.Impulse(Sequence.MaxLength + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sequence.Of(1).MovingAverage(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sequence.Of(1).Difference(65));
    }
}
