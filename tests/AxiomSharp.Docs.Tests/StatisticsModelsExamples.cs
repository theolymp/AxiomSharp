using AxiomSharp.Core.Expressions;
using AxiomSharp.Statistics;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/statistics.md: distributions, chains, queues, models and information measures.</summary>
public class StatisticsModelsExamples
{
    [Fact]
    public void MoreDistributions()
    {
        #region MoreDistributions
        var waiting = new NegativeBinomialDistribution(3, new Rational(1, 2)).ProbabilityMass(5);   // 3/16
        var counts = new MultinomialDistribution(4, new Rational(1, 2), new Rational(1, 4), new Rational(1, 4));
        var mass = counts.ProbabilityMass(2, 1, 1);                                                // 3/16
        var pareto = new ParetoDistribution(1, 3);
        var tail = pareto.SurvivalProbability(2);                                                  // 1/8
        var cauchy = new CauchyDistribution(0, 1).Quantile(new Rational(3, 4));                    // 1 (30 digits)
        #endregion

        Assert.Equal(new Rational(3, 16), waiting);
        Assert.Equal(new Rational(3, 16), mass);
        Assert.Equal(new Rational(1, 8), tail);
        Assert.True(Rational.Abs(cauchy - 1) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void DistributionMoments()
    {
        #region DistributionMoments
        var waiting = new ExponentialDistribution(2);
        var third = waiting.RawMoment(3);                                       // 3!/2^3 = 3/4
        var skew = new LaplaceDistribution(1, 2).Skewness;                      // 0
        var t = Expression.Variable("t");
        var mgf = waiting.MomentGeneratingFunction(t);                          // 2/(2 - t) for t < 2
        var pgf = new PoissonDistribution(3).ProbabilityGeneratingFunction(t);  // exp(3 (t - 1))
        #endregion

        Assert.Equal(Expression.Constant(new Rational(3, 4)), third);
        Assert.Equal(Expression.Constant(0), skew);
        Assert.Equal(new Rational(2), mgf.Value.Evaluate(("t", 1)));
        Assert.True(mgf.Domain.Holds(t.Is(1)));
        Assert.False(mgf.Domain.Holds(t.Is(2)));
        Assert.Equal(Rational.One, pgf.Value.Evaluate(("t", 1)));
    }

    [Fact]
    public void MarkovChains()
    {
        #region MarkovChains
        // a walk on 0..3 that stops at both ends
        Rational half = new(1, 2);
        var ruin = new MarkovChain(new Rational[,] { { 1, 0, 0, 0 }, { half, 0, half, 0 }, { 0, half, 0, half }, { 0, 0, 0, 1 } });
        var win = ruin.HittingProbabilities(3);           // 0, 1/3, 2/3, 1
        var duration = ruin.ExpectedAbsorptionTimes();    // 0, 2, 2, 0
        var limits = ruin.StationaryDistributions;        // two: all mass on 0, or all on 3
        #endregion

        Assert.Equal([0, new Rational(1, 3), new Rational(2, 3), 1], win);
        Assert.Equal([0, 2, 2, 0], duration);
        Assert.Equal(2, limits.Count);
    }

    [Fact]
    public void QueueFiguresSample()
    {
        #region Queues
        var queue = Queues.MMc(arrivalRate: 5, serviceRate: 2, servers: 3);
        var idle = queue.EmptyProbability;       // 4/89
        var waiting = queue.MeanInQueue;         // 625/178

        var machine = new ContinuousTimeMarkovChain(new Rational[,] { { -1, 1 }, { 2, -2 } });
        var share = machine.StationaryDistributions[0];   // 2/3, 1/3
        #endregion

        Assert.Equal(new Rational(4, 89), idle);
        Assert.Equal(new Rational(625, 178), waiting);
        Assert.Equal([new Rational(2, 3), new Rational(1, 3)], share);
    }

    [Fact]
    public void AnovaTables()
    {
        #region AnovaTables
        var table = Anova.TwoWay(new Rational[,] { { 4, 6, 8 }, { 5, 9, 13 } });
        var f = table["Columns"].F;                       // 9
        var fit = Regression.Multiple(new Rational[,] { { 0 }, { 1 }, { 2 }, { 3 } }, [1, 3, 4, 8]);
        var covariance = fit.CoefficientCovariance![1, 1];   // 9/50
        #endregion

        Assert.Equal(9, f);
        Assert.Equal(new Rational(9, 50), covariance);
    }

    [Fact]
    public void OrderStatisticsSample()
    {
        #region OrderStatistics
        Rational third = new(1, 3);
        var die = new FiniteDistribution([1, 2, 3], [third, third, third]);
        var largest = die.OrderStatistic(k: 3, n: 3);
        var chance = largest.ProbabilityMass(3);                     // 19/27
        var median = new UniformOrderStatistic(2, 3).Mean;           // 1/2
        var last = new ExponentialOrderStatistic(3, 3, 1).Mean;      // 11/6
        #endregion

        Assert.Equal(new Rational(19, 27), chance);
        Assert.Equal(new Rational(1, 2), median);
        Assert.Equal(new Rational(11, 6), last);
    }

    [Fact]
    public void InformationSample()
    {
        #region Information
        Rational[] p = [new(1, 2), new(1, 4), new(1, 4)];
        var entropy = InformationMeasures.Entropy(p);              // 3/2 bits
        var code = InformationMeasures.HuffmanCode(p);             // words of length 1, 2, 2
        var divergence = InformationMeasures.KullbackLeibler(p, [1, 0, 0]);   // infinite
        #endregion

        Assert.Equal(new Rational(3, 2), entropy.Evaluate(EvaluationContext.Empty));
        Assert.Equal(new Rational(3, 2), code.ExpectedLength);
        Assert.True(divergence.IsInfinite);
    }

    [Fact]
    public void MaximumLikelihoodSample()
    {
        #region MaximumLikelihood
        Rational[] data = [1, 2, 4, 9];
        var (mean, variance) = MaximumLikelihood.Normal(data);   // 4, 19/2
        var rate = MaximumLikelihood.Exponential(data);          // 1/4
        var (minimum, shape) = MaximumLikelihood.Pareto(data);   // 1, 4 / ln 72
        #endregion

        Assert.Equal((4, new Rational(19, 2)), (mean, variance));
        Assert.Equal(new Rational(1, 4), rate);
        Assert.Equal(1, minimum);
        Assert.Equal(4 / Math.Log(72), shape.Evaluate(EvaluationContext.Empty).ToDouble(), 1e-12);
    }
}
