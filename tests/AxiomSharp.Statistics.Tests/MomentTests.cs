using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class MomentTests
{
    private static double V(Expression e) => e.Evaluate(EvaluationContext.Empty).ToDouble();

    private static double At(GeneratingFunction g, Rational t) => g.Value.Evaluate(("t", t)).ToDouble();

    private static Expression T => Expression.Variable("t");

    public static TheoryData<DiscreteDistribution> Discrete => new()
    {
        new BernoulliDistribution(new Rational(1, 3)),
        new BinomialDistribution(6, new Rational(2, 7)),
        new PoissonDistribution(new Rational(3, 2)),
        new GeometricDistribution(new Rational(2, 3)),
        new NegativeBinomialDistribution(3, new Rational(3, 5)),
        new HypergeometricDistribution(12, 5, 4),
        new DiscreteUniformDistribution(-3, 5),
    };

    [Theory]
    [MemberData(nameof(Discrete))]
    public void DiscreteMomentsAndGeneratingFunctionsMatchTheSums(DiscreteDistribution d)
    {
        var moments = new double[5];
        double mgf = 0, pgf = 0;
        for (int k = -5; k <= 90; k++)
        {
            double mass = d.ProbabilityMass(k).ToDouble();
            for (int m = 0; m < 5; m++)
            {
                moments[m] += Math.Pow(k, m) * mass;
            }

            if (mass != 0)
            {
                mgf += Math.Exp(0.1 * k) * mass;
                pgf += Math.Pow(0.5, k) * mass;
            }
        }

        for (int m = 0; m < 5; m++)
        {
            Assert.Equal(moments[m], V(d.RawMoment(m)), 1e-7 * (1 + Math.Abs(moments[m])));
        }

        Assert.Equal(d.Variance, d.CentralMoment(2).Evaluate(EvaluationContext.Empty));
        Assert.Equal(mgf, At(d.MomentGeneratingFunction(T), new Rational(1, 10)), 1e-9);
        Assert.Equal(pgf, At(d.ProbabilityGeneratingFunction(T), new Rational(1, 2)), 1e-9);
    }

    // composite Simpson rule with the density in double precision
    private static double Integral(Func<double, double> f, double a, double b, int n = 2000)
    {
        double h = (b - a) / n, sum = f(a) + f(b);
        for (int i = 1; i < n; i++)
        {
            sum += (i % 2 == 0 ? 2 : 4) * f(a + i * h);
        }

        return sum * h / 3;
    }

    public static TheoryData<ContinuousDistribution, double, double> Continuous => new()
    {
        { new UniformDistribution(-1, 3), -1, 3 },
        { new TriangularDistribution(0, 4, 1), 0, 4 },
        { new TriangularDistribution(1, 3, 1), 1, 3 },
        { new TriangularDistribution(1, 3, 3), 1, 3 },
        { new ExponentialDistribution(2), 0, 25 },
        { new GammaDistribution(3, 2), 0, 30 },
        { new ChiSquaredDistribution(6), 0, 90 },
        { new BetaDistribution(2, 3), 0, 1 },
        { new NormalDistribution(1, 2), -23, 25 },
        { new LaplaceDistribution(1, new Rational(1, 2)), -19, 21 },
        { new LogisticDistribution(1, new Rational(1, 2)), -29, 31 },
        { new WeibullDistribution(2, 3), 0, 25 },
    };

    [Theory]
    [MemberData(nameof(Continuous))]
    public void ContinuousMomentsMatchNumericalIntegrals(ContinuousDistribution d, double a, double b)
    {
        var context = EvaluationContext.Empty.WithDigits(16);
        var cache = new Dictionary<double, double>();
        // the support ends of the densities with kinks: integrate piecewise at the mode and the location
        double[] cuts = d switch
        {
            TriangularDistribution t => [a, t.Mode.ToDouble(), b],
            LaplaceDistribution l => [a, l.Location.ToDouble(), b],
            _ => [a, b],
        };
        double Density(double x) => cache.TryGetValue(x, out var y) ? y
            : cache[x] = d.ProbabilityDensity(Rational.FromDouble(x), context).ToDouble();
        double Expect(Func<double, double> g)
            => Enumerable.Range(0, cuts.Length - 1).Sum(i => cuts[i] < cuts[i + 1] ? Integral(x => g(x) * Density(x), cuts[i], cuts[i + 1], 600) : 0);

        for (int k = 1; k <= 4; k++)
        {
            double expected = Expect(x => Math.Pow(x, k));
            Assert.Equal(expected, V(d.RawMoment(k)), 2e-4 * (1 + Math.Abs(expected)));
        }

        double mean = V(d.RawMoment(1)), variance = V(d.CentralMoment(2));
        Assert.Equal(Expect(x => Math.Pow((x - mean) / Math.Sqrt(variance), 3)), V(d.Skewness), 2e-3);
        Assert.Equal(Expect(x => Math.Pow((x - mean) / Math.Sqrt(variance), 4)) - 3, V(d.ExcessKurtosis), 2e-2);

        if (d is not (BetaDistribution or WeibullDistribution))
        {
            var t = new Rational(1, 7);
            double mgf = Expect(x => Math.Exp(x / 7));
            Assert.Equal(mgf, At(d.MomentGeneratingFunction(T), t), 1e-3 * mgf);
        }
    }

    [Fact]
    public void ExactValuesAndMissingMoments()
    {
        Assert.Equal(2, V(new ExponentialDistribution(5).Skewness), 1e-12);
        Assert.Equal(Expression.Constant(0), new NormalDistribution(3, 2).Skewness);
        Assert.Equal(Expression.Constant(3), new LaplaceDistribution(0, 1).ExcessKurtosis);
        Assert.Throws<InvalidOperationException>(() => new CauchyDistribution(0, 1).RawMoment(1));
        Assert.Throws<InvalidOperationException>(() => new CauchyDistribution(0, 1).CentralMoment(2));
        Assert.Throws<InvalidOperationException>(() => new StudentTDistribution(3).ExcessKurtosis);
        Assert.Throws<InvalidOperationException>(() => new StudentTDistribution(1).CentralMoment(1));
        Assert.Throws<InvalidOperationException>(() => new ParetoDistribution(1, 3).RawMoment(3));
        Assert.Throws<InvalidOperationException>(() => new FDistribution(3, 4).RawMoment(2));
        Assert.Throws<InvalidOperationException>(() => new BernoulliDistribution(1).Skewness);
        Assert.Throws<InvalidOperationException>(() => new LogNormalDistribution(0, 1).MomentGeneratingFunction(T));
        Assert.Throws<NotSupportedException>(() => new BetaDistribution(1, 1).MomentGeneratingFunction(T));
        Assert.Equal(Expression.Constant(3), new StudentTDistribution(6).ExcessKurtosis);
        Assert.Equal(new Rational(3), new ParetoDistribution(1, 3).RawMoment(2).Evaluate(EvaluationContext.Empty));
    }

    [Fact]
    public void LogNormalSkewnessAndDomains()
    {
        double w = Math.Exp(1);
        Assert.Equal((w + 2) * Math.Sqrt(w - 1), V(new LogNormalDistribution(0, 1).Skewness), 1e-10);
        var domain = new ExponentialDistribution(2).MomentGeneratingFunction(T).Domain;
        Assert.True(domain.Holds(Expression.Variable("t").Is(1)));
        Assert.False(domain.Holds(Expression.Variable("t").Is(2)));
        var geometric = new GeometricDistribution(new Rational(1, 2)).MomentGeneratingFunction(T).Domain;
        Assert.True(geometric.Holds(Expression.Variable("t").Is(new Rational(69, 100))));
        Assert.False(geometric.Holds(Expression.Variable("t").Is(new Rational(7, 10))));
    }
}
