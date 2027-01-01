using AxiomSharp.Calculus;
using System.Collections.Concurrent;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.NumericalAnalysis.ExactLinearAlgebra;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>
/// Numerical integration (quadrature) for $\int_a^b f(x)\,dx$.
/// </summary>
/// <remarks>
/// <para>
/// Closed Newton-Cotes rules and Romberg extrapolation run in exact rational arithmetic and are exact for polynomials
/// up to the stated degree. Gauss-Legendre, Gauss-Kronrod and Clenshaw-Curtis nodes are computed from their defining
/// conditions (roots of the Legendre polynomial, Stieltjes polynomial, cosines) with <see cref="Rational"/>
/// arithmetic to the accuracy of the <see cref="EvaluationContext"/> (default 30 digits), so there are no tabulated,
/// rounded constants. The <c>Error</c> fields are a-posteriori estimates, not rigorous bounds: the fixed Newton-Cotes
/// rules compare with the same rule on a coarser or finer grid (see the individual methods).
/// </para>
/// <para>
/// Each rule has an overload for a symbolic integrand <c>(Expression f, Expression variable, ...)</c> that compiles
/// $f$ once and takes an optional <see cref="EvaluationContext"/>. Every method reports what it does through
/// <see cref="Steps"/>.
/// </para>
/// </remarks>
public static partial class NumericalIntegration
{
    /// <summary>
    /// Result of numerical integration
    /// </summary>
    /// <remarks><c>Error</c> is an estimate whose meaning is documented at the method that produced the result.</remarks>
    public record IntegrationResult(
        Rational Value,
        Rational Error,
        int FunctionEvaluations,
        QuadratureMethod Method)
    {
        /// <summary>The rule as readable text.</summary>
        public string Description { get => _description ?? Method.Describe(); init => _description = value; }

        private readonly string? _description;
    }

    private static void Rule(string description, string latex, string rule) =>
        Steps.AddFormula(description, latex, rule: rule);

    // ------------------------------------------------------------------ Newton-Cotes

    /// <summary>
    /// Trapezoidal rule
    /// </summary>
    /// <remarks>
    /// $T_n=h\left[\tfrac{1}{2}f(a)+\sum_{i=1}^{n-1}f(a+ih)+\tfrac{1}{2}f(b)\right]$, $h=\frac{b-a}{n}$; true error $-\frac{(b-a)h^2}{12}f''(\xi)$.
    /// <c>Error</c> is the Richardson estimate of $|T_n-I|$: $\frac13|T_n-T_{n/2}|$ for even $n$ (no further evaluations), else
    /// $\frac43|T_n-T_{2n}|$ ($n$ further evaluations). It is exact for quadratic $f$, an estimate for smooth $f$ and not a bound.
    /// </remarks>
    public static IntegrationResult TrapezoidalRule(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int n)
    {
        if (n <= 0)
        {
            throw new ArgumentException("Number of intervals must be positive");
        }

        var h = (b - a) / new Rational(n);
        if (Steps.IsRecording)
        {
            Rule("Sum of trapezoids with equal width", @"T_n = h\left[\tfrac12 f(a) + f(a+h) + \dots + f(b-h) + \tfrac12 f(b)\right]", "trapezoidal rule");
            NumericHelpers.Value("Step width", "h", h);
        }
        var sum = (function(a) + function(b)) / new Rational(2);
        var coarseSum = sum;
        for (int i = 1; i < n; i++)
        {
            var y = function(a + new Rational(i) * h);
            sum += y;
            if (i % 2 == 0)
            {
                coarseSum += y;
            }
        }

        var result = h * sum;
        int evaluations = n + 1;
        Rational error;
        if (n % 2 == 0)
        {
            error = Rational.Abs(result - 2 * h * coarseSum) / new Rational(3);
        }
        else
        {
            var midpoints = Rational.Zero;
            for (int i = 0; i < n; i++)
            {
                midpoints += function(a + new Rational(2 * i + 1, 2) * h);
            }

            // T_{2n} = (T_n + M_n) / 2, hence 4/3 |T_n - T_{2n}| = 2/3 |T_n - M_n|
            error = Rational.Abs(result - h * midpoints) * new Rational(2, 3);
            evaluations += n;
        }

        NumericHelpers.Value("Integral", "T_n", result);
        NumericHelpers.Value("Error estimate", "E", error);
        return new IntegrationResult(result, error, evaluations, QuadratureMethod.Trapezoidal);
    }

    /// <summary>
    /// Midpoint rule
    /// </summary>
    /// <remarks>
    /// $M_n=h\sum_{i=0}^{n-1}f\left(a+(i+\tfrac12)h\right)$, $h=\frac{b-a}{n}$, exact for polynomials up to degree $1$; true error $\frac{(b-a)h^2}{24}f''(\xi)$.
    /// <c>Error</c> is the Richardson estimate of $|M_n-I|$: $\frac18|M_n-M_{n/3}|$ if $3$ divides $n$ (no further evaluations), else
    /// $\frac98|M_n-M_{3n}|$ ($2n$ further evaluations). It is exact for quadratic $f$, an estimate for smooth $f$ and not a bound.
    /// </remarks>
    public static IntegrationResult MidpointRule(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int n)
    {
        if (n <= 0)
        {
            throw new ArgumentException("Number of intervals must be positive");
        }

        var h = (b - a) / new Rational(n);
        if (Steps.IsRecording)
        {
            Rule("Rectangles of equal width with the function value at the midpoint", @"M_n = h\sum_{i=0}^{n-1} f\!\left(a+(i+\tfrac12)h\right)", "midpoint rule");
            NumericHelpers.Value("Step width", "h", h);
        }
        var sum = Rational.Zero;
        var coarseSum = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            var y = function(a + (new Rational(2 * i + 1, 2)) * h);
            sum += y;
            if (i % 3 == 1)
            {
                coarseSum += y;   // midpoints of the grid with n/3 intervals
            }
        }

