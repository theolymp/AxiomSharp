using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

/// <summary>The exact tests compared with plain enumeration of the null distribution.</summary>
public class ExactRankAndCountTests
{
    private static IEnumerable<T[]> Permutations<T>(T[] items)
    {
        if (items.Length <= 1)
        {
            yield return items;
            yield break;
        }

        for (int i = 0; i < items.Length; i++)
        {
            foreach (var rest in Permutations([.. items[..i], .. items[(i + 1)..]]))
            {
                yield return [items[i], .. rest];
            }
        }
    }

    private static Rational[] MidRanks(Rational[] v)
        => [.. v.Select(a => new Rational(2 * v.Count(x => x < a) + v.Count(x => x == a) + 1, 2))];

    private static Rational Share(IEnumerable<bool> hits)
    {
        var list = hits.ToList();
        return new Rational(list.Count(h => h), list.Count);
    }

    [Fact]
    public void Kruskal_Wallis_equals_enumeration_with_ties()
    {
        Rational[][] groups = [[1, 2, 2], [3, 5, 2], [4, 6]];
        var ranks = MidRanks([.. groups.SelectMany(g => g)]);
        // H is increasing in sum R_j^2 / n_j
        static Rational S(Rational[] r)
        {
            Rational a = r[0] + r[1] + r[2], b = r[3] + r[4] + r[5], c = r[6] + r[7];
            return a * a / 3 + b * b / 3 + c * c / 2;
        }

        var observed = S(ranks);
        var result = ExactTests.KruskalWallis(groups);
        Assert.Equal(Share(Permutations(ranks).Select(p => S(p) >= observed)), result.PValue);
        Assert.Equal(AdvancedHypothesisTesting.KruskalWallisTest(groups).TestStatistic, result.TestStatistic);
    }

    [Fact]
    public void Friedman_equals_enumeration_with_ties()
    {
        Rational[][] blocks = [[1, 2, 3], [2, 2, 5], [1, 3, 4], [3, 1, 4]];
        var rows = blocks.Select(MidRanks).ToArray();
        static Rational S(IReadOnlyList<Rational[]> r)
            => Enumerable.Range(0, 3).Select(j => r.Aggregate(Rational.Zero, (s, row) => s + row[j]))
                .Aggregate(Rational.Zero, (s, c) => s + c * c);

        var observed = S(rows);
        var all = from a in Permutations(rows[0])
                  from b in Permutations(rows[1])
                  from c in Permutations(rows[2])
                  from d in Permutations(rows[3])
                  select S([a, b, c, d]) >= observed;
        var result = ExactTests.Friedman(blocks);
        Assert.Equal(Share(all), result.PValue);
        // ranks: (1,2,3), (3/2,3/2,3), (1,2,3), (2,1,3): column sums 11/2, 13/2, 12, minus b(k+1)/2 = 8;
        // Q = 12 (25/4 + 9/4 + 16) / (4*3*4 - 6/2) = 294/45 = 98/15
        Assert.Equal(new Rational(98, 15), result.TestStatistic);
    }

    [Fact]
    public void Permutation_test_equals_enumeration()
    {
        Rational[] a = [new(1, 2), 3, new(7, 3)], b = [0, 1, new(1, 2), 2];
        Rational[] pooled = [.. a, .. b];
        var total = pooled.Aggregate(Rational.Zero, (s, x) => s + x);
        Rational Difference(Rational[] p)
        {
            var first = p[0] + p[1] + p[2];
            return first / 3 - (total - first) / 4;
        }

        var observed = Difference(pooled);
        foreach (var alternative in Enum.GetValues<Alternative>())
        {
            var result = ExactTests.Permutation(a, b, alternative);
            Assert.Equal(observed, result.TestStatistic);
            Assert.Equal(Share(Permutations(pooled).Select(p => alternative switch
            {
                Alternative.Greater => Difference(p) >= observed,
                Alternative.Less => Difference(p) <= observed,
                _ => Rational.Abs(Difference(p)) >= Rational.Abs(observed),
            })), result.PValue);
        }
    }

    [Fact]
    public void Binomial_and_McNemar()
    {
        // B(5, 1/3): weights 32, 80, 80, 40, 10, 1 over 243
        Assert.Equal(new Rational(51, 243), ExactTests.Binomial(3, 5, new Rational(1, 3), Alternative.Greater).PValue);
        Assert.Equal(new Rational(232, 243), ExactTests.Binomial(3, 5, new Rational(1, 3), Alternative.Less).PValue);
        Assert.Equal(new Rational(83, 243), ExactTests.Binomial(3, 5, new Rational(1, 3)).PValue);
        // 9 against 2 discordant pairs: 2 (1 + 11 + 55) / 2^11
        Assert.Equal(new Rational(67, 1024), ExactTests.McNemar(9, 2).PValue);
        Assert.Equal(new Rational(67, 2048), ExactTests.McNemar(9, 2, Alternative.Greater).PValue);
        Assert.Equal(Rational.One, ExactTests.McNemar(3, 3).PValue);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExactTests.McNemar(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExactTests.Binomial(1, 2, Rational.One));
    }

    [Fact]
    public void Kolmogorov_tail_has_the_known_small_cases()
    {
        // n = 1: D = max(U, 1 - U), P(D >= d) = 2 - 2d for d >= 1/2
        Assert.Equal(new Rational(1, 2), ExactTests.KolmogorovSmirnovTail(1, new Rational(3, 4)));
        // n = 1, one-sided: P(1 - U >= d) = 1 - d
        Assert.Equal(new Rational(1, 4), ExactTests.KolmogorovSmirnovTail(1, new Rational(3, 4), Alternative.Greater));
        // n = 2, 1/4 <= d <= 1/2: P(D < d) = 2 (2d - 1/2)^2
        Assert.Equal(new Rational(49, 50), ExactTests.KolmogorovSmirnovTail(2, new Rational(3, 10)));
    }

