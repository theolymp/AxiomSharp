using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Optimization;
using Xunit;

namespace AxiomSharp.Optimization.Tests;

public class GameTheoryTests
{
    private static Rational R(long n, long d) => new(n, d);

    private static Rational Dot(IReadOnlyList<Rational> x, Func<int, Rational> f)
        => x.Select((v, i) => v * f(i)).Aggregate(Rational.Zero, (a, b) => a + b);

    [Fact]
    public void RandomMatrixGamesSatisfyTheMinimaxConditions()
    {
        var random = new Random(3);
        for (int run = 0; run < 100; run++)
        {
            int m = random.Next(1, 6), n = random.Next(1, 6);
            var a = new Rational[m, n];
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    a[i, j] = random.Next(-3, 4);
                }
            }

            var s = GameTheory.SolveMatrixGame(a);
            Assert.Equal((Rational.One, Rational.One), (Dot(s.Row, _ => 1), Dot(s.Column, _ => 1)));
            Assert.All(s.Row.Concat(s.Column), v => Assert.False(v.IsNegative));
            for (int j = 0; j < n; j++)
            {
                Assert.True(Dot(s.Row, i => a[i, j]) >= s.Value);
            }

            for (int i = 0; i < m; i++)
            {
                Assert.True(Dot(s.Column, j => a[i, j]) <= s.Value);
            }
        }
    }

    [Fact]
    public void BattleOfTheSexesHasThreeEquilibria()
    {
        var result = GameTheory.NashEquilibria(new Rational[,] { { 2, 0 }, { 0, 1 } }, new Rational[,] { { 1, 0 }, { 0, 2 } });
        Assert.False(result.IsDegenerate);
        Assert.Equal(3, result.Equilibria.Length);
        var mixed = result.Equilibria.Single(e => !e.Row.Contains(1));
        Assert.Equal([R(2, 3), R(1, 3)], mixed.Row.ToArray());
        Assert.Equal([R(1, 3), R(2, 3)], mixed.Column.ToArray());
        Assert.Equal((R(2, 3), R(2, 3)), (mixed.RowPayoff, mixed.ColumnPayoff));
    }

    [Fact]
    public void DegenerateGameIsReported()
    {
        // the column player is indifferent against the first row: a segment of equilibria with the ends below
        var result = GameTheory.NashEquilibria(new Rational[,] { { 1, 1 }, { 0, 0 } }, new Rational[,] { { 1, 1 }, { 0, 1 } });
        Assert.True(result.IsDegenerate);
        Assert.Equal(2, result.Equilibria.Count(e => e.Row[0] == 1));
    }

    [Fact]
    public void EveryReportedEquilibriumHasNoProfitableDeviation()
    {
        var random = new Random(11);
        for (int run = 0; run < 50; run++)
        {
            var a = new Rational[3, 4];
            var b = new Rational[3, 4];
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    (a[i, j], b[i, j]) = (random.Next(-20, 21), random.Next(-20, 21));
                }
            }

            var result = GameTheory.NashEquilibria(a, b);
            Assert.NotEmpty(result.Equilibria);
            foreach (var e in result.Equilibria)
            {
                Assert.All(Enumerable.Range(0, 3), i => Assert.True(Dot(e.Column, j => a[i, j]) <= e.RowPayoff));
                Assert.All(Enumerable.Range(0, 4), j => Assert.True(Dot(e.Row, i => b[i, j]) <= e.ColumnPayoff));
            }

            // a non-degenerate game has an odd number of equilibria
            Assert.True(result.IsDegenerate || result.Equilibria.Length % 2 == 1);
        }
    }

    [Fact]
    public void DominanceAlsoByMixedStrategies()
    {
        // the third row is below the average of the first two, but below neither of them alone
        var a = new Rational[,] { { 3, 0 }, { 0, 3 }, { 1, 1 } };
        var result = GameTheory.EliminateDominated(a, new Rational[3, 2]);
        Assert.Equal([0, 1], result.Rows.ToArray());
        Assert.Equal([0, 1], result.Columns.ToArray());
        // prisoners' dilemma: only mutual defection survives
        var dilemma = GameTheory.EliminateDominated(new Rational[,] { { 3, 0 }, { 5, 1 } }, new Rational[,] { { 3, 5 }, { 0, 1 } });
        Assert.Equal([1], dilemma.Rows.ToArray());
        Assert.Equal([1], dilemma.Columns.ToArray());
    }

    [Fact]
    public void ShapleyValueOfSimpleGames()
    {
        // glove game: player 0 owns a left glove, players 1 and 2 a right one each
        var gloves = GameTheory.ShapleyValue(3, s => s.Contains(0) && s.Count > 1 ? 1 : 0);
        Assert.Equal([R(2, 3), R(1, 6), R(1, 6)], gloves.ToArray());
        Assert.Throws<ArgumentException>(() => GameTheory.ShapleyValue(2, _ => 1));
    }
}
