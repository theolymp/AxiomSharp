using System.Numerics;

namespace AxiomSharp.Algorithms.Tests;

public class NetworkSortTests
{
    private static int[] Widths => [128, .. System.Runtime.Intrinsics.X86.Avx2.IsSupported ? [256] : Array.Empty<int>(), .. System.Runtime.Intrinsics.X86.Avx512F.IsSupported ? [512] : Array.Empty<int>()];

    [Fact]
    public void Network_sorts_every_pattern_of_zeros_and_ones()
    {
        // 0-1 principle: a comparator network that sorts all sequences of 0 and 1 sorts everything. All patterns up to 16 elements, then random ones
        var random = new Random(1);
        foreach (int width in Widths)
        {
            for (int n = 0; n <= 16; n++)
                for (int bits = 0; bits < 1 << n; bits++)
                {
                    var x = new int[n];
                    for (int i = 0; i < n; i++) x[i] = bits >> i & 1;
                    Sorted(x, width);
                }
            for (int k = 0; k < 3000; k++)
            {
                var x = new long[random.Next(1, 700)];
                int ones = random.Next(x.Length + 1);
                for (int i = 0; i < ones; i++) x[random.Next(x.Length)] = 1;
                Sorted(x, width);
                Sorted(Array.ConvertAll(x, v => (int)v), width);
            }
        }
    }

    private static void Sorted<T>(T[] x, int width) where T : unmanaged, INumber<T>
    {
        var expected = (T[])x.Clone();
        Array.Sort(expected);
        NetworkSort.Sort(x.AsSpan(), width);
        Assert.True(expected.AsSpan().SequenceEqual(x), $"{typeof(T).Name}, {x.Length} elements, {width} bits");
    }

