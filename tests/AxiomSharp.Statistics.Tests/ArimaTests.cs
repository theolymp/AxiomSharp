using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

/// <summary>ARIMA estimation by conditional least squares and forecasting.</summary>
public class ArimaTests
{
    [Fact]
    public void Ar1_is_the_exact_least_squares_solution()
    {
        // x = 1,3,2,4,3: mu = 13/5, z = -8/5, 2/5, -3/5, 7/5, 2/5.
        // sum_{t>=1} z_t z_{t-1} = (-16 - 6 - 21 + 14)/25 = -29/25, sum_{t>=1} z_{t-1}^2 = (64 + 4 + 9 + 49)/25 = 126/25,
        // phi = -29/126; S = sum z_t^2 - (sum z_t z_{t-1})^2 / sum z_{t-1}^2 = 66/25 - 841/3150 = 299/126, sigma^2 = S/4 = 299/504.
        Rational[] x = [1, 3, 2, 4, 3];
        var model = TimeSeriesAnalysis.FitARIMAModel(x, 1, 0, 0);
        Assert.Equal(new Rational(-29, 126), model.ARCoefficients[0]);
        Assert.Equal(new Rational(13, 5), model.Intercept);
        Assert.Equal(new Rational(299, 126), model.SumOfSquares);
        Assert.Equal(new Rational(299, 504), model.Variance);

        // one step ahead: z_hat = phi * z_4 = -29/126 * 2/5 = -29/315, x_hat = 13/5 - 29/315 = 158/63
        Assert.Equal(new Rational(158, 63), TimeSeriesAnalysis.ForecastARIMA(model, x, 1)[0]);
    }

    [Fact]
    public void Random_walk_with_drift_forecasts_linearly()
    {
        // differences of 1,2,4,7,11 are 1,2,3,4 with mean 5/2: ARIMA(0,1,0) forecasts 11 + 5h/2
        Rational[] x = [1, 2, 4, 7, 11];
        var model = TimeSeriesAnalysis.FitARIMAModel(x, 0, 1, 0);
        Assert.Equal(new Rational(5, 2), model.Intercept);
        // S = sum (w_t - 5/2)^2 = 9/4 + 1/4 + 1/4 + 9/4 = 5, sigma^2 = 5/4
        Assert.Equal(new Rational(5, 4), model.Variance);
        Assert.Equal([new Rational(27, 2), new Rational(16), new Rational(37, 2)], TimeSeriesAnalysis.ForecastARIMA(model, x, 3));
    }

    [Fact]
    public void Arima_110_undoes_the_differencing()
    {
        // x = 0,1,3,4,6,7,9: w = 1,2,1,2,1,2 (mean 3/2), z = -1/2, 1/2, ... alternating: phi = sum z_t z_{t-1} / sum z_{t-1}^2 = -1,
        // S = 0. Forecast of w: 3/2 + (-1)(1/2) = 1, then 2, so x continues 10, 12.
        Rational[] x = [0, 1, 3, 4, 6, 7, 9];
        var model = TimeSeriesAnalysis.FitARIMAModel(x, 1, 1, 0);
        Assert.Equal(-Rational.One, model.ARCoefficients[0]);
        Assert.Equal(Rational.Zero, model.SumOfSquares);
        Assert.Equal([new Rational(10), new Rational(12)], TimeSeriesAnalysis.ForecastARIMA(model, x, 2));
    }

    private static Rational[] SimulateArma11(double phi, double theta, int n)
    {
        // deterministic pseudo-random innovations in (-1, 1) from a linear congruential generator, values rounded to 1e-6
        ulong state = 12345;
        double Next()
        {
            state = state * 6364136223846793005UL + 1442695040888963407UL;
            return ((state >> 11) * (1.0 / (1UL << 53))) * 2 - 1;
        }
        var result = new Rational[n];
        double previous = 0, previousEps = 0;
        for (int t = 0; t < n + 50; t++)
        {
            var eps = Next();
            var value = phi * previous + eps + theta * previousEps;
            previous = value; previousEps = eps;
            if (t >= 50)
            {
                result[t - 50] = new Rational((long)Math.Round(value * 1e6), 1_000_000);
            }
        }
        return result;
    }

