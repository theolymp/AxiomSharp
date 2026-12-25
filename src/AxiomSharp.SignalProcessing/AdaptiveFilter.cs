using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The result of an adaptive run: final weights and, per sample, the filter output and the error $e = d - y$.</summary>
public sealed record AdaptiveResult(double[] Weights, double[] Output, double[] Error);

/// <summary>The result of an exact adaptive run: final weights and, per sample, the filter output and the error $e = d - y$.</summary>
public sealed record ExactAdaptiveResult(Sequence Weights, Sequence Output, Sequence Error);

/// <summary>
/// The result of an exact lattice run: the reflection coefficients of the stages $1 \dots M-1$ and the regression coefficients of the
/// orders $0 \dots M-1$ after the last sample, and per sample the output and the a priori error $e = d - y$.
/// </summary>
public sealed record ExactLatticeResult(Sequence ForwardReflection, Sequence BackwardReflection, Sequence Regression, Sequence Output, Sequence Error);

/// <summary>
/// Least-mean-squares (LMS), normalised LMS, recursive least-squares and (exact only) least-squares lattice adaptive FIR filters, trained sample by sample on a desired signal:
/// exact over the rationals with <see cref="Sequence"/> inputs, floating point with <c>double</c> inputs.
/// </summary>
/// <remarks>
/// With regressor $u[n] = (x[n], x[n-1], \dots, x[n-M+1])$ (zeros before the start), output $y[n] = w^T u[n]$ and error $e[n] = d[n] - y[n]$:
/// LMS updates $w \leftarrow w + \mu\,e[n]\,u[n]$; NLMS updates $w \leftarrow w + \mu\,e[n]\,u[n] / (\varepsilon + \lVert u[n]\rVert^2)$.
/// For a single tap and a regressor with $u^2 = 1$ the LMS error contracts as $e \to (1 - \mu)e$ per step, and NLMS with $\varepsilon = 0$ is the same
/// recursion. Convergence needs a small step: LMS is stable for $0 &lt; \mu &lt; 2/(M\,\sigma_x^2)$, NLMS for $0 &lt; \mu &lt; 2$.
/// </remarks>
public static class AdaptiveFilter
{
    /// <summary>The largest number of taps accepted.</summary>
    public const int MaxTaps = 512;

    // bound on samples times taps (work per call)
    private const long MaxWork = 1L << 24;

    /// <summary>The least-mean-squares filter with step size $\mu \in (0, 2)$.</summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or the work exceeds the limit.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 512 or a step size outside (0, 2).</exception>
    /// <exception cref="InvalidOperationException">The iteration diverged (the error became infinite or undefined); a step above the stability bound does this.</exception>
    public static AdaptiveResult Lms(ReadOnlySpan<double> input, ReadOnlySpan<double> desired, int taps, double stepSize)
    {
        CheckArguments(input, desired, taps, stepSize);
        return Run(input, desired, taps, stepSize, normalised: false, regularization: 0);
    }

    /// <summary>
    /// The normalised LMS filter with step size $\mu \in (0, 2)$ and regularisation $\varepsilon \ge 0$ added to the regressor energy.
    /// </summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or the work exceeds the limit.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 512, a step size outside (0, 2), or a negative regularisation.</exception>
    /// <exception cref="InvalidOperationException">The iteration diverged (the error became infinite or undefined); a step above the stability bound does this.</exception>
    public static AdaptiveResult Nlms(ReadOnlySpan<double> input, ReadOnlySpan<double> desired, int taps, double stepSize, double regularization = 1e-12)
    {
        CheckArguments(input, desired, taps, stepSize);
        if (!(regularization >= 0 && double.IsFinite(regularization)))
        {
            throw new ArgumentOutOfRangeException(nameof(regularization), regularization, "The regularisation must be finite and not negative.");
        }

        return Run(input, desired, taps, stepSize, normalised: true, regularization);
    }

    /// <summary>The largest number of taps of <see cref="Rls(ReadOnlySpan{double}, ReadOnlySpan{double}, int, double, double)"/> (the cost per sample is quadratic in the taps).</summary>
    public const int MaxRlsTaps = 64;

