using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Extensions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Statistics;

/// <summary>
/// Time series analysis methods including ARIMA models and spectral analysis
/// </summary>
/// <remarks>
/// Exact rational arithmetic is used for differencing, the autocovariance/autocorrelation function and low-order Yule-Walker fits. Decomposition on the log scale and several model fits are approximations; see the notes of the individual methods.
/// </remarks>
public static partial class TimeSeriesAnalysis
{
    /// <summary>
    /// Time series decomposition result
    /// </summary>
    public partial record TimeSeriesDecomposition(
        IReadOnlyList<Rational> Trend,
        IReadOnlyList<Rational> Seasonal,
        IReadOnlyList<Rational> Residual,
        DecompositionModel DecompositionType
    );

    /// <summary>
    /// Autoregressive model parameters
    /// </summary>
    public partial record ARModel(
        IReadOnlyList<Rational> Coefficients,
        Rational Intercept,
        Rational Variance,
        int Order
    );

    /// <summary>
    /// Moving average model parameters
    /// </summary>
    public partial record MAModel(
        IReadOnlyList<Rational> Coefficients,
        Rational Variance,
        int Order
    );

    /// <summary>
    /// ARIMA$(p,d,q)$ model $\varphi(L)\,(\nabla^d x_t - \mu) = \theta(L)\,\varepsilon_t$, as estimated by <see cref="FitARIMAModel"/>.
    /// </summary>
    /// <param name="ARCoefficients">$\varphi_1,\dots,\varphi_p$.</param>
    /// <param name="MACoefficients">$\theta_1,\dots,\theta_q$.</param>
    /// <param name="Intercept">Mean $\mu$ of the differenced series $w_t=\nabla^d x_t$ (a drift for $d \ge 1$).</param>
    /// <param name="Variance">Innovation variance $\hat\sigma^2 = S/N$ (conditional sum of squares per residual).</param>
    /// <param name="AROrder">$p$.</param>
    /// <param name="DifferencingOrder">$d$.</param>
    /// <param name="MAOrder">$q$.</param>
    /// <param name="SumOfSquares">Conditional sum of squares $S$ at the estimate, if the model was fitted.</param>
    /// <param name="Converged"><c>false</c> if the Gauss-Newton iteration hit its iteration limit.</param>
    public partial record ARIMAModel(
        IReadOnlyList<Rational> ARCoefficients,
        IReadOnlyList<Rational> MACoefficients,
        Rational Intercept,
        Rational Variance,
        int AROrder,
        int DifferencingOrder,
        int MAOrder,
        Rational? SumOfSquares = null,
        bool Converged = true
    )
    {
        /// <summary>Whether $1 - \sum_i\varphi_i z^i$ has no root in $\lvert z\rvert \le 1$ (exact test, <see cref="IsStationaryAR"/>).</summary>
        public bool IsStationary => IsStationaryAR(ARCoefficients);

        /// <summary>Whether $1 + \sum_j\theta_j z^j$ has no root in $\lvert z\rvert \le 1$ (exact test, <see cref="IsInvertibleMA"/>).</summary>
        public bool IsInvertible => IsInvertibleMA(MACoefficients);
    }

    /// <summary>
    /// Autocorrelation function result
    /// </summary>
    public partial record AutocorrelationResult(
        IReadOnlyList<Rational> Autocorrelations,
        IReadOnlyList<Rational> PartialAutocorrelations,
        IReadOnlyList<Rational> Lags,
        IReadOnlyList<Rational> ConfidenceBands
    );

    /// <summary>
    /// Classical time series decomposition (additive model)
    /// Y_t = Trend_t + Seasonal_t + Residual_t
    /// </summary>
    /// <remarks>
    /// Centered moving average for the trend, seasonal means of the detrended series, residual $=Y_t-T_t-S_t$. At the series ends where no centered average exists the trend is reported as $0$.
    /// </remarks>
    public static TimeSeriesDecomposition AdditiveDecomposition(
        IEnumerable<Rational> timeSeries,
        int seasonalPeriod)
    {
        var data = timeSeries.ToList();
        if (data.Count < 2 * seasonalPeriod)
        {
            throw new ArgumentException("Time series must be at least 2 seasonal periods long");
        }

        if (seasonalPeriod <= 1)
        {
            throw new ArgumentException("Seasonal period must be greater than 1");
        }

        // Extract trend using centered moving average
        var trend = ExtractTrend(data, seasonalPeriod);

        // Detrend the data
        var detrended = data.Zip(trend, (obs, tr) => tr.HasValue ? obs - tr.Value : (Rational?)null).ToList();

        // Extract seasonal component
        var seasonal = ExtractSeasonalComponent(detrended, seasonalPeriod);

        // Calculate residuals
        var residual = new List<Rational>();
        for (int i = 0; i < data.Count; i++)
        {
            var trendValue = trend[i] ?? Rational.Zero;
            var seasonalValue = seasonal[i];
            residual.Add(data[i] - trendValue - seasonalValue);
        }

        return new TimeSeriesDecomposition(
            trend.Select(t => t ?? Rational.Zero).ToList(),
            seasonal,
            residual,
            DecompositionModel.Additive
        );
    }