    private static double Css(Rational[] x, double mu, double phi, double theta)
    {
        // independent double-precision version of the residual recursion e_t = z_t - phi z_{t-1} - theta e_{t-1}, t >= 1
        double s = 0, e = 0;
        for (int t = 1; t < x.Length; t++)
        {
            e = (x[t].ToDouble() - mu) - phi * (x[t - 1].ToDouble() - mu) - theta * e;
            s += e * e;
        }
        return s;
    }

    [Fact]
    public void Arma11_recovers_the_parameters_and_minimises_the_sum_of_squares()
    {
        var x = SimulateArma11(0.5, 0.3, 400);
        var model = TimeSeriesAnalysis.FitARIMAModel(x, 1, 0, 1);
        Assert.True(model.Converged);
        double phi = model.ARCoefficients[0].ToDouble(), theta = model.MACoefficients[0].ToDouble(), mu = model.Intercept.ToDouble();

        // sampling error of the estimates is O(1/sqrt(400)) = 0.05
        Assert.InRange(phi, 0.35, 0.65);
        Assert.InRange(theta, 0.15, 0.45);
        // the innovations are uniform on (-1, 1): variance 1/3
        Assert.InRange(model.Variance.ToDouble(), 0.29, 0.38);

        // the estimate is a local minimum of S: perturbing either parameter increases the independently computed S
        double s0 = Css(x, mu, phi, theta);
        Assert.True(Math.Abs(s0 - model.SumOfSquares!.Value.ToDouble()) < 1e-6 * s0);
        foreach (var (dp, dt) in new[] { (1e-3, 0.0), (-1e-3, 0.0), (0.0, 1e-3), (0.0, -1e-3), (1e-3, 1e-3), (1e-3, -1e-3) })
        {
            Assert.True(Css(x, mu, phi + dp, theta + dt) > s0, $"S not minimal in direction ({dp}, {dt})");
        }
    }

    [Fact]
    public void Ma1_forecast_uses_the_last_residual()
    {
        var x = SimulateArma11(0.0, 0.6, 300);
        var model = TimeSeriesAnalysis.FitARIMAModel(x, 0, 0, 1);
        Assert.InRange(model.MACoefficients[0].ToDouble(), 0.45, 0.75);
        // MA(1): x_hat_{N+1} = mu + theta e_{N-1}, x_hat_{N+2} = mu (the innovation e_N is unknown)
        double mu = model.Intercept.ToDouble(), theta = model.MACoefficients[0].ToDouble(), e = 0;
        for (int t = 0; t < x.Length; t++)
        {
            e = x[t].ToDouble() - mu - theta * e;
        }

        var forecast = TimeSeriesAnalysis.ForecastARIMA(model, x, 2);
        Assert.True(Math.Abs(forecast[0].ToDouble() - (mu + theta * e)) < 1e-9);
        Assert.Equal(model.Intercept, forecast[1]);
    }

    [Fact]
    public void Too_short_series_are_rejected()
        => Assert.Throws<ArgumentException>(() => TimeSeriesAnalysis.FitARIMAModel(new Rational[] { 1, 2, 3, 4, 5 }, 1, 0, 1));

    [Fact]
    public void Stationarity_of_ar2_matches_the_triangle()
    {
        // AR(2) is stationary iff phi1 + phi2 < 1, phi2 - phi1 < 1 and |phi2| < 1 (the stationarity triangle)
        for (int a = -24; a <= 24; a++)
        {
            for (int b = -12; b <= 12; b++)
            {
                var phi1 = new Rational(a, 6);
                var phi2 = new Rational(b, 6);
                bool triangle = phi1 + phi2 < 1 && phi2 - phi1 < 1 && Rational.Abs(phi2) < 1;
                Assert.Equal(triangle, TimeSeriesAnalysis.IsStationaryAR([phi1, phi2]));
            }
        }
    }

