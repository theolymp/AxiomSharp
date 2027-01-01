using System.Numerics;

namespace AxiomSharp.NumericalAnalysis;

// Approximate overloads over every number type with roots (double, float, Half, Real). The Rational overloads stay the
// exact default with worked-solution steps; integer arguments (no IRootFunctions) bind to them.
public static partial class RootFinding
{
    /// <summary>The result of a root search in <typeparamref name="T"/>: the root, $f$ there, the iterations and whether the tolerance was met.</summary>
    public sealed record RootResult<T>(T Root, T FunctionValue, int Iterations, bool Converged, RootFindingMethod Method)
    {
        /// <summary>The method as readable text.</summary>
        public string Description { get => _description ?? Method.Describe(); init => _description = value; }

        private readonly string? _description;
    }

    // default(T) tolerance: 1e-12 (Half and float cannot reach it and stop at maxIterations or a stalled step)
    private static T TolOf<T>(T tolerance) where T : INumber<T> =>
        T.IsZero(tolerance) ? T.CreateChecked(1e-12) : T.Abs(tolerance);

    /// <summary>
    /// Bisection on $[a,b]$ with $f(a)f(b) \le 0$ in <typeparamref name="T"/>: $|x_n-\xi| \le \frac{b-a}{2^{n}}$.
    /// Stops when $|f(m)| \lt$ tolerance or $b-a \lt$ tolerance.
    /// </summary>
    /// <exception cref="ArgumentException">$f$ has the same sign at both ends.</exception>
    public static RootResult<T> Bisection<T>(Func<T, T> function, T a, T b, T tolerance = default!, int maxIterations = 100)
        where T : INumber<T>, IRootFunctions<T>
    {
        var tol = TolOf(tolerance);
        T fa = function(a), fb = function(b);
        if (T.Sign(fa) * T.Sign(fb) > 0)
        {
            throw new ArgumentException("Function must have opposite signs at endpoints");
        }

        if (T.IsZero(fa))
        {
            return new(a, fa, 0, true, RootFindingMethod.Bisection);
        }

        if (T.IsZero(fb))
        {
            return new(b, fb, 0, true, RootFindingMethod.Bisection);
        }

        var two = T.CreateChecked(2);
        T mid = (a + b) / two, fmid = function(mid);
        int k = 0;
        while (T.Abs(b - a) > tol && k < maxIterations)
        {
            mid = (a + b) / two;
            fmid = function(mid);
            if (T.Abs(fmid) < tol)
            {
                break;
            }

            if (T.Sign(fa) * T.Sign(fmid) < 0) { b = mid; } else { a = mid; fa = fmid; }
            k++;
        }
        return new(mid, fmid, k, T.Abs(fmid) < tol || T.Abs(b - a) <= tol, RootFindingMethod.Bisection);
    }

    /// <summary>
    /// Newton's method $x_{k+1}=x_k-\frac{f(x_k)}{f'(x_k)}$ in <typeparamref name="T"/> (quadratic convergence at a simple root).
    /// Converged means $|f(x)| \lt$ tolerance or a step shorter than the tolerance; stops unconverged if $f'(x_k)=0$.
    /// </summary>
    public static RootResult<T> NewtonRaphson<T>(Func<T, T> function, Func<T, T> derivative, T initialGuess,
        T tolerance = default!, int maxIterations = 100) where T : INumber<T>, IRootFunctions<T>
    {
        var tol = TolOf(tolerance);
        T x = initialGuess, fx = function(x);
        for (int k = 0; k < maxIterations; k++)
        {
            if (T.Abs(fx) < tol)
            {
                return new(x, fx, k, true, RootFindingMethod.NewtonRaphson);
            }

            var d = derivative(x);
            if (T.IsZero(d))
            {
                return new(x, fx, k, false, RootFindingMethod.NewtonRaphson);
            }

            var step = fx / d;
            x -= step;
            fx = function(x);
            if (T.Abs(step) < tol)
            {
                return new(x, fx, k + 1, true, RootFindingMethod.NewtonRaphson);
            }
        }
        return new(x, fx, maxIterations, T.Abs(fx) < tol, RootFindingMethod.NewtonRaphson);
    }

