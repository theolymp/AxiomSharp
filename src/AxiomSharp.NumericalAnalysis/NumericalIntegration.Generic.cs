using AxiomSharp.Calculus;
using System.Numerics;

namespace AxiomSharp.NumericalAnalysis;

// Approximate overloads over every number type with roots (double, float, Half, Real). The Rational overloads stay the
// exact default with worked-solution steps; integer bounds (no IRootFunctions) bind to them.
public static partial class NumericalIntegration
{
    /// <summary>The result of a quadrature in <typeparamref name="T"/>: the value, the error estimate, the number of function evaluations.</summary>
    public sealed record IntegrationResult<T>(T Value, T Error, int FunctionEvaluations, QuadratureMethod Method)
    {
        /// <summary>The rule as readable text.</summary>
        public string Description { get => _description ?? Method.Describe(); init => _description = value; }

        private readonly string? _description;
    }

    /// <summary>
    /// The composite trapezoidal rule $T_n=h\left[\tfrac12 f_0+f_1+\dots+f_{n-1}+\tfrac12 f_n\right]$, $h=\frac{b-a}{n}$, in
    /// <typeparamref name="T"/>; <c>Error</c> is the Richardson estimate of the rational overload (compare with
    /// $T_{n/2}$ for even $n$, else with $T_{2n}$), not a bound.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="n"/> is not positive.</exception>
    public static IntegrationResult<T> TrapezoidalRule<T>(Func<T, T> function, T a, T b, int n) where T : INumber<T>, IRootFunctions<T>
    {
        if (n <= 0)
        {
            throw new ArgumentException("Number of intervals must be positive");
        }

        var h = (b - a) / T.CreateChecked(n);
        var two = T.CreateChecked(2);
        var sum = (function(a) + function(b)) / two;
        var coarseSum = sum;
        for (int i = 1; i < n; i++)
        {
            var y = function(a + T.CreateChecked(i) * h);
            sum += y;
            if (i % 2 == 0)
            {
                coarseSum += y;
            }
        }

        var result = h * sum;
        if (n % 2 == 0)
        {
            return new(result, T.Abs(result - two * h * coarseSum) / T.CreateChecked(3), n + 1, QuadratureMethod.Trapezoidal);
        }

        var midpoints = T.Zero;
        for (int i = 0; i < n; i++)
        {
            midpoints += function(a + T.CreateChecked(2 * i + 1) * h / two);
        }

        return new(result, T.Abs(result - h * midpoints) * two / T.CreateChecked(3), 2 * n + 1, QuadratureMethod.Trapezoidal);
    }

