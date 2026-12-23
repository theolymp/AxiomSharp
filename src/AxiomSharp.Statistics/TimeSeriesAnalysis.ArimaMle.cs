using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Statistics;

/// <summary>How <see cref="TimeSeriesAnalysis.FitARIMAModel"/> estimates the ARMA coefficients.</summary>
public enum ARIMAEstimationMethod
{
    /// <summary>Conditional least squares: minimum of the conditional sum of squares (the first $p$ residuals are conditioned on).</summary>
    ConditionalLeastSquares,

    /// <summary>Exact Gaussian maximum likelihood (innovations algorithm), restricted to the stationary and invertible region.</summary>
    ExactMaximumLikelihood,
}

public static partial class TimeSeriesAnalysis
{
    /// <summary>
    /// Innovations algorithm for the ARMA process with unit innovation variance: the coefficients $\theta_{k,j}$ of the one-step
    /// predictions and the relative variances $r_k$ for a series of length <paramref name="n"/>.
    /// </summary>
    private static (Rational[][] Coefficients, Rational[] RelativeVariances) InnovationsCoefficients(int n, Rational[] phi, Rational[] theta, int digits)
    {
        int p = phi.Length, q = theta.Length, m = Math.Max(p, q);
        var gamma = ArmaAutocovariances(phi, theta, 2 * m + 1, digits);
        Rational Th(int j) => j == 0 ? Rational.One : (j <= q ? theta[j - 1] : Rational.Zero);
        Rational Gamma(int h) => gamma[Math.Abs(h)];

        // covariance of the transformed series W_t = X_t (t <= m), W_t = phi(B) X_t (t > m); 1-based indices
        Rational Kappa(int i, int j)
        {
            int lo = Math.Min(i, j), hi = Math.Max(i, j), h = hi - lo;
            if (hi <= m)
            {
                return Gamma(h);
            }

            if (lo <= m)
            {
                if (hi > 2 * m)
                {
                    return Rational.Zero;
                }

                var v = Gamma(h);
                for (int r = 1; r <= p; r++)
                {
                    v -= phi[r - 1] * Gamma(r - h);
                }

                return v;
            }
            if (h > q)
            {
                return Rational.Zero;
            }

            var s = Rational.Zero;
            for (int r = 0; r + h <= q; r++)
            {
                s += Th(r) * Th(r + h);
            }

            return s;
        }

        // innovations recursion: theta_{k, j} for j = 1..len(k), v_k
        var coefficients = new Rational[n][];
        var v = new Rational[n];
        v[0] = Kappa(1, 1);
        coefficients[0] = [];
        for (int k = 1; k < n; k++)
        {
            int length = k < m ? k : Math.Min(k, q);
            var row = new Rational[length];
            for (int offset = length; offset >= 1; offset--)
            {
                int l = k - offset;                        // theta_{k, k-l}
                var sum = Kappa(k + 1, l + 1);
                int lengthL = coefficients[l].Length;
                for (int j = Math.Max(0, Math.Max(k - length, l - lengthL)); j < l; j++)
                {
                    sum -= coefficients[l][l - j - 1] * row[k - j - 1] * v[j];
                }

                row[offset - 1] = RationalMath.Round(sum / v[l], digits);
            }
            var vk = Kappa(k + 1, k + 1);
            for (int j = Math.Max(0, k - length); j < k; j++)
            {
                vk -= row[k - j - 1] * row[k - j - 1] * v[j];
            }

            v[k] = RationalMath.Round(vk, digits);
            coefficients[k] = row;
        }
        return (coefficients, v);
    }

    /// <summary>One-step prediction errors $e_t = z_t - \hat z_t$ (linear in $z$).</summary>
    private static Rational[] PredictionErrors(Rational[] z, Rational[][] coefficients, Rational[] phi, int q, int digits)
    {
        int n = z.Length, p = phi.Length, m = Math.Max(p, q);
        var errors = new Rational[n];
        for (int t = 0; t < n; t++)
        {
            var prediction = Rational.Zero;
            if (t >= m)
            {
                for (int i = 1; i <= p; i++)
                {
                    prediction += phi[i - 1] * z[t - i];
                }
            }

            if (t > 0)
            {
                var row = coefficients[t];
                for (int j = 1; j <= row.Length; j++)
                {
                    prediction += row[j - 1] * errors[t - j];
                }
            }
            errors[t] = RationalMath.Round(z[t] - prediction, digits);
        }
        return errors;
    }

