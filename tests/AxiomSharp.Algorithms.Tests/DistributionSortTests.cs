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

    [Fact]
    public void Radix_with_items_refuses_Int128_keys_and_the_digit_methods_refuse_Int128()
    {
        var keys = new Int128[] { 2, 1 };
        Assert.Throws<NotSupportedException>(() => DistributionSort.Radix<Int128, int>(keys, [1, 2]));
        Assert.Throws<NotSupportedException>(() => DistributionSort.AmericanFlag<Int128>(keys));
        Assert.Throws<NotSupportedException>(() => DistributionSort.Bucket<Int128>(keys));
    }
}
