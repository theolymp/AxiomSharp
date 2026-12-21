using AxiomSharp.Core.Expressions;
using AxiomSharp.Statistics;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/statistics.md.</summary>
public class StatisticsExamples
{
    private static readonly Rational[] Data = [2, 4, 4, 4, 5, 5, 7, 9];

    [Fact]
    public void LocationAndSpread()
    {
        #region LocationAndSpread
        Rational[] data = [2, 4, 4, 4, 5, 5, 7, 9];

        Rational mean = DescriptiveStatistics.Mean(data);                 // 5
        Rational median = DescriptiveStatistics.Median(data);             // (4 + 5) / 2 = 9/2
        var mode = DescriptiveStatistics.Mode(data);                      // [4]

        Rational sampleVar = DescriptiveStatistics.Variance(data);        // 32/7  (divisor n - 1)
        Rational populationVar = DescriptiveStatistics.Variance(data, sample: false); // 4  (divisor n)
        Rational range = DescriptiveStatistics.Range(data);               // 9 - 2 = 7
        #endregion

        Assert.Equal(new Rational(5), mean);
        Assert.Equal(new Rational(9, 2), median);
        Assert.Equal(new Rational(4), Assert.Single(mode));
        Assert.Equal(new Rational(32, 7), sampleVar);
        Assert.Equal(new Rational(4), populationVar);
        Assert.Equal(new Rational(7), range);
    }

    [Fact]
    public void ApproximateDescriptive()
    {
        #region ApproximateDescriptive
        double[] measured = [2.0, 4.0, 4.0, 4.0, 5.0, 5.0, 7.0, 9.0];
        double mean = DescriptiveStatistics.Mean(measured);                       // 5.0
        double sd = DescriptiveStatistics.StandardDeviation(measured, sample: false); // 2.0
        Real precise = DescriptiveStatistics.Median<Real>([1, 2]);                // 3/2 as a constructive real
        Rational exact = DescriptiveStatistics.Mean([1, 2]);                      // 3/2: integers stay exact
        double iqr = DescriptiveStatistics.InterquartileRange(measured);           // Q3 - Q1 = 5.5 - 4 = 1.5
        double skew = DescriptiveStatistics.Skewness(measured);                    // m3 / m2^(3/2) = 0.65625
        double r = DescriptiveStatistics.Correlation(measured, measured.Select(x => 2 * x + 1));   // 1 (linear)
        #endregion
        Assert.Equal(1.5, iqr, 12);
        Assert.Equal(0.65625, skew, 12);
        Assert.Equal(1.0, r, 12);
        Assert.Equal(-0.21875, DescriptiveStatistics.Kurtosis(measured), 12);
        Assert.Equal(8.0, DescriptiveStatistics.Covariance(measured, measured.Select(x => 2 * x + 1), sample: false), 12);
        Assert.Equal(7.6, DescriptiveStatistics.Quantile(measured, 0.9), 12);   // h = 6.3: 7 + 0.3 (9 - 7)

        // same data as LocationAndSpread: mean 5, population variance 4
        Assert.Equal(5.0, mean);
        Assert.Equal(2.0, sd, 12);
        Assert.Equal(1.5, precise.ToDouble(), 12);
        Assert.Equal(new Rational(3, 2), exact);
        Assert.Equal(32.0 / 7, DescriptiveStatistics.Variance(measured), 12);
        Assert.Equal(4.5, DescriptiveStatistics.Median(measured));
    }