    /// <summary>
    /// Simpson's rule $S_n=\frac{h}{3}\left[f_0+4f_1+2f_2+\dots+4f_{n-1}+f_n\right]$ ($n$ even) in <typeparamref name="T"/>,
    /// exact up to degree 3; <c>Error</c> is the Richardson estimate of the rational overload (compare with
    /// $S_{n/2}$ if $4$ divides $n$, else with $S_{2n}$), not a bound.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="n"/> is not positive and even.</exception>
    public static IntegrationResult<T> SimpsonsRule<T>(Func<T, T> function, T a, T b, int n) where T : INumber<T>, IRootFunctions<T>
    {
        if (n <= 0 || n % 2 != 0)
        {
            throw new ArgumentException("Number of intervals must be positive and even");
        }

        var h = (b - a) / T.CreateChecked(n);
        T four = T.CreateChecked(4), two = T.CreateChecked(2);
        var ends = function(a) + function(b);
        T odd = T.Zero, twiceOdd = T.Zero, fourth = T.Zero;   // interior nodes i odd, 2 mod 4, 0 mod 4
        for (int i = 1; i < n; i++)
        {
            var y = function(a + T.CreateChecked(i) * h);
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

        var result = h * (ends + four * odd + two * (twiceOdd + fourth)) / T.CreateChecked(3);
        if (n % 4 == 0)
        {
            var coarse = two * h * (ends + four * twiceOdd + two * fourth) / T.CreateChecked(3);
            return new(result, T.Abs(result - coarse) / T.CreateChecked(15), n + 1, QuadratureMethod.Simpson);
        }

        var midpoints = T.Zero;
        for (int i = 0; i < n; i++)
        {
            midpoints += function(a + T.CreateChecked(2 * i + 1) * h / two);
        }

        var fine = h * (ends + four * midpoints + two * (odd + twiceOdd + fourth)) / T.CreateChecked(6);
        return new(result, T.Abs(result - fine) * T.CreateChecked(16) / T.CreateChecked(15), 2 * n + 1, QuadratureMethod.Simpson);
    }

    /// <summary>
    /// Romberg integration in <typeparamref name="T"/>: Richardson extrapolation of trapezoid sums, $R_{i,0}=T_{2^i}$,
    /// $R_{i,j}=\frac{4^jR_{i,j-1}-R_{i-1,j-1}}{4^j-1}$. Stops when $|R_{ii}-R_{i-1,i-1}|$ is below the tolerance (default
    /// $10^{-12}$); <c>Error</c> is this difference.
    /// </summary>
    public static IntegrationResult<T> RombergIntegration<T>(Func<T, T> function, T a, T b, int maxIterations = 10, T tolerance = default!)
        where T : INumber<T>, IRootFunctions<T>
    {
        var tol = T.IsZero(tolerance) ? T.CreateChecked(1e-12) : T.Abs(tolerance);
        var two = T.CreateChecked(2);
        var h = b - a;
        var previous = new[] { h * (function(a) + function(b)) / two };
        int evaluations = 2;
        for (int i = 1; i <= maxIterations; i++)
        {
            h /= two;
            var sum = T.Zero;
            for (int k = 1; k < 1 << i; k += 2)
            {
                sum += function(a + T.CreateChecked(k) * h);
            }

            evaluations += 1 << (i - 1);
            var row = new T[i + 1];
            row[0] = previous[0] / two + h * sum;
            var power = T.One;
            for (int j = 1; j <= i; j++)
            {
                power *= T.CreateChecked(4);
                row[j] = (power * row[j - 1] - previous[j - 1]) / (power - T.One);
            }
            var error = T.Abs(row[i] - previous[i - 1]);
            if (error < tol)
            {
                return new(row[i], error, evaluations, QuadratureMethod.Romberg);
            }

            previous = row;
        }
        return new(previous[^1], T.Abs(previous[^1] - previous[^2]), evaluations, QuadratureMethod.Romberg);
    }

    public static partial class GaussianQuadrature
    {
        /// <summary>
        /// Gauss–Legendre quadrature with $n\ge1$ points in <typeparamref name="T"/>:
        /// $\int_a^b f\,dx\approx\frac{b-a}{2}\sum_i w_i\,f\!\left(\frac{b-a}{2}t_i+\frac{a+b}{2}\right)$, exact up to degree $2n-1$.
        /// The nodes $t_i$ (roots of $P_n$) are refined by Newton's method in <typeparamref name="T"/> from the double estimate
        /// $\cos\frac{\pi(i+3/4)}{n+1/2}$, the weights are $w_i=\frac{2}{(1-t_i^2)P_n'(t_i)^2}$. <c>Error</c> is $|G_n-G_{n+1}|$.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="n"/> is less than 1.</exception>
        public static IntegrationResult<T> GaussLegendre<T>(Func<T, T> function, T a, T b, int n = 3) where T : INumber<T>, IRootFunctions<T>
        {
            if (n < 1)
            {
                throw new ArgumentException("At least one node is needed", nameof(n));
            }

            var value = Sum(function, a, b, n);
            var next = Sum(function, a, b, n + 1);
            return new(value, T.Abs(next - value), 2 * n + 1, QuadratureMethod.GaussianQuadrature) { Description = $"Gauss-Legendre ({n})" };
        }

        private static T Sum<T>(Func<T, T> function, T a, T b, int n) where T : INumber<T>, IRootFunctions<T>
        {
            T two = T.CreateChecked(2), half = (b - a) / two, mid = (a + b) / two, eps = T.CreateChecked(1e-30), sum = T.Zero;
            for (int i = 0; i < n; i++)
            {
                var t = T.CreateChecked(Math.Cos(Math.PI * (i + 0.75) / (n + 0.5)));
                T dp = T.One;
                for (int k = 0; k < 100; k++)
                {
                    // P_n and P_n' by the three-term recurrence (j+1) P_{j+1} = (2j+1) t P_j - j P_{j-1}
                    T p0 = T.One, p1 = t;
                    for (int j = 1; j < n; j++)
                    {
                        (p0, p1) = (p1, (T.CreateChecked(2 * j + 1) * t * p1 - T.CreateChecked(j) * p0) / T.CreateChecked(j + 1));
                    }

                    dp = T.CreateChecked(n) * (t * p1 - p0) / (t * t - T.One);
                    var step = p1 / dp;
                    t -= step;
                    if (T.Abs(step) <= eps * (T.One + T.Abs(t)))
                    {
                        break;
                    }
                }
                sum += two / ((T.One - t * t) * dp * dp) * function(half * t + mid);
            }
            return half * sum;
        }
    }
}
