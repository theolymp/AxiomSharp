using System.Numerics;
using AxiomSharp.Algorithms;
using Xunit;

namespace AxiomSharp.Algorithms.Tests;

/// <summary>
/// Every algorithm against the reference: <c>Array.Sort</c> for the values, and LINQ's <c>OrderBy</c> (documented as stable) for the order of equal elements.
/// </summary>
public class SortAlgorithmTests
{
    public static TheoryData<string> Names => [.. SortAlgorithm.All.Select(a => a.Name)];

    private static SortAlgorithm Get(string name) => SortAlgorithm.All.Single(a => a.Name == name);

    // inputs that are known to be difficult for one algorithm or another
    private static IEnumerable<int[]> Inputs(int n)
    {
        var random = new Random(n);
        int[] Make(Func<int, int> f) => [.. Enumerable.Range(0, n).Select(f)];
        yield return Make(_ => random.Next(-1000000, 1000000));
        yield return Make(_ => random.Next(4));
        yield return Make(_ => 7);
        yield return Make(i => i);
        yield return Make(i => -i);
        yield return Make(i => Math.Min(i, n - i));                             // organ pipe
        yield return Make(i => i % 17);                                         // saw tooth
        yield return Make(i => i % 10 == 0 ? random.Next(n) : i);               // nearly sorted
        yield return Make(i => i / 100 % 2 == 0 ? i : 3 * n - i);               // ascending and descending runs
        yield return Make(i => i < n - 5 ? i : random.Next(n));                 // a few new elements at the end
    }

    [Theory, MemberData(nameof(Names))]
    public void SortsEveryPatternOfZerosOnesAndTwos(string name)
    {
        var algorithm = Get(name);
        for (int n = 0; n <= 7; n++)
        {
            for (int code = 0; code < (int)Math.Pow(3, n); code++)
            {
                int[] x = [.. Enumerable.Range(0, n).Select(i => code / (int)Math.Pow(3, i) % 3)];
                int[] expected = [.. x.Order()];
                algorithm.Sort(x);
                Assert.Equal(expected, x);
            }
        }
    }

    [Theory, MemberData(nameof(Names))]
    public void SortsInputsOfManyShapes(string name)
    {
        var algorithm = Get(name);
        int[] sizes = algorithm == SortAlgorithm.Stooge ? [10, 50, 100]
            : algorithm.WorstCase == "n^2" ? [10, 31, 64, 100, 257, 1000] : [10, 31, 64, 100, 257, 1000, 4097, 50000];
        foreach (int n in sizes)
        {
            foreach (int[] x in Inputs(n))
            {
                int[] expected = [.. x];
                Array.Sort(expected);
                algorithm.Sort(x);
                Assert.Equal(expected, x);
            }
        }
    }

    [Theory, MemberData(nameof(Names))]
    public void StableAlgorithmsKeepTheOrderOfEqualElements(string name)
    {
        var algorithm = Get(name);
        if (!algorithm.IsStable)
        {
            return;
        }

        var byKey = Comparer<(int Key, int Index)>.Create((a, b) => a.Key.CompareTo(b.Key));
        foreach (int n in (int[])[2, 5, 20, 100, 700, 1500])
        {
            foreach (int[] keys in Inputs(n).Append([.. Enumerable.Range(0, n).Select(i => -i / 3)]))
            {
                (int Key, int Index)[] x = [.. keys.Select((k, i) => (k, i))];
                var expected = x.OrderBy(p => p.Key).ToArray();
                algorithm.Sort(x, byKey);
                Assert.Equal(expected, x);
            }
        }
    }

    [Fact]
    public void StableAlgorithmsAreStableForLongInputs()
    {
        // long enough for the parallel parts (more than 8192 elements)
        var byKey = Comparer<(int Key, int Index)>.Create((a, b) => a.Key.CompareTo(b.Key));
        foreach (var algorithm in SortAlgorithm.All.Where(a => a.IsStable && a.WorstCase != "n^2"))
        {
            foreach (int[] keys in Inputs(60000))
            {
                (int Key, int Index)[] x = [.. keys.Select((k, i) => (k, i))];
                var expected = x.OrderBy(p => p.Key).ToArray();
                algorithm.Sort(x, byKey);
                Assert.True(expected.AsSpan().SequenceEqual(x), algorithm.Name);
            }
        }
    }