    [Fact]
    public void QuantilesExact()
    {
        #region QuantilesExact
        Rational[] data = [2, 4, 4, 4, 5, 5, 7, 9];

        // Linear interpolation between order statistics at position p * (n - 1) (zero based):
        Rational q1 = DescriptiveStatistics.FirstQuartile(data);          // position 7/4 -> 4
        Rational q3 = DescriptiveStatistics.ThirdQuartile(data);          // position 21/4 -> 5 * 3/4 + 7 * 1/4 = 11/2
        Rational iqr = DescriptiveStatistics.InterquartileRange(data);    // 11/2 - 4 = 3/2
        Rational p90 = DescriptiveStatistics.Quantile(data, 9.Over(10)); // position 63/10
        #endregion

        Assert.Equal(new Rational(4), q1);
        Assert.Equal(new Rational(11, 2), q3);
        Assert.Equal(new Rational(3, 2), iqr);
        // sorted[6] = 7, sorted[7] = 9, weight 3/10: 7 * 7/10 + 9 * 3/10 = 38/5
        Assert.Equal(new Rational(38, 5), p90);
    }

    [Fact]
    public void MeansFamily()
    {
        #region MeansFamily
        Rational[] values = [1, 2, 4];

        Rational harmonic = DescriptiveStatistics.HarmonicMean(values);   // 3 / (1 + 1/2 + 1/4) = 12/7
        Rational weighted = DescriptiveStatistics.WeightedMean(
            [1, 2, 3], [1, 1, 2]);                                        // (1 + 2 + 6) / 4 = 9/4
        Rational mad = DescriptiveStatistics.MeanAbsoluteDeviation(Data); // mean of |x - 5| = 3/2
        #endregion

        Assert.Equal(new Rational(12, 7), harmonic);
        Assert.Equal(new Rational(9, 4), weighted);
        Assert.Equal(new Rational(3, 2), mad);
    }

    [Fact]
    public void CovarianceAndRanks()
    {
        #region CovarianceAndRanks
        Rational[] x = [1, 2, 3, 4];
        Rational[] y = [2, 4, 6, 8];

        Rational sampleCov = DescriptiveStatistics.Covariance(x, y);                 // 10/3
        Rational populationCov = DescriptiveStatistics.Covariance(x, y, sample: false); // 5/2

        // Tied values share the average of the ranks they occupy (needed for Spearman's rho):
        List<Rational> ranks = DescriptiveStatistics.ComputeRanks([10, 20, 20, 30]); // 1, 5/2, 5/2, 4
        #endregion

        Assert.Equal(new Rational(10, 3), sampleCov);
        Assert.Equal(new Rational(5, 2), populationCov);
        Assert.Equal([new Rational(1), new Rational(5, 2), new Rational(5, 2), new Rational(4)], ranks);
    }

    [Fact]
    public void ExactDiscreteDistributions()
    {
        #region ExactDiscreteDistributions
        var binomial = new BinomialDistribution(4, 1.Over(2));
        Rational pmf = binomial.ProbabilityMass(2);          // C(4,2) / 2^4 = 3/8
        Rational cdf = binomial.CumulativeProbability(2);    // (1 + 4 + 6) / 16 = 11/16
        Rational mean = binomial.Mean;                                     // n p = 2
        Rational variance = binomial.Variance;                             // n p (1 - p) = 1

        var geometric = new GeometricDistribution(1.Over(6));
        Rational firstSixOnThrow3 = geometric.ProbabilityMass(3); // (5/6)^2 * 1/6 = 25/216
        Rational expectedThrows = geometric.Mean;                          // 1/p = 6
        #endregion

        Assert.Equal(new Rational(3, 8), pmf);
        Assert.Equal(new Rational(11, 16), cdf);
        Assert.Equal(new Rational(2), mean);
        Assert.Equal(new Rational(1), variance);
        Assert.Equal(new Rational(25, 216), firstSixOnThrow3);
        Assert.Equal(new Rational(6), expectedThrows);
    }

    [Fact]
    public void UniformDistribution_Exact()
    {
        #region UniformDistribution
        var u = new UniformDistribution(0, 4);

        Rational density = u.ProbabilityDensity(1);          // 1 / (b - a) = 1/4
        Rational cdf = u.CumulativeProbability(1);           // (x - a) / (b - a) = 1/4
        Rational variance = u.Variance;                                    // (b - a)^2 / 12 = 4/3
        #endregion

        Assert.Equal(new Rational(1, 4), density);
        Assert.Equal(new Rational(1, 4), cdf);
        Assert.Equal(new Rational(4, 3), variance);
    }

