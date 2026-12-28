using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class MaximumLikelihoodTests
{
    private static Rational Q(int a, int b) => new(a, b);

    private static double Value(AxiomSharp.Core.Expressions.Expression e) => e.Evaluate(EvaluationContext.Empty).ToDouble();

    // the estimate beats nearby parameter values
    private static void Maximises(Func<double, double> logLikelihood, double estimate)
    {
        foreach (var step in new[] { -1e-3, 1e-3 })
        {
            Assert.True(logLikelihood(estimate) > logLikelihood(estimate * (1 + step)));
        }
    }

    [Fact]
    public void DiscreteEstimatorsMaximiseTheLikelihood()
    {
        Rational[] data = [3, 5, 4, 8];
        double Log(DiscreteDistribution d) => data.Sum(x => Math.Log(d.ProbabilityMass(x).ToDouble()));
        Assert.Equal((Rational)5, MaximumLikelihood.Poisson(data));
        Assert.Equal(Q(1, 5), MaximumLikelihood.Geometric(data));
        Assert.Equal(Q(1, 2), MaximumLikelihood.Binomial(data, 10));
        Assert.Equal(Q(3, 5), MaximumLikelihood.NegativeBinomial(data, 3));
        Maximises(p => Log(new GeometricDistribution(new Rational((long)Math.Round(p * 1e9), 1_000_000_000))), 0.2);
        Maximises(p => Log(new BinomialDistribution(10, new Rational((long)Math.Round(p * 1e9), 1_000_000_000))), 0.5);
        Assert.Equal(Q(3, 4), MaximumLikelihood.Bernoulli([1, 1, 0, 1]));
        Assert.Equal([Q(1, 5), Q(4, 5), 0], MaximumLikelihood.Multinomial([2, 8, 0]));
        Assert.Equal((3, 8), MaximumLikelihood.DiscreteUniform(data));
    }

    [Fact]
    public void ContinuousEstimators()
    {
        Rational[] data = [1, 2, 4, 9];
        double[] x = [1, 2, 4, 9];
        Assert.Equal((4, Q(19, 2)), MaximumLikelihood.Normal(data));
        Assert.Equal(Q(1, 4), MaximumLikelihood.Exponential(data));
        Assert.Equal(Q(1, 2), MaximumLikelihood.GammaRate(data, 2));
        Assert.Equal((1, 9), MaximumLikelihood.Uniform(data));
        Assert.Equal((3, Q(5, 2)), MaximumLikelihood.Laplace(data));

        var scale = Value(MaximumLikelihood.WeibullScale(data, 2));
        Assert.Equal(Math.Sqrt(102.0 / 4), scale, 1e-12);
        Maximises(s => x.Sum(v => Math.Log(2 * v / (s * s)) - v * v / (s * s)), scale);

        var (minimum, shape) = MaximumLikelihood.Pareto(data);
        Assert.Equal(Rational.One, minimum);
        Maximises(a => x.Sum(v => Math.Log(a) - (a + 1) * Math.Log(v)), Value(shape));

        var (mu, variance) = MaximumLikelihood.LogNormal(data);
        var mean = x.Average(Math.Log);
        Assert.Equal(mean, Value(mu), 1e-12);
        Assert.Equal(x.Average(v => Math.Pow(Math.Log(v) - mean, 2)), Value(variance), 1e-12);
    }

    [Fact]
    public void DataWithoutAnEstimate()
    {
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Poisson([0, 0]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Poisson([Q(1, 2)]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Bernoulli([2]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Geometric([0]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Normal([3, 3]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Uniform([3]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Pareto([2, 2]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Exponential([0]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.LogNormal([-1, 2]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Multinomial([0, 0]));
        Assert.Throws<ArgumentException>(() => MaximumLikelihood.Exponential([]));
    }
}