    private static Rational[] ArFromRoots(params Rational[] roots)
    {
        // prod (1 - z / r) = 1 - sum phi_i z^i: returns phi_1..phi_p
        var c = new List<Rational> { Rational.One };
        foreach (var r in roots)
        {
            var next = new List<Rational>();
            for (int i = 0; i <= c.Count; i++)
            {
                next.Add((i < c.Count ? c[i] : Rational.Zero) - (i > 0 ? c[i - 1] / r : Rational.Zero));
            }

            c = next;
        }
        return c.Skip(1).Select(v => -v).ToArray();
    }

    [Fact]
    public void Stationarity_and_invertibility_from_known_roots()
    {
        // roots 2, 3, -4 lie outside the unit circle; one root 1/2 (or exactly 1, or -1) inside or on it
        Assert.True(TimeSeriesAnalysis.IsStationaryAR(ArFromRoots(2, 3, -4)));
        Assert.False(TimeSeriesAnalysis.IsStationaryAR(ArFromRoots(2, new Rational(1, 2), -4)));
        Assert.False(TimeSeriesAnalysis.IsStationaryAR(ArFromRoots(2, 1, -4)));
        Assert.False(TimeSeriesAnalysis.IsStationaryAR(ArFromRoots(-1, 5)));
        Assert.True(TimeSeriesAnalysis.IsStationaryAR(ArFromRoots(new Rational(-11, 10), new Rational(11, 10), 7, -7)));
        Assert.True(TimeSeriesAnalysis.IsStationaryAR([]));
        Assert.True(TimeSeriesAnalysis.IsStationaryAR([new Rational(1, 2), 0]));  // a trailing zero is ignored

        // MA: 1 + theta z is invertible iff |theta| < 1
        Assert.True(TimeSeriesAnalysis.IsInvertibleMA([new Rational(1, 2)]));
        Assert.False(TimeSeriesAnalysis.IsInvertibleMA([2]));
        // 1 + theta_1 z + theta_2 z^2 = (1 - z/2)(1 - z/3)... has roots 2, 3: theta = -(phi of ArFromRoots)
        Assert.True(TimeSeriesAnalysis.IsInvertibleMA(ArFromRoots(2, 3).Select(v => -v).ToArray()));
        Assert.False(TimeSeriesAnalysis.IsInvertibleMA(ArFromRoots(new Rational(9, 10), 3).Select(v => -v).ToArray()));

        // the fitted ARMA(1,1) of the simulated stationary and invertible process
        var model = TimeSeriesAnalysis.FitARIMAModel(SimulateArma11(0.5, 0.3, 200), 1, 0, 1);
        Assert.True(model.IsStationary);
        Assert.True(model.IsInvertible);
        // the AR(1) fit of 0,1,3,... alternating differences has phi = -1: on the unit circle, not stationary
        Assert.False(TimeSeriesAnalysis.FitARIMAModel([0, 1, 3, 4, 6, 7, 9], 1, 1, 0).IsStationary);
    }