    [Fact]
    public void BayesianBetaBinomial()
    {
        #region BayesianBetaBinomial
        // Uniform prior Beta(1, 1), 7 successes in 10 trials -> posterior Beta(8, 4).
        var posterior = BayesianInference.BetaBinomialConjugate(
            priorAlpha: 1, priorBeta: 1,
            successes: 7, trials: 10);

        Rational mean = posterior.PosteriorMean;          // 8 / 12 = 2/3
        Rational variance = posterior.PosteriorVariance;  // 8 * 4 / (12^2 * 13) = 2/117

        // Model comparison with Bayes factors:
        Rational bf = BayesianInference.BayesFactor(6, 2); // 3
        string verdict = BayesianInference.InterpretBayesFactor(bf);                  // "Substantial evidence for M1"
        var weights = BayesianInference.PosteriorModelProbabilities(
            [3, 1],
            [1.Over(2), 1.Over(2)]);                                // 3/4, 1/4
        #endregion

        Assert.Equal(new Rational(2, 3), mean);
        Assert.Equal(new Rational(2, 117), variance);
        Assert.Equal(new Rational(3), bf);
        Assert.Equal("Substantial evidence for M1", verdict);
        Assert.Equal([new Rational(3, 4), new Rational(1, 4)], weights);
    }

    [Fact]
    public void OneWayAnova_FStatistic()
    {
        #region OneWayAnova
        List<IEnumerable<Rational>> groups = [[1, 2, 3], [2, 3, 4], [3, 4, 5]];

        // SSB = 6 (df 2), SSW = 6 (df 6)  ->  F = (6/2) / (6/6) = 3
        var result = StatisticalTests.OneWayANOVA(groups);
        Rational f = result.TestStatistic;
        #endregion

        Assert.Equal(new Rational(3), f);
    }

    [Fact]
    public void ChiSquaredIndependence_Statistic()
    {
        #region ChiSquaredIndependence
        int[,] table =
        {
            { 20, 30 },
            { 30, 20 },
        };

        // All expected counts are 25, so chi^2 = 4 * (5^2 / 25) = 4 with (2-1)(2-1) = 1 degree of freedom.
        var result = AdvancedHypothesisTesting.ChiSquareIndependenceTest(table);
        #endregion

        Assert.Equal(new Rational(4), result.TestStatistic);
        Assert.Equal(1, result.DegreesOfFreedom);
    }

    [Fact]
    public void TimeSeries_DifferencesAndAutocorrelation()
    {
        #region TimeSeries
        Rational[] series = [1, 4, 9, 16, 25];

        var first = TimeSeriesAnalysis.DifferenceSeries(series, 1);   // 3, 5, 7, 9
        var second = TimeSeriesAnalysis.DifferenceSeries(series, 2);  // 2, 2, 2

        // rho(k) = gamma(k) / gamma(0), gamma(k) = (1/n) sum (x_t - mean)(x_{t+k} - mean)
        var acf = TimeSeriesAnalysis.CalculateAutocorrelation([1, 2, 3, 4, 5], 2);
        #endregion

        Assert.Equal([new Rational(3), new Rational(5), new Rational(7), new Rational(9)], first);
        Assert.Equal([new Rational(2), new Rational(2), new Rational(2)], second);
        Assert.Equal(new Rational(1), acf.Autocorrelations[0]);
        Assert.Equal(new Rational(2, 5), acf.Autocorrelations[1]);
        Assert.Equal(new Rational(-1, 10), acf.Autocorrelations[2]);
    }

