using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Numerical integration result with error estimation
/// </summary>
public class CalculusIntegrationResult
{
    /// <summary>Approximate value of the integral.</summary>
    public Rational Value { get; set; }
    /// <summary>Always true: a quadrature rule approximates the integral, <see cref="Value"/> is not a proved value.</summary>
    public bool IsApproximate => true;
    /// <summary>Estimated error, if available.</summary>
    public Rational? ErrorEstimate { get; set; }
    /// <summary>Number of integrand evaluations.</summary>
    public int Evaluations { get; set; }
    /// <summary>Name of the quadrature rule used.</summary>
    public QuadratureMethod Method { get; set; }

    /// <summary>The rule with its parameters as readable text.</summary>
    public string Description { get => _description ?? Method.ToString(); set => _description = value; }

    private string? _description;
    /// <summary><c>true</c> if the requested accuracy was reached.</summary>
    public bool Converged { get; set; } = true;
}

/// <summary>
/// Numerical integration methods
/// Implements Trapezoidal rule, Simpson's rule, and Gaussian quadrature
/// </summary>
public static class NumericalIntegration
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult TrapezoidalRule(Expression f, VariableExpression variable, Rational a, Rational b, int n = 100)
        => SymbolIsolation.Distinct(f, variable, (e, name) => TrapezoidalRule(e, name, a, b, n));

    /// <summary>
    /// Trapezoidal rule: ∫[a,b] f(x) dx ≈ (b-a)/2 · [f(a) + f(b)]
    /// </summary>
    public static CalculusIntegrationResult TrapezoidalRule(Expression f, string variable, Rational a, Rational b, int n = 100)
    {
        return TrapezoidalRuleAsync(f, variable, a, b, n, CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Task<CalculusIntegrationResult> TrapezoidalRuleAsync(Expression f, VariableExpression variable, Rational a, Rational b, int n = 100, CancellationToken cancellationToken = default)
        => SymbolIsolation.Distinct(f, variable, (e, name) => TrapezoidalRuleAsync(e, name, a, b, n, cancellationToken));

    /// <summary>
    /// Async version of trapezoidal rule with cancellation support
    /// </summary>
    public static async Task<CalculusIntegrationResult> TrapezoidalRuleAsync(Expression f, string variable, Rational a, Rational b, int n = 100, CancellationToken cancellationToken = default)
    {
        var h = (b - a) / new Rational(n);
        var sum = EvaluateAt(f, variable, a) + EvaluateAt(f, variable, b);

        // Optimized chunking: Use larger chunks to reduce Task.Run overhead
        const int chunkSize = 5000;

        // For small problems, avoid async overhead
        if (n <= chunkSize)
        {
            cancellationToken.ThrowIfCancellationRequested();

            for (int i = 1; i < n; i++)
            {
                var x = a + new Rational(i) * h;
                sum += new Rational(2) * EvaluateAt(f, variable, x);
            }
        }
        else
        {
            // Process in optimized chunks for better async performance
            for (int chunk = 1; chunk < n; chunk += chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var endChunk = Math.Min(chunk + chunkSize, n);

                var chunkSum = await Task.Run(() =>
                {
                    var localSum = Rational.Zero;
                    for (int i = chunk; i < endChunk; i++)
                    {
                        // Check cancellation periodically within chunk
                        if (i % 1000 == 0)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                        }

                        var x = a + new Rational(i) * h;
                        localSum += new Rational(2) * EvaluateAt(f, variable, x);
                    }
                    return localSum;
                }, cancellationToken).ConfigureAwait(false);

                sum += chunkSum;
            }
        }

        var result = h * sum / new Rational(2);

        return new CalculusIntegrationResult
        {
            Value = result,
            Evaluations = n + 1,
            Method = QuadratureMethod.Trapezoidal,
            Description = "Trapezoidal Rule (Async)",
            ErrorEstimate = await EstimateTrapezoidalErrorAsync(f, variable, a, b, h, cancellationToken).ConfigureAwait(false)
        };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult AdaptiveTrapezoidalRule(Expression f, VariableExpression variable, Rational a, Rational b, Rational tolerance = default, int maxIterations = 20)
        => SymbolIsolation.Distinct(f, variable, (e, name) => AdaptiveTrapezoidalRule(e, name, a, b, tolerance, maxIterations));

    /// <summary>
    /// Composite trapezoidal rule with adaptive refinement
    /// </summary>
    public static CalculusIntegrationResult AdaptiveTrapezoidalRule(Expression f, string variable, Rational a, Rational b,
        Rational tolerance = default, int maxIterations = 20)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000); // 1e-6
        }

        var n = 2;
        var previousResult = TrapezoidalRule(f, variable, a, b, n);

        for (int iteration = 0; iteration < maxIterations; iteration++)
        {
            n *= 2;
            var currentResult = TrapezoidalRule(f, variable, a, b, n);
            var error = Rational.Abs(currentResult.Value - previousResult.Value);

            if (error < tolerance)
            {
                currentResult.ErrorEstimate = error;
                return currentResult;
            }

            previousResult = currentResult;
        }

        return new CalculusIntegrationResult
        {
            Value = previousResult.Value,
            Evaluations = previousResult.Evaluations,
            Method = QuadratureMethod.AdaptiveTrapezoidal,
            Description = "Adaptive Trapezoidal",
            Converged = false,
            ErrorEstimate = new Rational(1, 10) // Large error indicating non-convergence
        };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult SimpsonsRule(Expression f, VariableExpression variable, Rational a, Rational b, int n = 100)
        => SymbolIsolation.Distinct(f, variable, (e, name) => SimpsonsRule(e, name, a, b, n));

    /// <summary>
    /// Simpson's rule: ∫[a,b] f(x) dx ≈ (b-a)/6 · [f(a) + 4f((a+b)/2) + f(b)]
    /// </summary>
    public static CalculusIntegrationResult SimpsonsRule(Expression f, string variable, Rational a, Rational b, int n = 100)
    {
        return SimpsonsRuleAsync(f, variable, a, b, n, CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Task<CalculusIntegrationResult> SimpsonsRuleAsync(Expression f, VariableExpression variable, Rational a, Rational b, int n = 100, CancellationToken cancellationToken = default)
        => SymbolIsolation.Distinct(f, variable, (e, name) => SimpsonsRuleAsync(e, name, a, b, n, cancellationToken));

    /// <summary>
    /// Async version of Simpson's rule with cancellation support
    /// </summary>
    public static async Task<CalculusIntegrationResult> SimpsonsRuleAsync(Expression f, string variable, Rational a, Rational b, int n = 100, CancellationToken cancellationToken = default)
    {
        // Ensure n is even for Simpson's rule
        if (n % 2 == 1)
        {
            n++;
        }

        var h = (b - a) / new Rational(n);
        var sum = EvaluateAt(f, variable, a) + EvaluateAt(f, variable, b);

        // Optimized chunking for better async performance
        const int chunkSize = 4000; // Slightly smaller for Simpson's rule complexity

        // For small problems, avoid async overhead
        if (n <= chunkSize)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Odd-indexed points (coefficient 4)
            for (int i = 1; i < n; i += 2)
            {
                var x = a + new Rational(i) * h;
                sum += new Rational(4) * EvaluateAt(f, variable, x);
            }

            // Even-indexed points (coefficient 2)
            for (int i = 2; i < n; i += 2)
            {
                var x = a + new Rational(i) * h;
                sum += new Rational(2) * EvaluateAt(f, variable, x);
            }
        }
        else
        {
            // Process odd-indexed points in chunks
            for (int chunk = 1; chunk < n; chunk += chunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var endChunk = Math.Min(chunk + chunkSize, n);

                var chunkSum = await Task.Run(() =>
                {
                    var localSum = Rational.Zero;

                    // Process odd indices in this chunk
                    for (int i = chunk; i < endChunk; i += 2)
                    {
                        if (i % 1000 == 1) // Check cancellation periodically
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                        }

                        var x = a + new Rational(i) * h;
                        localSum += new Rational(4) * EvaluateAt(f, variable, x);
                    }

                    // Process even indices in this chunk  
                    for (int i = chunk + 1; i < endChunk; i += 2)
                    {
                        var x = a + new Rational(i) * h;
                        localSum += new Rational(2) * EvaluateAt(f, variable, x);
                    }

                    return localSum;
                }, cancellationToken).ConfigureAwait(false);

                sum += chunkSum;
            }
        }

        var result = h * sum / new Rational(3);

        return new CalculusIntegrationResult
        {
            Value = result,
            Evaluations = n + 1,
            Method = QuadratureMethod.Simpson,
            Description = "Simpson's Rule (Async)",
            ErrorEstimate = await EstimateSimpsonsErrorAsync(f, variable, a, b, h, cancellationToken).ConfigureAwait(false)
        };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult AdaptiveSimpsonsRule(Expression f, VariableExpression variable, Rational a, Rational b, Rational tolerance = default, int maxIterations = 20)
        => SymbolIsolation.Distinct(f, variable, (e, name) => AdaptiveSimpsonsRule(e, name, a, b, tolerance, maxIterations));

    /// <summary>
    /// Adaptive Simpson's rule
    /// </summary>
    public static CalculusIntegrationResult AdaptiveSimpsonsRule(Expression f, string variable, Rational a, Rational b,
        Rational tolerance = default, int maxIterations = 20)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        var n = 4;
        var previousResult = SimpsonsRule(f, variable, a, b, n);

        for (int iteration = 0; iteration < maxIterations; iteration++)
        {
            n *= 2;
            var currentResult = SimpsonsRule(f, variable, a, b, n);
            var error = Rational.Abs(currentResult.Value - previousResult.Value);

            if (error < tolerance)
            {
                currentResult.ErrorEstimate = error;
                return currentResult;
            }

            previousResult = currentResult;
        }

        return new CalculusIntegrationResult
        {
            Value = previousResult.Value,
            Evaluations = previousResult.Evaluations,
            Method = QuadratureMethod.AdaptiveSimpson,
            Description = "Adaptive Simpson's",
            Converged = false,
            ErrorEstimate = new Rational(1, 10)
        };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult GaussianQuadrature(Expression f, VariableExpression variable, Rational a, Rational b, int n = 5, EvaluationContext? context = null)
        => SymbolIsolation.Distinct(f, variable, (e, name) => GaussianQuadrature(e, name, a, b, n, context));

    /// <summary>
    /// $n$-point Gauss-Legendre quadrature $\int_a^b f\,dx \approx \frac{b-a}{2}\sum_{i=1}^{n} w_i\,f\bigl(\tfrac{a+b}{2} + \tfrac{b-a}{2}t_i\bigr)$,
    /// exact for polynomials of degree $\le 2n-1$.
    /// </summary>
    /// <remarks>
    /// The nodes $t_i$ are the roots of the Legendre polynomial $P_n$ (Newton's method from $\cos\frac{\pi(i - 1/4)}{n + 1/2}$, with the
    /// recurrence $kP_k = (2k-1)tP_{k-1} - (k-1)P_{k-2}$ and $P_n' = \frac{n(tP_n - P_{n-1})}{t^2-1}$), the weights
    /// $w_i = \frac{2}{(1-t_i^2)P_n'(t_i)^2}$; both are accurate to <c>context.Digits</c> digits (default 30), any $n \ge 1$.
    /// <c>ErrorEstimate</c> is $|G_{n+1} - G_n|$, the difference to the rule with one more node (it overestimates the error of $G_n$
    /// when the integrand is smooth, because $G_{n+1}$ is much more accurate).
    /// </remarks>
    public static CalculusIntegrationResult GaussianQuadrature(Expression f, string variable, Rational a, Rational b, int n = 5,
        EvaluationContext? context = null)
    {
        if (n < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "At least one node is needed.");
        }

        int digits = (context ?? EvaluationContext.Empty).Digits;
        var g = f.Compile(EvaluationContext.Empty.WithDigits(digits + 5), variable);
        Rational Rule(int points)
        {
            var (nodes, weights) = GetGaussLegendreNodesAndWeights(points, digits);
            var mid = (a + b) / 2;
            var half = (b - a) / 2;
            var sum = Rational.Zero;
            for (int i = 0; i < points; i++)
            {
                sum += weights[i] * g.Invoke(mid + half * nodes[i]);
            }

            return RationalMath.Round(half * sum, digits + 5);
        }
        var value = Rule(n);
        var refined = Rule(n + 1);
        Steps.AddValue($"Gauss-Legendre rule with {n} nodes", "G_n", value, approximate: true);
        return new CalculusIntegrationResult
        {
            Value = value,
            Evaluations = 2 * n + 1,
            Method = QuadratureMethod.GaussianQuadrature,
            Description = $"Gaussian Quadrature (n={n})",
            ErrorEstimate = Rational.Abs(refined - value),
            Converged = true,
        };
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int N, int Digits), (Rational[] Nodes, Rational[] Weights)> LegendreRules = new();

    /// <summary>Nodes (ascending) and weights of the $n$-point Gauss-Legendre rule on $[-1, 1]$, accurate to <paramref name="digits"/> digits.</summary>
    internal static (Rational[] Nodes, Rational[] Weights) GetGaussLegendreNodesAndWeights(int n, int digits = 30)
        => LegendreRules.GetOrAdd((n, digits), key => ComputeLegendre(key.N, key.Digits));

    private static (Rational P, Rational DP) Legendre(int n, Rational x, int digits)
    {
        Rational p0 = Rational.One, p1 = x;
        for (int k = 2; k <= n; k++)
        {
            (p0, p1) = (p1, RationalMath.Round(((2 * k - 1) * x * p1 - (k - 1) * p0) / k, digits));
        }

        if (n == 0)
        {
            p1 = Rational.One;
        }

        var dp = n == 0 ? Rational.Zero : RationalMath.Round(n * (x * p1 - p0) / (x * x - 1), digits);
        return (p1, dp);
    }

    private static (Rational[], Rational[]) ComputeLegendre(int n, int digits)
    {
        int work = digits + 10;
        var eps = new Rational(1, System.Numerics.BigInteger.Pow(10, digits + 5));
        var nodes = new Rational[n];
        var weights = new Rational[n];
        for (int i = 0; i < (n + 1) / 2; i++)
        {
            Rational x;
            if (n % 2 == 1 && i == n / 2)
            {
                x = Rational.Zero;
            }
            else
            {
                x = Rational.FromDouble(Math.Cos(Math.PI * (i + 0.75) / (n + 0.5)), 1e-17);
                for (int iteration = 0; iteration < 100; iteration++)
                {
                    var (p, dp) = Legendre(n, x, work);
                    var dx = p / dp;
                    x = RationalMath.Round(x - dx, work);
                    if (Rational.Abs(dx) < eps)
                    {
                        break;
                    }
                }
            }
            var (_, d) = Legendre(n, x, work);
            var w = RationalMath.Round(new Rational(2) / ((1 - x * x) * d * d), digits + 5);
            x = RationalMath.Round(x, digits + 5);
            nodes[n - 1 - i] = x; weights[n - 1 - i] = w;
            nodes[i] = -x; weights[i] = w;
        }
        return (nodes, weights);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult MonteCarloIntegration(Expression f, VariableExpression variable, Rational a, Rational b, int sampleCount = 10000, int seed = 42)
        => SymbolIsolation.Distinct(f, variable, (e, name) => MonteCarloIntegration(e, name, a, b, sampleCount, seed));

    /// <summary>
    /// Monte Carlo integration for high-dimensional problems
    /// </summary>
    public static CalculusIntegrationResult MonteCarloIntegration(Expression f, string variable, Rational a, Rational b,
        int sampleCount = 10000, int seed = 42)
    {
        var random = new Random(seed);
        var sum = Rational.Zero;
        var sumSquares = Rational.Zero;

        for (int i = 0; i < sampleCount; i++)
        {
            // Generate random point in [a, b]
            var randomValue = Rational.FromDouble(random.NextDouble());
            var x = a + (b - a) * randomValue;

            var fx = EvaluateAt(f, variable, x);
            sum += fx;
            sumSquares += fx * fx;
        }

        var mean = sum / new Rational(sampleCount);
        var result = (b - a) * mean;

        // Estimate variance and standard error
        var variance = (sumSquares / new Rational(sampleCount)) - (mean * mean);
        var standardError = Rational.Sqrt(variance / new Rational(sampleCount));
        var errorEstimate = (b - a) * standardError;

        return new CalculusIntegrationResult
        {
            Value = result,
            Evaluations = sampleCount,
            Method = QuadratureMethod.MonteCarlo,
            Description = "Monte Carlo",
            ErrorEstimate = errorEstimate
        };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult RombergIntegration(Expression f, VariableExpression variable, Rational a, Rational b, int maxRows = 10, Rational tolerance = default)
        => SymbolIsolation.Distinct(f, variable, (e, name) => RombergIntegration(e, name, a, b, maxRows, tolerance));

    /// <summary>
    /// Romberg integration using Richardson extrapolation
    /// </summary>
    public static CalculusIntegrationResult RombergIntegration(Expression f, string variable, Rational a, Rational b,
        int maxRows = 10, Rational tolerance = default)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        var R = new Rational[maxRows, maxRows];
        var h = b - a;

        // First row - single trapezoidal rule
        R[0, 0] = h * (EvaluateAt(f, variable, a) + EvaluateAt(f, variable, b)) / new Rational(2);

        int evaluations = 2;

        for (int i = 1; i < maxRows; i++)
        {
            h = h / new Rational(2);
            var sum = Rational.Zero;
            var n = (int)Math.Pow(2, i - 1);

            // Add new points
            for (int k = 1; k <= n; k++)
            {
                var x = a + new Rational(2 * k - 1) * h;
                sum += EvaluateAt(f, variable, x);
                evaluations++;
            }

            // Composite trapezoidal rule
            R[i, 0] = R[i - 1, 0] / new Rational(2) + h * sum;

            // Richardson extrapolation
            for (int j = 1; j <= i; j++)
            {
                var fourPowJ = new Rational((long)Math.Pow(4, j));
                R[i, j] = R[i, j - 1] + (R[i, j - 1] - R[i - 1, j - 1]) / (fourPowJ - Rational.One);
            }

            // Check convergence
            if (i > 0 && Rational.Abs(R[i, i] - R[i - 1, i - 1]) < tolerance)
            {
                return new CalculusIntegrationResult
                {
                    Value = R[i, i],
                    Evaluations = evaluations,
                    Method = QuadratureMethod.Romberg,
                    Description = $"Romberg (rows={i + 1})",
                    ErrorEstimate = Rational.Abs(R[i, i] - R[i - 1, i - 1])
                };
            }
        }

        return new CalculusIntegrationResult
        {
            Value = R[maxRows - 1, maxRows - 1],
            Evaluations = evaluations,
            Method = QuadratureMethod.Romberg,
            Description = $"Romberg (max rows={maxRows})",
            Converged = false,
            ErrorEstimate = new Rational(1, 10)
        };
    }

    /// <summary>
    /// Evaluate expression at a specific point
    /// </summary>
    private static Rational EvaluateAt(Expression expr, string variable, Rational value)
    {
        var substitutions = new Dictionary<string, Rational> { [variable] = value };
        return expr.Evaluate(substitutions);
    }

    /// <summary>
    /// Estimate error for trapezoidal rule
    /// Error ≈ -(b-a)³/12n² · f''(ξ) for some ξ ∈ [a,b]
    /// </summary>
    private static Task<Rational?> EstimateTrapezoidalErrorAsync(Expression f, string variable, Rational a, Rational b, Rational h, CancellationToken cancellationToken) =>
        Task.Run(() => EstimateTrapezoidalError(f, variable, a, b, h), cancellationToken);

    private static Task<Rational?> EstimateSimpsonsErrorAsync(Expression f, string variable, Rational a, Rational b, Rational h, CancellationToken cancellationToken) =>
        Task.Run(() => EstimateSimpsonsError(f, variable, a, b, h), cancellationToken);

    private static Rational? EstimateTrapezoidalError(Expression f, string variable, Rational a, Rational b, Rational h)
    {
        try
        {
            var fDoublePrime = f.Differentiate(variable).Differentiate(variable);

            // Simplified: use midpoint to estimate f''
            var midpoint = (a + b) / new Rational(2);
            var fDoublePrimeValue = EvaluateAt(fDoublePrime, variable, midpoint);

            var error = -(b - a) * h * h * fDoublePrimeValue / new Rational(12);
            return Rational.Abs(error);
        }
        catch
        {
            return null; // Cannot estimate error
        }
    }

    /// <summary>
    /// Estimate error for Simpson's rule  
    /// Error ≈ -(b-a)⁵/180n⁴ · f⁽⁴⁾(ξ) for some ξ ∈ [a,b]
    /// </summary>
    private static Rational? EstimateSimpsonsError(Expression f, string variable, Rational a, Rational b, Rational h)
    {
        try
        {
            var f4th = f.Differentiate(variable).Differentiate(variable)
                       .Differentiate(variable).Differentiate(variable);

            var midpoint = (a + b) / new Rational(2);
            var f4thValue = EvaluateAt(f4th, variable, midpoint);

            var error = -(b - a) * h * h * h * h * f4thValue / new Rational(180);
            return Rational.Abs(error);
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Improper integral handling
/// </summary>
public static partial class ImproperIntegrals
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult IntegrateToInfinity(Expression f, VariableExpression variable, Rational a, Rational tolerance = default, int maxIterations = 50)
        => SymbolIsolation.Distinct(f, variable, (e, name) => IntegrateToInfinity(e, name, a, tolerance, maxIterations));

    // the integral between the bound and infinity (direction 1) or minus infinity (direction -1)
    private static CalculusIntegrationResult Tail(Expression f, string variable, Rational bound, int direction, (QuadratureMethod Kind, string Text) method, Rational tolerance, int maxIterations)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        CalculusIntegrationResult NotConvergent(Rational value) => new() { Value = value, Method = method.Kind, Description = method.Text + " (non-convergent)", Converged = false, ErrorEstimate = new Rational(1, 10) };
        // a divergent integral is recognised first: the numbers of an integrand such as x e^(2x) would grow without end
        try
        {
            var x = new VariableExpression(variable);
            var decision = Antiderivatives.Quiet(() => direction > 0 ? Evaluate(f, x, bound, null) : Evaluate(f, x, null, bound));
            if (decision.Convergence == Convergence.Divergent)
            {
                return NotConvergent(Rational.Zero);
            }
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException) { }

        var length = Rational.One;
        var previous = Rational.Zero;
        for (int i = 0; i < maxIterations; i++, length *= 2)
        {
            var result = direction > 0 ? NumericalIntegration.AdaptiveSimpsonsRule(f, variable, bound, bound + length)
                : NumericalIntegration.AdaptiveSimpsonsRule(f, variable, bound - length, bound);
            var change = Rational.Abs(result.Value - previous);
            if (i > 0 && change < tolerance)
            {
                return new CalculusIntegrationResult { Value = result.Value, Evaluations = result.Evaluations, Method = method.Kind, Description = method.Text, ErrorEstimate = change };
            }

            previous = result.Value;
        }
        return NotConvergent(previous);
    }

    /// <summary>
    /// Evaluate improper integral with infinite limits
    /// ∫[a,∞] f(x) dx = lim(t→∞) ∫[a,t] f(x) dx
    /// </summary>
    public static CalculusIntegrationResult IntegrateToInfinity(Expression f, string variable, Rational a,
        Rational tolerance = default, int maxIterations = 50)
        => Tail(f, variable, a, 1, (QuadratureMethod.ImproperToInfinity, "Improper integral to ∞"), tolerance, maxIterations);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult IntegrateFromNegativeInfinity(Expression f, VariableExpression variable, Rational b, Rational tolerance = default, int maxIterations = 50)
        => SymbolIsolation.Distinct(f, variable, (e, name) => IntegrateFromNegativeInfinity(e, name, b, tolerance, maxIterations));

    /// <summary>
    /// Evaluate improper integral from negative infinity
    /// ∫[-∞,b] f(x) dx = lim(t→-∞) ∫[t,b] f(x) dx
    /// </summary>
    public static CalculusIntegrationResult IntegrateFromNegativeInfinity(Expression f, string variable, Rational b,
        Rational tolerance = default, int maxIterations = 50)
        => Tail(f, variable, b, -1, (QuadratureMethod.ImproperFromMinusInfinity, "Improper integral from -∞"), tolerance, maxIterations);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static CalculusIntegrationResult IntegrateWithSingularity(Expression f, VariableExpression variable, Rational a, Rational b, Rational singularity, Rational tolerance = default)
        => SymbolIsolation.Distinct(f, variable, (e, name) => IntegrateWithSingularity(e, name, a, b, singularity, tolerance));

    /// <summary>
    /// Evaluate improper integral with singularity
    /// Handle cases where f(x) has vertical asymptote at c ∈ [a,b]
    /// </summary>
    public static CalculusIntegrationResult IntegrateWithSingularity(Expression f, string variable, Rational a, Rational b,
        Rational singularity, Rational tolerance = default)
    {
        if (tolerance == default)
        {
            tolerance = new Rational(1, 1000000);
        }

        var epsilon = new Rational(1, 100);
        var leftResult = Rational.Zero;
        var rightResult = Rational.Zero;

        // Split at singularity and approach from both sides
        while (epsilon > tolerance)
        {
            try
            {
                // Left side: ∫[a, c-ε] f(x) dx
                if (singularity - epsilon > a)
                {
                    var leftIntegral = NumericalIntegration.AdaptiveSimpsonsRule(f, variable, a, singularity - epsilon);
                    leftResult = leftIntegral.Value;
                }

                // Right side: ∫[c+ε, b] f(x) dx
                if (singularity + epsilon < b)
                {
                    var rightIntegral = NumericalIntegration.AdaptiveSimpsonsRule(f, variable, singularity + epsilon, b);
                    rightResult = rightIntegral.Value;
                }

                epsilon = epsilon / new Rational(2);
            }
            catch
            {
                // If evaluation fails, the integral likely diverges
                return new CalculusIntegrationResult
                {
                    Value = Rational.Zero,
                    Method = QuadratureMethod.ImproperSingularity,
                    Description = "Improper integral with singularity (divergent)",
                    Converged = false,
                    ErrorEstimate = new Rational(1)
                };
            }
        }

        return new CalculusIntegrationResult
        {
            Value = leftResult + rightResult,
            Method = QuadratureMethod.ImproperSingularity,
            Description = "Improper integral with singularity",
            ErrorEstimate = tolerance
        };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static bool TestConvergence(Expression f, VariableExpression variable, Rational a, bool toInfinity = true)
        => SymbolIsolation.Distinct(f, variable, (e, name) => TestConvergence(e, name, a, toInfinity));

    /// <summary>
    /// True if $\int_a^{\infty} f\,dx$ (or $\int_{-\infty}^a f\,dx$) is proven convergent by <see cref="Evaluate"/>
    /// (limits of an antiderivative or comparison with $p$-integrals); false if it diverges or no test decides.
    /// </summary>
    public static bool TestConvergence(Expression f, string variable, Rational a, bool toInfinity = true)
        => Evaluate(f, Expression.Variable(variable), toInfinity ? a : null, toInfinity ? null : a).Converges;
}