    /// <summary>
    /// The secant method $x_{k+1}=x_k-f(x_k)\frac{x_k-x_{k-1}}{f(x_k)-f(x_{k-1})}$ in <typeparamref name="T"/>
    /// (order $\frac{1+\sqrt5}{2}$ at a simple root, no derivative needed).
    /// </summary>
    public static RootResult<T> SecantMethod<T>(Func<T, T> function, T x0, T x1, T tolerance = default!, int maxIterations = 100)
        where T : INumber<T>, IRootFunctions<T>
    {
        var tol = TolOf(tolerance);
        T f0 = function(x0), f1 = function(x1);
        for (int k = 0; k < maxIterations; k++)
        {
            if (T.Abs(f1) < tol)
            {
                return new(x1, f1, k, true, RootFindingMethod.Secant);
            }

            if (f1 == f0)
            {
                return new(x1, f1, k, false, RootFindingMethod.Secant);
            }

            var x2 = x1 - f1 * (x1 - x0) / (f1 - f0);
            (x0, f0, x1) = (x1, f1, x2);
            f1 = function(x1);
            if (T.Abs(x1 - x0) < tol)
            {
                return new(x1, f1, k + 1, true, RootFindingMethod.Secant);
            }
        }
        return new(x1, f1, maxIterations, T.Abs(f1) < tol, RootFindingMethod.Secant);
    }

    /// <summary>
    /// Brent's method in <typeparamref name="T"/>: inverse quadratic interpolation or a secant step inside a guaranteed
    /// bracket $[b,c]$ with $f(b)f(c)\le0$, a bisection step whenever the interpolated step would leave the bracket or shrink
    /// too slowly; superlinear for smooth $f$ and never worse than bisection.
    /// </summary>
    /// <exception cref="ArgumentException">$f$ has the same sign at both ends.</exception>
    public static RootResult<T> BrentMethod<T>(Func<T, T> function, T a, T b, T tolerance = default!, int maxIterations = 100)
        where T : INumber<T>, IRootFunctions<T>
    {
        var tol = TolOf(tolerance);
        T fa = function(a), fb = function(b);
        if (T.Sign(fa) * T.Sign(fb) > 0)
        {
            throw new ArgumentException("Function must have opposite signs at endpoints");
        }

        T two = T.CreateChecked(2), three = T.CreateChecked(3);
        T c = a, fc = fa, d = b - a, e = d;
        for (int k = 0; k < maxIterations; k++)
        {
            if (T.Sign(fb) * T.Sign(fc) > 0) { c = a; fc = fa; d = e = b - a; }
            if (T.Abs(fc) < T.Abs(fb)) { (a, b, c) = (b, c, b); (fa, fb, fc) = (fb, fc, fb); }
            var m = (c - b) / two;
            if (T.Abs(fb) < tol || T.Abs(m) <= tol)
            {
                return new(b, fb, k, true, RootFindingMethod.Brent);
            }

            if (T.Abs(e) >= tol && T.Abs(fa) > T.Abs(fb))
            {
                T p, q, s = fb / fa;
                if (a == c) { p = two * m * s; q = T.One - s; }
                else
                {
                    T qa = fa / fc, r = fb / fc;
                    p = s * (two * m * qa * (qa - r) - (b - a) * (r - T.One));
                    q = (qa - T.One) * (r - T.One) * (s - T.One);
                }
                if (p > T.Zero)
                {
                    q = -q;
                }
                else
                {
                    p = -p;
                }

                if (two * p < T.Min(three * m * q - T.Abs(tol * q), T.Abs(e * q))) { e = d; d = p / q; }
                else { d = m; e = m; }
            }
            else { d = m; e = m; }
            (a, fa) = (b, fb);
            b += T.Abs(d) > tol ? d : (m > T.Zero ? tol : -tol);
            fb = function(b);
        }
        return new(b, fb, maxIterations, T.Abs(fb) < tol, RootFindingMethod.Brent);
    }

