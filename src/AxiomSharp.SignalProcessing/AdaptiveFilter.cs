using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The result of an adaptive run: final weights and, per sample, the filter output and the error $e = d - y$.</summary>
public sealed partial record AdaptiveResult(ImmutableArray<double> Weights, ImmutableArray<double> Output, ImmutableArray<double> Error);

/// <summary>The result of an exact adaptive run: final weights and, per sample, the filter output and the error $e = d - y$.</summary>
public sealed record ExactAdaptiveResult(Sequence Weights, Sequence Output, Sequence Error);

/// <summary>
/// The result of an exact lattice run: the reflection coefficients of the stages $1 \dots M-1$ and the regression coefficients of the
/// orders $0 \dots M-1$ after the last sample, and per sample the output and the a priori error $e = d - y$.
/// </summary>
public sealed record ExactLatticeResult(Sequence ForwardReflection, Sequence BackwardReflection, Sequence Regression, Sequence Output, Sequence Error);

/// <summary>
/// The result of a lattice run in <c>double</c>: the reflection coefficients of the stages $1 \dots M-1$ and the regression coefficients of
/// the orders $0 \dots M-1$ after the last sample, and per sample the output and the error $e = d - y$.
/// </summary>
public sealed partial record LatticeResult(ImmutableArray<double> ForwardReflection, ImmutableArray<double> BackwardReflection, ImmutableArray<double> Regression, ImmutableArray<double> Output, ImmutableArray<double> Error);