    [Fact]
    public void Forecast_intervals_of_ar1_and_random_walk()
    {
        // AR(1) of x = 1,3,2,4,3: phi = -29/126, sigma^2 = 299/504, psi_j = phi^j, Var_h = sigma^2 (1 + phi^2 + ... + phi^(2(h-1)))
        Rational[] x = [1, 3, 2, 4, 3];
        var model = TimeSeriesAnalysis.FitARIMAModel(x, 1, 0, 0);
        var phi = new Rational(-29, 126);
        var sigma2 = new Rational(299, 504);
        var f = TimeSeriesAnalysis.ForecastARIMAIntervals(model, x, 3);
        Assert.Equal(sigma2, f[0].Variance);
        Assert.Equal(sigma2 * (1 + phi * phi), f[1].Variance);
        Assert.Equal(sigma2 * (1 + phi * phi + phi * phi * phi * phi), f[2].Variance);
        Assert.Equal(new Rational(158, 63), f[0].Forecast);
        // 95 %: z = 1.959963984540054..., interval = forecast -+ z sqrt(Var)
        double se1 = Math.Sqrt(299.0 / 504);
        Assert.True(Math.Abs(f[0].StandardError.ToDouble() - se1) < 1e-14);
        Assert.True(Math.Abs((f[0].Upper - f[0].Forecast).ToDouble() - 1.959963984540054 * se1) < 1e-13);
        Assert.Equal(f[0].Forecast - f[0].Lower, f[0].Upper - f[0].Forecast);

        // random walk with drift (d = 1): psi_j = 1, Var_h = h sigma^2 = 5h/4; 80 %: z = 1.2815515655446004
        Rational[] walk = [1, 2, 4, 7, 11];
        var rw = TimeSeriesAnalysis.FitARIMAModel(walk, 0, 1, 0);
        var g = TimeSeriesAnalysis.ForecastARIMAIntervals(rw, walk, 4, new Rational(8, 10));
        Assert.Equal(new Rational(5), g[3].Variance);
        Assert.Equal(new Rational(16), g[1].Forecast);
        Assert.True(Math.Abs((g[3].Upper - g[3].Forecast).ToDouble() - 1.2815515655446004 * Math.Sqrt(5)) < 1e-13);
    }

    [Fact]
    public void Psi_weights_of_integrated_arma()
    {
        // ARIMA(1,1,1): phi*(L) = (1 - phi L)(1 - L) = 1 - (1 + phi) L + phi L^2, so
        // psi_1 = theta + (1 + phi), psi_2 = (1 + phi) psi_1 - phi, psi_3 = (1 + phi) psi_2 - phi psi_1
        var phi = new Rational(1, 2);
        var theta = new Rational(1, 3);
        var model = new TimeSeriesAnalysis.ARIMAModel([phi], [theta], 0, 1, 1, 1, 1);
        var psi = TimeSeriesAnalysis.PsiWeights(model, 4);
        var p1 = theta + 1 + phi;
        var p2 = (1 + phi) * p1 - phi;
        var p3 = (1 + phi) * p2 - phi * p1;
        Assert.Equal([Rational.One, p1, p2, p3], psi);
        Assert.Equal(new Rational(11, 6), p1);
    }

    // ------------------------------------------------------------------ exact maximum likelihood
    // References: an independent Python computation of the exact Gaussian likelihood by a Cholesky factorisation of the full
    // N x N Toeplitz covariance matrix (no innovations algorithm) with the mean profiled out by generalised least squares,
    // mu = 1'S^-1 w / 1'S^-1 1, minimised by golden-section search (Nelder-Mead for ARMA).

    private static readonly int[] MlAr = [-3, -2, -16, -1, 6, 13, 22, 17, 11, -6, 2, -5, -7, -17, -20, -17, 3, -19, -26, -13,
        7, 10, -13, -33, -16, -17, -21, -3, 9, 7, 7, 8, 21, 19, 16, 15, -6, 9, 15, 14];
    private static readonly int[] MlMa = [1, 2, 20, -16, -24, -3, 5, 4, -3, 4, 6, -4, 22, 16, -4, -4, -3, -2, -28, -19,
        8, -7, -7, 9, 13, 19, -10, -12, -5, 5, 14, -21, -3, -9, 0, -12, -6, 13, 4, 1];
    private static readonly int[] MlArma = [-18, -22, -31, -15, -1, -5, -5, 6, 7, 17, 13, 17, 27, 36, 18, 15, -8, -22, -35, -15,
        -15, -13, -8, -5, -9, -4, 17, 16, 13, 19, 11, -8, -14, 1, -12, -18, -1, 11, 9, 13, 11, -6, -23, -24, -5, -5, -14, -18, -27, -21];

