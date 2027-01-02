using AxiomSharp.Core;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Statistics.Tests;

public class CurveFitTests
{
    private static Rational R(Expression e) => e is ConstantExpression c ? c.Value : e.Evaluate(40);

    private static readonly VariableExpression X = Var.New();

    [Fact]
    public void AStraightLineThroughExactDataIsExact()
    {
        var a = Var.New();
        var b = Var.New();
        var data = FitData.Of([0, 1, 2, 3], [new Rational(1, 3), new Rational(4, 3), new Rational(7, 3), new Rational(10, 3)]);

        var fit = CurveFit.Of(a + b * X, X, [a, b], data);

        Assert.Equal(FitStatus.Converged, fit.Status);
        Assert.True(fit.IsExact);
        Assert.True(fit.IsLinear);
        Assert.Equal(new Rational(1, 3), fit.Value(a).Value);
        Assert.Equal(Rational.One, fit.Value(b).Value);
        Assert.Equal(Rational.Zero, fit.SumOfSquares);
        Assert.Equal(Rational.One, fit.RSquared);
        Assert.Null(fit.Aic);
        Assert.Equal(new Rational(16, 3), R(fit.Predict(5).Value));
    }

    [Fact]
    public void LinearFitsAgreeWithTheRegressionOfTheNormalEquations()
    {
        var random = new Random(11);
        var (a, b, c) = (Var.New(), Var.New(), Var.New());
        for (int run = 0; run < 20; run++)
        {
            var x = Enumerable.Range(0, 7).Select(i => (Rational)(i + random.Next(0, 1))).ToArray();
            var y = x.Select(_ => new Rational(random.Next(-50, 50), 7)).ToArray();

            var fit = CurveFit.Of(a + b * X + c * Expression.Pow(X, 2), X, [a, b, c], FitData.Of(x, y));
            var regression = Regression.Polynomial(x, y, 2);

            Assert.Equal(regression.Coefficients.Select(v => v), new[] { a, b, c }.Select(p => fit.Value(p).Value));
        }
    }

    [Fact]
    public void WeightedMeanWithItsUncertainty()
    {
        var a = Var.New();

        // weights 1 and 1/4: (10 + 20/4)/(5/4) = 12, variance 4/5
        var fit = CurveFit.Of(a, X, [a], FitData.Of([0, 0], [10, 20], [1, 2]));

        Assert.Equal((Rational)12, fit.Value(a).Value);
        Assert.Equal(new Rational(4, 5), R(fit[a].Variance));
        Assert.Equal((Rational)20, fit.ChiSquared);
        Assert.InRange(fit.ChiSquaredProbability!.Value.ToDouble(), 7.7e-6, 7.8e-6);
        Assert.Null(fit[a].DegreesOfFreedom);
    }

    [Fact]
    public void CovarianceOfTheParametersFeedsThePropagation()
    {
        var (a, b) = (Var.New(), Var.New());
        var fit = CurveFit.Of(a + b * X, X, [a, b], FitData.Of([1, 2, 3, 4, 5], [2, 4, 5, 4, 5]));

        // Sxx = 10, s^2 = 2.4/3: var b = 0.08, var a = 0.8 (1/5 + 9/10), cov = -3 var b
        Assert.Equal(new Rational(2, 25), R(fit[b].Variance));
        Assert.Equal(new Rational(22, 25), R(fit[a].Variance));
        Assert.Equal(new Rational(-6, 25), R(fit.Covariance(a, b)));
        Assert.Equal((Rational)3, fit[a].DegreesOfFreedom);
        // the parameters are one estimate, so their degrees of freedom count once
        var sum = (a + b).Propagate(a.Is(fit[a]), b.Is(fit[b])).Result;
        Assert.Equal((Rational)3, sum.DegreesOfFreedom);
        Assert.Equal(new Rational(22 + 2 - 12, 25), R(sum.Variance));
        // the band at the mean of x is the uncertainty of the mean of y: s^2/n
        Assert.Equal(new Rational(4, 25), R(fit.Predict(3).Variance));
        Assert.Equal(new Rational(4, 25) + new Rational(4, 5), R(fit.PredictObservation(3).Variance));
        Assert.Equal((Rational)3, fit.PredictObservation(3).DegreesOfFreedom);
        var (low, high) = fit.Band(3, new Rational(95, 100));
        // t(0.975, 3) = 3.182446305
        Assert.InRange((high.Value - low.Value).ToDouble() / 2, 3.182446305 * 0.4 - 1e-6, 3.182446305 * 0.4 + 1e-6);
    }

