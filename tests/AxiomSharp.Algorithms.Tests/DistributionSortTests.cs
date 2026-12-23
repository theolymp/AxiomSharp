namespace AxiomSharp.Algorithms.Tests;

public class DistributionSortTests
{
    [Fact]
    public void Radix_sorts_Int128_and_UInt128_with_their_high_halves()
    {
        var random = new Random(21);
        foreach (int n in new[] { 0, 1, 2, 9, 1000, 20000 })
        {
            // the high halves repeat, so the low halves decide, and the other way round for the ties of the low halves
            var data = Enumerable.Range(0, n).Select(_ => ((Int128)random.NextInt64(-2, 2) << 64) | (Int128)(UInt128)(ulong)random.NextInt64(-2, 2)).ToArray();
            if (n > 0)
            {
                data[0] = Int128.MinValue;
            }
            var reference = data.OrderBy(v => v).ToArray();
            var sorted = (Int128[])data.Clone();
            DistributionSort.Radix(sorted);
            Assert.Equal(reference, sorted);

            var unsigned = data.Select(v => (UInt128)(v ^ Int128.MinValue)).ToArray();
            var unsignedSorted = (UInt128[])unsigned.Clone();
            DistributionSort.Radix(unsignedSorted);
            Assert.Equal(unsigned.OrderBy(v => v).ToArray(), unsignedSorted);
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(300)]
    [InlineData(6000)]
    public void Digit_methods_sort_Int128_for_narrow_and_wide_ranges(int n)
    {
        var random = new Random(n);
        // narrow: across a 64-bit boundary; wide: more than 2^64 apart
        var narrow = Enumerable.Range(0, n).Select(_ => ((Int128)1 << 64) + random.NextInt64(-500, 500)).ToArray();
        var wide = Enumerable.Range(0, n).Select(_ => (Int128)random.NextInt64(-3, 3) * ((Int128)1 << 70) + random.Next(100)).ToArray();
        wide[0] = Int128.MinValue;
        wide[^1] = Int128.MaxValue;
        foreach (var data in new[] { narrow, wide })
        {
            var expected = data.Order().ToArray();
            foreach (var sort in new Action<Int128[]>[] { v => DistributionSort.AmericanFlag<Int128>(v), v => DistributionSort.Bucket<Int128>(v),
                v => DistributionSort.Flash<Int128>(v), v => DistributionSort.Learned<Int128>(v), v => DistributionSort.Fractal<Int128>(v) })
            {
                var copy = (Int128[])data.Clone();
                sort(copy);
                Assert.Equal(expected, copy);
            }
        }
        var counted = (Int128[])narrow.Clone();
        DistributionSort.Counting<Int128>(counted);
        Assert.Equal(narrow.Order().ToArray(), counted);
        Assert.Throws<ArgumentException>(() => DistributionSort.Counting<Int128>(wide));
        var unsigned = wide.Select(v => (UInt128)v).ToArray();
        DistributionSort.Flash<UInt128>(unsigned);
        Assert.Equal(wide.Select(v => (UInt128)v).Order().ToArray(), unsigned);
    }

    [Fact]
    public void Radix_with_items_keeps_the_order_of_equal_Int128_keys()
    {
        Int128 big = (Int128)1 << 100;
        Int128[] keys = [big, -big, 0, big, -big];
        int[] items = [1, 2, 3, 4, 5];
        DistributionSort.Radix<Int128, int>(keys, items);
        Assert.Equal([-big, -big, 0, big, big], keys);
        Assert.Equal([2, 5, 3, 1, 4], items);
    }
}
