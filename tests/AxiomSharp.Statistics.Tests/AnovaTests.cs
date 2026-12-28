using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class AnovaTests
{
    private static Rational Q(int a, int b) => new(a, b);

    [Fact]
    public void OneWayAgreesWithTheTestAndWithDummyRegression()
    {
        IReadOnlyList<IReadOnlyList<Rational>> groups = [[3, 5, 4], [8, 9, 7, 8], [5, 6]];
        var table = Anova.OneWay(groups);
        var test = StatisticalTests.OneWayANOVA(groups.Select(g => g.AsEnumerable()).ToList());
        Assert.Equal(test.TestStatistic, table["Groups"].F);
        Assert.Equal(test.PValue, table["Groups"].PValue);

        var design = new Rational[9, 2];
        var y = new List<Rational>();
        foreach (var (group, g) in groups.Select((x, i) => (x, i)))
        {
            foreach (var v in group)
            {
                if (g > 0)
                {
                    design[y.Count, g - 1] = 1;
                }

                y.Add(v);
            }
        }

        var fit = Regression.Multiple(design, y);
        Assert.Equal(table["Groups"].F, fit.FStatistic);
        Assert.Equal(table["Residual"].SumOfSquares, fit.ResidualSumOfSquares);
        Assert.Equal(table["Total"].SumOfSquares, fit.TotalSumOfSquares);
        Assert.Equal(table["Groups"].PValue, fit.FPValue);
    }

    [Fact]
    public void CoefficientCovarianceAndRankDeficiency()
    {
        var fit = Regression.Multiple(new Rational[,] { { 0 }, { 1 }, { 2 }, { 3 } }, [1, 3, 4, 8]);
        // s^2 = SSE/2, (X'X)^-1 = [[7/10, -3/10], [-3/10, 1/5]]
        Assert.Equal(Q(9, 10), fit.ResidualVariance);
        Assert.Equal(Q(63, 100), fit.CoefficientCovariance![0, 0]);
        Assert.Equal(Q(-27, 100), fit.CoefficientCovariance[0, 1]);
        Assert.Equal(Q(9, 50), fit.CoefficientCovariance[1, 1]);
        // one slope: F is the square of its t statistic
        var t = fit.TStatistics[1];
        Assert.Equal((t * t).ToDouble(), fit.FStatistic!.Value.ToDouble(), 1e-12);
        var exact = Regression.Multiple(new Rational[,] { { 0 }, { 1 }, { 2 } }, [1, 2, 3]);
        Assert.Null(exact.FStatistic);
        // exact fit: the standard errors are 0, so t = beta/0 is undefined and must not read as "not significant"
        Assert.Equal([Rational.Zero, Rational.Zero], exact.StandardErrors);
        Assert.Empty(exact.TStatistics);
        Assert.Empty(exact.PValues);
        Assert.Null(Regression.Multiple(new Rational[,] { { 0 }, { 1 } }, [1, 2]).CoefficientCovariance);
        Assert.Throws<ArgumentException>(() => Regression.Multiple(new Rational[,] { { 1, 2 }, { 2, 4 }, { 3, 6 }, { 4, 8 } }, [1, 2, 3, 5]));
    }

    [Fact]
    public void TwoWayMatchesBruteForceFits()
    {
        var table = Anova.TwoWay(new Rational[,] { { 4, 6, 8 }, { 5, 9, 13 } });
        // residual of the additive model: y - row mean - column mean + mean
        Rational[,] y = { { 4, 6, 8 }, { 5, 9, 13 } };
        Rational[] row = [6, 9], column = [Q(9, 2), Q(15, 2), Q(21, 2)];
        var sse = Rational.Zero;
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                var e = y[i, j] - row[i] - column[j] + Q(15, 2);
                sse += e * e;
            }
        }

        Assert.Equal(sse, table["Residual"].SumOfSquares);
        Assert.Equal((Rational)36, table["Columns"].SumOfSquares);
        Assert.Equal(Q(27, 2), table["Rows"].SumOfSquares);
        Assert.Equal((Rational)2, table["Residual"].DegreesOfFreedom);

        var replicated = Anova.TwoWay(new IReadOnlyList<Rational>[,] { { [1, 3], [4, 4] }, { [2, 6], [9, 11] } });
        Assert.Equal((Rational)12, replicated["Residual"].SumOfSquares);
        Assert.Equal(4, replicated["Residual"].DegreesOfFreedom);
        Assert.Equal(
            replicated["Total"].SumOfSquares,
            replicated.Rows.Where(r => r.Source != "Total").Aggregate(Rational.Zero, (s, r) => s + r.SumOfSquares));
        // cell means 2, 4, 4, 10: interaction contrast (2 - 4 - 4 + 10)^2 / 4 * 2
        Assert.Equal((Rational)8, replicated["Interaction"].SumOfSquares);
    }

    [Fact]
    public void InvalidDesignsAndExactFits()
    {
        Assert.Null(Anova.OneWay([[1, 1], [2, 2]])["Groups"].F);
        Assert.Throws<ArgumentException>(() => Anova.OneWay([[1, 2]]));
        Assert.Throws<ArgumentException>(() => Anova.OneWay([[1], [2]]));
        Assert.Throws<ArgumentException>(() => Anova.TwoWay(new Rational[,] { { 1, 2 } }));
        Assert.Throws<ArgumentException>(() => Anova.TwoWay(new IReadOnlyList<Rational>[,] { { [1], [2] }, { [3], [4, 5] } }));
    }
}