    [Fact]
    public void ExactlyDetermined()
    {
        var (a, b) = (Var.New(), Var.New());

        var fit = CurveFit.Of(a + b * X, X, [a, b], FitData.Of([1, 2], [3, 5]));

        Assert.Equal(FitStatus.ExactlyDetermined, fit.Status);
        Assert.Equal(0, fit.DegreesOfFreedom);
        Assert.Equal((Rational)2, fit.Value(b).Value);
        Assert.Contains("degree of freedom", Assert.Throws<InvalidOperationException>(() => fit[b]).Message);
        // with uncertainties of the data the parameters have one
        var weighted = CurveFit.Of(a + b * X, X, [a, b], FitData.Of([1, 2], [3, 5], [1, 1]));
        Assert.Equal((Rational)2, R(weighted[b].Variance));
        Assert.Null(weighted.ChiSquaredProbability);
    }

    [Fact]
    public void NotIdentifiableParametersAreNamed()
    {
        var (a, b, c) = (Var.New(), Var.New(), Var.New());

        var fit = CurveFit.Of(a + b + c * X, X, [a, b, c], FitData.Of([0, 1, 2], [1, 3, 5]));

        Assert.Equal(FitStatus.NotIdentifiable, fit.Status);
        Assert.Equal([a.Symbol, b.Symbol], fit.Unidentifiable.Select(v => v.Symbol));
        Assert.Equal((Rational)2, fit.Value(c).Value);
        Assert.Throws<InvalidOperationException>(() => fit.Value(a));
        Assert.Throws<InvalidOperationException>(() => fit[b]);

        var nonlinear = CurveFit.Of(a * b * Fn.Exp(-c * X), X, [a.Starting(1), b.Starting(2), c.Starting(1)],
            FitData.Of([0, 1, 2, 3], [4, 2, 1, new Rational(1, 2)]));
        Assert.Equal(FitStatus.NotIdentifiable, nonlinear.Status);
        Assert.Equal([a.Symbol, b.Symbol], nonlinear.Unidentifiable.Select(v => v.Symbol));
        Assert.Equal(Math.Log(2), nonlinear.Value(c).Value.ToDouble(), 1e-8);

        // the data determine the product a*b and c: two directions out of three, so 4 - 2 degrees of freedom remain
        Assert.Equal(2, nonlinear.DegreesOfFreedom);
    }