    [Fact]
    public void ShortFormsComparersAndBogosort()
    {
        string[] words = ["pear", "fig", "apple"];
        words.Sort(SortAlgorithm.Tim, StringComparer.Ordinal);
        Assert.Equal(["apple", "fig", "pear"], words);

        int[] x = [3, 1, 2, 9, 8];
        x.AsSpan(0, 3).Sort(SortAlgorithm.Heap);
        Assert.Equal([1, 2, 3, 9, 8], x);
        x.Sort(SortAlgorithm.Quick, Comparer<int>.Create((a, b) => b.CompareTo(a)));
        Assert.Equal([9, 8, 3, 2, 1], x);

        int[] y = [4, 2, 3, 1];
        y.Sort(SortAlgorithm.Bogo);
        Assert.Equal([1, 2, 3, 4], y);
        Assert.Throws<ArgumentException>(() => new int[11].Sort(SortAlgorithm.Bogo));
        Assert.DoesNotContain(SortAlgorithm.Bogo, SortAlgorithm.All);
    }

    // adaptive algorithms need a linear number of comparisons for sorted input, the others stay below 3 n log2 n for random input
    [Fact]
    public void NumbersOfComparisons()
    {
        const int n = 10000;
        long count = 0;
        var counting = Comparer<int>.Create((a, b) => { count++; return a.CompareTo(b); });
        long Count(SortAlgorithm a, int[] x) { count = 0; a.Sort(x, counting); return count; }

        int[] sorted = [.. Enumerable.Range(0, n)];
        foreach (var a in (SortAlgorithm[])[SortAlgorithm.Tim, SortAlgorithm.Power, SortAlgorithm.Drift, SortAlgorithm.NaturalMerge, SortAlgorithm.Insertion])
        {
            Assert.Equal(n - 1, Count(a, [.. sorted]));
        }

        Assert.InRange(Count(SortAlgorithm.Smooth, [.. sorted]), n, 8 * n);
        Assert.InRange(Count(SortAlgorithm.PatternDefeatingQuick, [.. sorted]), n, 8 * n);

        var random = new Random(5);
        int[] mixed = [.. sorted.Select(_ => random.Next())];
        double bound = n * Math.Log2(n);
        foreach (var a in (SortAlgorithm[])[SortAlgorithm.Merge, SortAlgorithm.Tim, SortAlgorithm.Power, SortAlgorithm.Tournament, SortAlgorithm.BottomUpHeap, SortAlgorithm.BinaryInsertion])
        {
            Assert.InRange(Count(a, [.. mixed]), 0.85 * bound, 1.15 * bound);
        }

        Assert.True(Count(SortAlgorithm.BottomUpHeap, [.. mixed]) < 0.7 * Count(SortAlgorithm.Heap, [.. mixed]));
    }

    private static void CheckNumbers<T>(Func<Random, T> next) where T : unmanaged, INumberBase<T>
    {
        var random = new Random(3);
        foreach (int n in (int[])[0, 1, 2, 3, 30, 300, 5000, 70000])
        {
            foreach (int kind in (int[])[0, 1, 2])
            {
                T[] x = [.. Enumerable.Range(0, n).Select(_ => next(random))];
                if (kind == 1)
                {
                    for (int i = 0; i < n; i++)
                    {
                        x[i] = x[i % 5];
                    }
                }

                if (kind == 2)
                {
                    NetworkSort.SortDescending(x.AsSpan());
                }

                T[] expected = [.. x];
                NetworkSort.Sort(expected.AsSpan());        // tested on its own; the same total order
                foreach (Sorter<T> sort in (Sorter<T>[])[DistributionSort.Radix, DistributionSort.AmericanFlag, DistributionSort.Bucket,
                    DistributionSort.Flash, DistributionSort.Learned, DistributionSort.Fractal])
                {
                    T[] y = [.. x];
                    sort(y);
                    Assert.True(expected.AsSpan().SequenceEqual(y), $"{sort.Method.Name}, {typeof(T).Name}, n = {n}, kind {kind}");
                }
            }
        }
    }