    /// <summary>
    /// Recursive least squares: the exact least-squares solution of the weighted problem $\sum_n \lambda^{N-n} e[n]^2$, updated per sample.
    /// With $P_0 = I/\delta$, the gain is $k = P u/(\lambda + u^{\mathsf T} P u)$, the error $e = d - w^{\mathsf T} u$ with the old weights,
    /// $w \leftarrow w + k\,e$ and $P \leftarrow (P - k\,(Pu)^{\mathsf T})/\lambda$. The forgetting factor $\lambda \in (0, 1]$ weights recent samples;
    /// $\delta > 0$ regularises the start.
    /// </summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or the work exceeds the limit.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to <see cref="MaxRlsTaps"/>, a forgetting factor outside (0, 1], or a non-positive regularisation.</exception>
    /// <exception cref="InvalidOperationException">The iteration diverged (the error became infinite or undefined).</exception>
    public static AdaptiveResult Rls(ReadOnlySpan<double> input, ReadOnlySpan<double> desired, int taps, double forgetting = 1.0, double delta = 1.0)
    {
        if (input.Length != desired.Length)
        {
            throw new ArgumentException("The input and the desired signal must have the same length.", nameof(desired));
        }

        if (input.Length == 0)
        {
            throw new ArgumentException("The signals must not be empty.", nameof(input));
        }

        if (taps < 1 || taps > MaxRlsTaps)
        {
            throw new ArgumentOutOfRangeException(nameof(taps), taps, $"The number of taps must be between 1 and {MaxRlsTaps}.");
        }

        if (!(forgetting > 0 && forgetting <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(forgetting), forgetting, "The forgetting factor must be in (0, 1].");
        }

        if (!(delta > 0 && double.IsFinite(delta)))
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "The regularisation must be finite and positive.");
        }

        if ((long)input.Length * taps * taps > MaxWork)
        {
            throw new ArgumentException($"The work (samples times taps squared) is limited to {MaxWork}.", nameof(input));
        }

        var w = new double[taps];
        var u = new double[taps];
        var pu = new double[taps];
        var p = new double[taps, taps];
        for (int i = 0; i < taps; i++)
        {
            p[i, i] = 1 / delta;
        }

        var y = new double[input.Length];
        var e = new double[input.Length];
        for (int n = 0; n < input.Length; n++)
        {
            Array.Copy(u, 0, u, 1, taps - 1);
            u[0] = input[n];
            double output = 0, quadratic = 0;
            for (int i = 0; i < taps; i++)
            {
                double sum = 0;
                for (int j = 0; j < taps; j++)
                {
                    sum += p[i, j] * u[j];
                }

                pu[i] = sum;
                output += w[i] * u[i];
                quadratic += u[i] * sum;
            }
            double error = desired[n] - output;
            if (!double.IsFinite(error))
            {
                throw new InvalidOperationException($"The adaptive iteration diverged at sample {n}.");
            }

            y[n] = output;
            e[n] = error;
            double denominator = forgetting + quadratic;
            for (int i = 0; i < taps; i++)
            {
                double gain = pu[i] / denominator;
                w[i] += gain * error;
                for (int j = 0; j < taps; j++)
                {
                    p[i, j] = (p[i, j] - gain * pu[j]) / forgetting;
                }
            }
        }
        return new AdaptiveResult(w, y, e);
    }

    /// <summary>The longest signal of the exact filters (the digit count grows with every sample).</summary>
    public const int MaxExactSamples = 1024;

    private const long MaxExactWork = 1L << 14;

    /// <summary>The exact least-mean-squares filter: every weight, output and error is the rational value of the recursion.</summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or are too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 512 or a step size outside (0, 2).</exception>
    public static ExactAdaptiveResult Lms(Sequence input, Sequence desired, int taps, Rational stepSize)
    {
        CheckExact(input, desired, taps, stepSize, taps);
        return RunExact(input, desired, taps, stepSize, normalised: false, default);
    }

    /// <summary>
    /// The exact normalised LMS filter; the regularisation defaults to 0, and a sample with zero regressor energy and zero
    /// regularisation leaves the weights unchanged.
    /// </summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or are too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 512, a step size outside (0, 2), or a negative regularisation.</exception>
    public static ExactAdaptiveResult Nlms(Sequence input, Sequence desired, int taps, Rational stepSize, Rational regularization = default)
    {
        CheckExact(input, desired, taps, stepSize, taps);
        if (regularization.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(regularization), regularization, "The regularisation must not be negative.");
        }

        return RunExact(input, desired, taps, stepSize, normalised: true, regularization);
    }

    /// <summary>Exact recursive least squares (see <see cref="Rls(ReadOnlySpan{double}, ReadOnlySpan{double}, int, double, double)"/>); $\lambda$ and $\delta$ default to 1.</summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or are too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to <see cref="MaxRlsTaps"/>, a forgetting factor outside (0, 1], or a non-positive regularisation.</exception>
    public static ExactAdaptiveResult Rls(Sequence input, Sequence desired, int taps, Rational? forgetting = null, Rational? delta = null)
    {
        Rational lambda = forgetting ?? Rational.One, d0 = delta ?? Rational.One;
        CheckExact(input, desired, taps, Rational.One, (long)taps * taps);
        if (taps > MaxRlsTaps)
        {
            throw new ArgumentOutOfRangeException(nameof(taps), taps, $"The number of taps must be between 1 and {MaxRlsTaps}.");
        }

        if (!(lambda.IsPositive && lambda <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(forgetting), lambda, "The forgetting factor must be in (0, 1].");
        }

        if (!d0.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), d0, "The regularisation must be positive.");
        }

        var w = new Rational[taps];
        var u = new Rational[taps];
        var pu = new Rational[taps];
        var p = new Rational[taps, taps];
        for (int i = 0; i < taps; i++)
        {
            p[i, i] = 1 / d0;
        }

        var y = new Rational[input.Length];
        var e = new Rational[input.Length];
        for (int n = 0; n < input.Length; n++)
        {
            Array.Copy(u, 0, u, 1, taps - 1);
            u[0] = input[n];
            Rational output = 0, quadratic = 0;
            for (int i = 0; i < taps; i++)
            {
                Rational sum = 0;
                for (int j = 0; j < taps; j++)
                {
                    sum += p[i, j] * u[j];
                }

                pu[i] = sum;
                output += w[i] * u[i];
                quadratic += u[i] * sum;
            }

            var error = desired[n] - output;
            y[n] = output;
            e[n] = error;
            var denominator = lambda + quadratic;
            for (int i = 0; i < taps; i++)
            {
                var gain = pu[i] / denominator;
                w[i] += gain * error;
                for (int j = 0; j < taps; j++)
                {
                    p[i, j] = (p[i, j] - gain * pu[j]) / lambda;
                }
            }
        }

        return new ExactAdaptiveResult(Sequence.Of(w), Sequence.Of(y), Sequence.Of(e));
    }

    /// <summary>
    /// The least-squares lattice: the exact solution of $\min_w \sum_{i \le n} \lambda^{n-i} (d[i] - w^{\mathsf T}u[i])^2$ for every $n$,
    /// computed stage by stage in $O(M)$ operations per sample. The error is the a priori one, $e[n] = d[n] - w_{n-1}^{\mathsf T}u[n]$.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Stage $m$ forms the forward and backward prediction errors $f_m = f_{m-1} - \kappa^f_m b_{m-1}[n-1]$ and
    /// $b_m = b_{m-1}[n-1] - \kappa^b_m f_{m-1}$ with $\kappa^f_m = \Delta_m / B_{m-1}$ and $\kappa^b_m = \Delta_m / F_{m-1}$, where
    /// $\Delta_m$ is the weighted cross-correlation of the two errors and $F$, $B$ are their weighted energies. The errors of the desired
    /// signal are removed one backward error at a time, $e_{m+1} = e_m - (\rho_m / B_m)\,b_m$, and the conversion factor $\gamma_m$ turns
    /// a priori into a posteriori errors. The last regression coefficient $\rho_{M-1}/B_{M-1}$ is the last weight $w_{M-1}$.
    /// </para>
    /// <para>
    /// There is no regularisation (unlike <see cref="Rls(Sequence, Sequence, int, Rational?, Rational?)"/>): the input is zero before the
    /// start and a quotient with denominator 0 counts as 0. While the input does not determine all $M$ weights, the higher orders
    /// contribute nothing.
    /// </para>
    /// </remarks>
    /// <example><code>AdaptiveFilter.LeastSquaresLattice(Sequence.Of(1, 1, 1), Sequence.Of(1, 1, 1), 1).Error   // (1, 0, 0)</code></example>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or are too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to <see cref="MaxRlsTaps"/>, or a forgetting factor outside (0, 1].</exception>
    public static ExactLatticeResult LeastSquaresLattice(Sequence input, Sequence desired, int taps, Rational? forgetting = null)
    {
        Rational lambda = forgetting ?? Rational.One;
        CheckExact(input, desired, taps, Rational.One, taps);
        if (taps > MaxRlsTaps)
        {
            throw new ArgumentOutOfRangeException(nameof(taps), taps, $"The number of taps must be between 1 and {MaxRlsTaps}.");
        }

        if (!(lambda.IsPositive && lambda <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(forgetting), lambda, "The forgetting factor must be in (0, 1].");
        }

        static Rational Ratio(Rational a, Rational b) => b.IsZero ? Rational.Zero : a / b;

        // index m = order; "old" holds the values of the previous sample, "older" the backward energy of the one before
        var delta = new Rational[taps];
        var rho = new Rational[taps];
        var oldF = new Rational[taps];
        var oldB = new Rational[taps];
        var older = new Rational[taps];
        var oldEb = new Rational[taps];
        var oldGamma = new Rational[taps];
        var y = new Rational[input.Length];
        var e = new Rational[input.Length];
        for (int n = 0; n < input.Length; n++)
        {
            var f = new Rational[taps];
            var b = new Rational[taps];
            var eb = new Rational[taps];
            var gamma = new Rational[taps];
            var ef = input[n];
            eb[0] = ef;
            f[0] = b[0] = lambda * oldF[0] + ef * ef;
            gamma[0] = Rational.One;
            for (int m = 1; m < taps; m++)
            {
                var forward = ef - Ratio(delta[m], older[m - 1]) * oldEb[m - 1];
                eb[m] = oldEb[m - 1] - Ratio(delta[m], oldF[m - 1]) * ef;
                delta[m] = lambda * delta[m] + oldGamma[m - 1] * ef * oldEb[m - 1];
                var square = delta[m] * delta[m];
                f[m] = f[m - 1] - Ratio(square, oldB[m - 1]);
                b[m] = oldB[m - 1] - Ratio(square, f[m - 1]);
                var post = gamma[m - 1] * eb[m - 1];
                gamma[m] = gamma[m - 1] - Ratio(post * post, b[m - 1]);
                ef = forward;
            }

            var error = desired[n];
            for (int m = 0; m < taps; m++)
            {
                var next = error - Ratio(rho[m], oldB[m]) * eb[m];
                rho[m] = lambda * rho[m] + gamma[m] * eb[m] * error;
                error = next;
            }

            e[n] = error;
            y[n] = desired[n] - error;
            older = oldB;
            oldF = f;
            oldB = b;
            oldEb = eb;
            oldGamma = gamma;
        }

        return new ExactLatticeResult(
            Sequence.From(Enumerable.Range(1, taps - 1).Select(m => Ratio(delta[m], older[m - 1])).ToArray()),
            Sequence.From(Enumerable.Range(1, taps - 1).Select(m => Ratio(delta[m], oldF[m - 1])).ToArray()),
            Sequence.From(Enumerable.Range(0, taps).Select(m => Ratio(rho[m], oldB[m])).ToArray()),
            Sequence.Of(y),
            Sequence.Of(e));
    }

    private static ExactAdaptiveResult RunExact(Sequence x, Sequence d, int taps, Rational mu, bool normalised, Rational regularization)
    {
        var w = new Rational[taps];
        var u = new Rational[taps];
        var y = new Rational[x.Length];
        var e = new Rational[x.Length];
        for (int n = 0; n < x.Length; n++)
        {
            Array.Copy(u, 0, u, 1, taps - 1);
            u[0] = x[n];
            Rational output = 0, energy = 0;
            for (int i = 0; i < taps; i++)
            {
                output += w[i] * u[i];
                energy += u[i] * u[i];
            }

            var error = d[n] - output;
            y[n] = output;
            e[n] = error;
            if (normalised && (regularization + energy).IsZero)
            {
                continue;
            }

            var gain = normalised ? mu / (regularization + energy) : mu;
            var step = gain * error;
            for (int i = 0; i < taps; i++)
            {
                w[i] += step * u[i];
            }
        }

        return new ExactAdaptiveResult(Sequence.Of(w), Sequence.Of(y), Sequence.Of(e));
    }

    private static void CheckExact(Sequence input, Sequence desired, int taps, Rational stepSize, long costPerSample)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(desired);
        if (input.Length != desired.Length)
        {
            throw new ArgumentException("The input and the desired signal must have the same length.", nameof(desired));
        }

        if (input.Length == 0)
        {
            throw new ArgumentException("The signals must not be empty.", nameof(input));
        }

        if (taps < 1 || taps > MaxTaps)
        {
            throw new ArgumentOutOfRangeException(nameof(taps), taps, $"The number of taps must be between 1 and {MaxTaps}.");
        }

        if (!(stepSize.IsPositive && stepSize < 2))
        {
            throw new ArgumentOutOfRangeException(nameof(stepSize), stepSize, "The step size must be in (0, 2).");
        }

        if (input.Length > MaxExactSamples || input.Length * costPerSample > MaxExactWork)
        {
            throw new ArgumentException($"The exact filters are limited to {MaxExactSamples} samples and {MaxExactWork} weight updates; use the double overloads.", nameof(input));
        }
    }

    private static AdaptiveResult Run(ReadOnlySpan<double> x, ReadOnlySpan<double> d, int taps, double mu, bool normalised, double regularization)
    {
        var w = new double[taps];
        var u = new double[taps];
        var y = new double[x.Length];
        var e = new double[x.Length];
        for (int n = 0; n < x.Length; n++)
        {
            // shift the delay line: u[i] = x[n - i]
            Array.Copy(u, 0, u, 1, taps - 1);
            u[0] = x[n];
            double output = 0, energy = 0;
            for (int i = 0; i < taps; i++)
            {
                output += w[i] * u[i];
                energy += u[i] * u[i];
            }
            double error = d[n] - output;
            if (!double.IsFinite(error))
            {
                throw new InvalidOperationException($"The adaptive iteration diverged at sample {n}; reduce the step size.");
            }

            y[n] = output;
            e[n] = error;
            double gain = normalised ? mu / (regularization + energy) : mu;
            for (int i = 0; i < taps; i++)
            {
                w[i] += gain * error * u[i];
            }
        }
        return new AdaptiveResult(w, y, e);
    }

    private static void CheckArguments(ReadOnlySpan<double> input, ReadOnlySpan<double> desired, int taps, double stepSize)
    {
        if (input.Length != desired.Length)
        {
            throw new ArgumentException("The input and the desired signal must have the same length.", nameof(desired));
        }

        if (input.Length == 0)
        {
            throw new ArgumentException("The signals must not be empty.", nameof(input));
        }

        if (taps < 1 || taps > MaxTaps)
        {
            throw new ArgumentOutOfRangeException(nameof(taps), taps, $"The number of taps must be between 1 and {MaxTaps}.");
        }

        if (!(stepSize > 0 && stepSize < 2))
        {
            throw new ArgumentOutOfRangeException(nameof(stepSize), stepSize, "The step size must be in (0, 2).");
        }

        if ((long)input.Length * taps > MaxWork)
        {
            throw new ArgumentException($"The signal length times the number of taps is limited to {MaxWork}.", nameof(input));
        }
    }
}
