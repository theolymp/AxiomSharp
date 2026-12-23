using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Statistics;

public static partial class TimeSeriesAnalysis
{
    /// <summary>
    /// Estimates an ARIMA$(p,d,q)$ model by conditional least squares (minimum conditional sum of squares) or by exact
    /// Gaussian maximum likelihood.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The series is differenced $d$ times, $w_t = \nabla^d x_t$, and centred with its mean $\mu$: $z_t = w_t - \mu$
    /// ($t = 0,\dots,N-1$). For given $\varphi$, $\theta$ the residuals follow the recursion
    /// $e_t = z_t - \sum_{i=1}^{p}\varphi_i z_{t-i} - \sum_{j=1}^{q}\theta_j e_{t-j}$ for $t = p,\dots,N-1$ with $e_t = 0$ for
    /// $t \lt p$, and the estimate minimises $S(\varphi,\theta) = \sum_t e_t^2$.
    /// </para>
    /// <para>
    /// Without MA part ($q = 0$) $S$ is quadratic and its minimum is the exact solution of the normal equations
    /// $\sum_t z_{t-i}z_{t-k}\,\varphi_k = \sum_t z_t z_{t-i}$. With an MA part the start values come from the Hannan-Rissanen
    /// procedure (a long autoregression supplies residuals $\hat e_t$; $z_t$ is then regressed on $z_{t-i}$ and $\hat e_{t-j}$),
    /// followed by Levenberg-Marquardt steps $(J^{\mathsf T}J + \lambda\,\operatorname{diag}J^{\mathsf T}J)\,\delta = -J^{\mathsf T}e$
    /// with the derivatives $\partial e_t/\partial\varphi_i = -z_{t-i} - \sum_j\theta_j\,\partial e_{t-j}/\partial\varphi_i$ and
    /// $\partial e_t/\partial\theta_j = -e_{t-j} - \sum_k\theta_k\,\partial e_{t-k}/\partial\theta_j$. The iteration is carried out
    /// in rationals rounded to <c>context.Digits</c> digits and stops when every step component is below <paramref name="tolerance"/>.
    /// </para>
    /// <para>
    /// The innovation variance is $\hat\sigma^2 = S/(N-p)$. Stationarity and invertibility are not imposed.
    /// </para>
    /// <para>
    /// <see cref="ARIMAEstimationMethod.ExactMaximumLikelihood"/> starts from the least-squares estimate (moved into the
    /// stationary and invertible region by $\varphi_i \mapsto c^i\varphi_i$, $c = 0.9$, if necessary) and maximises the exact
    /// Gaussian likelihood of $z_0, \dots, z_{N-1}$. The innovations algorithm applied to the autocovariances of the ARMA process
    /// (unit innovation variance) gives the one-step prediction errors $e_t = z_t - \hat z_t$ and their relative variances $r_t$;
    /// with $S = \sum_t e_t^2/r_t$ the variance is profiled out, $\hat\sigma^2 = S/N$, and
    /// $-2\ln L/N = \ln\hat\sigma^2 + \frac1N\sum_t\ln r_t + \text{const}$ is minimised by Levenberg-Marquardt steps on the
    /// scaled errors $u_t = \frac{e_t}{\sqrt{r_t}}\bigl(\prod_s r_s\bigr)^{1/(2N)}$ (whose sum of squares is $N e^{\ell}$) with
    /// forward-difference derivatives. Steps that leave the stationary and invertible region (exact tests
    /// <see cref="IsStationaryAR"/>, <see cref="IsInvertibleMA"/>) are rejected. The mean is estimated jointly: the prediction
    /// errors are linear in the data, $e(w - \mu) = e(w) - \mu\,e(\mathbf 1)$, so for given coefficients the likelihood is largest
    /// for the generalised least-squares mean $\hat\mu = \sum_t e_t(w)e_t(\mathbf 1)/r_t \big/ \sum_t e_t(\mathbf 1)^2/r_t$, which is
    /// profiled out in every evaluation (<see cref="ARIMAModel.Intercept"/>);
    /// <see cref="ARIMAModel.SumOfSquares"/> is $S$ and <see cref="ARIMAModel.Variance"/> is $S/N$.
    /// </para>
    /// </remarks>
    /// <param name="timeSeries">Observations $x_0,\dots,x_{n-1}$.</param>
    /// <param name="p">AR order.</param>
    /// <param name="d">Differencing order.</param>
    /// <param name="q">MA order.</param>
    /// <param name="context">Working accuracy (<c>Digits</c>).</param>
    /// <param name="tolerance">Stopping threshold for the Gauss-Newton steps (default $10^{-12}$).</param>
    /// <param name="maxIterations">Iteration limit; <see cref="ARIMAModel.Converged"/> is <c>false</c> when it is reached.</param>
    /// <param name="method">Conditional least squares (default) or exact maximum likelihood.</param>
    public static ARIMAModel FitARIMAModel(
        IEnumerable<Rational> timeSeries, int p, int d, int q,
        EvaluationContext? context = null, Rational? tolerance = null, int maxIterations = 200,
        ARIMAEstimationMethod method = ARIMAEstimationMethod.ConditionalLeastSquares)
    {
        if (p < 0 || d < 0 || q < 0)
        {
            throw new ArgumentException("The orders p, d, q must be non-negative");
        }

        var data = timeSeries.ToList();
        using var section = Steps.Section($"ARIMA({p},{d},{q}) by conditional least squares");
        var w = DifferenceSeries(data, d);
        int n = w.Count;
        int minimum = q == 0 ? p + 2 : 3 * (p + q) + 10;
        if (n < minimum)
        {
            throw new ArgumentException($"The differenced series needs at least {minimum} observations for ARIMA({p},{d},{q})");
        }

        if (d > 0)
        {
            Steps.Add($"Difference the series {d} time(s): {n} values remain", rule: "differencing");
        }

        int digits = ProbabilityDistribution.DigitsOf(context);
        var mu = DescriptiveStatistics.MeanCore(w.ToList());
        var z = w.Select(v => v - mu).ToArray();
        Steps.AddFormula("Centre the differenced series", $@"\mu = \bar w = {StatSteps.Num(mu)},\quad z_t = w_t - \mu", "mean");

        Rational[] phi, theta;
        bool converged = true;
        if (q == 0)
        {
            phi = p == 0 ? [] : LeastSquaresAutoregression(z, p, p);
            theta = [];
            if (p > 0)
            {
                Steps.AddFormula("Normal equations (exact)",
                    $@"\hat\varphi = ({string.Join(@",\,", phi.Select(c => StatSteps.Num(c)))})", "least squares");
            }
        }
        else
        {
            (phi, theta) = HannanRissanen(z, p, q, digits);
            Steps.AddFormula("Hannan-Rissanen start",
                $@"\varphi^{{(0)}} = ({string.Join(@",\,", phi.Select(c => StatSteps.Decimal(c, 6)))}),\ \theta^{{(0)}} = ({string.Join(@",\,", theta.Select(c => StatSteps.Decimal(c, 6)))})",
                "long autoregression and regression on residuals", approximate: true);
            (phi, theta, converged) = MinimiseConditionalSumOfSquares(z, phi, theta, digits,
                tolerance ?? new Rational(1, 1_000_000_000_000), maxIterations);
        }

        if (method == ARIMAEstimationMethod.ExactMaximumLikelihood && p + q > 0)
        {
            using var ml = Steps.Section("Exact maximum likelihood");
            var (mlPhi, mlTheta, mlS, mlMu, mlConverged) = MaximiseExactLikelihood([.. w], phi, theta, digits,
                tolerance ?? new Rational(1, 1_000_000_000_000), maxIterations);
            var mlVariance = RationalMath.Round(mlS / n, digits);
            Steps.AddFormula("Maximum-likelihood estimate",
                $@"\hat\varphi = ({string.Join(@",\,", mlPhi.Select(c => StatSteps.Decimal(c, 8)))}),\ \hat\theta = ({string.Join(@",\,", mlTheta.Select(c => StatSteps.Decimal(c, 8)))}),\ \hat\sigma^2 = \frac{{S}}{{N}} = {StatSteps.Decimal(mlVariance, 8)},\ \hat\mu = {StatSteps.Decimal(mlMu, 8)}",
                "exact Gaussian likelihood", approximate: true);
            return new ARIMAModel(mlPhi, mlTheta, mlMu, mlVariance, p, d, q, mlS, converged && mlConverged);
        }

        var s = ConditionalSumOfSquares(z, phi, theta, q == 0 ? null : digits, out _);
        var variance = s / new Rational(n - p);
        Steps.AddFormula("Conditional sum of squares", $@"S = \sum_t e_t^2 = {StatSteps.Decimal(s, 8)},\quad \hat\sigma^2 = \frac{{S}}{{N-p}} = {StatSteps.Decimal(variance, 8)}",
            "conditional least squares", approximate: q > 0);
        return new ARIMAModel(phi, theta, mu, variance, p, d, q, s, converged);
    }