    [Fact]
    public void Bounds()
    {
        var (a, b) = (Var.New(), Var.New());
        var data = FitData.Of([0, 1, 2], [0, 2, 4]);

        var fit = CurveFit.Of(a + b * X, X, [a, b.AtMost(1)], data);

        Assert.Equal(FitStatus.AtBound, fit.Status);
        Assert.Equal(Rational.One, fit.Value(b).Value);
        Assert.Equal(Rational.One, fit.Value(a).Value);
        Assert.Contains("bound", Assert.Throws<InvalidOperationException>(() => fit[b]).Message);

        var nonlinear = CurveFit.Of(Fn.Exp(b * X), X, [b.Within(0, new Rational(1, 2)).Starting(new Rational(1, 5))], FitData.Of([0, 1, 2], [1, 3, 9]));
        Assert.Equal(FitStatus.AtBound, nonlinear.Status);
        Assert.Equal(new Rational(1, 2), nonlinear.Value(b).Value);
        Assert.Throws<ArgumentException>(() => b.Within(2, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NonlinearFitsWithoutStartValuesRecoverTheParametersAtTheStatedRate(int family)
    {
        var random = new Random(1000 + family);
        var (a, b) = (Var.New(), Var.New());
        var model = family switch { 0 => a * Fn.Exp(b * X), 1 => a * Expression.Pow(X, b), _ => a * X / (b + X) };
        double F(double x, double p, double q) => family switch { 0 => p * Math.Exp(q * x), 1 => p * Math.Pow(x, q), _ => p * x / (q + x) };
        const int runs = 100;
        int inside = 0, total = 0;
        double worst = 0;
        for (int run = 0; run < runs; run++)
        {
            double p = 1 + 9 * random.NextDouble();
            double q = family switch { 0 => -0.8 + 0.5 * random.NextDouble(), 1 => 0.3 + 1.7 * random.NextDouble(), _ => 0.5 + 3 * random.NextDouble() };
            double sigma = 0.005 * p;
            var xs = Enumerable.Range(1, 15).Select(i => 0.4 * i).ToArray();
            var ys = xs.Select(x => F(x, p, q) + sigma * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble())).ToArray();

            var fit = CurveFit.Of(model, X, [a, b], FitData.Of([.. xs.Select(v => Rational.FromDouble(v))], [.. ys.Select(v => Rational.FromDouble(v))],
                [.. xs.Select(_ => Rational.FromDouble(sigma))]));

            Assert.Equal(FitStatus.Converged, fit.Status);
            Assert.False(fit.IsLinear);
            Assert.False(fit.IsExact);
            foreach (var (parameter, truth) in new[] { (a, p), (b, q) })
            {
                var z = Math.Abs(fit.Value(parameter).Value.ToDouble() - truth) / Math.Sqrt(R(fit[parameter].Variance).ToDouble());
                worst = Math.Max(worst, z);
                inside += z <= 2 ? 1 : 0;
                total++;
            }
        }

        // 95.4 % of normal deviations lie within two standard uncertainties
        Assert.InRange((double)inside / total, 0.90, 0.995);
        Assert.InRange(worst, 0, 4.5);
    }

    [Fact]
    public void ExactNonlinearDataGiveTheParameters()
    {
        var (a, b, c) = (Var.New(), Var.New(), Var.New());
        var xs = Enumerable.Range(0, 9).Select(i => (Rational)i).ToArray();
        var ys = xs.Select(x => Rational.FromDouble(2.5 * Math.Exp(-0.7 * x.ToDouble()) + 1.25)).ToArray();

        var fit = CurveFit.Of(a * Fn.Exp(-b * X) + c, X, [a.Starting(1), b.Starting(1), c.Starting(0)], FitData.Of(xs, ys));

        Assert.Equal(FitStatus.Converged, fit.Status);
        Assert.Equal(2.5, fit.Value(a).Value.ToDouble(), 1e-8);
        Assert.Equal(0.7, fit.Value(b).Value.ToDouble(), 1e-8);
        Assert.Equal(1.25, fit.Value(c).Value.ToDouble(), 1e-8);
    }

    [Theory]
    [InlineData(1e-18, 1e12)]
    [InlineData(1e15, 1e-9)]
    public void BadlyScaledData(double amplitude, double time)
    {
        var (a, k) = (Var.New(), Var.New());
        var xs = Enumerable.Range(0, 10).Select(i => time * i).ToArray();
        var ys = xs.Select(x => amplitude * Math.Exp(-0.3 * x / time) * (1 + 1e-6 * Math.Sin(x / time))).ToArray();

        var fit = CurveFit.Of(a * Fn.Exp(-k * X), X, [a, k], FitData.Of([.. xs.Select(v => Rational.FromDouble(v))], [.. ys.Select(v => Rational.FromDouble(v))]));

        Assert.Equal(FitStatus.Converged, fit.Status);
        Assert.Equal(1, fit.Value(a).Value.ToDouble() / amplitude, 1e-5);
        Assert.Equal(0.3, fit.Value(k).Value.ToDouble() * time, 1e-5);
    }

    [Fact]
    public void BadlyScaledLinearFitStaysExact()
    {
        var (a, b) = (Var.New(), Var.New());
        var big = Rational.Pow(10, 30);

        var fit = CurveFit.Of(a + b * X, X, [a, b], FitData.Of([big, big + 1, big + 2], [1, 3, 5]));

        Assert.Equal((Rational)2, fit.Value(b).Value);
        Assert.Equal(1 - 2 * big, fit.Value(a).Value);
    }

    [Fact]
    public void AWrongStartIsNotReportedAsConvergedGlobally()
    {
        var w = Var.New();
        var xs = Enumerable.Range(0, 40).Select(i => (Rational)i / 4).ToArray();
        var ys = xs.Select(x => Rational.FromDouble(Math.Sin(3 * x.ToDouble()))).ToArray();

        var local = CurveFit.Of(Fn.Sin(w * X), X, [w.Starting(1)], FitData.Of(xs, ys));
        var global = CurveFit.Of(Fn.Sin(w * X), X, [w.Starting(new Rational(29, 10))], FitData.Of(xs, ys));

        Assert.False(local.IsLinear);
        Assert.Equal(3, global.Value(w).Value.ToDouble(), 1e-8);
        Assert.True(local.SumOfSquares > 1);
        Assert.True(local.Aic > (global.Aic ?? -1000));
    }

    [Fact]
    public void UnitsOfTheParametersFollowFromTheData()
    {
        var t = Var.New();
        var (v, s0) = (Var.New(), Var.New());
        var data = FitData.Of([0.Seconds(), 1.Seconds(), 2.Seconds()], [1.Meters(), 3.Meters(), 5.Meters()]);

        var fit = CurveFit.Of(s0 + v * t, t, [s0, v], data);

        Assert.Equal((2.Meters().ToQuantity() / 1.Seconds().ToQuantity()).Dimensions, fit.Value(v).Dimensions);
        Assert.Equal(1.Meters().ToQuantity().Dimensions, fit.Value(s0).Dimensions);
        Assert.Equal((Rational)7, R(fit.Predict(3.Seconds()).Value));
        Assert.Throws<DimensionalAnalysisException>(() => fit.Predict(3.Meters()));
        Assert.Throws<DimensionalAnalysisException>(() => fit.Predict(3));
        Assert.Throws<DimensionalAnalysisException>(() => CurveFit.Of(s0 + v * t, t, [s0.Starting(1.Seconds()), v], data));
        Assert.Throws<DimensionalAnalysisException>(() => CurveFit.Of(s0 + t, t, [s0], data));
    }

    [Fact]
    public void ExponentialDecayWithUnits()
    {
        var t = Var.New();
        var (u0, k) = (Var.New(), Var.New());
        var times = Enumerable.Range(0, 6).Select(i => (2 * i).Seconds()).ToArray();
        var volts = Enumerable.Range(0, 6).Select(i => (10 * Math.Exp(-0.25 * 2 * i)).Volts()).ToArray();

        var fit = CurveFit.Of(u0 * Fn.Exp(-k * t), t, [u0, k], FitData.Of(times, volts));

        Assert.Equal(10, fit.Value(u0).Value.ToDouble(), 1e-8);
        Assert.Equal(0.25, fit.Value(k).Value.ToDouble(), 1e-8);
        Assert.Equal(10.Volts().ToQuantity().Dimensions, fit.Value(u0).Dimensions);
        Assert.Equal(Dimensions.Dimensionless / 1.Seconds().ToQuantity().Dimensions, fit.Value(k).Dimensions);
    }

    [Fact]
    public void ALinearModelWithIrrationalBasisFunctionsIsMarkedInexact()
    {
        var (a, b) = (Var.New(), Var.New());
        var xs = Enumerable.Range(0, 8).Select(i => (Rational)i).ToArray();
        var ys = xs.Select(x => Rational.FromDouble(2 * Math.Sin(x.ToDouble()) + 3)).ToArray();

        var fit = CurveFit.Of(a * Fn.Sin(X) + b, X, [a, b], FitData.Of(xs, ys));

        Assert.True(fit.IsLinear);
        Assert.False(fit.IsExact);
        Assert.Equal(2, fit.Value(a).Value.ToDouble(), 1e-12);
        Assert.Equal(3, fit.Value(b).Value.ToDouble(), 1e-12);
    }

    [Fact]
    public void MeasuredValuesWeighThePoints()
    {
        var a = Var.New();

        var fit = CurveFit.Of(a, X, [a], FitData.Of([0, 0], [Measured.Of(10, 1), Measured.Of(20, 2)]));

        Assert.Equal(12, fit.Value(a).Value.ToDouble(), 1e-12);
        Assert.Equal(0.8, R(fit[a].Variance).ToDouble(), 1e-12);
    }

    [Fact]
    public void FittedParametersStayCorrelatedInMonteCarlo()
    {
        var (a, b, p, q) = (Var.New(), Var.New(), Var.New(), Var.New());
        var fit = CurveFit.Of(a + b * X, X, [a, b], FitData.Of([1, 2, 3, 4, 5], [2, 4, 5, 4, 5], [1, 1, 1, 1, 1]));

        var result = (p + 3 * q).Propagate(p.Is(fit[a]), q.Is(fit[b]));

        // the curve at the mean of x: 1/n
        Assert.Equal(new Rational(1, 5), R(result.Result.Variance));
        Assert.InRange(result.MonteCarlo(100_000, 2).StandardDeviation.ToDouble(), Math.Sqrt(0.2) * 0.99, Math.Sqrt(0.2) * 1.01);
    }

    [Fact]
    public void MisuseNamesTheCause()
    {
        var (a, b, c) = (Var.New(), Var.New(), Var.New());
        var data = FitData.Of([1, 2, 3], [1, 2, 3]);

        Assert.Throws<ArgumentException>(() => CurveFit.Of(a * X, X, [], data));
        Assert.Contains("does not occur", Assert.Throws<ArgumentException>(() => CurveFit.Of(a * X, X, [a, b], data)).Message);
        Assert.Contains("neither", Assert.Throws<ArgumentException>(() => CurveFit.Of(a * X + b, X, [a], data)).Message);
        Assert.Contains("twice", Assert.Throws<ArgumentException>(() => CurveFit.Of(a * X, X, [a, a], data)).Message);
        Assert.Contains("Starting", Assert.Throws<ArgumentException>(() => CurveFit.Of(Fn.Sin(a * X) + b * c, X, [a, b, c], data)).Message);
        Assert.Throws<ArgumentException>(() => FitData.Of([1, 2], [1]));
        Assert.Throws<ArgumentException>(() => FitData.Of(Array.Empty<Rational>(), Array.Empty<Rational>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => FitData.Of([1], [1], [0]));
        Assert.Throws<DimensionalAnalysisException>(() => FitData.Of([1.Seconds()], [1.Meters()], 1.Seconds()));
        var fit = CurveFit.Of(a * X, X, [a], data);
        Assert.Throws<KeyNotFoundException>(() => fit.Value(b));
    }
}