    [Fact]
    public void RootsInDescriptiveStatistics()
    {
        #region RootsInDescriptiveStatistics
        Rational[] data = [2, 4, 4, 4, 5, 5, 7, 9];

        Rational sigma = DescriptiveStatistics.StandardDeviation(data, sample: false);   // sqrt(4) = 2, exact
        Rational skew = DescriptiveStatistics.Skewness(data);                            // m3 / m2^(3/2) = (21/4) / 8 = 21/32
        Rational gm = DescriptiveStatistics.GeometricMean([1, 2, 4]);                    // (1*2*4)^(1/3) = 2
        Rational r = DescriptiveStatistics.Correlation([1, 2, 3, 4], [2, 1, 4, 3]);      // 3 / sqrt(5*5) = 3/5
        #endregion

        Assert.Equal(new Rational(2), sigma);
        Assert.Equal(new Rational(21, 32), skew);
        Assert.Equal(new Rational(2), gm);
        Assert.Equal(new Rational(3, 5), r);
    }

    [Fact]
    public void ContinuousDistributions()
    {
        #region ContinuousDistributions
        var z = NormalDistribution.Standard();
        Rational phi1 = z.CumulativeProbability(Rational.One);              // 0.8413447460685429...
        Rational z975 = z.Quantile(975.Over(1000));                // 1.959963984540054...

        var t = new StudentTDistribution(4);
        Rational t975 = t.Quantile(975.Over(1000));                // 2.776445105197799...

        var chi = new ChiSquaredDistribution(2);
        Rational cdf = chi.CumulativeProbability(5);                         // 1 - e^(-5/2)

        // ask for more digits through an evaluation context
        Rational precise = z.CumulativeProbability(Rational.One, EvaluationContext.Empty.WithDigits(50));
        #endregion

        Assert.True(Math.Abs(phi1.ToDouble() - 0.8413447460685429) < 1e-15);
        Assert.True(Math.Abs(z975.ToDouble() - 1.959963984540054) < 1e-14);
        Assert.True(Math.Abs(t975.ToDouble() - 2.7764451051977987) < 1e-13);
        Assert.True(Math.Abs(cdf.ToDouble() - (1 - Math.Exp(-2.5))) < 1e-15);
        Assert.True(Rational.Abs(precise - phi1) < Rational.Parse("1/1000000000000000000000000000"));
    }

    [Fact]
    public void TTestWithSteps()
    {
        #region TTestWithSteps
        // H0: mu = 10. Mean 12, s^2 = 5/2, standard error sqrt(1/2), t = 2 sqrt(2), df = 4.
        var solved = Steps.Capture(() =>
            StatisticalTests.OneSampleTTest([10, 12, 14, 11, 13], 10));

        var result = solved.Value;
        Console.WriteLine(solved.Steps);     // hypotheses, statistic, critical value, p-value, decision
        #endregion

        Assert.True(Math.Abs(result.TestStatistic.ToDouble() - 2 * Math.Sqrt(2)) < 1e-15);
        Assert.True(Math.Abs(result.CriticalValue!.Value.ToDouble() - 2.7764451051977987) < 1e-13);
        Assert.True(result.RejectNull);
        Assert.True(solved.Steps.Count >= 6);
    }

    [Fact]
    public void LinearRegressionWithSteps()
    {
        #region LinearRegressionWithSteps
        // Normal equations X'X b = X'y for the points (1,2), (2,3), (3,5), (4,4), solved exactly.
        var fit = Steps.Capture(() => Regression.Simple([1, 2, 3, 4], [2, 3, 5, 4]));

        Rational intercept = fit.Value.Coefficients[0];    // 3/2
        Rational slope = fit.Value.Coefficients[1];        // 4/5
        Rational r2 = fit.Value.RSquared;                  // 16/25
        #endregion

        Assert.Equal(new Rational(3, 2), intercept);
        Assert.Equal(new Rational(4, 5), slope);
        Assert.Equal(new Rational(16, 25), r2);
        Assert.Contains("Normal equations", fit.Steps.ToString());
    }
}