    /// <summary>
    /// Regula falsi in <typeparamref name="T"/>: the secant through $(a,f(a))$ and $(b,f(b))$ cuts the bracket at
    /// $c=b-f(b)\frac{b-a}{f(b)-f(a)}$, and the sub-bracket with the sign change is kept (the Illinois variant halves the
    /// retained end value when the same end survives twice, so the convergence stays superlinear).
    /// </summary>
    /// <exception cref="ArgumentException">$f$ has the same sign at both ends.</exception>
    public static RootResult<T> RegulaFalsi<T>(Func<T, T> function, T a, T b, T tolerance = default!, int maxIterations = 100)
        where T : INumber<T>, IRootFunctions<T>
    {
        var tol = TolOf(tolerance);
        T fa = function(a), fb = function(b);
        if (T.Sign(fa) * T.Sign(fb) > 0)
        {
            throw new ArgumentException("Function must have opposite signs at endpoints");
        }

        T c = b, fc = fb, two = T.CreateChecked(2);
        int side = 0;
        for (int k = 0; k < maxIterations; k++)
        {
            c = b - fb * (b - a) / (fb - fa);
            fc = function(c);
            if (T.Abs(fc) < tol || T.Abs(b - a) < tol)
            {
                return new(c, fc, k + 1, true, RootFindingMethod.RegulaFalsi);
            }

            if (T.Sign(fc) == T.Sign(fb)) { b = c; fb = fc; if (side == -1) { fa /= two; } side = -1; }
            else { a = c; fa = fc; if (side == 1) { fb /= two; } side = 1; }
        }
        return new(c, fc, maxIterations, T.Abs(fc) < tol, RootFindingMethod.RegulaFalsi);
    }

    /// <summary>
    /// Ridders' method in <typeparamref name="T"/>: from the bracket $[a,b]$ and its midpoint $m$ the exponential fit gives
    /// $x=m+(m-a)\frac{\operatorname{sign}(f(a)-f(b))\,f(m)}{\sqrt{f(m)^2-f(a)f(b)}}$, which stays in the bracket;
    /// quadratic convergence per step.
    /// </summary>
    /// <exception cref="ArgumentException">$f$ has the same sign at both ends.</exception>
    public static RootResult<T> Ridders<T>(Func<T, T> function, T a, T b, T tolerance = default!, int maxIterations = 100)
        where T : INumber<T>, IRootFunctions<T>
    {
        var tol = TolOf(tolerance);
        T fa = function(a), fb = function(b);
        if (T.Sign(fa) * T.Sign(fb) > 0)
        {
            throw new ArgumentException("Function must have opposite signs at endpoints");
        }

        if (T.IsZero(fa))
        {
            return new(a, fa, 0, true, RootFindingMethod.Ridders);
        }

        if (T.IsZero(fb))
        {
            return new(b, fb, 0, true, RootFindingMethod.Ridders);
        }

        T x = a, fx = fa, two = T.CreateChecked(2);
        for (int k = 0; k < maxIterations; k++)
        {
            var m = (a + b) / two;
            var fm = function(m);
            var root = T.Sqrt(fm * fm - fa * fb);
            if (T.IsZero(root))
            {
                return new(m, fm, k + 1, T.Abs(fm) < tol, RootFindingMethod.Ridders);
            }

            x = m + (m - a) * T.CreateChecked(T.Sign(fa - fb)) * fm / root;
            fx = function(x);
            if (T.Abs(fx) < tol)
            {
                return new(x, fx, k + 1, true, RootFindingMethod.Ridders);
            }

            if (T.Sign(fm) != T.Sign(fx)) { a = m; fa = fm; b = x; fb = fx; }
            else if (T.Sign(fa) != T.Sign(fx)) { b = x; fb = fx; }
            else { a = x; fa = fx; }
            if (T.Abs(b - a) < tol)
            {
                return new(x, fx, k + 1, true, RootFindingMethod.Ridders);
            }
        }
        return new(x, fx, maxIterations, T.Abs(fx) < tol, RootFindingMethod.Ridders);
    }
}