    /// <summary>
    /// Multiplicative time series decomposition
    /// Y_t = Trend_t × Seasonal_t × Residual_t
    /// </summary>
    /// <remarks>
    /// Additive decomposition of $\ln Y_t$, transformed back with $\exp$; the components are accurate to 30 digits.
    /// </remarks>
    public static TimeSeriesDecomposition MultiplicativeDecomposition(
        IEnumerable<Rational> timeSeries,
        int seasonalPeriod)
    {
        var data = timeSeries.ToList();
        if (data.Any(x => x <= Rational.Zero))
        {
            throw new ArgumentException("Multiplicative decomposition requires all positive values");
        }

        // Take logarithms to convert to additive model
        var logData = data.Select(x => RationalMath.Ln(x)).ToList();

        // Perform additive decomposition on log data
        var logDecomposition = AdditiveDecomposition(logData, seasonalPeriod);

        // Exponentiate components back
        var trend = logDecomposition.Trend.Select(v => RationalMath.Exp(v)).ToList();
        var seasonal = logDecomposition.Seasonal.Select(v => RationalMath.Exp(v)).ToList();
        var residual = logDecomposition.Residual.Select(v => RationalMath.Exp(v)).ToList();

        return new TimeSeriesDecomposition(trend, seasonal, residual, DecompositionModel.Multiplicative);
    }

    /// <summary>
    /// Calculate autocorrelation function (ACF)
    /// ρ(k) = γ(k) / γ(0) where γ(k) = Cov(X_t, X_{t+k})
    /// </summary>
    /// <remarks>
    /// $\gamma(k)=\frac{1}{n}\sum_{t=1}^{n-k}(x_t-\bar{x})(x_{t+k}-\bar{x})$ and $\rho(k)=\gamma(k)/\gamma(0)$ (exact). The confidence bands are $\pm z_{0.975}/\sqrt{n}$ with the exact normal quantile $z_{0.975}=1.95996\ldots$ (accurate to 30 digits).
    /// </remarks>
    public static AutocorrelationResult CalculateAutocorrelation(
        IEnumerable<Rational> timeSeries,
        int maxLag)
    {
        var data = timeSeries.ToList();
        if (data.Count <= maxLag)
        {
            throw new ArgumentException("Time series must be longer than maximum lag");
        }

        if (maxLag <= 0)
        {
            throw new ArgumentException("Maximum lag must be positive");
        }

        var n = data.Count;
        var mean = DescriptiveStatistics.Mean(data);

        // Calculate autocovariances
        var autocovariances = new List<Rational>();
        for (int k = 0; k <= maxLag; k++)
        {
            var covariance = Rational.Zero;
            var count = n - k;

            for (int t = 0; t < count; t++)
            {
                covariance += (data[t] - mean) * (data[t + k] - mean);
            }

            covariance /= new Rational(n); // Use n instead of n-k for consistency
            autocovariances.Add(covariance);
        }

        // Convert to autocorrelations
        var variance = autocovariances[0];
        var autocorrelations = autocovariances.Select(cov =>
            variance.IsZero ? Rational.Zero : cov / variance).ToList();

        // Calculate partial autocorrelations using Yule-Walker equations
        var partialAutocorrelations = CalculatePartialAutocorrelations(autocorrelations);

        // Confidence bands (approximate)
        var z = NormalDistribution.Standard().Quantile(new Rational(975, 1000));      // 1.959964...
        var band = z / StatSteps.Sqrt(new Rational(n));
        var confidenceBands = Enumerable.Range(0, maxLag + 1)
            .Select(k => k == 0 ? Rational.Zero : band) // ±1.96/√n
            .ToList();
        Steps.AddFormula("Autocorrelations", $@"\rho(k) = \frac{{\gamma(k)}}{{\gamma(0)}},\quad \gamma(0) = {StatSteps.Num(variance)},\quad \text{{bands }} \pm\frac{{z_{{0.975}}}}{{\sqrt{{n}}}} = \pm {StatSteps.Decimal(band, 4)}", "sample autocorrelation", approximate: true);

        var lags = Enumerable.Range(0, maxLag + 1).Select(k => new Rational(k)).ToList();

        return new AutocorrelationResult(
            autocorrelations,
            partialAutocorrelations,
            lags,
            confidenceBands
        );
    }