    /// <summary>Autocovariances $\gamma(0..\text{count}-1)$ of the causal ARMA process with $\sigma^2 = 1$.</summary>
    private static Rational[] ArmaAutocovariances(Rational[] phi, Rational[] theta, int count, int digits)
    {
        int p = phi.Length, q = theta.Length;
        Rational Th(int j) => j == 0 ? Rational.One : (j <= q ? theta[j - 1] : Rational.Zero);
        var psi = new Rational[q + 1];
        for (int j = 0; j <= q; j++)
        {
            var s = Th(j);
            for (int r = 1; r <= Math.Min(j, p); r++)
            {
                s += phi[r - 1] * psi[j - r];
            }

            psi[j] = s;
        }
        Rational Rhs(int k)
        {
            var s = Rational.Zero;
            for (int j = k; j <= q; j++)
            {
                s += Th(j) * psi[j - k];
            }

            return s;
        }

        var gamma = new Rational[Math.Max(count, p + 1)];
        // gamma(k) - sum_r phi_r gamma(|k - r|) = sum_{j >= k} theta_j psi_{j-k}, k = 0..p
        var a = new Rational[p + 1, p + 1];
        var b = new Rational[p + 1];
        for (int k = 0; k <= p; k++)
        {
            for (int c = 0; c <= p; c++)
            {
                a[k, c] = Rational.Zero;
            }

            a[k, k] += Rational.One;
            for (int r = 1; r <= p; r++)
            {
                a[k, Math.Abs(k - r)] -= phi[r - 1];
            }

            b[k] = Rhs(k);
        }
        var head = SolveLinearSystem(a, b);
        for (int k = 0; k <= p; k++)
        {
            gamma[k] = RationalMath.Round(head[k], digits);
        }

        for (int k = p + 1; k < gamma.Length; k++)
        {
            var s = Rhs(k);
            for (int r = 1; r <= p; r++)
            {
                s += phi[r - 1] * gamma[k - r];
            }

            gamma[k] = RationalMath.Round(s, digits);
        }
        return gamma;
    }

    /// <summary>
    /// Scaled innovations $u_t = e_t \big/ \sqrt{r_{t-1}} \cdot \bigl(\prod_s r_s\bigr)^{1/(2N)}$ with
    /// $\sum u_t^2 = N\exp(\ell)$, $\ell = \ln\frac{S}{N} + \frac1N\sum\ln r_{t-1}$; also returns $S = \sum e_t^2/r_{t-1}$.
    /// </summary>
    /// <remarks>
    /// The mean is profiled out: the prediction errors are linear in the data, $e(w - \mu) = e(w) - \mu\,e(\mathbf 1)$, so
    /// $S(\mu) = \sum_t (e_t(w) - \mu e_t(\mathbf 1))^2 / r_t$ is least for the generalised least-squares mean
    /// $\hat\mu = \sum_t e_t(w) e_t(\mathbf 1)/r_t \big/ \sum_t e_t(\mathbf 1)^2/r_t$, which is returned as <c>Mu</c>.
    /// </remarks>
    private static (Rational[] U, Rational SumU, Rational S, Rational Mu) ScaledInnovations(Rational[] w, Rational[] phi, Rational[] theta, int digits)
    {
        var (coefficients, r) = InnovationsCoefficients(w.Length, phi, theta, digits);
        var ew = PredictionErrors(w, coefficients, phi, theta.Length, digits);
        var e1 = PredictionErrors([.. Enumerable.Repeat(Rational.One, w.Length)], coefficients, phi, theta.Length, digits);
        Rational num = Rational.Zero, den = Rational.Zero;
        for (int t = 0; t < w.Length; t++)
        {
            num += ew[t] * e1[t] / r[t];
            den += e1[t] * e1[t] / r[t];
        }
        var mu = RationalMath.Round(num / den, digits);
        var e = new Rational[w.Length];
        for (int t = 0; t < w.Length; t++)
        {
            e[t] = ew[t] - mu * e1[t];
        }

        int n = w.Length;
        var product = Rational.One;
        var s = Rational.Zero;
        var u = new Rational[n];
        for (int t = 0; t < n; t++)
        {
            product = RationalMath.Round(product * r[t], digits);
            s += e[t] * e[t] / r[t];
            u[t] = RationalMath.Round(e[t] / RationalMath.Sqrt(r[t], digits), digits);
        }
        var factor = RationalMath.Exp(RationalMath.Ln(product, digits) / (2 * n), digits);
        var sum = Rational.Zero;
        for (int t = 0; t < n; t++)
        {
            u[t] = RationalMath.Round(u[t] * factor, digits);
            sum += u[t] * u[t];
        }
        return (u, sum, RationalMath.Round(s, digits), mu);
    }

