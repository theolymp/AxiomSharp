using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Statistics;

public static partial class TimeSeriesAnalysis
{
    /// <summary>A point forecast with its standard error and a symmetric normal prediction interval.</summary>
    /// <param name="Horizon">Steps ahead $h \ge 1$.</param>
    /// <param name="Forecast">Point forecast $\hat x_{N+h}$ (as <see cref="ForecastARIMA"/>).</param>
    /// <param name="Variance">Forecast error variance $\hat\sigma^2 \sum_{j=0}^{h-1}\psi_j^2$ (exact).</param>
    /// <param name="StandardError">$\sqrt{\text{Variance}}$, accurate to <c>context.Digits</c> digits.</param>
    /// <param name="Lower">Lower bound $\hat x_{N+h} - z_{1-\alpha/2}\cdot\text{StandardError}$.</param>
    /// <param name="Upper">Upper bound $\hat x_{N+h} + z_{1-\alpha/2}\cdot\text{StandardError}$.</param>
    public record ARIMAForecast(int Horizon, Rational Forecast, Rational Variance, Rational StandardError, Rational Lower, Rational Upper);

    /// <summary>
    /// Forecasts $h$ steps ahead with prediction intervals.
    /// </summary>
    /// <remarks>
    /// <para>The model $\varphi(L)(1-L)^d x_t = c + \theta(L)\varepsilon_t$ is written as $\varphi^*(L) x_t = c + \theta(L)\varepsilon_t$
    /// with $\varphi^*(L) = \varphi(L)(1-L)^d = 1 - \sum_{i=1}^{p+d}\varphi^*_i L^i$. Its moving-average weights $\psi_j$ are</para>
    /// $$\psi_0 = 1, \qquad \psi_j = \theta_j + \sum_{i=1}^{\min(j,\,p+d)} \varphi^*_i\,\psi_{j-i} \quad (\theta_j = 0 \text{ for } j \gt q),$$
    /// <para>and the $h$-step forecast error $x_{N+h} - \hat x_{N+h} = \sum_{j=0}^{h-1}\psi_j\varepsilon_{N+h-j}$ has the variance
    /// $\hat\sigma^2\sum_{j=0}^{h-1}\psi_j^2$ (exact in rationals). Under normal innovations the interval
    /// $\hat x_{N+h} \pm z_{1-\alpha/2}\sqrt{\cdot}$ covers $x_{N+h}$ with probability $1-\alpha$; it treats the estimated
    /// coefficients as known. For $d \ge 1$ the $\psi_j$ do not decay and the width grows without bound.</para>
    /// </remarks>
    /// <param name="model">Fitted model.</param>
    /// <param name="timeSeries">The series the model was fitted to.</param>
    /// <param name="horizon">Number of steps $h \ge 1$.</param>
    /// <param name="confidence">Coverage $1 - \alpha$ (default $0.95$).</param>
    /// <param name="context">Accuracy of the square root and the normal quantile (<c>Digits</c>).</param>
    public static IReadOnlyList<ARIMAForecast> ForecastARIMAIntervals(ARIMAModel model, IEnumerable<Rational> timeSeries, int horizon,
        Rational? confidence = null, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        var level = confidence ?? new Rational(95, 100);
        if (level <= 0 || level >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(confidence), "The confidence level must lie in (0, 1)");
        }

        var points = ForecastARIMA(model, timeSeries, horizon);
        int digits = ProbabilityDistribution.DigitsOf(context);

        var psi = PsiWeights(model, horizon);
        var z = new NormalDistribution(0, 1).Quantile(1 - (1 - level) / 2, context);
        Steps.AddFormula("Normal quantile", $@"z_{{1-\alpha/2}} = {StatSteps.Decimal(z, 8)}", "normal quantile", approximate: true);