    /// <summary>
    /// Fit autoregressive model AR(p): X_t = φ_1*X_{t-1} + ... + φ_p*X_{t-p} + ε_t
    /// Uses Yule-Walker equations for parameter estimation
    /// </summary>
    /// <remarks>
    /// Yule-Walker equations $R\,\varphi=\rho$ with the Toeplitz matrix $R_{ij}=\rho(|i-j|)$. The system is solved exactly by Gaussian elimination for every order (a singular system gives zero coefficients). <c>Intercept</c> holds the sample mean.
    /// </remarks>
    public static ARModel FitARModel(
        IEnumerable<Rational> timeSeries,
        int order)
    {
        var data = timeSeries.ToList();
        if (data.Count <= order)
        {
            throw new ArgumentException("Time series must be longer than AR order");
        }

        if (order <= 0)
        {
            throw new ArgumentException("AR order must be positive");
        }

        var n = data.Count;
        var mean = DescriptiveStatistics.Mean(data);
        var centeredData = data.Select(x => x - mean).ToList();

        // Calculate autocorrelations up to lag p
        var autocorr = CalculateAutocorrelation(centeredData, order);
        var rho = autocorr.Autocorrelations.Skip(1).Take(order).ToList();

        // Build Yule-Walker system: R * φ = ρ
        // where R is the autocorrelation matrix and φ are the AR coefficients
        var R = new Rational[order, order];
        for (int i = 0; i < order; i++)
        {
            for (int j = 0; j < order; j++)
            {
                R[i, j] = autocorr.Autocorrelations[Math.Abs(i - j)];
            }
        }

        // Solve using simple methods (for small order)
        var coefficients = SolveLinearSystem(R, rho.ToArray());

        // Calculate residual variance
        var variance = autocorr.Autocorrelations[0]; // γ(0)
        for (int i = 0; i < order; i++)
        {
            variance -= coefficients[i] * rho[i];
        }

        Steps.AddFormula("Yule-Walker equations", $@"R\,\varphi = \rho \;\Rightarrow\; \varphi = ({string.Join(",\\,", coefficients.Select(c => StatSteps.Num(c)))})", "Yule-Walker");
        return new ARModel(coefficients.ToList(), mean, variance, order);
    }