    private static bool Admissible(Rational[] phi, Rational[] theta) => IsStationaryAR(phi) && IsInvertibleMA(theta);

    // phi_i -> phi_i c^i moves every root of 1 - sum phi_i z^i outwards by 1/c; repeat with c = 9/10 until admissible
    private static Rational[] ShrinkIntoRegion(Rational[] coefficients, bool ma)
    {
        var c = coefficients.ToArray();
        while (!(ma ? IsInvertibleMA(c) : IsStationaryAR(c)))
        {
            var power = Rational.One;
            for (int i = 0; i < c.Length; i++)
            {
                power *= new Rational(9, 10);
                c[i] *= power;
            }
        }
        return c;
    }

    private static (Rational[] Phi, Rational[] Theta, Rational S, Rational Mu, bool Converged) MaximiseExactLikelihood(
        Rational[] w, Rational[] phi, Rational[] theta, int digits, Rational tolerance, int maxIterations)
    {
        int p = phi.Length, q = theta.Length, k = p + q, n = w.Length;
        phi = ShrinkIntoRegion(phi, false);
        theta = ShrinkIntoRegion(theta, true);
        var (u, f, s, mu) = ScaledInnovations(w, phi, theta, digits);
        var h = new Rational(System.Numerics.BigInteger.One, System.Numerics.BigInteger.Pow(10, Math.Max(6, digits / 2 - 2)));   // forward-difference step
        var lambda = new Rational(1, 1000);
        for (int iteration = 1; iteration <= maxIterations; iteration++)
        {
            var jac = new Rational[k][];
            for (int c = 0; c < k; c++)
            {
                var ph = phi.ToArray();
                var th = theta.ToArray();
                if (c < p)
                {
                    ph[c] += h;
                }
                else
                {
                    th[c - p] += h;
                }

                var (uc, _, _, _) = ScaledInnovations(w, ph, th, digits);
                jac[c] = new Rational[n];
                for (int t = 0; t < n; t++)
                {
                    jac[c][t] = RationalMath.Round((uc[t] - u[t]) / h, digits);
                }
            }
            var m = new Rational[k, k];
            var g = new Rational[k];
            for (int i = 0; i < k; i++)
            {
                g[i] = Rational.Zero;
                for (int t = 0; t < n; t++)
                {
                    g[i] -= jac[i][t] * u[t];
                }

                for (int j = 0; j < k; j++)
                {
                    var sum = Rational.Zero;
                    for (int t = 0; t < n; t++)
                    {
                        sum += jac[i][t] * jac[j][t];
                    }

                    m[i, j] = sum;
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
                bool small = delta.All(v => Rational.Abs(v) < tolerance);
                var newPhi = phi.Select((v, i) => v + delta[i]).ToArray();
                var newTheta = theta.Select((v, j) => v + delta[p + j]).ToArray();
                if (Admissible(newPhi, newTheta))
                {
                    var (newU, newF, newS, newMu) = ScaledInnovations(w, newPhi, newTheta, digits);
                    if (newF <= f)
                    {
                        (phi, theta, u, f, s, mu) = (newPhi, newTheta, newU, newF, newS, newMu);
                        lambda /= 10;
                        if (Steps.IsRecording)
                        {
                            Steps.AddFormula($"Iteration {iteration}",
                                $@"N e^{{\ell}} = {StatSteps.Decimal(f, 10)},\quad \max|\delta| = {StatSteps.Decimal(delta.Max(Rational.Abs), 3)}",
                                "Levenberg-Marquardt step on the exact likelihood", approximate: true);
                        }

                        if (small)
                        {
                            return (phi, theta, s, mu, true);
                        }

                        break;
                    }
                }
                if (small)
                {
                    return (phi, theta, s, mu, true);
                }

                lambda *= 10;
                if (lambda > new Rational(1_000_000_000_000))
                {
                    return (phi, theta, s, mu, true);
                }
            }
        }
        return (phi, theta, s, mu, false);
    }
}
