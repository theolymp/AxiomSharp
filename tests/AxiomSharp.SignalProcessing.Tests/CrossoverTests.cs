using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.SignalProcessing.Tests;

public class CrossoverTests
{
    private static CrossoverNetwork Create(bool linkwitzRiley, int order) =>
        linkwitzRiley ? CrossoverNetwork.LinkwitzRiley(order, 2000) : CrossoverNetwork.Butterworth(order, 2000);

    [Theory]
    [InlineData(true, 2)]
    [InlineData(true, 4)]
    [InlineData(true, 8)]
    [InlineData(false, 1)]
    [InlineData(false, 3)]
    [InlineData(false, 5)]
    [InlineData(false, 7)]
    public void SumIsAllPassProvenAndNumerically(bool linkwitzRiley, int order)
    {
        var crossover = Create(linkwitzRiley, order);
        Assert.True(crossover.IsSumAllPass());
        // odd Butterworth orders work with both polarities, Linkwitz-Riley with one only
        Assert.Equal(!linkwitzRiley, crossover.IsSumAllPass(!crossover.HighPassInverted));
        var (low, high) = crossover.Digital(48000, 40);
        var sum = low + high;
        foreach (var f in new[] { 100, 1500, 2000, 3000, 15000 })
        {
            var h = sum.ResponseAt(2 * RationalMath.Pi(50) * f / 48000, 30);
            Assert.Equal(1.0, (h.Re * h.Re + h.Im * h.Im).ToDouble(), 1e-12);
        }

        // at f0 each way of a Linkwitz-Riley crossover is 1/2, of a Butterworth crossover 1/sqrt 2
        var at = low.ResponseAt(2 * RationalMath.Pi(50) / 24, 30);
        Assert.Equal(linkwitzRiley ? 0.25 : 0.5, (at.Re * at.Re + at.Im * at.Im).ToDouble(), 1e-12);
    }

    [Fact]
    public void ExactSectionsAgreeWithTheRoundedFilter()
    {
        var crossover = CrossoverNetwork.LinkwitzRiley(2, 1000);
        var (_, high) = crossover.Digital(48000);
        var (_, rounded) = crossover.Digital(48000, 30);
        var exact = high.ToFilter(30);
        for (int i = 0; i <= 2; i++)
        {
            Assert.True(Rational.Abs(exact.Numerator[i] - rounded.Numerator[i]) < Rational.Pow(10, -25));
        }

        Assert.True(rounded.Numerator[0].IsNegative); // inverted high-pass of order 2
    }

    [Fact]
    public void AnalogSumAtTheCrossoverFrequencyHasMagnitudeOne()
    {
        var crossover = CrossoverNetwork.Butterworth(3, Expression.Variable("f"));
        Assert.Equal(["f > 0"], crossover.Requirements);
        // real s: s = 0 passes the low way only
        Assert.Equal(Rational.One, crossover.Sum(Expression.Variable("s")).Evaluate(30, ("s", 0), ("f", 100)));
    }

    [Fact]
    public void WrongOrdersAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CrossoverNetwork.LinkwitzRiley(3, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => CrossoverNetwork.Butterworth(2, 100));
    }

    [Fact]
    public void TheLargestNumberOfDigitsWorks()
    {
        var (low, high) = CrossoverNetwork.LinkwitzRiley(2, 1000).Digital(48000, 500);
        Assert.Equal(2, low.Order);
        Assert.Equal(2, high.Order);
    }
}