    /// <summary>
    /// Forecasts $h$ steps ahead with a fitted ARIMA model (minimum mean-square-error forecasts given the conditional residuals).
    /// </summary>
    /// <remarks>
    /// The residuals $e_t$ of the series are computed with the recursion of <see cref="FitARIMAModel"/>. Future innovations are
    /// replaced by $0$ and future values by their forecasts:
    /// $\hat z_{N+h} = \sum_i \varphi_i \hat z_{N+h-i} + \sum_{j \ge h}\theta_j e_{N+h-j}$, $\hat w = \hat z + \mu$; the
    /// differencing is undone by summing $d$ times, starting from the last observed value of each difference level.
    /// </remarks>
    public static IReadOnlyList<Rational> ForecastARIMA(ARIMAModel model, IEnumerable<Rational> timeSeries, int horizon)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (horizon < 1)
        {
            throw new ArgumentException("The horizon must be positive");
        }

        var data = timeSeries.ToList();
        var levels = new List<IReadOnlyList<Rational>> { data };
        for (int k = 1; k <= model.DifferencingOrder; k++)
        {
            levels.Add(DifferenceSeries(levels[k - 1], 1));
        }

        var w = levels[^1];
        if (w.Count < model.AROrder + 1)
        {
            throw new ArgumentException("The series is too short for this model");
        }

