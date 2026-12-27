using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class ReductionTests
{
    // (s+1)(s+2)(s+5)(s+10) = s^4 + 18s^3 + 97s^2 + 180s + 100
    private static readonly TransferFunction Fourth = TransferFunction.Of([3, 200], [1, 18, 97, 180, 100]);

    [Fact]
    public void MomentsAreTaylorCoefficients()
    {
        // 1/(1+s) = 1 - s + s^2 - ...; at s0 = 1 it is 1/(2+x) = 1/2 - x/4 + x^2/8
        var lag = TransferFunction.Of([1], [1, 1]);
        Assert.Equal([1, -1, 1, -1], lag.Moments(4).AsEnumerable());
        Assert.Equal([new Rational(1, 2), new Rational(-1, 4), new Rational(1, 8)], lag.Moments(3, 1).AsEnumerable());
        Assert.Throws<InvalidOperationException>(() => lag.Moments(2, -1));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(2, 3)]
    public void MatchedModelsHaveTheMoments(int order, int at)
    {
        foreach (var g in new[] { Fourth, Fourth + TransferFunction.Gain(7) })
        {
            var r = g.MatchMoments(order, at);
            Assert.Equal(order, r.Order);
            Assert.Equal(g.Moments(2 * order, at).AsEnumerable(), r.Moments(2 * order, at).AsEnumerable());
            Assert.Equal(g.Numerator[4], r.Numerator[order]);   // the same G(infinity), both denominators are monic
        }
    }

    [Fact]
    public void MomentsThatNoModelOfTheOrderHas()
    {
        // 1/(1+s^2) = 1 - s^2 + ...: P/(1+qs) with P constant would need q = 0, which is no model of order 1
        var g = TransferFunction.Of([1], [1, 0, 1]);
        Assert.Throws<InvalidOperationException>(() => g.MatchMoments(1));
        Assert.Same(g, g.MatchMoments(2));
        Assert.Throws<InvalidOperationException>(() => TransferFunction.Of([1, 0, 0], [1, 1]).MatchMoments(1));
    }

    [Fact]
    public void RouthApproximationByHand()
    {
        // E = s^4 + 97s^2 + 100, O = 18s^3 + 180s: a1 = 100/180 = 5/9, E - (a1/s) O = s^4 + 87s^2, a2 = 180/87 = 60/29.
        // Order 2: s^2 + a2 s + a1 a2 = s^2 + 60/29 s + 100/87. The numerator is D_r G up to s^1: 200/100 = 2 is the DC gain,
        // m1 = (3 - 180*2)/100 = -357/100, so b0 = 200/87 and b1 = 2*60/29 - 357/87 = 3/87.
        var r = Fourth.ReduceOrder(2);
        Assert.Equal(TransferFunction.Of([new Rational(3, 87), new Rational(200, 87)], [1, new Rational(60, 29), new Rational(100, 87)]), r);
        Assert.Equal(TransferFunction.Of([new Rational(10, 9)], [1, new Rational(5, 9)]), Fourth.ReduceOrder(1));
    }

    [Fact]
    public void RouthApproximationKeepsStabilityWhereMomentsDoNot()
    {
        // 1/(1+s)^3 times (1 + 4s): m = 1, 1, -6, ...; order 1 with 2 moments is 1/(1 - s), unstable
        var g = TransferFunction.Of([4, 1], [1, 3, 3, 1]);
        Assert.False(g.MatchMoments(1).IsStable);
        foreach (var model in new[] { g, Fourth, Fourth + TransferFunction.Gain(2), TransferFunction.Of([1, 0, 5], [1, 6, 15, 20, 15, 6, 1]) })
        {
            for (int order = 1; order < model.Order; order++)
            {
                var r = model.ReduceOrder(order);
                Assert.True(r.IsStable);
                Assert.Equal(order, r.Denominator.Degree);
                Assert.Equal(model.Moments(order).AsEnumerable(), r.Moments(order).AsEnumerable());
            }

            Assert.Same(model, model.ReduceOrder(model.Order));
        }

        Assert.Throws<InvalidOperationException>(() => TransferFunction.Of([1], [1, -1, 1]).ReduceOrder(1));
    }

    [Fact]
    public void DiscreteModels()
    {
        // poles 1/2, 1/3, -1/4 and feedthrough
        var h = DiscreteTransferFunction.Of([2, 1, 0, 1], [24, -14, -1, 1], new Rational(1, 10));
        Assert.True(h.IsStable);
        for (int order = 1; order <= 2; order++)
        {
            var r = h.ReduceOrder(order);
            Assert.True(r.IsStable);
            Assert.True(r.IsProper);
            Assert.Equal(order, r.Order);
            Assert.Equal(h.SampleTime, r.SampleTime);
            Assert.Equal(h.Moments(order).AsEnumerable(), r.Moments(order).AsEnumerable());
            Assert.Equal(h.Numerator.Evaluate(-1) / h.Denominator.Evaluate(-1), r.Numerator.Evaluate(-1) / r.Denominator.Evaluate(-1));

            var p = h.MatchMoments(order);
            Assert.Equal(h.Moments(2 * order).AsEnumerable(), p.Moments(2 * order).AsEnumerable());
        }

        Assert.Same(h, h.ReduceOrder(3));
        Assert.Throws<InvalidOperationException>(() => DiscreteTransferFunction.Of([1], [1, -3, 2], 1).ReduceOrder(1));
    }
}