        var result = new List<ARIMAForecast>(horizon);
        var sumSquares = Rational.Zero;
        for (int h = 1; h <= horizon; h++)
        {
            sumSquares += psi[h - 1] * psi[h - 1];
            var variance = model.Variance * sumSquares;
            var se = RationalMath.Sqrt(variance, digits);
            var half = RationalMath.Round(z * se, digits);
            result.Add(new ARIMAForecast(h, points[h - 1], variance, se, points[h - 1] - half, points[h - 1] + half));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Interval h = {h}",
                    $@"\psi_{{{h - 1}}} = {StatSteps.Num(psi[h - 1])},\ \operatorname{{Var}} = \hat\sigma^2\sum_{{j<{h}}}\psi_j^2 = {StatSteps.Num(variance)},\ \hat x \pm z\,\mathrm{{SE}} = {StatSteps.Decimal(points[h - 1], 6)} \pm {StatSteps.Decimal(half, 6)}",
                    "forecast error variance", approximate: true);
            }
        }
        return result;
    }

    /// <summary>The weights $\psi_0, \dots, \psi_{n-1}$ of the MA($\infty$) form of the (integrated) model, exact.</summary>
    public static IReadOnlyList<Rational> PsiWeights(ARIMAModel model, int count)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        // phi*(L) = phi(L) (1 - L)^d as coefficients of 1, L, L^2, ... (phi*(L) = 1 - sum phiStar_i L^i)
        var poly = new List<Rational> { Rational.One };
        foreach (var c in model.ARCoefficients)
        {
            poly.Add(-c);
        }

        for (int k = 0; k < model.DifferencingOrder; k++)
        {
            var next = new List<Rational>(poly.Count + 1);
            for (int i = 0; i <= poly.Count; i++)
            {
                next.Add((i < poly.Count ? poly[i] : Rational.Zero) - (i > 0 ? poly[i - 1] : Rational.Zero));
            }

            poly = next;
        }
        var phiStar = poly.Skip(1).Select(c => -c).ToArray();
        var theta = model.MACoefficients;

        var psi = new Rational[count];
        for (int j = 0; j < count; j++)
        {
            var v = j == 0 ? Rational.One : (j <= theta.Count ? theta[j - 1] : Rational.Zero);
            for (int i = 1; i <= Math.Min(j, phiStar.Length); i++)
            {
                v += phiStar[i - 1] * psi[j - i];
            }

            psi[j] = v;
        }
        return psi;
    }

    /// <summary>
    /// Whether the AR polynomial $1 - \sum_{i=1}^{p}\varphi_i z^i$ has all its roots outside the unit circle (the AR part is
    /// stationary), decided exactly.
    /// </summary>
    /// <remarks>
    /// Schur–Cohn step-down (inverse Levinson–Durbin) recursion: with $a^{(p)}_i = \varphi_i$, for $k = p, p-1, \dots, 1$ take
    /// the reflection coefficient $\kappa_k = a^{(k)}_k$ and
    /// $$a^{(k-1)}_i = \frac{a^{(k)}_i + \kappa_k\,a^{(k)}_{k-i}}{1 - \kappa_k^2}, \qquad i = 1, \dots, k-1.$$
    /// All roots lie outside the unit circle iff $\lvert\kappa_k\rvert \lt 1$ for every $k$ (the $\kappa_k$ are then the
    /// partial autocorrelations of the process). All operations are rational, so the decision is exact; a root on the unit
    /// circle gives <c>false</c>.
    /// </remarks>
    public static bool IsStationaryAR(IReadOnlyList<Rational> arCoefficients)
    {
        ArgumentNullException.ThrowIfNull(arCoefficients);
        var a = arCoefficients.ToArray();
        int p = a.Length;
        while (p > 0 && a[p - 1].IsZero)
        {
            p--;               // trailing zero coefficients do not change the roots
        }

        for (int k = p; k >= 1; k--)
        {
            var kappa = a[k - 1];
            if (Rational.Abs(kappa) >= 1)
            {
                return false;
            }

            var denominator = 1 - kappa * kappa;
            var next = new Rational[k - 1];
            for (int i = 1; i < k; i++)
            {
                next[i - 1] = (a[i - 1] + kappa * a[k - i - 1]) / denominator;
            }

            a = next;
        }
        return true;
    }

    /// <summary>
    /// Whether the MA polynomial $1 + \sum_{j=1}^{q}\theta_j z^j$ has all its roots outside the unit circle (the MA part is
    /// invertible), decided exactly by the step-down test of <see cref="IsStationaryAR"/> applied to $-\theta_j$.
    /// </summary>
    public static bool IsInvertibleMA(IReadOnlyList<Rational> maCoefficients)
    {
        ArgumentNullException.ThrowIfNull(maCoefficients);
        return IsStationaryAR(maCoefficients.Select(t => -t).ToArray());
    }
}