    /// <summary>
    /// Fit moving average model MA(q): X_t = ε_t + θ_1*ε_{t-1} + ... + θ_q*ε_{t-q}
    /// Uses method of moments approximation
    /// </summary>
    /// <remarks>
    /// Order $1$: method of moments from $\rho(1)=\frac{\theta}{1+\theta^2}$ (invertible root; noise variance $\gamma(0)/(1+\theta^2)$). Orders $\ge 2$: the innovations algorithm applied to the sample autocovariances (exact rational arithmetic, no roots): $\theta_{m,j}$ and $v_m$ after $m=\max(10,5q)$ steps estimate $\theta_j$ and the noise variance $\sigma^2$.
    /// </remarks>
    public static MAModel FitMAModel(
        IEnumerable<Rational> timeSeries,
        int order)
    {
        var data = timeSeries.ToList();
        if (data.Count <= order * 3)
        {
            throw new ArgumentException("Time series should be at least 3 times the MA order");
        }

        if (order <= 0)
        {
            throw new ArgumentException("MA order must be positive");
        }

        var mean = DescriptiveStatistics.Mean(data);
        var centeredData = data.Select(x => x - mean).ToList();

        // For MA(1), use simple formula: ρ(1) = θ/(1+θ²)
        if (order == 1)
        {
            var autocorr = CalculateAutocorrelation(centeredData, 1);
            var rho1 = autocorr.Autocorrelations[1];

            // Solve quadratic equation: θ²ρ₁ - θ + ρ₁ = 0
            var discriminant = Rational.One - new Rational(4) * rho1 * rho1;
            if (discriminant < Rational.Zero)
            {
                // Non-invertible case, use approximation
                var approxTheta = rho1 / (Rational.One + rho1 * rho1);
                var approxVariance = DescriptiveStatistics.Variance(centeredData, false);
                return new MAModel(new[] { approxTheta }, approxVariance, 1);
            }

            var sqrtDisc = StatSteps.Sqrt(discriminant);
            var theta1 = (Rational.One - sqrtDisc) / (new Rational(2) * rho1);
            var theta2 = (Rational.One + sqrtDisc) / (new Rational(2) * rho1);

            // Choose invertible solution (|θ| < 1)
            var theta = Rational.Abs(theta1) < Rational.One ? theta1 : theta2;
            var variance = DescriptiveStatistics.Variance(centeredData, false) / (Rational.One + theta * theta);
            Steps.AddFormula("MA(1) by moments", $@"\rho(1) = \frac{{\theta}}{{1+\theta^2}} = {StatSteps.Num(rho1)} \Rightarrow \theta = {StatSteps.Decimal(theta)}", "method of moments", approximate: true);

            return new MAModel(new[] { theta }, variance, 1);
        }

        // Higher orders: innovations algorithm on the autocovariances
        int m = Math.Min(Math.Max(10, 5 * order), data.Count - 1);
        var acf = CalculateAutocorrelation(centeredData, m);
        var gamma0 = DescriptiveStatistics.Variance(centeredData, false);
        var gamma = acf.Autocorrelations.Select(r => r * gamma0).ToList();

        // theta[n][k] = theta_{n,k}, v[n]
        var thetaTable = new Rational[m + 1][];
        var v = new Rational[m + 1];
        v[0] = gamma[0];
        for (int n = 1; n <= m; n++)
        {
            thetaTable[n] = new Rational[n + 1];
            for (int k = 0; k < n; k++)
            {
                var sum = gamma[n - k];
                for (int j = 0; j < k; j++)
                {
                    sum -= thetaTable[k][k - j] * thetaTable[n][n - j] * v[j];
                }
                thetaTable[n][n - k] = v[k].IsZero ? Rational.Zero : RationalMath.Round(sum / v[k], 40);
            }
            var vn = gamma[0];
            for (int j = 0; j < n; j++)
            {
                vn -= thetaTable[n][n - j] * thetaTable[n][n - j] * v[j];
            }

            v[n] = RationalMath.Round(vn, 40);
        }

        var coefficients = new Rational[order];
        for (int i = 0; i < order; i++)
        {
            coefficients[i] = thetaTable[m][i + 1];
        }

        Steps.AddFormula("Innovations algorithm", $@"\hat\theta = ({string.Join(",\\,", coefficients.Select(c => StatSteps.Decimal(c, 4)))}),\quad \hat\sigma^2 = {StatSteps.Decimal(v[m], 4)}\quad(m = {m})", "innovations algorithm", approximate: true);
        return new MAModel(coefficients.ToList(), v[m], order);
    }

    /// <summary>
    /// Difference time series to achieve stationarity
    /// ∇^d X_t = (1-L)^d X_t where L is the lag operator
    /// </summary>
    /// <remarks>
    /// Applies $\nabla x_t=x_t-x_{t-1}$ $d$ times; the result has $n-d$ elements.
    /// </remarks>
    public static IReadOnlyList<Rational> DifferenceSeries(
        IEnumerable<Rational> timeSeries,
        int order)
    {
        var data = timeSeries.ToList();
        if (order <= 0)
        {
            return data;
        }

        if (data.Count <= order)
        {
            throw new ArgumentException("Cannot difference series: not enough observations");
        }

        var result = new List<Rational>(data);

        for (int d = 0; d < order; d++)
        {
            var differenced = new List<Rational>();
            for (int i = 1; i < result.Count; i++)
            {
                differenced.Add(result[i] - result[i - 1]);
            }
            result = differenced;
        }

        return result;
    }

    /// <summary>
    /// Result of unit root test
    /// </summary>
    public record UnitRootTestResult(
        Rational TestStatistic,
        Rational PValue,
        StatisticalTest TestName,
        string Conclusion,
        Rational CriticalValue
    )
    {
        /// <summary>The test as readable text.</summary>
        public string Description { get => _description ?? TestName.Describe(); init => _description = value; }

        private readonly string? _description;

        /// <summary>Always true: the p-value and the critical value are MacKinnon approximations.</summary>
        public bool IsApproximate => true;
    }