        var result = h * sum;
        int evaluations = n;
        Rational error;
        if (n % 3 == 0)
        {
            error = Rational.Abs(result - 3 * h * coarseSum) / new Rational(8);
        }
        else
        {
            var fineSum = sum;
            for (int i = 0; i < n; i++)
            {
                fineSum += function(a + new Rational(6 * i + 1, 6) * h);
                fineSum += function(a + new Rational(6 * i + 5, 6) * h);
            }

            error = Rational.Abs(result - h * fineSum / new Rational(3)) * new Rational(9, 8);
            evaluations += 2 * n;
        }

        NumericHelpers.Value("Integral", "M_n", result);
        NumericHelpers.Value("Error estimate", "E", error);
        return new IntegrationResult(result, error, evaluations, QuadratureMethod.Midpoint);
    }

    /// <summary>
    /// Simpson's rule (1/3 rule)
    /// </summary>
    /// <remarks>
    /// $S_n=\frac{h}{3}\left[f_0+4f_1+2f_2+\dots+4f_{n-1}+f_n\right]$ ($n$ even), exact up to degree $3$; true error $-\frac{(b-a)h^4}{180}f^{(4)}(\xi)$.
    /// <c>Error</c> is the Richardson estimate of $|S_n-I|$: $\frac1{15}|S_n-S_{n/2}|$ if $4$ divides $n$ (no further evaluations), else
    /// $\frac{16}{15}|S_n-S_{2n}|$ ($n$ further evaluations). It is exact up to degree $5$, an estimate for smooth $f$ and not a bound.
    /// </remarks>
    public static IntegrationResult SimpsonsRule(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int n)
    {
        if (n <= 0 || n % 2 != 0)
        {
            throw new ArgumentException("Number of intervals must be positive and even");
        }

        var h = (b - a) / new Rational(n);
        if (Steps.IsRecording)
        {
            Rule("Parabolas through three neighbouring points: weights $1,4,2,4,\\dots,4,1$", @"S_n = \frac{h}{3}\left[f_0 + 4f_1 + 2f_2 + \dots + 4f_{n-1} + f_n\right]", "Simpson's rule");
            NumericHelpers.Value("Step width", "h", h);
        }
        var ends = function(a) + function(b);
        var odd = Rational.Zero;
        var twiceOdd = Rational.Zero;   // interior nodes i = 2 mod 4
        var fourth = Rational.Zero;     // interior nodes i = 0 mod 4
        for (int i = 1; i < n; i++)
        {
            var y = function(a + new Rational(i) * h);
            if (i % 2 == 1)
            {
                odd += y;
            }
            else if (i % 4 == 2)
            {
                twiceOdd += y;
            }
            else
            {
                fourth += y;
            }
        }

        var result = h * (ends + 4 * odd + 2 * (twiceOdd + fourth)) / new Rational(3);
        int evaluations = n + 1;
        Rational error;
        if (n % 4 == 0)
        {
            var coarse = 2 * h * (ends + 4 * twiceOdd + 2 * fourth) / new Rational(3);
            error = Rational.Abs(result - coarse) / new Rational(15);
        }
        else
        {
            var midpoints = Rational.Zero;
            for (int i = 0; i < n; i++)
            {
                midpoints += function(a + new Rational(2 * i + 1, 2) * h);
            }

            var fine = h * (ends + 4 * midpoints + 2 * (odd + twiceOdd + fourth)) / new Rational(6);
            error = Rational.Abs(result - fine) * new Rational(16, 15);
            evaluations += n;
        }

        NumericHelpers.Value("Integral", "S_n", result);
        NumericHelpers.Value("Error estimate", "E", error);
        return new IntegrationResult(result, error, evaluations, QuadratureMethod.Simpson);
    }

    /// <summary>
    /// Simpson's 3/8 rule
    /// </summary>
    /// <remarks>
    /// $\frac{3h}{8}\left[f_0+3f_1+3f_2+2f_3+\dots+f_n\right]$ ($n$ divisible by $3$), exact up to degree $3$; true error $-\frac{(b-a)h^4}{80}f^{(4)}(\xi)$.
    /// <c>Error</c> is the Richardson estimate of $|S_n-I|$: $\frac1{15}|S_n-S_{n/2}|$ if $6$ divides $n$ (no further evaluations), else
    /// $\frac{16}{15}|S_n-S_{2n}|$ ($n$ further evaluations). It is exact up to degree $5$, an estimate for smooth $f$ and not a bound.
    /// </remarks>
    public static IntegrationResult Simpsons38Rule(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int n)
    {
        if (n <= 0 || n % 3 != 0)
        {
            throw new ArgumentException("Number of intervals must be positive and divisible by 3");
        }

        var h = (b - a) / new Rational(n);
        if (Steps.IsRecording)
        {
            Rule("Cubics through four neighbouring points: weights $1,3,3,2,3,3,2,\\dots,1$", @"\frac{3h}{8}\left[f_0 + 3f_1 + 3f_2 + 2f_3 + \dots + f_n\right]", "Simpson's 3/8 rule");
            NumericHelpers.Value("Step width", "h", h);
        }
        var values = new Rational[n + 1];
        for (int i = 0; i <= n; i++)
        {
            values[i] = function(i == n ? b : a + new Rational(i) * h);
        }

        static Rational Weighted(IReadOnlyList<Rational> y, Rational width)
        {
            var total = y[0] + y[^1];
            for (int i = 1; i < y.Count - 1; i++)
            {
                total += (i % 3 == 0 ? new Rational(2) : new Rational(3)) * y[i];
            }

            return new Rational(3) * width * total / new Rational(8);
        }

        var result = Weighted(values, h);
        int evaluations = n + 1;
        Rational error;
        if (n % 6 == 0)
        {
            var coarse = Weighted([.. values.Where((_, i) => i % 2 == 0)], 2 * h);
            error = Rational.Abs(result - coarse) / new Rational(15);
        }
        else
        {
            var refined = new Rational[2 * n + 1];
            for (int i = 0; i <= 2 * n; i++)
            {
                refined[i] = i % 2 == 0 ? values[i / 2] : function(a + new Rational(i, 2) * h);
            }

            error = Rational.Abs(result - Weighted(refined, h / 2)) * new Rational(16, 15);
            evaluations += n;
        }

        NumericHelpers.Value("Integral", "S^{3/8}_n", result);
        NumericHelpers.Value("Error estimate", "E", error);
        return new IntegrationResult(result, error, evaluations, QuadratureMethod.SimpsonThreeEighths);
    }

    /// <summary>
    /// Romberg integration
    /// </summary>
    /// <remarks>
    /// Richardson extrapolation of trapezoid sums: $R_{i,0}=T_{2^i}$, $R_{i,j}=\frac{4^jR_{i,j-1}-R_{i-1,j-1}}{4^j-1}$. Stops when $|R_{ii}-R_{i-1,i-1}|$ is below the tolerance; <c>Error</c> is then this difference (an estimate of the error of the previous diagonal value).
    /// </remarks>
    public static IntegrationResult RombergIntegration(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int maxIterations = 10,
        Rational tolerance = default)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        if (maxIterations < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxIterations));
        }

        var R = Zeros(maxIterations, maxIterations);
        int evaluations = 0;
        if (Steps.IsRecording)
        {
            Rule("Trapezoid sums with halved step width, then Richardson extrapolation", @"R_{i,j} = \frac{4^j R_{i,j-1} - R_{i-1,j-1}}{4^j - 1}", "Romberg integration");
        }

        for (int i = 0; i < maxIterations; i++)
        {
            int n = 1 << i;
            var h = (b - a) / new Rational(n);

            if (i == 0)
            {
                R[0, 0] = (b - a) * (function(a) + function(b)) / new Rational(2);
                evaluations += 2;
            }
            else
            {
                var sum = Rational.Zero;
                for (int k = 1; k < n; k += 2)
                {
                    sum += function(a + new Rational(k) * h);
                    evaluations++;
                }
                R[i, 0] = R[i - 1, 0] / new Rational(2) + h * sum;
            }

            for (int j = 1; j <= i; j++)
            {
                var four = new Rational(1L << (2 * j));
                R[i, j] = (four * R[i, j - 1] - R[i - 1, j - 1]) / (four - Rational.One);
            }

            Rational diff = i > 0 ? Rational.Abs(R[i, i] - R[i - 1, i - 1]) : Rational.Zero;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Row {i} ({n} subinterval{(n == 1 ? "" : "s")})"))
                {
                    NumericHelpers.Value("Trapezoid sum", $"R_{{{i},0}}", R[i, 0]);
                    if (i > 0)
                    {
                        NumericHelpers.Value("Extrapolated value", $"R_{{{i},{i}}}", R[i, i]);
                        Steps.AddFormula(diff < tolerance ? "Stopping criterion met" : "Stopping criterion not met",
                            $"|R_{{{i},{i}}} - R_{{{i - 1},{i - 1}}}| = {NumericHelpers.Fmt(diff)} {(diff < tolerance ? "<" : @"\ge")} {NumericHelpers.Fmt(tolerance)}");
                    }
                }
            }

            if (i > 0 && diff < tolerance)
            {
                return new IntegrationResult(R[i, i], diff, evaluations, QuadratureMethod.Romberg);
            }
        }

        var last = maxIterations - 1;
        return new IntegrationResult(
            R[last, last],
            last > 0 ? Rational.Abs(R[last, last] - R[last - 1, last - 1]) : Rational.Abs(R[0, 0]),
            evaluations,
            QuadratureMethod.Romberg);
    }

    // ------------------------------------------------------------------ Gauss-type rules

    private static readonly ConcurrentDictionary<(int N, int Digits), (Rational[] Nodes, Rational[] Weights)> LegendreCache = new();
    private static readonly ConcurrentDictionary<(int N, int Digits), (Rational[] Nodes, Rational[] Weights, Rational[] GaussNodes, Rational[] GaussWeights)> KronrodCache = new();

    /// <summary>
    /// Nodes $t_i\in(-1,1)$ (ascending) and weights $w_i$ of the $n$-point Gauss-Legendre rule: the roots of the Legendre polynomial $P_n$
    /// (Newton iteration from the cosine start values, evaluated with the three-term recurrence) and $w_i=\frac{2}{(1-t_i^2)P_n'(t_i)^2}$.
    /// </summary>
    /// <remarks>Accurate to <paramref name="context"/> digits (default 30), rounded to dyadic rationals.</remarks>
    public static (Rational[] Nodes, Rational[] Weights) GaussLegendreRule(int n, EvaluationContext? context = null)
    {
        if (n < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        int digits = (context ?? EvaluationContext.Empty).Digits;
        var (nodes, weights) = LegendreCache.GetOrAdd((n, digits), key => ComputeLegendre(key.N, key.Digits));
        return ((Rational[])nodes.Clone(), (Rational[])weights.Clone());
    }

    private static (Rational P, Rational DP) Legendre(int n, Rational x, int bits)
    {
        if (n == 0)
        {
            return (Rational.One, Rational.Zero);
        }

        Rational p0 = Rational.One, p1 = x;
        for (int k = 2; k <= n; k++)
        {
            var p2 = NumericHelpers.Limit(((2 * k - 1) * x * p1 - (k - 1) * p0) / k, bits);
            p0 = p1; p1 = p2;
        }
        // P_n'(x) = n (x P_n - P_{n-1}) / (x^2 - 1)
        var dp = NumericHelpers.Limit(n * (x * p1 - p0) / (x * x - Rational.One), bits);
        return (p1, dp);
    }

    private static (Rational[], Rational[]) ComputeLegendre(int n, int digits)
    {
        int bits = (int)Math.Ceiling((digits + 10) * 3.3219280948873622) + 40;
        var eps = new Rational(1, System.Numerics.BigInteger.One << (bits - 30));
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
                for (int iter = 0; iter < 100; iter++)
                {
                    var (p, dp) = Legendre(n, x, bits);
                    var dx = p / dp;
                    x = NumericHelpers.Limit(x - dx, bits);
                    if (Rational.Abs(dx) < eps)
                    {
                        break;
                    }
                }
            }
            var (_, d) = Legendre(n, x, bits);
            var w = NumericHelpers.Limit(new Rational(2) / ((Rational.One - x * x) * d * d), bits);
            nodes[n - 1 - i] = x; weights[n - 1 - i] = w;
            nodes[i] = -x; weights[i] = w;
        }
        return (nodes, weights);
    }

    private static IntegrationResult GaussRule(Func<Rational, Rational> function, Rational a, Rational b,
        Rational[] nodes, Rational[] weights)
    {
        var half = (b - a) / new Rational(2);
        var mid = (a + b) / new Rational(2);
        var sum = Rational.Zero;
        for (int i = 0; i < nodes.Length; i++)
        {
            sum += weights[i] * function(half * nodes[i] + mid);
        }

        return new IntegrationResult(half * sum, Rational.Zero, nodes.Length, QuadratureMethod.None);
    }

    /// <summary>
    /// Gaussian quadrature (Gauss-Legendre)
    /// </summary>
    public static partial class GaussianQuadrature
    {
        /// <summary>
        /// Gauss-Legendre quadrature with $n\ge1$ points.
        /// </summary>
        /// <remarks>
        /// $\int_a^b f\,dx\approx\frac{b-a}{2}\sum_i w_i\,f\!\left(\frac{b-a}{2}t_i+\frac{a+b}{2}\right)$, exact up to degree $2n-1$, nodes $t_i$ = roots of $P_n$ (e.g. $\pm1/\sqrt3$ for $n=2$,
        /// $\pm\sqrt{3/5},0$ for $n=3$), see <see cref="GaussLegendreRule"/>. The nodes are rational approximations accurate to <paramref name="context"/> digits, so polynomials are integrated exactly up to that accuracy.
        /// <c>Error</c> is $|G_n-G_{n+1}|$, the difference to the next higher rule (an estimate for smooth $f$).
        /// </remarks>
        public static IntegrationResult GaussLegendre(
            Func<Rational, Rational> function,
            Rational a,
            Rational b,
            int n = 3,
            EvaluationContext? context = null)
        {
            var (nodes, weights) = GaussLegendreRule(n, context);
            if (Steps.IsRecording)
            {
                Rule("Nodes are the roots of the Legendre polynomial $P_n$, weights $w_i = 2/((1-t_i^2)P_n'(t_i)^2)$",
                    @"\int_a^b f\,dx \approx \frac{b-a}{2}\sum_{i=1}^{n} w_i\, f\!\left(\frac{b-a}{2}t_i + \frac{a+b}{2}\right)", "Gauss-Legendre quadrature");
                NumericHelpers.Values("Nodes", "t", nodes);
                NumericHelpers.Values("Weights", "w", weights);
            }
            var g = GaussRule(function, a, b, nodes, weights);
            var (n2, w2) = GaussLegendreRule(n + 1, context);
            var higher = GaussRule(function, a, b, n2, w2);
            NumericHelpers.Value("Integral", "G_n", g.Value);
            return new IntegrationResult(g.Value, Rational.Abs(higher.Value - g.Value), 2 * n + 1, QuadratureMethod.GaussianQuadrature);
        }

        /// <summary>
        /// Gauss-Kronrod quadrature $G_n$ / $K_{2n+1}$ (default $n=7$: G7/K15)
        /// </summary>
        /// <remarks>
        /// The $2n+1$-point Kronrod rule contains the $n$ Gauss-Legendre nodes and adds $n+1$ nodes (the roots of the Stieltjes polynomial $E_{n+1}$ that is orthogonal to all polynomials of degree $\le n$ with weight $P_n$); it is exact up to degree $3n+1$.
        /// Nodes and weights are computed exactly from these conditions, to <paramref name="context"/> accuracy. <c>Value</c> is the Kronrod value $K_{2n+1}$, <c>Error</c> is $|K_{2n+1}-G_n|$.
        /// </remarks>
        public static IntegrationResult GaussKronrod(
            Func<Rational, Rational> function,
            Rational a,
            Rational b,
            int n = 7,
            EvaluationContext? context = null)
        {
            var (nodes, weights, gaussNodes, gaussWeights) = KronrodRule(n, context);
            if (Steps.IsRecording)
            {
                Rule($"Kronrod rule with {2 * n + 1} points containing the {n}-point Gauss rule", @"K_{2n+1} = \frac{b-a}{2}\sum w^K_i f(x_i),\quad G_n = \frac{b-a}{2}\sum w^G_i f(t_i)", "Gauss-Kronrod quadrature");
                NumericHelpers.Values("Kronrod nodes", "x", nodes);
            }
            var k = GaussRule(function, a, b, nodes, weights);
            var g = GaussRule(function, a, b, gaussNodes, gaussWeights);
            NumericHelpers.Value("Kronrod value", "K", k.Value);
            NumericHelpers.Value("Gauss value", "G", g.Value);
            return new IntegrationResult(k.Value, Rational.Abs(k.Value - g.Value), 2 * n + 1, QuadratureMethod.GaussKronrod);
        }

        /// <summary>Nodes and weights (ascending nodes) of the $(2n+1)$-point Kronrod extension of the $n$-point Gauss-Legendre rule, plus the Gauss rule itself.</summary>
        public static (Rational[] Nodes, Rational[] Weights, Rational[] GaussNodes, Rational[] GaussWeights) KronrodRule(int n, EvaluationContext? context = null)
        {
            if (n < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(n));
            }

            int digits = (context ?? EvaluationContext.Empty).Digits;
            var r = KronrodCache.GetOrAdd((n, digits), key => ComputeKronrod(key.N, key.Digits));
            return ((Rational[])r.Nodes.Clone(), (Rational[])r.Weights.Clone(), (Rational[])r.GaussNodes.Clone(), (Rational[])r.GaussWeights.Clone());
        }

        private static (Rational[], Rational[], Rational[], Rational[]) ComputeKronrod(int n, int digits)
        {
            int work = digits + 15;
            int bits = (int)Math.Ceiling(work * 3.3219280948873622) + 40;
            var (gNodes, gWeights) = ComputeLegendre(n, work);

            // monomial coefficients of P_n via the recurrence
            var p0 = AxiomSharp.Core.Algebra.Polynomial.Of(1);
            var p1 = AxiomSharp.Core.Algebra.Polynomial.X;
            for (int k = 2; k <= n; k++)
            {
                var p2 = new Rational(1, k) * (new Rational(2 * k - 1) * AxiomSharp.Core.Algebra.Polynomial.X * p1 - new Rational(k - 1) * p0);
                p0 = p1; p1 = p2;
            }
            var pn = p1.Coefficients;
            Rational Moment(int j)   // integral of P_n(x) x^j over [-1,1]
            {
                var s = Rational.Zero;
                for (int i = 0; i < pn.Length; i++)
                {
                    if ((i + j) % 2 == 0)
                    {
                        s += pn[i] * new Rational(2, i + j + 1);
                    }
                }

                return s;
            }
            // Monic E of degree n+1: sum_i e_i M(i+j) = -M(n+1+j), j = 0..n
            var M = Zeros(n + 1, n + 1);
            var rhs = Zeros(n + 1);
            for (int j = 0; j <= n; j++)
            {
                for (int i = 0; i <= n; i++)
                {
                    M[j, i] = Moment(i + j);
                }

                rhs[j] = -Moment(n + 1 + j);
            }
            var e = Solve(M, rhs) ?? throw new InvalidOperationException("The Kronrod extension does not exist for this n.");
            var E = new Rational[n + 2];
            for (int i = 0; i <= n; i++)
            {
                E[i] = e[i];
            }

            E[n + 1] = Rational.One;
            Rational EvalE(Rational x)
            {
                var r = E[n + 1];
                for (int i = n; i >= 0; i--)
                {
                    r = NumericHelpers.Limit(r * x + E[i], bits * 2);
                }

                return r;
            }

            // roots of E interlace the Gauss nodes: one in each interval between consecutive points of -1, t_1..t_n, 1
            var pts = new List<Rational> { Rational.NegativeOne };
            pts.AddRange(gNodes);
            pts.Add(Rational.One);
            var kNodes = new List<Rational>();
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Rational lo = pts[i], hi = pts[i + 1];
                var flo = EvalE(lo);
                var fhi = EvalE(hi);
                if (flo.IsZero) { kNodes.Add(lo); continue; }
                if (flo.Numerator.Sign == fhi.Numerator.Sign)
                {
                    throw new InvalidOperationException("The Kronrod nodes do not interlace the Gauss nodes for this n.");
                }

                for (int it = 0; it < bits + 10; it++)
                {
                    var mid = NumericHelpers.Limit((lo + hi) / 2, bits * 2);
                    var fm = EvalE(mid);
                    if (fm.IsZero) { lo = hi = mid; break; }
                    if (fm.Numerator.Sign == flo.Numerator.Sign) { lo = mid; flo = fm; }
                    else
                    {
                        hi = mid;
                    }
                }
                kNodes.Add(NumericHelpers.Limit((lo + hi) / 2, bits));
            }
            var all = gNodes.Concat(kNodes).Select(x => x).OrderBy(x => x).ToArray();

            // symmetric weights from exactness for x^{2k}, k = 0..n over the non-negative nodes
            var nonNeg = all.Where(x => x >= Rational.Zero).ToArray();
            for (int i = 0; i < nonNeg.Length; i++)
            {
                if (Rational.Abs(nonNeg[i]) < new Rational(1, System.Numerics.BigInteger.One << (bits - 20)))
                {
                    nonNeg[i] = Rational.Zero;
                }
            }

            int cnt = nonNeg.Length;   // = n + 1
            var V = Zeros(cnt, cnt);
            var b = Zeros(cnt);
            for (int k = 0; k < cnt; k++)
            {
                for (int i = 0; i < cnt; i++)
                {
                    V[k, i] = (nonNeg[i].IsZero ? Rational.One : new Rational(2)) * (k == 0 ? Rational.One : Rational.Pow(nonNeg[i], 2 * k));
                }

                b[k] = new Rational(2, 2 * k + 1);
            }
            var w = Solve(V, b) ?? throw new InvalidOperationException("Singular Kronrod weight system.");
            var kn = new Rational[2 * cnt - 1];
            var kw = new Rational[2 * cnt - 1];
            for (int i = 0; i < cnt; i++)
            {
                kn[cnt - 1 + i] = NumericHelpers.Limit(nonNeg[i], bits);
                kw[cnt - 1 + i] = NumericHelpers.Limit(w[i], bits);
                kn[cnt - 1 - i] = -kn[cnt - 1 + i];
                kw[cnt - 1 - i] = kw[cnt - 1 + i];
            }
            return (kn, kw, gNodes, gWeights);
        }

        /// <summary>
        /// Clenshaw-Curtis quadrature with $N$ (even) subdivisions of the cosine grid $x_k=\cos\frac{k\pi}{N}$
        /// </summary>
        /// <remarks>
        /// Interpolates $f$ at the Chebyshev extreme points and integrates the interpolant exactly; the weights are
        /// $w_k=\frac{c_k}{N}\Bigl[1-\sum_{j=1}^{N/2}\frac{b_j}{4j^2-1}\cos\frac{2jk\pi}{N}\Bigr]$ ($c_0=c_N=1$, else $2$; $b_{N/2}=1$, else $2$). It is exact up to degree $N$ (odd $N$ not allowed) and, unlike Gauss rules, has nested nodes.
        /// <c>Error</c> is the difference to the rule with $N/2$ subdivisions. Cosines are evaluated to <paramref name="context"/> accuracy.
        /// </remarks>
        public static IntegrationResult ClenshawCurtis(
            Func<Rational, Rational> function,
            Rational a,
            Rational b,
            int n = 16,
            EvaluationContext? context = null)
        {
            if (n < 2 || n % 2 != 0)
            {
                throw new ArgumentException("N must be even and at least 2", nameof(n));
            }

            if (Steps.IsRecording)
            {
                Rule("Integrate the interpolant at the Chebyshev points $\\cos(k\\pi/N)$ exactly", @"\int_{-1}^{1} f\,dx \approx \sum_{k=0}^{N} w_k f\!\left(\cos\tfrac{k\pi}{N}\right)", "Clenshaw-Curtis quadrature");
            }

            var fine = ClenshawCurtisSum(function, a, b, n, context);
            var coarse = ClenshawCurtisSum(function, a, b, Math.Max(2, n / 2 - (n / 2) % 2), context);
            NumericHelpers.Value("Integral", "Q_N", fine);
            return new IntegrationResult(fine, Rational.Abs(fine - coarse), n + 1, QuadratureMethod.ClenshawCurtis);
        }

        private static Rational ClenshawCurtisSum(Func<Rational, Rational> f, Rational a, Rational b, int n, EvaluationContext? context)
        {
            if (n < 2)
            {
                n = 2;
            }

            int digits = (context ?? EvaluationContext.Empty).Digits + 5;
            int bits = NumericHelpers.Bits(context);
            var pi = RationalMath.Pi(digits);
            var half = (b - a) / 2;
            var mid = (a + b) / 2;
            // cos(k pi / N) for k = 0..N, then cos(2 j k pi / N) = cos((2jk mod 2N) pi / N)
            var cosTable = new Rational[2 * n];
            for (int k = 0; k <= n; k++)
            {
                cosTable[k] = RationalMath.Cos(pi * new Rational(k, n), digits);
            }

            for (int k = n + 1; k < 2 * n; k++)
            {
                cosTable[k] = cosTable[2 * n - k];
            }

            var sum = Rational.Zero;
            for (int k = 0; k <= n; k++)
            {
                var s = Rational.One;
                for (int j = 1; j <= n / 2; j++)
                {
                    var bj = j == n / 2 ? Rational.One : new Rational(2);
                    s -= bj / (4 * j * j - 1) * cosTable[(2 * j * k) % (2 * n)];
                }
                var ck = (k == 0 || k == n) ? Rational.One : new Rational(2);
                var w = ck / n * s;
                var x = NumericHelpers.Limit(half * cosTable[k] + mid, bits);
                sum += w * f(x);
            }
            return half * sum;
        }
    }

    // ------------------------------------------------------------------ adaptive

    /// <summary>
    /// Adaptive quadrature (adaptive Simpson rule)
    /// </summary>
    /// <remarks>
    /// Compares $S(a,b)$ with $S(a,m)+S(m,b)$; with $\delta=S_2-S_1$ the interval is accepted if $|\delta|\le15\,\text{tol}$ and then contributes the Richardson-corrected value $S_2+\frac{\delta}{15}$, otherwise it is split and the tolerance halved for both halves.
    /// <c>Error</c> is the sum of $|\delta|/15$ over the accepted intervals (a-posteriori estimate). <c>maxDepth</c> limits the recursion; intervals that hit it are accepted as they are.
    /// </remarks>
    public static IntegrationResult AdaptiveQuadrature(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        Rational tolerance = default,
        int maxDepth = 10)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        int evaluations = 3;
        var errorSum = Rational.Zero;
        if (Steps.IsRecording)
        {
            Rule("Split an interval until the Simpson estimates on the whole and on its halves agree", @"\delta = S_2 - S_1,\quad I \approx S_2 + \frac{\delta}{15}", "adaptive Simpson rule");
        }

        Rational Helper(Rational left, Rational right, Rational fl, Rational fm, Rational fr, Rational whole, Rational tol, int depth)
        {
            var mid = (left + right) / 2;
            var lm = (left + mid) / 2;
            var rm = (mid + right) / 2;
            var flm = function(lm);
            var frm = function(rm);
            evaluations += 2;
            var leftHalf = (mid - left) / 6 * (fl + 4 * flm + fm);
            var rightHalf = (right - mid) / 6 * (fm + 4 * frm + fr);
            var delta = leftHalf + rightHalf - whole;
            bool accept = Rational.Abs(delta) <= 15 * tol || depth >= maxDepth;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Interval [{NumericHelpers.Decimal(left, 5)}, {NumericHelpers.Decimal(right, 5)}], depth {depth}"))
                {
                    NumericHelpers.Value("Difference of the two Simpson estimates", @"\delta", delta);
                    Steps.AddFormula(accept ? "Accepted" : "Split", $"|\\delta| = {NumericHelpers.Fmt(Rational.Abs(delta))} {(accept ? @"\le" : "\\gt")} 15\\cdot\\text{{tol}} = {NumericHelpers.Fmt(15 * tol)}");
                }
            }

            if (accept)
            {
                errorSum += Rational.Abs(delta) / 15;
                return leftHalf + rightHalf + delta / 15;
            }
            return Helper(left, mid, fl, flm, fm, leftHalf, tol / 2, depth + 1)
                 + Helper(mid, right, fm, frm, fr, rightHalf, tol / 2, depth + 1);
        }

        var fa = function(a);
        var fb = function(b);
        var fmid = function((a + b) / 2);
        var whole = (b - a) / 6 * (fa + 4 * fmid + fb);
        var result = Helper(a, b, fa, fmid, fb, whole, tolerance, 0);
        NumericHelpers.Value("Integral", "I", result);
        return new IntegrationResult(result, errorSum, evaluations, QuadratureMethod.AdaptiveSimpson);
    }

    // ------------------------------------------------------------------ Monte Carlo

    /// <summary>
    /// Monte Carlo integration
    /// </summary>
    /// <remarks>
    /// Inherently a floating-point method: $\int_a^b f\approx(b-a)\frac{1}{N}\sum f(x_i)$ with pseudo-random $x_i$ on a grid of $10^{-6}$. Pass a <paramref name="seed"/> for reproducible results (otherwise a time-dependent seed is used).
    /// <c>Error</c> is the standard error $(b-a)\,\sigma/\sqrt{N}$ with $\sigma^2$ the sample variance of $f(x_i)$ (the root evaluated to 15 digits).
    /// </remarks>
    public static IntegrationResult MonteCarloIntegration(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int samples = 10000,
        int? seed = null)
    {
        if (samples < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(samples));
        }

        var random = seed is { } s ? new Random(s) : new Random();
        var sum = Rational.Zero;
        var sumSquares = Rational.Zero;

        for (int i = 0; i < samples; i++)
        {
            var r = new Rational(random.Next(1_000_000), 1_000_000);
            var fx = function(a + r * (b - a));
            sum += fx;
            sumSquares += fx * fx;
        }

        var mean = sum / new Rational(samples);
        var result = (b - a) * mean;
        var variance = sumSquares / new Rational(samples) - mean * mean;
        if (variance.IsNegative)
        {
            variance = Rational.Zero;
        }

        var error = Rational.Abs(b - a) * RationalMath.Sqrt(variance / new Rational(samples), 15);
        if (Steps.IsRecording)
        {
            Rule("Mean of the integrand at random points times the interval length", @"I \approx (b-a)\,\frac1N\sum_{i=1}^N f(x_i),\quad \text{error} \approx (b-a)\frac{\sigma}{\sqrt N}", "Monte Carlo integration");
            NumericHelpers.Value("Estimate", "I", result);
            NumericHelpers.Value("Standard error", @"\varepsilon", error);
        }
        return new IntegrationResult(result, error, samples, QuadratureMethod.MonteCarlo);
    }

    // ------------------------------------------------------------------ Expression overloads

    /// <summary>Trapezoidal rule for a symbolic integrand.</summary>
    /// <param name="function">The integrand.</param>
    /// <param name="variable">Its variable.</param>
    /// <param name="a">Lower limit.</param>
    /// <param name="b">Upper limit.</param>
    /// <param name="n">Number of subintervals.</param>
    /// <param name="context">Constants, user functions, accuracy.</param>
    public static IntegrationResult TrapezoidalRule(Expression function, Expression variable, Rational a, Rational b, int n, EvaluationContext? context = null) =>
        TrapezoidalRule(NumericHelpers.Func1(function, variable, context), a, b, n);

    /// <summary>Midpoint rule for a symbolic integrand.</summary>
    public static IntegrationResult MidpointRule(Expression function, Expression variable, Rational a, Rational b, int n, EvaluationContext? context = null) =>
        MidpointRule(NumericHelpers.Func1(function, variable, context), a, b, n);

    /// <summary>Simpson's rule for a symbolic integrand.</summary>
    public static IntegrationResult SimpsonsRule(Expression function, Expression variable, Rational a, Rational b, int n, EvaluationContext? context = null) =>
        SimpsonsRule(NumericHelpers.Func1(function, variable, context), a, b, n);

    /// <summary>Simpson's 3/8 rule for a symbolic integrand.</summary>
    public static IntegrationResult Simpsons38Rule(Expression function, Expression variable, Rational a, Rational b, int n, EvaluationContext? context = null) =>
        Simpsons38Rule(NumericHelpers.Func1(function, variable, context), a, b, n);

    /// <summary>Romberg integration for a symbolic integrand.</summary>
    public static IntegrationResult RombergIntegration(Expression function, Expression variable, Rational a, Rational b,
        int maxIterations = 10, Rational tolerance = default, EvaluationContext? context = null) =>
        RombergIntegration(NumericHelpers.Func1(function, variable, context), a, b, maxIterations, tolerance);

    /// <summary>Adaptive Simpson quadrature for a symbolic integrand.</summary>
    public static IntegrationResult AdaptiveQuadrature(Expression function, Expression variable, Rational a, Rational b,
        Rational tolerance = default, int maxDepth = 10, EvaluationContext? context = null) =>
        AdaptiveQuadrature(NumericHelpers.Func1(function, variable, context), a, b, tolerance, maxDepth);

    /// <summary>Monte Carlo integration for a symbolic integrand (see the delegate overload).</summary>
    public static IntegrationResult MonteCarloIntegration(Expression function, Expression variable, Rational a, Rational b,
        int samples = 10000, int? seed = null, EvaluationContext? context = null) =>
        MonteCarloIntegration(NumericHelpers.Func1(function, variable, context), a, b, samples, seed);

    /// <summary>Gauss-Legendre quadrature for a symbolic integrand.</summary>
    public static IntegrationResult GaussLegendre(Expression function, Expression variable, Rational a, Rational b,
        int n = 3, EvaluationContext? context = null) =>
        GaussianQuadrature.GaussLegendre(NumericHelpers.Func1(function, variable, context), a, b, n, context);

    /// <summary>Gauss-Kronrod quadrature for a symbolic integrand.</summary>
    public static IntegrationResult GaussKronrod(Expression function, Expression variable, Rational a, Rational b,
        int n = 7, EvaluationContext? context = null) =>
        GaussianQuadrature.GaussKronrod(NumericHelpers.Func1(function, variable, context), a, b, n, context);

    /// <summary>Clenshaw-Curtis quadrature for a symbolic integrand.</summary>
    public static IntegrationResult ClenshawCurtis(Expression function, Expression variable, Rational a, Rational b,
        int n = 16, EvaluationContext? context = null) =>
        GaussianQuadrature.ClenshawCurtis(NumericHelpers.Func1(function, variable, context), a, b, n, context);
}
