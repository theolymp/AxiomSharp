using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.SignalProcessing.Tests;

public class FixedPointFilterTests
{
    private static Rational Q(int n, int d = 1) => new(n, d);

    [Fact]
    public void TheModelRoundsAndOverflowsAsStated()
    {
        // coefficient 3/4, format with 4 bits and no fraction: inputs -8..7
        var gain = DigitalFilter.Fir(Q(3, 4));
        FixedPointFormat signal = new(4, 0), coefficients = new(4, 2);
        Rational[] input = [2, -2, 6];    // products 3/2, -3/2, 9/2
        Assert.Equal(new Rational[] { 1, -2, 4 }, gain.ToFixedPoint(signal, coefficients, FixedPointRounding.Floor, FixedPointOverflow.Wrap).Filter(input));
        Assert.Equal(new Rational[] { 2, -1, 5 }, gain.ToFixedPoint(signal, coefficients, FixedPointRounding.NearestUp, FixedPointOverflow.Wrap).Filter(input));
        Assert.Equal(new Rational[] { 2, -2, 4 }, gain.ToFixedPoint(signal, coefficients, FixedPointRounding.NearestEven, FixedPointOverflow.Wrap).Filter(input));
        // 2 x with x = 7 is 14, which wraps to -2 and saturates at 7
        var twice = DigitalFilter.Fir(Q(2));
        Assert.Equal(new Rational[] { -2 }, twice.ToFixedPoint(signal, new(4, 0), FixedPointRounding.Floor, FixedPointOverflow.Wrap).Filter(7));
        Assert.Equal(new Rational[] { 7 }, twice.ToFixedPoint(signal, new(4, 0), FixedPointRounding.Floor, FixedPointOverflow.Saturate).Filter(7));
    }

    [Fact]
    public void CoefficientsAreRoundedAndTheErrorIsExact()
    {
        var f = DigitalFilter.Of([Q(1, 3)], [1, Q(-1, 5)]).ToFixedPoint(new(16, 8), new(8, 6), FixedPointRounding.Floor, FixedPointOverflow.Wrap);
        // 64/3 rounds to 21, 64/5 to 13
        Assert.Equal(Q(21, 64), f.Quantized[0].Numerator[0]);
        Assert.Equal(Q(-13, 64), f.Quantized[0].Denominator[1]);
        Assert.Equal(Q(1, 3) - Q(21, 64), f.CoefficientError);    // 1/192, larger than 13/64 - 1/5 = 1/320
        Assert.True(f.IsStable);
        Assert.Throws<ArgumentException>(() =>
            DigitalFilter.Fir(2).ToFixedPoint(new(8, 4), new(8, 7), FixedPointRounding.Floor, FixedPointOverflow.Wrap));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedPointFormat(8, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedPointFormat(65, 0));
    }

    [Fact]
    public void TheBoundOfAnFirFilterIsAttained()
    {
        var f = DigitalFilter.Fir(Q(1, 2), Q(-3, 4), Q(1, 4)).ToFixedPoint(new(8, 0), new(8, 4), FixedPointRounding.Floor,
            FixedPointOverflow.Saturate);
        // largest negative result: -128/2 - 3*127/4 - 128/4 = -191.25, rounded down
        Assert.Equal(192, f.PeakBound);
        Assert.False(f.CannotOverflow);
        Assert.Equal(-128, f.Filter(-128, 127, -128)[2]);
    }

    [Fact]
    public void TheBoundOfARecursiveFilterHolds()
    {
        // y = x + 0.5 y: the sum of |h| is 2, the rounding error adds at most 1/2 * 2
        var first = DigitalFilter.Of([1], [1, Q(-1, 2)]).ToFixedPoint(new(10, 0), new(4, 1), FixedPointRounding.NearestEven,
            FixedPointOverflow.Saturate);
        Assert.InRange(first.PeakBound!.Value.ToDouble(), 1025, 1026);

        // against the truncated sum of |h| of the rounded second order section, from below and close to it
        var second = DigitalFilter.Of([Q(1, 4), Q(1, 2)], [1, Q(-3, 2), Q(7, 8)]).ToFixedPoint(new(16, 0), new(8, 4),
            FixedPointRounding.Floor, FixedPointOverflow.Saturate);
        Rational h1 = 0, h2 = 0, sum = 0, noise = 0, g1 = 0, g2 = 0;
        for (int n = 0; n < 400; n++)
        {
            var h = (n == 0 ? Q(1, 4) : n == 1 ? Q(1, 2) : 0) + (Q(3, 2) * h1) - (Q(7, 8) * h2);
            var g = (n == 0 ? 1 : 0) + (Q(3, 2) * g1) - (Q(7, 8) * g2);
            (h2, h1, g2, g1) = (h1, h, g1, g);
            sum += Rational.Abs(h);
            noise += Rational.Abs(g);
        }

        var reference = (32768 * sum) + noise;
        var bound = second.PeakBound!.Value;
        Assert.True(bound >= Q((int)(reference.Numerator / reference.Denominator)));
        Assert.True(bound.ToDouble() <= reference.ToDouble() * 1.001);
    }

    [Fact]
    public void AnUnstableFilterHasNoBound()
    {
        var f = DigitalFilter.Of([1], [1, -1]).ToFixedPoint(new(8, 0), new(4, 1), FixedPointRounding.Floor, FixedPointOverflow.Wrap);
        Assert.False(f.IsStable);
        Assert.Null(f.PeakBound);
        Assert.False(f.CannotOverflow);
    }

    [Fact]
    public void RoundingCanSustainALimitCycle()
    {
        // without input y_n = -29/32 y_(n-1) rounded to integers: an amplitude of 4 or 5 gives itself again (29/32 * 5 = 4.53)
        var f = DigitalFilter.Of([1], [1, Q(29, 32)]).ToFixedPoint(new(8, 0), new(8, 5), FixedPointRounding.NearestEven,
            FixedPointOverflow.Saturate);
        var y = f.Filter([40, .. Enumerable.Repeat(Rational.Zero, 60)]);
        Assert.Equal(y[^1], -y[^2]);
        Assert.NotEqual(0, y[^1]);
    }

    [Fact]
    public void TheNamesOfTheModuleAreLegal()
    {
        var f = DigitalFilter.Fir(1).ToFixedPoint(new(8, 0), new(4, 0), FixedPointRounding.Floor, FixedPointOverflow.Wrap);
        Assert.Contains("module clk_2 (", f.ToVerilog("clk").Code);
        Assert.Contains("entity entity_x is", f.ToVhdl("entity").Code);
        Assert.Throws<ArgumentException>(() => f.ToTestBench(HdlLanguage.Vhdl, []));
    }
}