    private static T[] Values<T>(int n, int seed) where T : unmanaged
    {
        var x = new T[n];
        new Random(seed).NextBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(x.AsSpan()));
        return x;
    }

    private static void All<T>() where T : unmanaged, INumber<T>
    {
        foreach (int n in new[] { 0, 1, 2, 3, 7, 17, 63, 64, 65, 100, 255, 256, 257, 1000, 4096, 5000, 70001 })
        {
            var x = Values<T>(n, n + 1);
            for (int i = 0; i < n; i++) if (T.IsNaN(x[i])) x[i] = T.One;
            foreach (int width in Widths) Sorted((T[])x.Clone(), width);

            // the stable permutation, as LINQ computes it
            var order = NetworkSort.ArgSort<T>(x);
            Assert.Equal(Enumerable.Range(0, n).OrderBy(i => x[i]), order);

            var ascending = x.Order().ToArray();
            foreach (int k in new[] { 0, 1, 5, 300, n }.Where(k => k <= n))
            {
                Assert.Equal(ascending.Take(k), NetworkSort.Smallest<T>(x, k));
                Assert.Equal(ascending.Reverse().Take(k), NetworkSort.Largest<T>(x, k));
            }
            NetworkSort.SortDescending(x.AsSpan());
            Assert.Equal(ascending.Reverse(), x);
        }
    }

    [Fact]
    public void All_element_types_and_functions()
    {
        All<sbyte>(); All<byte>(); All<short>(); All<ushort>(); All<char>();
        All<int>(); All<uint>(); All<long>(); All<ulong>(); All<float>(); All<double>();
    }

    [Fact]
    public void Floating_point_numbers_follow_the_total_order()
    {
        double positiveNaN = BitConverter.Int64BitsToDouble(0x7FF8000000000000);
        double[] x = [positiveNaN, 1, 0.0, double.PositiveInfinity, -0.0, double.NaN, -1, double.NegativeInfinity];
        NetworkSort.Sort<double>(x);
        double[] expected = [double.NaN, double.NegativeInfinity, -1, -0.0, 0.0, 1, double.PositiveInfinity, positiveNaN];
        Assert.Equal(expected.Select(BitConverter.DoubleToInt64Bits), x.Select(BitConverter.DoubleToInt64Bits));
    }

    [Fact]
    public void Items_move_with_their_keys()
    {
        int[] keys = [3, 1, 2, 1];
        string[] items = ["c", "a1", "b", "a2"];
        NetworkSort.Sort(keys.AsSpan(), items.AsSpan());
        Assert.Equal([1, 1, 2, 3], keys);
        Assert.Equal(["a1", "a2", "b", "c"], items);
        Assert.Throws<ArgumentException>(() => NetworkSort.Sort(keys.AsSpan(), new string[3].AsSpan()));
    }

    [Fact]
    public void Half_follows_the_total_order_and_agrees_with_the_reference_on_random_data()
    {
        Assert.True(NetworkSort.IsSupported<Half>());
        // same policy as float/double: negative NaN, -inf, negatives, -0, +0, positives, +inf, positive NaN
        var positiveNaN = BitConverter.Int16BitsToHalf(0x7E00);
        Half[] x = [positiveNaN, (Half)1, (Half)0.0, Half.PositiveInfinity, Half.NegativeZero, Half.NaN, (Half)(-1), Half.NegativeInfinity];
        NetworkSort.Sort<Half>(x);
        Half[] expected = [Half.NaN, Half.NegativeInfinity, (Half)(-1), Half.NegativeZero, (Half)0.0, (Half)1, Half.PositiveInfinity, positiveNaN];
        Assert.Equal(expected.Select(BitConverter.HalfToInt16Bits), x.Select(BitConverter.HalfToInt16Bits));
        // random finite values: the order of Array.Sort (equal values, including -0 and +0, may differ in bits, so compare as numbers)
        var random = new Random(7);
        foreach (int n in new[] { 0, 1, 5, 17, 100, 1000, 4099 })
        {
            var data = new Half[n];
            for (int i = 0; i < n; i++) data[i] = (Half)((random.NextDouble() - 0.5) * 2000);
            var reference = (Half[])data.Clone();
            Array.Sort(reference);
            var sorted = (Half[])data.Clone();
            NetworkSort.Sort<Half>(sorted);
            Assert.Equal(reference, sorted);
            var descending = (Half[])data.Clone();
            NetworkSort.SortDescending<Half>(descending);
            Assert.Equal(reference.Reverse(), descending);
            // ArgSort is the stable permutation, Smallest/Largest take the ends of the sorted order
            var order = NetworkSort.ArgSort<Half>(data);
            Assert.Equal(reference, order.Select(i => data[i]));
            if (n >= 100)
            {
                Assert.Equal(reference.Take(10), NetworkSort.Smallest<Half>(data, 10));
                Assert.Equal(reference.TakeLast(10).Reverse(), NetworkSort.Largest<Half>(data, 10));
            }
        }
    }

    [Fact]
    public void Decimal_is_sorted_by_the_scalar_fallback()
    {
        Assert.True(NetworkSort.IsSupported<decimal>());
        var random = new Random(11);
        foreach (int n in new[] { 0, 1, 7, 300, 3000 })
        {
            var data = new decimal[n];
            // few distinct values so that ties occur and the stability of ArgSort is checked
            for (int i = 0; i < n; i++) data[i] = random.Next(-50, 50) / 4m;
            var reference = (decimal[])data.Clone();
            Array.Sort(reference);
            var sorted = (decimal[])data.Clone();
            NetworkSort.Sort<decimal>(sorted);
            Assert.Equal(reference, sorted);
            // stable permutation: ties keep their order
            var expectedOrder = Enumerable.Range(0, n).OrderBy(i => data[i]).ToArray();
            Assert.Equal(expectedOrder, NetworkSort.ArgSort<decimal>(data));
            if (n >= 300)
            {
                Assert.Equal(reference.Take(5), NetworkSort.Smallest<decimal>(data, 5));
                Assert.Equal(reference.TakeLast(5).Reverse(), NetworkSort.Largest<decimal>(data, 5));
            }
            var keys = (decimal[])data.Clone();
            var items = Enumerable.Range(0, n).ToArray();
            NetworkSort.Sort<decimal, int>(keys, items);
            Assert.Equal(expectedOrder, items);
        }
    }

    [Fact]
    public void Wrong_arguments_are_refused()
    {
        Assert.False(NetworkSort.IsSupported<Int128>());
        Assert.Throws<NotSupportedException>(() => NetworkSort.Sort<Int128>([2, 1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetworkSort.Smallest<int>([1, 2], 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetworkSort.Largest<int>([1, 2], -1));
    }
}