        var phi = model.ARCoefficients.ToArray();
        var theta = model.MACoefficients.ToArray();
        var zList = w.Select(v => v - model.Intercept).ToList();
        ConditionalSumOfSquares(zList.ToArray(), phi, theta, null, out var residuals);
        var e = residuals.ToList();
        var last = levels.Take(model.DifferencingOrder).Select(l => l[^1]).ToArray();

        var result = new List<Rational>(horizon);
        using var _ = Steps.Section($"Forecast {horizon} step(s) ahead");
        for (int h = 0; h < horizon; h++)
        {
            int t = zList.Count;
            var zHat = Rational.Zero;
            for (int i = 1; i <= phi.Length; i++)
            {
                zHat += phi[i - 1] * zList[t - i];
            }

            for (int j = 1; j <= theta.Length; j++)
            {
                if (t - j >= 0)
                {
                    zHat += theta[j - 1] * e[t - j];
                }
            }

            zList.Add(zHat);
            e.Add(Rational.Zero);                                   // future innovations have mean 0
            var value = zHat + model.Intercept;
            for (int k = model.DifferencingOrder - 1; k >= 0; k--)
            {
                value = last[k] += value;
            }

            result.Add(value);
            Steps.AddValue($"Forecast h = {h + 1}", $@"\hat x_{{N+{h + 1}}}", value);
        }
        return result;
    }

    /// <summary>Residual recursion of the CSS method; returns $S$. Residuals before index $p$ are $0$.</summary>
    private static Rational ConditionalSumOfSquares(Rational[] z, Rational[] phi, Rational[] theta, int? roundDigits, out Rational[] e)
    {
        int n = z.Length, p = phi.Length;
        e = new Rational[n];
        Array.Fill(e, Rational.Zero);
        var s = Rational.Zero;
        for (int t = p; t < n; t++)
        {
            var r = z[t];
            for (int i = 1; i <= p; i++)
            {
                r -= phi[i - 1] * z[t - i];
            }

            for (int j = 1; j <= theta.Length; j++)
            {
                if (t - j >= 0)
                {
                    r -= theta[j - 1] * e[t - j];
                }
            }

            if (roundDigits is int rd)
            {
                r = RationalMath.Round(r, rd);
            }

            e[t] = r;
            s += r * r;
        }
        return s;
    }

    /// <summary>Exact least-squares AR(<paramref name="order"/>) fit of $z_t$ for $t \ge$ <paramref name="start"/>.</summary>
    private static Rational[] LeastSquaresAutoregression(Rational[] z, int order, int start)
    {
        var a = new Rational[order, order];
        var b = new Rational[order];
        for (int i = 0; i < order; i++)
        {
            b[i] = Rational.Zero;
            for (int k = 0; k < order; k++)
            {
                a[i, k] = Rational.Zero;
            }
        }
        for (int t = start; t < z.Length; t++)
        {
            for (int i = 0; i < order; i++)
            {
                b[i] += z[t] * z[t - 1 - i];
                for (int k = 0; k < order; k++)
                {
                    a[i, k] += z[t - 1 - i] * z[t - 1 - k];
                }
            }
        }

        return SolveLinearSystem(a, b);
    }

    private static (Rational[] Phi, Rational[] Theta) HannanRissanen(Rational[] z, int p, int q, int digits)
    {
        int n = z.Length;
        int m = Math.Min(Math.Max(2 * (p + q), 6), n / 3);
        var rounded = z.Select(v => RationalMath.Round(v, digits)).ToArray();
        var longAr = LeastSquaresAutoregression(rounded, m, m).Select(c => RationalMath.Round(c, digits)).ToArray();
        var eHat = new Rational[n];
        Array.Fill(eHat, Rational.Zero);
        for (int t = m; t < n; t++)
        {
            var r = rounded[t];
            for (int i = 1; i <= m; i++)
            {
                r -= longAr[i - 1] * rounded[t - i];
            }

            eHat[t] = RationalMath.Round(r, digits);
        }

        int k = p + q, start = m + q;
        var a = new Rational[k, k];
        var b = new Rational[k];
        for (int i = 0; i < k; i++)
        {
            b[i] = Rational.Zero; for (int j = 0; j < k; j++)
            {
                a[i, j] = Rational.Zero;
            }
        }
        var row = new Rational[k];
        for (int t = Math.Max(start, p); t < n; t++)
        {
            for (int i = 0; i < p; i++)
            {
                row[i] = rounded[t - 1 - i];
            }

            for (int j = 0; j < q; j++)
            {
                row[p + j] = eHat[t - 1 - j];
            }

            for (int i = 0; i < k; i++)
            {
                b[i] += row[i] * rounded[t];
                for (int j = 0; j < k; j++)
                {
                    a[i, j] += row[i] * row[j];
                }
            }
        }
        var beta = SolveLinearSystem(a, b).Select(c => RationalMath.Round(c, digits)).ToArray();
        return (beta[..p], beta[p..]);
    }

    private static (Rational[] Phi, Rational[] Theta, bool Converged) MinimiseConditionalSumOfSquares(
        Rational[] z, Rational[] phi, Rational[] theta, int digits, Rational tolerance, int maxIterations)
    {
        int p = phi.Length, q = theta.Length, k = p + q, n = z.Length;
        var lambda = new Rational(1, 1000);
        var s = ConditionalSumOfSquares(z, phi, theta, digits, out var e);
        for (int iteration = 1; iteration <= maxIterations; iteration++)
        {
            // derivatives of e_t with respect to (phi, theta)
            var jac = new Rational[n, k];
            for (int t = 0; t < n; t++)
            {
                for (int c = 0; c < k; c++)
                {
                    jac[t, c] = Rational.Zero;
                }
            }

            for (int t = p; t < n; t++)
            {
                for (int c = 0; c < k; c++)
                {
                    var v = c < p ? -z[t - 1 - c] : (t - 1 - (c - p) >= 0 ? -e[t - 1 - (c - p)] : Rational.Zero);
                    for (int j = 1; j <= q; j++)
                    {
                        if (t - j >= 0)
                        {
                            v -= theta[j - 1] * jac[t - j, c];
                        }
                    }

                    jac[t, c] = RationalMath.Round(v, digits);
                }
            }

            var m = new Rational[k, k];
            var g = new Rational[k];
            for (int i = 0; i < k; i++)
            {
                g[i] = Rational.Zero;
                for (int j = 0; j < k; j++)
                {
                    var sum = Rational.Zero;
                    for (int t = p; t < n; t++)
                    {
                        sum += jac[t, i] * jac[t, j];
                    }

                    m[i, j] = sum;
                }
                for (int t = p; t < n; t++)
                {
                    g[i] -= jac[t, i] * e[t];
                }
            }

            while (true)
            {
                var damped = (Rational[,])m.Clone();
                for (int i = 0; i < k; i++)
                {
                    damped[i, i] = m[i, i] * (Rational.One + lambda);
                }

                var delta = SolveLinearSystem(damped, g).Select(v => RationalMath.Round(v, digits)).ToArray();
                var newPhi = phi.Select((v, i) => v + delta[i]).ToArray();
                var newTheta = theta.Select((v, j) => v + delta[p + j]).ToArray();
                var newS = ConditionalSumOfSquares(z, newPhi, newTheta, digits, out var newE);
                bool small = delta.All(v => Rational.Abs(v) < tolerance);
                if (newS <= s)
                {
                    (phi, theta, s, e) = (newPhi, newTheta, newS, newE);
                    lambda = lambda / 10;
                    if (Steps.IsRecording)
                    {
                        Steps.AddFormula($"Iteration {iteration}", $@"S = {StatSteps.Decimal(s, 10)},\quad \max|\delta| = {StatSteps.Decimal(delta.Max(Rational.Abs), 3)}", "Levenberg-Marquardt step", approximate: true);
                    }

                    if (small)
                    {
                        return (phi, theta, true);
                    }

                    break;
                }
                if (small)
                {
                    return (phi, theta, true);              // no descent at the resolution of the tolerance
                }

                lambda *= 10;
                if (lambda > new Rational(1_000_000_000_000))
                {
                    return (phi, theta, true);
                }
            }
        }
        return (phi, theta, false);
    }
}