    private delegate void Sorter<T>(Span<T> values);

    [Fact]
    public void DistributionSortsForEveryNumberType()
    {
        CheckNumbers(r => (sbyte)r.Next(-128, 128));
        CheckNumbers(r => (byte)r.Next(256));
        CheckNumbers(r => (short)r.Next(short.MinValue, short.MaxValue + 1));
        CheckNumbers(r => (ushort)r.Next(65536));
        CheckNumbers(r => (char)r.Next(65536));
        CheckNumbers(r => r.Next(int.MinValue, int.MaxValue));
        CheckNumbers(r => r.Next(-500, 500));
        CheckNumbers(r => (uint)r.NextInt64(1L << 32));
        CheckNumbers(r => r.NextInt64(long.MinValue, long.MaxValue));
        CheckNumbers(r => (ulong)r.NextInt64(long.MinValue, long.MaxValue));
        CheckNumbers(r => (float)(r.NextDouble() - 0.5));
        CheckNumbers(r => r.NextDouble());
        CheckNumbers(r => Math.Exp(50 * (r.NextDouble() - 0.5)) * (r.Next(2) - 0.5));       // very uneven
    }

    [Fact]
    public void DistributionSortsUseTheTotalOrder()
    {
        double[] x = [0.0, double.PositiveInfinity, -0.0, -1, double.NaN, double.NegativeInfinity, 1];
        DistributionSort.Radix(x.AsSpan());
        Assert.Equal([double.NaN, double.NegativeInfinity, -1, -0.0, 0.0, 1, double.PositiveInfinity], x);
        Assert.True(double.IsNegative(x[3]) && !double.IsNegative(x[4]));
        Assert.Throws<NotSupportedException>(() => DistributionSort.Radix(new decimal[3].AsSpan()));
    }

    [Fact]
    public void CountingSortAndRadixSortWithItems()
    {
        int[] x = [5, -3, 5, 0, 2, -3];
        DistributionSort.Counting(x.AsSpan());
        Assert.Equal([-3, -3, 0, 2, 5, 5], x);
        Assert.Throws<ArgumentException>(() => DistributionSort.Counting(((int[])[0, int.MaxValue]).AsSpan()));

        var random = new Random(8);
        int[] keys = [.. Enumerable.Range(0, 3000).Select(_ => random.Next(-300, 300))];
        int[] items = [.. Enumerable.Range(0, 3000)];
        int[] expected = [.. items.OrderBy(i => keys[i])];
        DistributionSort.Radix(keys.AsSpan(), items.AsSpan());
        Assert.Equal(expected, items);
        Assert.Throws<ArgumentException>(() => DistributionSort.Radix(new int[2].AsSpan(), new int[3].AsSpan()));
    }

    [Fact]
    public void StringSorts()
    {
        var random = new Random(4);
        foreach (int n in (int[])[0, 1, 10, 1000, 30000])
        {
            string?[] x = [.. Enumerable.Range(0, n).Select(i => i % 50 == 7 ? null
                : "pre"[..random.Next(4)] + new string([.. Enumerable.Range(0, random.Next(6)).Select(_ => (char)random.Next('a', 'd'))]) + (i % 9 == 0 ? "￿\0" : ""))];
            string?[] expected = [.. x];
            Array.Sort(expected, StringComparer.Ordinal);
            string?[] y = [.. x];
            StringSort.Multikey(y);
            Assert.Equal(expected, y);
            StringSort.BurstTrie(x);
            Assert.Equal(expected, x);
        }
    }
}
