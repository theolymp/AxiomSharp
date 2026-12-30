namespace AxiomSharp.Realtime.Tests;

public class TimingHistogramTests
{
    [Fact]
    public void ClassesCoverTheRangeWithoutGaps()
    {
        long lower = 0;
        for (int i = 0; i < TimingHistogram.Size; i++)
        {
            long upper = TimingHistogram.Upper(i);
            Assert.Equal(i, TimingHistogram.Index(lower));
            Assert.Equal(i, TimingHistogram.Index(upper));
            Assert.True((upper - lower) * 32 <= lower);        // at most 1/32 wide
            lower = upper + 1;
        }

        Assert.Equal(TimingHistogram.Limit + 1, lower);
        Assert.Equal(TimingHistogram.Size - 1, TimingHistogram.Index(long.MaxValue));
    }

    [Fact]
    public void PercentilesBoundTheExactValuesFromAbove()
    {
        var histogram = new TimingHistogram();
        var values = Enumerable.Range(1, 1000).Select(i => (long)i * i * 1000).ToArray();    // nanoseconds, ascending
        foreach (long value in values.Reverse())
        {
            histogram.Record(value, value > values[^4]);
        }

        var result = histogram.Read();
        Assert.Equal((1000L, 3L), (result.Count, result.Missed));
        // rank 500 and rank 990 by sorting; one tick of 100 ns for the rounding up
        Assert.InRange(result.P50.Ticks * 100, values[499], (values[499] * 33 / 32) + 100);
        Assert.InRange(result.P99.Ticks * 100, values[989], (values[989] * 33 / 32) + 100);
        Assert.Equal(values[^1], result.Max.Ticks * 100);
        histogram.Clear();
        Assert.Equal(default, histogram.Read());
    }

    [Fact]
    public void HugeAndNegativeDurations()
    {
        var histogram = new TimingHistogram();
        histogram.Record(-5, false);
        Assert.Equal(new TimingStatistics(1, 0, default, default, default), histogram.Read());
        histogram.Record(TimingHistogram.Limit * 4, true);
        Assert.Equal(histogram.Read().Max, histogram.Read().P99);
    }
}
