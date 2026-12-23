using System.Numerics;

namespace AxiomSharp.NumericalAnalysis;

// Approximate overloads over every number type with roots (double, float, Half, Real). The Rational overloads stay the
// exact default; integer arguments (no IRootFunctions) bind to them.
public static partial class AdvancedNumericalMethods
{
    public static partial class NumericalDifferentiation
    {
        // default(T) step: c (1 + |x|) with c = 1e-5 for the O(h^2) and 1e-3 for the O(h^4) formulas (near the optimum for double)
        private static T StepOf<T>(T h, T x, double c) where T : INumber<T> =>
            T.IsZero(h) ? T.CreateChecked(c) * (T.One + T.Abs(x)) : h;

        /// <summary>Forward difference $f'(x)\approx\frac{f(x+h)-f(x)}{h}$ in <typeparamref name="T"/>, error $O(h)$.</summary>
        public static T ForwardDifference<T>(Func<T, T> f, T x, T h) where T : INumber<T>, IRootFunctions<T> =>
            (f(x + h) - f(x)) / h;

        /// <summary>Backward difference $f'(x)\approx\frac{f(x)-f(x-h)}{h}$ in <typeparamref name="T"/>, error $O(h)$.</summary>
        public static T BackwardDifference<T>(Func<T, T> f, T x, T h) where T : INumber<T>, IRootFunctions<T> =>
            (f(x) - f(x - h)) / h;

        /// <summary>
        /// Central difference $f'(x)\approx\frac{f(x+h)-f(x-h)}{2h}$ in <typeparamref name="T"/>, error $O(h^2)$;
        /// without <paramref name="h"/> the step is $10^{-5}(1+|x|)$.
        /// </summary>
        public static T CentralDifference<T>(Func<T, T> f, T x, T h = default!) where T : INumber<T>, IRootFunctions<T>
        {
            h = StepOf(h, x, 1e-5);
            return (f(x + h) - f(x - h)) / (h + h);
        }

        /// <summary>
        /// Five-point stencil $f'(x)\approx\frac{-f(x+2h)+8f(x+h)-8f(x-h)+f(x-2h)}{12h}$ in <typeparamref name="T"/>,
        /// error $O(h^4)$; without <paramref name="h"/> the step is $10^{-3}(1+|x|)$.
        /// </summary>
        public static T FivePointStencil<T>(Func<T, T> f, T x, T h = default!) where T : INumber<T>, IRootFunctions<T>
        {
            h = StepOf(h, x, 1e-3);
            T two = T.CreateChecked(2), eight = T.CreateChecked(8);
            return (-f(x + two * h) + eight * f(x + h) - eight * f(x - h) + f(x - two * h)) / (T.CreateChecked(12) * h);
        }

        /// <summary>
        /// Second derivative $f''(x)\approx\frac{f(x+h)-2f(x)+f(x-h)}{h^2}$ in <typeparamref name="T"/>, error $O(h^2)$;
        /// without <paramref name="h"/> the step is $10^{-4}(1+|x|)$.
        /// </summary>
        public static T SecondDerivative<T>(Func<T, T> f, T x, T h = default!) where T : INumber<T>, IRootFunctions<T>
        {
            h = StepOf(h, x, 1e-4);
            return (f(x + h) - T.CreateChecked(2) * f(x) + f(x - h)) / (h * h);
        }

        /// <summary>
        /// Richardson extrapolation in <typeparamref name="T"/>: $D=D_2+\frac{D_2-D_1}{2^{p}-1}$ with the central differences
        /// $D_1=D(h)$, $D_2=D(h/2)$ and error order $p$ (<paramref name="order"/>).
        /// </summary>
        public static T RichardsonExtrapolation<T>(Func<T, T> f, T x, T h, int order = 2) where T : INumber<T>, IRootFunctions<T>
        {
            var two = T.CreateChecked(2);
            var d1 = (f(x + h) - f(x - h)) / (two * h);
            var d2 = (f(x + h / two) - f(x - h / two)) / h;
            return d2 + (d2 - d1) / (T.CreateChecked(Math.Pow(2, order)) - T.One);
        }
    }

