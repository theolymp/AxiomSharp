using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class RestrictedPartitionTests
{
    // partitions of n into parts of the set, by brute-force recursion
    private static long Brute(int n, int[] parts, int from, bool distinct)
    {
        if (n == 0)
        {
            return 1;
        }

        long sum = 0;
        for (int i = from; i < parts.Length; i++)
        {
            if (parts[i] <= n)
            {
                sum += Brute(n - parts[i], parts, distinct ? i + 1 : i, distinct);
            }
        }

        return sum;
    }

    [Fact]
    public void Counts_agree_with_enumeration()
    {
        int[] parts = [2, 3, 5];
        var all = Enumerable.Range(1, 15).ToArray();
        for (int n = 0; n <= 15; n++)
        {
            Assert.Equal(Brute(n, parts, 0, false), RestrictedPartitions.Count(n, parts));
            Assert.Equal(Brute(n, parts, 0, true), RestrictedPartitions.Count(n, parts, distinct: true));
            Assert.Equal(Brute(n, all, 0, true), RestrictedPartitions.DistinctCount(n));
            Assert.Equal(Brute(n, [1, 2, 3, 4], 0, false), RestrictedPartitions.CountAtMostParts(n, 4));
        }

        // compositions of 5 with parts 1, 2: a Fibonacci number
        Assert.Equal(new BigInteger(8), RestrictedPartitions.CompositionCount(5, [1, 2]));
    }

    [Theory]
    [InlineData(new[] { 1, 2, 3 })]
    [InlineData(new[] { 2, 3, 5 })]
    [InlineData(new[] { 4, 6 })]
    [InlineData(new[] { 7 })]
    public void Quasi_polynomial_agrees_with_the_count(int[] parts)
    {
        var formula = RestrictedPartitions.Formula(parts);
        for (int n = 0; n <= 400; n++)
        {
            Assert.Equal(RestrictedPartitions.Count(n, parts), formula[n]);
        }

        var x = Expression.Variable("n");
        var at = formula.Polynomial(31 % formula.Period, x).Evaluate(("n", new Rational(31)));
        Assert.Equal(new Rational(RestrictedPartitions.Count(31, parts)), at);
    }

    [Fact]
    public void Generating_functions_have_the_counts_as_coefficients()
    {
        var x = Expression.Variable("x");
        var at = new Rational(1, 10);
        double Series(Func<int, BigInteger> count) => Enumerable.Range(0, 60).Sum(n => (double)count(n) * Math.Pow(0.1, n));
        double Value(Expression f) => f.Evaluate(("x", at)).ToDouble();

        Assert.Equal(Series(n => RestrictedPartitions.Count(n, [2, 3])), Value(RestrictedPartitions.GeneratingFunction([2, 3], x)), 12);
        Assert.Equal(Series(n => RestrictedPartitions.Count(n, [2, 3], true)), Value(RestrictedPartitions.GeneratingFunction([2, 3], x, true)), 12);
        Assert.Equal(Series(n => RestrictedPartitions.CountAtMostParts(n, 3)), Value(RestrictedPartitions.AtMostPartsGeneratingFunction(3, x)), 12);
        Assert.Equal(Series(n => RestrictedPartitions.CompositionCount(n, [1, 3])), Value(RestrictedPartitions.CompositionGeneratingFunction([1, 3], x)), 12);
    }

    [Fact]
    public void Arguments_are_checked()
    {
        Assert.Throws<ArgumentException>(() => RestrictedPartitions.Count(3, [0, 1]));
        Assert.Throws<ArgumentException>(() => RestrictedPartitions.Formula([]));
        Assert.Throws<ArgumentException>(() => RestrictedPartitions.Formula([997, 991]));
        Assert.Throws<ArgumentOutOfRangeException>(() => RestrictedPartitions.DistinctCount(-1));
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(49_999_999)]
    public void Huge_tables_are_rejected(int n)
        => Assert.Throws<ArgumentOutOfRangeException>(() => RestrictedPartitions.Count(n, [1]));

    [Fact]
    public void Huge_composition_counts_are_rejected_and_long_ones_need_little_memory()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RestrictedPartitions.CompositionCount(1_000_000, [1, 2]));
        // compositions into parts 1, 2 are Fibonacci numbers
        BigInteger a = 1, b = 1;
        for (int i = 2; i <= 20_000; i++)
        {
            (a, b) = (b, a + b);
        }

        Assert.Equal(b, RestrictedPartitions.CompositionCount(20_000, [1, 2]));
        Assert.Equal(BigInteger.One, RestrictedPartitions.CompositionCount(0, []));
        Assert.Equal(BigInteger.Zero, RestrictedPartitions.CompositionCount(3, [5]));
    }

    [Fact]
    public void Endless_part_sequences_are_rejected()
    {
        // ends after a million items so that a missing bound fails instead of hanging
        static IEnumerable<int> Ones() => Enumerable.Repeat(1, 1_000_000).Concat([0]);
        var taken = 0;
        var counted = Ones().Select(p => { taken++; return p; });

        Assert.Throws<ArgumentException>(() => RestrictedPartitions.Count(3, counted));
        Assert.True(taken < 200_000);
    }
}
