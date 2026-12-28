using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

public class ExactTestsTests
{
    private static Rational[] R(params int[] values) => [.. values.Select(v => (Rational)v)];

    private static BigInteger Choose(int n, int k)
    {
        BigInteger r = 1;
        for (int i = 1; i <= k; i++)
        {
            r = r * (n - k + i) / i;
        }

        return r;
    }

    [Fact]
    public void Fisher_two_by_two_matches_the_hypergeometric_sum()
    {
        // margins 4, 4 and 4, 4: P(n11 = k) = C(4,k)C(4,4-k)/C(8,4) = 1, 16, 36, 16, 1 over 70
        var table = new[,] { { 3, 1 }, { 1, 3 } };
        Assert.Equal(new Rational(34, 70), ExactTests.Fisher(table).PValue);
        Assert.Equal(new Rational(17, 70), ExactTests.Fisher(table, Alternative.Greater).PValue);
        Assert.Equal(new Rational(69, 70), ExactTests.Fisher(table, Alternative.Less).PValue);
        Assert.Equal(new Rational(16, 70), ExactTests.Fisher(table).TestStatistic);
    }

    [Fact]
    public void Fisher_two_by_three_matches_brute_force()
    {
        // second route: all ways to give the 10 observations the column labels of the margins 4, 3, 3 (row 1 = first 5)
        var table = new[,] { { 3, 2, 0 }, { 1, 1, 3 } };
        var counts = new Dictionary<(int, int, int), int>();
        for (int code = 0; code < Math.Pow(3, 10); code++)
        {
            int c = code;
            var labels = Enumerable.Range(0, 10).Select(_ => { var l = c % 3; c /= 3; return l; }).ToArray();
            if (labels.Count(l => l == 0) != 4 || labels.Count(l => l == 1) != 3)
            {
                continue;
            }

            var key = (labels.Take(5).Count(l => l == 0), labels.Take(5).Count(l => l == 1), labels.Take(5).Count(l => l == 2));
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        var observed = counts[(3, 2, 0)];
        var expected = new Rational(counts.Values.Where(v => v <= observed).Sum(), counts.Values.Sum());
        Assert.Equal(expected, ExactTests.Fisher(table).PValue);
    }

    [Fact]
    public void Rank_tests_with_ties_match_brute_force()
    {
        // pooled mid-ranks of {1,2,2,5} and {2,3,3,4,6}: 1, 3, 3, 8 | 3, 5.5, 5.5, 7, 9
        var doubled = new[] { 2, 6, 6, 16, 6, 11, 11, 14, 18 };
        int observed = 2 + 6 + 6 + 16, centre = 4 * 10, all = 0, extreme = 0, less = 0;
        for (int mask = 0; mask < 1 << 9; mask++)
        {
            if (BitOperations.PopCount((uint)mask) == 4)
            {
                var sum = doubled.Where((_, i) => (mask >> i & 1) != 0).Sum();
                all++;
                extreme += Math.Abs(sum - centre) >= Math.Abs(observed - centre) ? 1 : 0;
                less += sum <= observed ? 1 : 0;
            }
        }

        var first = R(1, 2, 2, 5);
        var second = R(2, 3, 3, 4, 6);
        Assert.Equal(new Rational(extreme, all), ExactTests.MannWhitney(first, second).PValue);
        Assert.Equal(new Rational(less, all), ExactTests.MannWhitney(first, second, Alternative.Less).PValue);

        // differences 1, -1, 2, 2, -3 have mid-ranks 1.5, 1.5, 3.5, 3.5, 5: W+ = 8.5, mean 7.5
        var ranks = new[] { 3, 3, 7, 7, 10 };
        var two = Enumerable.Range(0, 32).Count(m => Math.Abs(ranks.Where((_, i) => (m >> i & 1) != 0).Sum() - 15) >= 2);
        var greater = Enumerable.Range(0, 32).Count(m => ranks.Where((_, i) => (m >> i & 1) != 0).Sum() >= 17);
        var sample = R(1, -1, 2, 2, -3, 0);
        Assert.Equal(new Rational(17, 2), ExactTests.WilcoxonSignedRank(sample).TestStatistic);
        Assert.Equal(new Rational(two, 32), ExactTests.WilcoxonSignedRank(sample).PValue);
        Assert.Equal(new Rational(greater, 32), ExactTests.WilcoxonSignedRank(sample, alternative: Alternative.Greater).PValue);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(3, 10)]
    [InlineData(7, 9)]
    [InlineData(12, 12)]
    [InlineData(1, 60)]
    [InlineData(40, 60)]
    public void Clopper_Pearson_limits_have_the_tail_probability(int k, int n)
    {
        var interval = ConfidenceIntervals.ProportionClopperPearson(k, n, context: EvaluationContext.Empty.WithDigits(20));
        Rational Tail(Rational p, int from, int to)
            => Enumerable.Range(from, to - from + 1)
                .Aggregate(Rational.Zero, (s, i) => s + (Rational)Choose(n, i) * Rational.Pow(p, i) * Rational.Pow(Rational.One - p, n - i));
        var target = new Rational(1, 40);
        var slack = new Rational(1, BigInteger.Pow(10, 17));
        if (k == 0)
        {
            Assert.Equal(Rational.Zero, interval.Lower);
        }
        else
        {
            Assert.True(Rational.Abs(Tail(interval.Lower, k, n) - target) < slack);
            Assert.True(Tail(interval.Lower, k, n) < target);
        }

        if (k == n)
        {
            Assert.Equal(Rational.One, interval.Upper);
        }
        else
        {
            Assert.True(Rational.Abs(Tail(interval.Upper, 0, k) - target) < slack);
            Assert.True(Tail(interval.Upper, 0, k) <= target);
        }
    }

    [Fact]
    public void Clopper_Pearson_reaches_its_largest_sample()
    {
        // exchanging successes and failures reflects the interval
        var few = ConfidenceIntervals.ProportionClopperPearson(700, 2000);
        var many = ConfidenceIntervals.ProportionClopperPearson(1300, 2000);
        Assert.Equal(Rational.One, few.Lower + many.Upper);
        Assert.Equal(Rational.One, few.Upper + many.Lower);

        // the normal approximation 0.35 -+ 1.96 sqrt(0.35 * 0.65 / 2000) = 0.3291, 0.3709, widened by about 1/(2n)
        Assert.Equal(0.3291, few.Lower.ToDouble(), 0.0005);
        Assert.Equal(0.3713, few.Upper.ToDouble(), 0.0005);
    }

    [Fact]
    public void Invalid_input_is_refused()
    {
        Assert.Throws<ArgumentException>(() => ExactTests.Fisher(new[,] { { 1, 2 } }));
        Assert.Throws<ArgumentException>(() => ExactTests.Fisher(new int[2, 3], Alternative.Greater));
        Assert.Throws<ArgumentException>(() => ExactTests.MannWhitney(R(), R(1)));
        Assert.Throws<ArgumentException>(() => ExactTests.WilcoxonSignedRank(R(0, 0)));
    }
}