    public static partial class OptimizationAlgorithms
    {
        /// <summary>
        /// Golden section search in <typeparamref name="T"/>: shrinks $[a,b]$ by $\frac{\sqrt5-1}{2}\approx0.618$ per step for
        /// a unimodal $f$ until it is shorter than the tolerance (default $10^{-12}$) and returns the midpoint of the final interval.
        /// </summary>
        public static T GoldenSectionSearch<T>(Func<T, T> f, T a, T b, T tolerance = default!) where T : INumber<T>, IRootFunctions<T>
        {
            var tol = T.IsZero(tolerance) ? T.CreateChecked(1e-12) : T.Abs(tolerance);
            var two = T.CreateChecked(2);
            var invPhi = (T.Sqrt(T.CreateChecked(5)) - T.One) / two;
            T c = b - invPhi * (b - a), d = a + invPhi * (b - a);
            T fc = f(c), fd = f(d);
            for (int k = 0; k < 10_000 && T.Abs(b - a) > tol; k++)
            {
                if (fc < fd) { b = d; d = c; fd = fc; c = b - invPhi * (b - a); fc = f(c); }
                else { a = c; c = d; fc = fd; d = a + invPhi * (b - a); fd = f(d); }
            }
            return (a + b) / two;
        }

        /// <summary>
        /// The Nelder–Mead simplex search in <typeparamref name="T"/> from <paramref name="start"/> (simplex edge
        /// <paramref name="step"/>, default 1): reflection $\alpha=1$, expansion $\gamma=2$, contraction $\rho=\tfrac12$,
        /// shrink $\sigma=\tfrac12$. Stops when the spread of the vertex values and the simplex diameter are both below the
        /// tolerance (default $10^{-12}$). Derivative-free, no convergence guarantee for general $f$.
        /// </summary>
        public static T[] NelderMead<T>(Func<T[], T> f, T[] start, T tolerance = default!, int maxIterations = 1000, T step = default!)
            where T : INumber<T>, IRootFunctions<T>
        {
            var tol = T.IsZero(tolerance) ? T.CreateChecked(1e-12) : T.Abs(tolerance);
            if (T.IsZero(step))
            {
                step = T.One;
            }

            int n = start.Length;
            T half = T.One / T.CreateChecked(2), two = T.CreateChecked(2);
            var x = new T[n + 1][];
            var fx = new T[n + 1];
            for (int i = 0; i <= n; i++)
            {
                x[i] = (T[])start.Clone();
                if (i > 0)
                {
                    x[i][i - 1] += step;
                }

                fx[i] = f(x[i]);
            }
            T[] Along(T[] from, T[] to, T t) { var r = new T[n]; for (int j = 0; j < n; j++) { r[j] = from[j] + t * (to[j] - from[j]); } return r; }
            for (int k = 0; k < maxIterations; k++)
            {
                var order = Enumerable.Range(0, n + 1).OrderBy(i => fx[i]).ToArray();
                x = [.. order.Select(i => x[i])];
                fx = [.. order.Select(i => fx[i])];
                var diameter = T.Zero;
                for (int i = 1; i <= n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        diameter = T.Max(diameter, T.Abs(x[i][j] - x[0][j]));
                    }
                }

                if (T.Abs(fx[n] - fx[0]) < tol && diameter < tol)
                {
                    break;
                }

                var centroid = new T[n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        centroid[j] += x[i][j] / T.CreateChecked(n);
                    }
                }

                var reflected = Along(centroid, x[n], -T.One);
                var fr = f(reflected);
                if (fr < fx[0])
                {
                    var expanded = Along(centroid, x[n], -two);
                    var fe = f(expanded);
                    (x[n], fx[n]) = fe < fr ? (expanded, fe) : (reflected, fr);
                }
                else if (fr < fx[n - 1])
                {
                    (x[n], fx[n]) = (reflected, fr);
                }
                else
                {
                    var contracted = fr < fx[n] ? Along(centroid, reflected, half) : Along(centroid, x[n], half);
                    var fc = f(contracted);
                    if (fc < T.Min(fr, fx[n]))
                    {
                        (x[n], fx[n]) = (contracted, fc);
                    }
                    else
                    {
                        for (int i = 1; i <= n; i++) { x[i] = Along(x[0], x[i], half); fx[i] = f(x[i]); }
                    }
                }
            }
            return x[Enumerable.Range(0, n + 1).MinBy(i => fx[i])];
        }
    }
}
