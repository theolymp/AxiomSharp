using AxiomSharp.Algorithms;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/algorithms.md.</summary>
public class AlgorithmsExamples
{
    [Fact]
    public void SuffixArrays()
    {
        #region SuffixArrays
        var suffixes = SuffixArray.Of("mississippi");

        var at = suffixes.Occurrences("ss");              // positions 5 and 2
        var different = suffixes.DistinctSubstrings;      // 53
        var repeat = suffixes.LongestRepeated();          // "issi" at 1 and 4
        var shared = SuffixArray.LongestCommon<char>("mississippi", "missouri");   // "miss"

        var transform = BurrowsWheeler.Transform(suffixes);
        var back = new string([.. transform.Invert()]);
        #endregion

        Assert.Equal([2, 5], at.ToArray().Order());
        Assert.Equal(53, different);
        Assert.Equal(new AxiomSharp.Algorithms.RepeatedSubstring(1, 4, 4), repeat);
        Assert.Equal(new AxiomSharp.Algorithms.CommonSubstring(0, 0, 4), shared);
        Assert.Equal("ipssmpissii", new string([.. transform.Symbols]));
        Assert.Equal("mississippi", back);
    }

    [Fact]
    public void Sorting()
    {
        #region Sorting
        double[] temperatures = [21.5, 18.0, 25.25, 19.75];
        string[] cities = ["Rome", "Oslo", "Cairo", "Paris"];

        int[] order = NetworkSort.ArgSort<double>(temperatures);              // [1, 3, 0, 2]
        double[] warmest = NetworkSort.Largest<double>(temperatures, 2);      // [25.25, 21.5]
        NetworkSort.Sort(temperatures.AsSpan(), cities.AsSpan());             // Oslo, Paris, Rome, Cairo
        NetworkSort.SortDescending(temperatures.AsSpan());                    // 25.25, 21.5, 19.75, 18
        #endregion

        Assert.Equal([1, 3, 0, 2], order);
        Assert.Equal([25.25, 21.5], warmest);
        Assert.Equal(["Oslo", "Paris", "Rome", "Cairo"], cities);
        Assert.Equal([25.25, 21.5, 19.75, 18.0], temperatures);
    }

    [Fact]
    public void Comparers()
    {
        #region Comparers
        Rational[] fractions = [3.Over(4), 1.Over(3), 1.Over(2)];
        NetworkSort.Sort(fractions.AsSpan(), Comparer<Rational>.Default);     // 1/3, 1/2, 3/4

        Int128[] big = [Int128.MaxValue, -5, Int128.One << 100];
        NetworkSort.Sort(big.AsSpan());                                       // -5, 2^100, Int128.MaxValue
        DistributionSort.Radix(big);                                          // the same order, by radix passes
        #endregion

        Assert.Equal([1.Over(3), 1.Over(2), 3.Over(4)], fractions);
        Assert.Equal([-5, Int128.One << 100, Int128.MaxValue], big);
    }

    [Fact]
    public void Algorithms()
    {
        #region SortAlgorithms
        string[] words = ["pear", "fig", "apple", "date"];
        words.Sort(SortAlgorithm.Tim, StringComparer.Ordinal);                // apple, date, fig, pear

        Rational[] fractions = [1.Over(2), 1.Over(3), 3.Over(4)];
        fractions.Sort(SortAlgorithm.PatternDefeatingQuick);                  // 1/3, 1/2, 3/4

        var merge = SortAlgorithm.Merge;
        string facts = $"{merge}: stable {merge.IsStable}, worst case {merge.WorstCase}";   // Merge sort: stable True, worst case n \log n

        var stableInPlace = SortAlgorithm.All.Where(a => a.IsStable && a.IsInPlace && a.AverageCase != "n^2");   // In-place merge sort
        #endregion

        Assert.Equal(["apple", "date", "fig", "pear"], words);
        Assert.Equal([1.Over(3), 1.Over(2), 3.Over(4)], fractions);
        Assert.Equal(@"Merge sort: stable True, worst case n \log n", facts);
        Assert.Equal([SortAlgorithm.InPlaceMerge], stableInPlace);
    }

    [Fact]
    public void WithoutComparisons()
    {
        #region DistributionSorts
        int[] ages = [34, 21, 34, 18, 65];
        DistributionSort.Counting(ages);                                      // 18, 21, 34, 34, 65

        double[] values = [2.5, -1, 1e10, 0.125];
        DistributionSort.Fractal(values);                                     // -1, 0.125, 2.5, 1E+10

        int[] years = [1999, 1987, 1999];
        string[] titles = ["first", "second", "third"];
        DistributionSort.Radix<int, string>(years, titles);                   // second, first, third

        string[] names = ["anna", "ann", "andy"];
        StringSort.Multikey(names);                                           // andy, ann, anna
        #endregion

        Assert.Equal([18, 21, 34, 34, 65], ages);
        Assert.Equal([-1, 0.125, 2.5, 1e10], values);
        Assert.Equal(["second", "first", "third"], titles);
        Assert.Equal(["andy", "ann", "anna"], names);
    }
}