    [Theory]
    [InlineData(5, 3, 10)]
    [InlineData(7, 2, 9)]
    [InlineData(12, 1, 3)]
    public void One_sided_Kolmogorov_equals_the_Birnbaum_Tingey_sum(int n, int num, int den)
    {
        // P(D+ >= d) = d sum_{j <= n(1-d)} C(n,j) (d + j/n)^(j-1) (1 - d - j/n)^(n-j)
        var d = new Rational(num, den);
        var sum = Rational.Zero;
        var choose = Rational.One;
        for (int j = 0; new Rational(j, n) <= 1 - d; j++)
        {
            var u = d + new Rational(j, n);
            var term = choose * (j == 0 ? 1 / u : Power(u, j - 1)) * Power(1 - u, n - j);
            sum += term;
            choose = choose * (n - j) / (j + 1);
        }

        Assert.Equal(d * sum, ExactTests.KolmogorovSmirnovTail(n, d, Alternative.Greater));

        static Rational Power(Rational x, int k)
        {
            var result = Rational.One;
            for (int i = 0; i < k; i++)
            {
                result *= x;
            }

            return result;
        }
    }

    [Theory]
    [InlineData(new[] { 1, 2, 3 }, new[] { 4, 5, 6, 7 })]
    [InlineData(new[] { 1, 4, 4, 6 }, new[] { 2, 4, 5 })]
    [InlineData(new[] { 2, 3 }, new[] { 2, 3 })]
    public void Two_sample_Kolmogorov_equals_enumeration(int[] x, int[] y)
    {
        Rational[] a = [.. x.Select(v => (Rational)v)], b = [.. y.Select(v => (Rational)v)];
        Rational[] pooled = [.. a, .. b];
        Rational Distance(Rational[] p, Alternative alternative)
            => pooled.Select(t =>
            {
                var d = new Rational(p[..a.Length].Count(v => v <= t), a.Length) - new Rational(p[a.Length..].Count(v => v <= t), b.Length);
                return alternative switch { Alternative.Greater => d, Alternative.Less => -d, _ => Rational.Abs(d) };
            }).Aggregate(Rational.Zero, (m, d) => d > m ? d : m);

        foreach (var alternative in Enum.GetValues<Alternative>())
        {
            var observed = Distance(pooled, alternative);
            var result = ExactTests.KolmogorovSmirnov(a, b, alternative);
            Assert.Equal(observed, result.TestStatistic);
            Assert.Equal(Share(Permutations(pooled).Select(p => Distance(p, alternative) >= observed)), result.PValue);
        }
    }

    [Theory]
    [InlineData(new[] { 1, 2, 3, 4, 5, 6 }, new[] { 2, 1, 4, 3, 6, 5 })]
    [InlineData(new[] { 1, 1, 2, 3, 3, 3 }, new[] { 2, 1, 1, 3, 3, 2 })]
    [InlineData(new[] { 1, 2, 3, 4, 5 }, new[] { 1, 1, 2, 2, 3 })]
    public void Kendall_equals_enumeration(int[] x, int[] y)
    {
        long S(int[] b)
        {
            long s = 0;
            for (int i = 0; i < x.Length; i++)
            {
                for (int j = i + 1; j < x.Length; j++)
                {
                    s += Math.Sign(x[j] - x[i]) * Math.Sign(b[j] - b[i]);
                }
            }

            return s;
        }

        long observed = S(y);
        foreach (var alternative in Enum.GetValues<Alternative>())
        {
            var result = ExactTests.Kendall(x.Select(v => (Rational)v), y.Select(v => (Rational)v), alternative);
            Assert.Equal((Rational)observed, result.TestStatistic);
            Assert.Equal(Share(Permutations(y).Select(b => alternative switch
            {
                Alternative.Greater => S(b) >= observed,
                Alternative.Less => S(b) <= observed,
                _ => Math.Abs(S(b)) >= Math.Abs(observed),
            })), result.PValue);
        }
    }

    [Fact]
    public void Limits_are_reported()
    {
        Rational[] many = [.. Enumerable.Range(0, 30).Select(i => (Rational)i)];
        Assert.Throws<ArgumentException>(() => ExactTests.KruskalWallis([many[..20], many[10..], many[5..25]]));
        Assert.Throws<ArgumentException>(() => ExactTests.Friedman([many[..8], many[..8]]));
        Assert.Throws<ArgumentException>(() => ExactTests.KruskalWallis([[1, 1], [1]]));
    }

    [Fact]
    public void Kendall_uses_the_variable_with_fewer_states()
    {
        // y has almost no ties, x has two values: only the states over x stay small
        var x = Enumerable.Range(0, 40).Select(i => (Rational)(i < 20 ? 0 : 1)).ToArray();
        var y = Enumerable.Range(0, 40).Select(i => (Rational)Math.Max(i, 1)).ToArray();

        var result = ExactTests.Kendall(x, y);

        Assert.Equal(ExactTests.Kendall(y, x).PValue, result.PValue);
        // complete separation: only the two extreme choices of the 20 values of one group (the tie lies inside a group)
        BigInteger choose = 1;
        for (int j = 1; j <= 20; j++)
        {
            choose = choose * (20 + j) / j;
        }

        Assert.Equal(new Rational(2, choose), result.PValue);
    }
}
