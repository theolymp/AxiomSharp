using AxiomSharp.Calculus;
using System.Numerics;

namespace AxiomSharp.NumericalAnalysis;

// Double-exponential quadrature over every number type with hyperbolic functions (double, float, Half, Real).
public static partial class NumericalIntegration
{
    /// <summary>
    /// Tanh-sinh quadrature in <typeparamref name="T"/>: $x=\frac{a+b}{2}+\frac{b-a}{2}\tanh\left(\frac{\pi}{2}\sinh t\right)$,
    /// trapezoidal sums in $t$ with the step halved until two sums differ by less than <paramref name="tolerance"/>
    /// (default $10^{-12}$). End points are never evaluated and their distance is computed without cancellation, so
    /// integrable end-point singularities such as $\frac{1}{\sqrt{x}}$ are fine; non-finite values are skipped.
    /// </summary>
    public static IntegrationResult<T> DoubleExponentialQuadrature<T>(Func<T, T> function, T a, T b, T tolerance = default!,
        int maxLevel = 12) where T : INumber<T>, IRootFunctions<T>, IHyperbolicFunctions<T>, IExponentialFunctions<T>
    {
        T two = T.CreateChecked(2), d = (b - a) / two, c = (a + b) / two;
        return DeSum(t =>
        {
            // x = b - d delta and a + d delta with delta = 1 - tanh u = 2/(e^{2u}+1), weight d (pi/2) cosh t sech^2 u
            T u = T.Pi / two * T.Sinh(t), delta = two / (T.Exp(two * u) + T.One), cu = T.Cosh(u);
            T w = d * T.Pi / two * T.Cosh(t) / (cu * cu);
            return (b - d * delta, a + d * delta, w, d * delta == T.Zero || T.IsZero(w));
        }, function, c, d * T.Pi / two, tolerance, maxLevel, QuadratureMethod.TanhSinh);
    }

    /// <summary>
    /// Sinh-sinh quadrature over $(-\infty,\infty)$ in <typeparamref name="T"/>: $x=\sinh\left(\frac{\pi}{2}\sinh t\right)$
    /// with weight $\frac{\pi}{2}\cosh t\cosh\left(\frac{\pi}{2}\sinh t\right)$; for integrands that decay at least like
    /// $|x|^{-1-\varepsilon}$.
    /// </summary>
    public static IntegrationResult<T> DoubleExponentialRealLine<T>(Func<T, T> function, T tolerance = default!, int maxLevel = 12)
        where T : INumber<T>, IRootFunctions<T>, IHyperbolicFunctions<T>, IExponentialFunctions<T>
    {
        var halfPi = T.Pi / T.CreateChecked(2);
        return DeSum(t =>
        {
            T u = halfPi * T.Sinh(t), x = T.Sinh(u), w = halfPi * T.Cosh(t) * T.Cosh(u);
            return (x, -x, w, !T.IsFinite(x) || !T.IsFinite(w));
        }, function, T.Zero, halfPi, tolerance, maxLevel, QuadratureMethod.SinhSinh);
    }

    // trapezoidal sum h (w0 f(x0) + sum_k w_k (f(x_k^+) + f(x_k^-))) over t = k h, refined by halving h
    private static IntegrationResult<T> DeSum<T>(Func<T, (T Plus, T Minus, T Weight, bool Stop)> node, Func<T, T> f, T x0, T w0,
        T tolerance, int maxLevel, QuadratureMethod method) where T : INumber<T>
    {
        var tol = T.IsZero(tolerance) ? T.CreateChecked(1e-12) : T.Abs(tolerance);
        int evaluations = 0;
        T Eval(T x) { evaluations++; var y = f(x); return T.IsFinite(y) ? y : T.Zero; }
        T tMax = T.CreateChecked(6), h = T.One, sum = w0 * Eval(x0), previous = T.Zero, estimate = T.Zero, error = T.Zero;
        for (int level = 0; level <= maxLevel; level++)
        {
            // at level 0 all k h with k >= 1; afterwards only the new odd multiples of the halved step
            T step = level == 0 ? h : h + h;
            for (T t = h; t <= tMax; t += step)
            {
                var (plus, minus, w, stop) = node(t);
                if (stop)
                {
                    break;
                }

                sum += w * (Eval(plus) + Eval(minus));
            }
            estimate = h * sum;
            error = T.Abs(estimate - previous);
            if (level > 2 && error < tol)
            {
                return new(estimate, error, evaluations, method);
            }

            previous = estimate;
            h /= T.CreateChecked(2);
        }
        return new(estimate, error, evaluations, method);
    }
}