/// <summary>
/// Least-mean-squares (LMS), normalised LMS, block LMS, recursive least-squares, gradient lattice and least-squares lattice adaptive FIR filters, trained sample by sample on a desired signal:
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
        return new AdaptiveResult(ImmutableCollectionsMarshal.AsImmutableArray(w), ImmutableCollectionsMarshal.AsImmutableArray(y), ImmutableCollectionsMarshal.AsImmutableArray(e));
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

        var (forward, backward, regression, y, e) = LeastSquares<Rational>(input.Values, desired.Values, taps, lambda, Rational.Zero);
        return new ExactLatticeResult(Sequence.From(forward), Sequence.From(backward), Sequence.From(regression), Sequence.Of(y), Sequence.Of(e));
    }

    /// <summary>
    /// The least-squares lattice in <c>double</c>, the recursion of
    /// <see cref="LeastSquaresLattice(Sequence, Sequence, int, Rational?)"/>. A prediction-error energy below $10^{-12}$ times the input
    /// energy counts as 0.
    /// </summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or the work exceeds the limit.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 512, or a forgetting factor outside (0, 1].</exception>
    /// <exception cref="InvalidOperationException">An error became infinite or undefined.</exception>
    public static LatticeResult LeastSquaresLattice(ReadOnlySpan<double> input, ReadOnlySpan<double> desired, int taps, double forgetting = 1)
    {
        CheckArguments(input, desired, taps, 1);
        if (!(forgetting > 0 && forgetting <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(forgetting), forgetting, "The forgetting factor must be in (0, 1].");
        }

        var (forward, backward, regression, y, e) = LeastSquares(input, desired, taps, forgetting, 1e-12);
        if (e.Any(v => !double.IsFinite(v)))
        {
            throw new InvalidOperationException("The lattice recursion produced an infinite or undefined error.");
        }

        return new LatticeResult(ImmutableCollectionsMarshal.AsImmutableArray(forward), ImmutableCollectionsMarshal.AsImmutableArray(backward), ImmutableCollectionsMarshal.AsImmutableArray(regression), ImmutableCollectionsMarshal.AsImmutableArray(y), ImmutableCollectionsMarshal.AsImmutableArray(e));
    }

    /// <summary>
    /// The gradient adaptive lattice: every stage $m$ has one reflection coefficient $k_m$ for both prediction errors,
    /// $f_m = f_{m-1} - k_m b_{m-1}[n-1]$ and $b_m = b_{m-1}[n-1] - k_m f_{m-1}$ with $f_0 = b_0 = x[n]$, adapted by a gradient step
    /// $k_m \leftarrow k_m + \mu\,(f_m b_{m-1}[n-1] + b_m f_{m-1})$. The output is $y = \sum_{m=0}^{M-1} g_m b_m$ with
    /// $g_m \leftarrow g_m + \mu\,e\,b_m$. All coefficients start at 0; with one tap this is <see cref="Lms(Sequence, Sequence, int, Rational)"/>.
    /// </summary>
    /// <remarks>
    /// The step size is not normalised by the signal power, so it has to be small against $1/\sigma_x^2$. Without
    /// <paramref name="digits"/> every value is exact and its length grows like a power of the sample index (short runs only). With
    /// <paramref name="digits"/> the coefficients $k_m$ and $g_m$ are rounded to that many decimals after every update, which bounds
    /// the length of all values; the recursion on the rounded coefficients stays exact.
    /// </remarks>
    /// <example><code>AdaptiveFilter.GradientLattice(Sequence.Of(1, 1), Sequence.Of(1, 1), 2, new Rational(1, 2)).Error   // (1, 1/2)</code></example>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or are too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to <see cref="MaxRlsTaps"/>, a step size outside (0, 2) or fewer than 1 digit.</exception>
    /// <exception cref="InvalidOperationException">A coefficient grew beyond 65536 bits: pass <paramref name="digits"/> or reduce the step.</exception>
    public static ExactLatticeResult GradientLattice(Sequence input, Sequence desired, int taps, Rational stepSize, int? digits = null)
    {
        CheckExact(input, desired, taps, stepSize, taps);
        if (taps > MaxRlsTaps)
        {
            throw new ArgumentOutOfRangeException(nameof(taps), taps, $"The number of taps must be between 1 and {MaxRlsTaps}.");
        }

        if (digits is < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), digits, "At least one digit is required.");
        }

        Func<Rational, Rational> keep = digits is int places
            ? v => RationalMath.Round(v, places)
            : v => v.Numerator.GetBitLength() + v.Denominator.GetBitLength() <= 1 << 16
                ? v
                : throw new InvalidOperationException("The exact coefficients grew beyond 65536 bits; pass digits or reduce the step size.");
        var (reflection, regression, y, e) = Gradient<Rational>(input.Values, desired.Values, taps, stepSize, keep);
        var k = Sequence.From(reflection);
        return new ExactLatticeResult(k, k, Sequence.From(regression), Sequence.Of(y), Sequence.Of(e));
    }

    /// <summary>
    /// The gradient adaptive lattice in <c>double</c>, the recursion of
    /// <see cref="GradientLattice(Sequence, Sequence, int, Rational, int?)"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or the work exceeds the limit.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 512 or a step size outside (0, 2).</exception>
    /// <exception cref="InvalidOperationException">The iteration diverged (the error became infinite or undefined).</exception>
    public static LatticeResult GradientLattice(ReadOnlySpan<double> input, ReadOnlySpan<double> desired, int taps, double stepSize)
    {
        CheckArguments(input, desired, taps, stepSize);
        var (reflection, regression, y, e) = Gradient(input, desired, taps, stepSize, v => v);
        if (e.Any(v => !double.IsFinite(v)) || regression.Any(v => !double.IsFinite(v)))
        {
            throw new InvalidOperationException("The iteration diverged; reduce the step size.");
        }

        return new LatticeResult(ImmutableCollectionsMarshal.AsImmutableArray(reflection), [.. reflection], ImmutableCollectionsMarshal.AsImmutableArray(regression), ImmutableCollectionsMarshal.AsImmutableArray(y), ImmutableCollectionsMarshal.AsImmutableArray(e));
    }

    private static (T[] Reflection, T[] Regression, T[] Output, T[] Error) Gradient<T>(
        ReadOnlySpan<T> input, ReadOnlySpan<T> desired, int taps, T mu, Func<T, T> keep)
        where T : struct, System.Numerics.INumber<T>
    {
        var k = Enumerable.Repeat(T.Zero, taps - 1).ToArray();
        var g = Enumerable.Repeat(T.Zero, taps).ToArray();
        var b = Enumerable.Repeat(T.Zero, taps).ToArray();
        var old = Enumerable.Repeat(T.Zero, taps).ToArray();
        var y = new T[input.Length];
        var e = new T[input.Length];
        for (int n = 0; n < input.Length; n++)
        {
            var f = input[n];
            b[0] = f;
            for (int m = 1; m < taps; m++)
            {
                var previous = old[m - 1];
                var next = f - k[m - 1] * previous;
                b[m] = previous - k[m - 1] * f;
                k[m - 1] = keep(k[m - 1] + mu * (next * previous + b[m] * f));
                f = next;
            }

            var output = T.Zero;
            for (int m = 0; m < taps; m++)
            {
                output += g[m] * b[m];
            }

            y[n] = output;
            e[n] = desired[n] - output;
            var step = mu * e[n];
            for (int m = 0; m < taps; m++)
            {
                g[m] = keep(g[m] + step * b[m]);
            }

            (old, b) = (b, old);
        }

        return (k, g, y, e);
    }

    // the least-squares lattice recursion; a quotient whose denominator is at most tolerance times the input energy counts as 0
    private static (T[] Forward, T[] Backward, T[] Regression, T[] Output, T[] Error) LeastSquares<T>(
        ReadOnlySpan<T> input, ReadOnlySpan<T> desired, int taps, T lambda, T tolerance)
        where T : struct, System.Numerics.INumber<T>
    {
        static T[] Zeros(int count) => Enumerable.Repeat(T.Zero, count).ToArray();
        var floor = T.Zero;
        T Ratio(T a, T b) => T.Abs(b) <= floor ? T.Zero : a / b;

        // index m = order; "old" holds the values of the previous sample, "older" the backward energy of the one before
        var delta = Zeros(taps);
        var rho = Zeros(taps);
        var oldF = Zeros(taps);
        var oldB = Zeros(taps);
        var older = Zeros(taps);
        var oldEb = Zeros(taps);
        var oldGamma = Zeros(taps);
        var y = new T[input.Length];
        var e = new T[input.Length];
        for (int n = 0; n < input.Length; n++)
        {
            var f = new T[taps];
            var b = new T[taps];
            var eb = new T[taps];
            var gamma = new T[taps];
            var ef = input[n];
            eb[0] = ef;
            f[0] = b[0] = lambda * oldF[0] + ef * ef;
            gamma[0] = T.One;
            floor = tolerance * f[0];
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

        return (
            [.. Enumerable.Range(1, taps - 1).Select(m => Ratio(delta[m], older[m - 1]))],
            [.. Enumerable.Range(1, taps - 1).Select(m => Ratio(delta[m], oldF[m - 1]))],
            [.. Enumerable.Range(0, taps).Select(m => Ratio(rho[m], oldB[m]))],
            y,
            e);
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

    /// <summary>The largest block length of the block filters.</summary>
    public const int MaxBlockSize = 1 << 16;

    // bound on samples times taps of the block filter with digits
    private const long MaxRoundedWork = 1L << 20;

    // bound on the guard digits of the block filter with digits
    private const int MaxGuardDigits = 2000;

    /// <summary>
    /// The block LMS filter: the weights are fixed over a block of $L$ samples and then updated once with the sum of the gradients,
    /// $w \leftarrow w + \mu \sum_{n \in \text{block}} e[n]\,u[n]$. With $L = 1$ this is <see cref="Lms(Sequence, Sequence, int, Rational)"/>;
    /// a shorter last block updates with the samples it has.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The outputs of a block and the gradient are two linear convolutions of a segment of $M-1$ old and $L$ new input samples
    /// (overlap-save), the form that is computed with FFTs in the frequency domain (constrained frequency-domain LMS). Over the rationals the
    /// convolutions are formed directly, so every value equals that of the sample-by-sample definition above.
    /// </para>
    /// <para>
    /// With <paramref name="digits"/> the weights are rounded after every block and longer signals are accepted. Every returned weight, output
    /// and error is within $10^{-\text{digits}}$ of the exact value. The working precision follows from a bound on the propagated rounding
    /// error: with $R_k = \sum u[n]u[n]^T$ over block $k$, a weight error is multiplied by at most
    /// $\lVert I - \mu R_k \rVert_2 \le \max(1, \mu\,\mathrm{tr}\,R_k - 1)$. The bound grows slowly while
    /// $\mu\,\mathrm{tr}\,R_k \le 2$ and geometrically beyond that.
    /// </para>
    /// </remarks>
    /// <example><code>AdaptiveFilter.BlockLms(Sequence.Of(1, 1), Sequence.Of(1, 1), 1, 2, new Rational(1, 4)).Weights   // (1/2)</code></example>
    /// <exception cref="ArgumentException">The signals differ in length, are empty or too long, or the error bound needs too many digits.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 512, a block length outside 1 to <see cref="MaxBlockSize"/>, a step size outside (0, 2) or digits out of range.</exception>
    public static ExactAdaptiveResult BlockLms(Sequence input, Sequence desired, int taps, int blockSize, Rational stepSize, int? digits = null)
    {
        CheckBlockSize(blockSize);
        if (digits is int requested)
        {
            Precise.CheckDigits(requested);
            CheckExact(input, desired, taps, stepSize, taps, Sequence.MaxLength, MaxRoundedWork);
        }
        else
        {
            CheckExact(input, desired, taps, stepSize, taps);
        }

        var x = input.Values;
        int places = digits is int wanted ? wanted + GuardDigits(x, taps, blockSize, stepSize) + 1 : 0;
        var w = new Rational[taps];
        var y = new Rational[input.Length];
        var e = new Rational[input.Length];
        for (int start = 0; start < input.Length; start += blockSize)
        {
            int length = Math.Min(blockSize, input.Length - start);
            var segment = new Rational[taps - 1 + length];
            for (int i = 0; i < segment.Length; i++)
            {
                int n = start - (taps - 1) + i;
                segment[i] = n < 0 ? Rational.Zero : x[n];
            }

            var filtered = Sequence.Of(segment).Convolve(Sequence.Of(w));
            var errors = new Rational[length];
            for (int j = 0; j < length; j++)
            {
                var output = filtered[taps - 1 + j];
                errors[j] = desired[start + j] - output;
                y[start + j] = digits is int d ? RationalMath.Round(output, d) : output;
                e[start + j] = digits is int f ? RationalMath.Round(errors[j], f) : errors[j];
            }

            // gradient[i] = sum_j errors[j] x[start + j - i]: index length - 1 + i of the reversed segment convolved with the errors
            Array.Reverse(segment);
            var gradient = Sequence.Of(segment).Convolve(Sequence.Of(errors));
            for (int i = 0; i < taps; i++)
            {
                var next = w[i] + stepSize * gradient[length - 1 + i];
                w[i] = digits is null ? next : RationalMath.Round(next, places);
            }
        }

        if (digits is int last)
        {
            for (int i = 0; i < taps; i++)
            {
                w[i] = RationalMath.Round(w[i], last);
            }
        }

        return new ExactAdaptiveResult(Sequence.Of(w), Sequence.Of(y), Sequence.Of(e));
    }

    /// <summary>
    /// The block LMS filter of <see cref="BlockLms(Sequence, Sequence, int, int, Rational, int?)"/> in <c>double</c>, computed in the
    /// frequency domain (overlap-save with FFTs of the next power of two of at least $M + L - 1$ points).
    /// </summary>
    /// <exception cref="ArgumentException">The signals differ in length, are empty, or the work exceeds the limit.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 512, a block length outside 1 to <see cref="MaxBlockSize"/>, or a step size outside (0, 2).</exception>
    /// <exception cref="InvalidOperationException">The iteration diverged (the error became infinite or undefined).</exception>
    public static AdaptiveResult BlockLms(ReadOnlySpan<double> input, ReadOnlySpan<double> desired, int taps, int blockSize, double stepSize)
    {
        CheckArguments(input, desired, taps, stepSize);
        CheckBlockSize(blockSize);
        int block = Math.Min(blockSize, input.Length);
        int size = (int)BitOperations.RoundUpToPowerOf2((uint)(taps + block - 1));
        var w = new double[taps];
        var y = new double[input.Length];
        var e = new double[input.Length];
        var segment = new Complex[size];
        var other = new Complex[size];
        for (int start = 0; start < input.Length; start += block)
        {
            int length = Math.Min(block, input.Length - start);
            Array.Clear(segment);
            for (int i = 0; i < taps - 1 + length; i++)
            {
                int n = start - (taps - 1) + i;
                segment[i] = n < 0 ? 0 : input[n];
            }

            var spectrum = Fft.Transform(segment);
            Array.Clear(other);
            for (int i = 0; i < taps; i++)
            {
                other[i] = w[i];
            }

            var weights = Fft.Transform(other);
            for (int k = 0; k < size; k++)
            {
                weights[k] *= spectrum[k];
            }

            // the first taps - 1 samples of the cyclic convolution are wrapped around and are discarded
            var filtered = Fft.Inverse(weights);
            Array.Clear(other);
            for (int j = 0; j < length; j++)
            {
                y[start + j] = filtered[taps - 1 + j].Real;
                e[start + j] = desired[start + j] - y[start + j];
                if (!double.IsFinite(e[start + j]))
                {
                    throw new InvalidOperationException($"The adaptive iteration diverged at sample {start + j}; reduce the step size.");
                }

                other[taps - 1 + j] = e[start + j];
            }

            // cross-correlation of the errors with the segment: the first taps lags are free of wrap-around
            var correlation = Fft.Transform(other);
            for (int k = 0; k < size; k++)
            {
                correlation[k] *= Complex.Conjugate(spectrum[k]);
            }

            var gradient = Fft.Inverse(correlation);
            for (int i = 0; i < taps; i++)
            {
                w[i] += stepSize * gradient[i].Real;
            }
        }

        return new AdaptiveResult(ImmutableCollectionsMarshal.AsImmutableArray(w), ImmutableCollectionsMarshal.AsImmutableArray(y), ImmutableCollectionsMarshal.AsImmutableArray(e));
    }

    private static void CheckBlockSize(int blockSize)
    {
        if (blockSize < 1 || blockSize > MaxBlockSize)
        {
            throw new ArgumentOutOfRangeException(nameof(blockSize), blockSize, $"The block length must be between 1 and {MaxBlockSize}.");
        }
    }

    // decimal digits of (bound of the weight error in units of the last place) times (bound of the regressor norm)
    private static int GuardDigits(ReadOnlySpan<Rational> x, int taps, int blockSize, Rational mu)
    {
        var limit = BigInteger.Pow(10, MaxGuardDigits);
        BigInteger bound = 0, rounding = 1;
        while (rounding * rounding < taps)
        {
            rounding++;
        }

        Rational energy = 0, trace = 0, largest = 0;
        for (int n = 0; n < x.Length; n++)
        {
            energy += x[n] * x[n] - (n >= taps ? x[n - taps] * x[n - taps] : Rational.Zero);
            trace += energy;
            largest = energy > largest ? energy : largest;
            if ((n + 1) % blockSize == 0 || n == x.Length - 1)
            {
                var growth = mu * trace > 2 ? mu * trace - 1 : Rational.One;
                bound = (bound * growth.Numerator + growth.Denominator - 1) / growth.Denominator + rounding;
                trace = 0;
                if (bound >= limit)
                {
                    throw new ArgumentException($"The error bound needs more than {MaxGuardDigits} guard digits; reduce the step size or shorten the signal.", nameof(x));
                }
            }
        }

        // an integer upper bound of the largest regressor norm
        var norm = (BigInteger.One << (int)(((largest.Numerator / largest.Denominator + 1).GetBitLength() + 1) / 2)) + 1;
        return (bound * norm).ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
    }

    private static void CheckExact(
        Sequence input, Sequence desired, int taps, Rational stepSize, long costPerSample, int maxSamples = MaxExactSamples, long maxWork = MaxExactWork)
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

        if (input.Length > maxSamples || input.Length * costPerSample > maxWork)
        {
            throw new ArgumentException($"The exact filters are limited to {maxSamples} samples and {maxWork} weight updates; use the double overloads.", nameof(input));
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
        return new AdaptiveResult(ImmutableCollectionsMarshal.AsImmutableArray(w), ImmutableCollectionsMarshal.AsImmutableArray(y), ImmutableCollectionsMarshal.AsImmutableArray(e));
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