    /// <summary>
    /// Augmented Dickey-Fuller test for a unit root (constant, no trend)
    /// Tests the null hypothesis of non-stationarity
    /// </summary>
    /// <remarks>
    /// Least-squares regression $\Delta y_t=\alpha+\gamma\,y_{t-1}+\sum_{i=1}^{p}\delta_i\,\Delta y_{t-i}+\varepsilon_t$ with $p=$ <c>lags</c>
    /// (see <see cref="Regression"/>); the statistic is the $t$-ratio $\tau=\hat\gamma/\mathrm{SE}(\hat\gamma)$, which does <em>not</em> follow a Student
    /// distribution under $H_0:\gamma=0$. Critical values and the p-value use the response-surface approximation for the constant-only case
    /// (asymptotic $-3.43,\,-2.86,\,-2.57$ for $1\%,5\%,10\%$, with $1/N$ finite-sample corrections), accurate to about two decimals;
    /// $H_0$ is rejected (stationary) if $\tau$ is below the critical value. The statistic itself is exact up to the square root of the standard error.
    /// </remarks>
    public static UnitRootTestResult AugmentedDickeyFullerTest(
        IEnumerable<Rational> timeSeries,
        int lags = 1,
        Rational alpha = default,
        EvaluationContext? context = null)
    {
        if (alpha == default)
        {
            alpha = new Rational(5, 100);
        }

        if (lags < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lags));
        }

        var data = timeSeries.ToList();
        int parameters = 2 + lags;                                  // constant, y_{t-1}, lagged differences
        int observations = data.Count - 1 - lags;
        if (observations <= parameters)
        {
            throw new ArgumentException("Insufficient data for ADF test");
        }

        using var _ = Steps.Section("Augmented Dickey-Fuller test");
        Steps.AddFormula("Hypotheses", @"H_0:\ \gamma = 0\ (\text{unit root}) \qquad H_1:\ \gamma \lt 0\ (\text{stationary})");
        Steps.AddFormula("Regression", $@"\Delta y_t = \alpha + \gamma\,y_{{t-1}} + \sum_{{i=1}}^{{{lags}}} \delta_i\,\Delta y_{{t-i}} + \varepsilon_t");

        var differences = DifferenceSeries(data, 1).ToList();        // differences[k] = y[k+1] - y[k]
        var design = new Rational[observations, 1 + lags];
        var response = new List<Rational>();
        for (int r = 0; r < observations; r++)
        {
            int t = r + lags;                                       // index into differences: Δy_{t+1}
            response.Add(differences[t]);
            design[r, 0] = data[t];                                 // y_t
            for (int i = 1; i <= lags; i++)
            {
                design[r, i] = differences[t - i];
            }
        }

        RegressionResult fit;
        using (Steps.Section("Least-squares fit"))
        {
            fit = Regression.Multiple(design, response, true, context);
        }

        if (fit.TStatistics.Count == 0)
        {
            throw new ArgumentException("The regression fits the series exactly, so the Dickey-Fuller statistic is undefined", nameof(timeSeries));
        }

        var testStatistic = fit.TStatistics[1];                     // coefficient of y_{t-1}
        Steps.AddFormula("Test statistic", $@"\tau = \frac{{\hat\gamma}}{{\mathrm{{SE}}(\hat\gamma)}} = {StatSteps.Num(fit.Coefficients[1])}\big/{StatSteps.Num(fit.StandardErrors[1])} = {StatSteps.Decimal(testStatistic, 4)}", "Dickey-Fuller tau", approximate: true);

        double n = observations;
        double c1 = alpha <= new Rational(1, 100) ? Surface(-3.43035, -6.5393, -16.786, -79.433, n)
                  : alpha <= new Rational(5, 100) ? Surface(-2.86154, -2.8903, -4.234, -40.040, n)
                  : Surface(-2.56677, -1.5384, -2.809, 0, n);
        var criticalValue = Rational.FromDouble(c1, 1e-9);

        var pValue = DickeyFullerPValue(testStatistic.ToDouble());
        bool reject = testStatistic < criticalValue;
        Steps.AddFormula("Critical value", $@"\tau_{{\alpha}} \approx {StatSteps.Decimal(criticalValue, 3)}", "MacKinnon response surface", approximate: true);
        Steps.Add(reject ? "τ below the critical value: reject H0, the series is stationary" : "τ not below the critical value: do not reject H0 (unit root)");
        var conclusion = reject ? "Reject H₀ (Stationary)" : "Fail to reject H₀ (Non-stationary)";

        return new UnitRootTestResult(
            testStatistic,
            pValue,
            StatisticalTest.AugmentedDickeyFuller,
            $"{conclusion} (ADF = {StatSteps.Decimal(testStatistic, 4)}, critical = {StatSteps.Decimal(criticalValue, 3)}, α = {alpha})",
            criticalValue
        );
    }

    private static double Surface(double b0, double b1, double b2, double b3, double n)
        => b0 + b1 / n + b2 / (n * n) + b3 / (n * n * n);

    // MacKinnon (1994) approximate p-value for the constant-only case: p = Phi(polynomial(tau))
    private static Rational DickeyFullerPValue(double tau)
    {
        if (tau > 2.74)
        {
            return Rational.One;
        }

        if (tau < -18.83)
        {
            return Rational.Zero;
        }

        double x = tau <= -1.61
            ? 2.1659 + 1.4412 * tau + 0.038269 * tau * tau
            : 1.7339 + 0.93202 * tau - 0.12745 * tau * tau - 0.010368 * tau * tau * tau;
        return NormalDistribution.Standard().CumulativeProbability(Rational.FromDouble(x, 1e-12), EvaluationContext.Empty.WithDigits(15));
    }

    /// <summary>
    /// Extract trend component using centered moving average
    /// </summary>
    private static List<Rational?> ExtractTrend(List<Rational> data, int period)
    {
        var trend = new List<Rational?>();
        var halfPeriod = period / 2;

        for (int i = 0; i < data.Count; i++)
        {
            if (i < halfPeriod || i >= data.Count - halfPeriod)
            {
                trend.Add(null); // Cannot calculate trend at endpoints
                continue;
            }

            var sum = Rational.Zero;
            for (int j = i - halfPeriod; j <= i + halfPeriod; j++)
            {
                sum += data[j];
            }

            trend.Add(sum / new Rational(period));
        }

        return trend;
    }

    /// <summary>
    /// Extract seasonal component from detrended data
    /// </summary>
    private static List<Rational> ExtractSeasonalComponent(List<Rational?> detrended, int period)
    {
        var seasonal = new List<Rational>();
        var seasonalAverages = new Rational[period];
        Array.Fill(seasonalAverages, Rational.Zero);
        var seasonalCounts = new int[period];

        // Calculate seasonal averages
        for (int i = 0; i < detrended.Count; i++)
        {
            if (detrended[i].HasValue)
            {
                var seasonIndex = i % period;
                seasonalAverages[seasonIndex] += detrended[i].Value;
                seasonalCounts[seasonIndex]++;
            }
        }

        for (int i = 0; i < period; i++)
        {
            if (seasonalCounts[i] > 0)
            {
                seasonalAverages[i] /= new Rational(seasonalCounts[i]);
            }
        }

        // Center seasonal components (sum to zero)
        var seasonalMean = seasonalAverages.Sum() / new Rational(period);
        for (int i = 0; i < period; i++)
        {
            seasonalAverages[i] -= seasonalMean;
        }

        // Assign seasonal values
        for (int i = 0; i < detrended.Count; i++)
        {
            seasonal.Add(seasonalAverages[i % period]);
        }

        return seasonal;
    }

    /// <summary>
    /// Calculate partial autocorrelations using Durbin-Levinson algorithm
    /// </summary>
    private static List<Rational> CalculatePartialAutocorrelations(List<Rational> autocorrelations)
    {
        var pacf = new List<Rational> { Rational.One }; // PACF at lag 0 is always 1

        if (autocorrelations.Count <= 1)
        {
            return pacf;
        }

        pacf.Add(autocorrelations[1]); // PACF at lag 1 equals ACF at lag 1

        // Durbin-Levinson recursion for higher lags
        for (int k = 2; k < autocorrelations.Count; k++)
        {
            var numerator = autocorrelations[k];
            for (int j = 1; j < k; j++)
            {
                numerator -= pacf[j] * autocorrelations[k - j];
            }

            var denominator = Rational.One;
            for (int j = 1; j < k; j++)
            {
                denominator -= pacf[j] * autocorrelations[j];
            }

            if (denominator.IsZero)
            {
                pacf.Add(Rational.Zero);
            }
            else
            {
                pacf.Add(numerator / denominator);
            }
        }

        return pacf;
    }

    /// <summary>
    /// Solve the linear system Ax = b exactly by Gaussian elimination with pivoting; a singular system yields zeros.
    /// </summary>
    // A singular system (constant series) keeps the zero coefficients it always had.
    private static Rational[] SolveLinearSystem(Rational[,] A, Rational[] b) => FieldMath.Solve(A, b) ?? new Rational[b.Length];
}