    private static Rational[] AsSeries(int[] v) => [.. v.Select(i => new Rational(i))];

    private static void AssertNear(double expected, Rational actual, double tolerance)
        => Assert.True(Math.Abs(actual.ToDouble() - expected) < tolerance, $"expected {expected}, got {actual.ToDouble()}");

    [Fact]
    public void ExactMaximumLikelihood_Ar1_MatchesFullCovarianceLikelihood()
    {
        var model = TimeSeriesAnalysis.FitARIMAModel(AsSeries(MlAr), 1, 0, 0, method: ARIMAEstimationMethod.ExactMaximumLikelihood);
        AssertNear(0.662602262043444, model.ARCoefficients[0], 1e-6);
        AssertNear(-0.19116695601444442, model.Intercept, 1e-5);   // joint (GLS) mean, not the sample mean -3/4
        AssertNear(111.95846203331469, model.Variance, 1e-4);
        Assert.True(model.Converged && model.IsStationary);
        // differs from the conditional least-squares estimate (which drops the first observation's density)
        var css = TimeSeriesAnalysis.FitARIMAModel(AsSeries(MlAr), 1, 0, 0);
        Assert.NotEqual(css.ARCoefficients[0], model.ARCoefficients[0]);
    }

    [Fact]
    public void ExactMaximumLikelihood_Ma1_MatchesFullCovarianceLikelihood()
    {
        var model = TimeSeriesAnalysis.FitARIMAModel(AsSeries(MlMa), 0, 0, 1, method: ARIMAEstimationMethod.ExactMaximumLikelihood);
        AssertNear(0.29279511766148003, model.MACoefficients[0], 1e-6);
        AssertNear(-0.8655873584220591, model.Intercept, 1e-5);    // sample mean -9/10
        AssertNear(127.89355641733746, model.Variance, 1e-4);
        Assert.True(model.Converged && model.IsInvertible);
    }

    [Fact]
    public void ExactMaximumLikelihood_Arma11_MatchesFullCovarianceLikelihood()
    {
        var model = TimeSeriesAnalysis.FitARIMAModel(AsSeries(MlArma), 1, 0, 1, method: ARIMAEstimationMethod.ExactMaximumLikelihood);
        AssertNear(0.6420206400763999, model.ARCoefficients[0], 1e-5);
        AssertNear(0.3663474897107652, model.MACoefficients[0], 1e-5);
        AssertNear(-4.140169618247529, model.Intercept, 1e-4);     // sample mean -3
        AssertNear(93.39601423654119, model.Variance, 1e-3);
    }

    [Fact]
    public void ExactMaximumLikelihood_StaysStationaryWhereLeastSquaresExplodes()
    {
        // a doubling series: conditional least squares gives an explosive AR(1) coefficient (> 1), the exact likelihood
        // is only defined for |phi| < 1 and its maximiser stays inside
        Rational[] x = [1, 2, 4, 8, 16, 32, 64, 128];
        var css = TimeSeriesAnalysis.FitARIMAModel(x, 1, 0, 0);
        Assert.False(css.IsStationary);
        var ml = TimeSeriesAnalysis.FitARIMAModel(x, 1, 0, 0, method: ARIMAEstimationMethod.ExactMaximumLikelihood);
        Assert.True(ml.IsStationary);
        Assert.True(ml.ARCoefficients[0] > new Rational(1, 2));
    }

    [Fact]
    public void ExactMaximumLikelihood_ReportsSteps()
    {
        var s = Steps.Capture(() => TimeSeriesAnalysis.FitARIMAModel(AsSeries(MlMa), 0, 0, 1, method: ARIMAEstimationMethod.ExactMaximumLikelihood));
        Assert.Contains(s.Steps, st => st.Rule == "exact Gaussian likelihood");
    }
}
