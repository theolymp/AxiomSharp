using System.Runtime.InteropServices;
using System.Collections.Immutable;
using System.Numerics;

namespace AxiomSharp.Optimization;

// Approximate overloads over every number type with roots (double, float, Half, Real) for objectives given as delegates.
// The Expression overloads stay the exact default with symbolic gradients.
public static partial class UnconstrainedOptimization
{
    /// <summary>The result of a minimisation in <typeparamref name="T"/>: the point, $f$ there, the iterations and whether the gradient test was met.</summary>
    public sealed partial record OptimizationResult<T>(ImmutableArray<T> Point, T Value, int Iterations, bool Converged, OptimizationMethod Method)
    {
        /// <summary>The method as readable text.</summary>
        public string Description { get => _description ?? Method.Describe(); init => _description = value; }

        private readonly string? _description;
    }

    /// <summary>
    /// The BFGS quasi-Newton method in <typeparamref name="T"/> for $f$ and its gradient given as delegates: the inverse
    /// Hessian approximation is updated by $H_{k+1}=(I-\rho s y^{\top})H_k(I-\rho y s^{\top})+\rho s s^{\top}$ with
    /// $s=x_{k+1}-x_k$, $y=\nabla f_{k+1}-\nabla f_k$, $\rho=1/(y^{\top}s)$ (skipped when $y^{\top}s\le0$), and the step
    /// along $-H_k\nabla f_k$ is chosen by Armijo backtracking. Converged means $\|\nabla f\|_\infty \lt$ tolerance (default $10^{-10}$).
    /// </summary>
    public static OptimizationResult<T> BFGS<T>(Func<T[], T> f, Func<T[], T[]> gradient, T[] start, T tolerance = default!,
        int maxIterations = 1000) where T : INumber<T>, IRootFunctions<T>
    {
        var tol = T.IsZero(tolerance) ? T.CreateChecked(1e-10) : T.Abs(tolerance);
        int n = start.Length;
        var h = new T[n, n];
        for (int i = 0; i < n; i++)
        {
            h[i, i] = T.One;
        }

        var x = (T[])start.Clone();
        T fx = f(x);
        var g = gradient(x);
        T half = T.One / T.CreateChecked(2), armijo = T.CreateChecked(1e-4);
        static T Dot(T[] a, T[] b) { var s = T.Zero; for (int i = 0; i < a.Length; i++) { s += a[i] * b[i]; } return s; }
        for (int k = 0; k < maxIterations; k++)
        {
            if (g.All(v => T.Abs(v) < tol))
            {
                return new(ImmutableCollectionsMarshal.AsImmutableArray(x), fx, k, true, OptimizationMethod.Bfgs);
            }

            var p = new T[n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    p[i] -= h[i, j] * g[j];
                }
            }

            var slope = Dot(g, p);
            if (slope >= T.Zero)
            {
                // not a descent direction: restart from steepest descent
                for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) { h[i, j] = i == j ? T.One : T.Zero; } p[i] = -g[i]; }
                slope = Dot(g, p);
            }
            T t = T.One, fNew;
            T[] xNew;
            int tries = 0;
            while (true)
            {
                xNew = new T[n];
                for (int i = 0; i < n; i++)
                {
                    xNew[i] = x[i] + t * p[i];
                }

                fNew = f(xNew);
                if (fNew <= fx + armijo * t * slope || ++tries > 60)
                {
                    break;
                }

                t *= half;
            }
            var gNew = gradient(xNew);
            var s = new T[n];
            var y = new T[n];
            for (int i = 0; i < n; i++) { s[i] = xNew[i] - x[i]; y[i] = gNew[i] - g[i]; }
            var ys = Dot(y, s);
            if (ys > T.Zero)
            {
                var rho = T.One / ys;
                var hy = new T[n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        hy[i] += h[i, j] * y[j];
                    }
                }

                var yhy = Dot(y, hy);
                // expanded form of the product update (H symmetric)
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        h[i, j] += (T.One + rho * yhy) * rho * s[i] * s[j] - rho * (hy[i] * s[j] + s[i] * hy[j]);
                    }
                }
            }
            if (s.All(v => T.IsZero(v)))
            {
                return new(ImmutableCollectionsMarshal.AsImmutableArray(xNew), fNew, k + 1, gNew.All(v => T.Abs(v) < tol), OptimizationMethod.Bfgs);
            }

            (x, fx, g) = (xNew, fNew, gNew);
        }
        return new(ImmutableCollectionsMarshal.AsImmutableArray(x), fx, maxIterations, g.All(v => T.Abs(v) < tol), OptimizationMethod.Bfgs);
    }

    /// <summary>
    /// Limited-memory BFGS in <typeparamref name="T"/>: the product $H_k\nabla f_k$ is formed by the two-loop recursion from
    /// the last <paramref name="memory"/> pairs $(s_i,y_i)$ with initial scaling $\gamma=\frac{s^{\top}y}{y^{\top}y}$, so the
    /// cost per step is $O(mn)$ instead of $O(n^2)$; Armijo backtracking along the direction. Converged means
    /// $\|\nabla f\|_\infty \lt$ tolerance (default $10^{-10}$).
    /// </summary>
    public static OptimizationResult<T> LBFGS<T>(Func<T[], T> f, Func<T[], T[]> gradient, T[] start, int memory = 5,
        T tolerance = default!, int maxIterations = 1000) where T : INumber<T>, IRootFunctions<T>
    {
        var tol = T.IsZero(tolerance) ? T.CreateChecked(1e-10) : T.Abs(tolerance);
        int n = start.Length;
        var x = (T[])start.Clone();
        T fx = f(x);
        var g = gradient(x);
        var pairs = new List<(T[] S, T[] Y, T Rho)>();
        for (int k = 0; k < maxIterations; k++)
        {
            if (g.All(v => T.Abs(v) < tol))
            {
                return new(ImmutableCollectionsMarshal.AsImmutableArray(x), fx, k, true, OptimizationMethod.LimitedMemoryBfgs);
            }

            var q = (T[])g.Clone();
            var alpha = new T[pairs.Count];
            for (int i = pairs.Count - 1; i >= 0; i--)
            {
                alpha[i] = pairs[i].Rho * DotOf(pairs[i].S, q);
                for (int j = 0; j < n; j++)
                {
                    q[j] -= alpha[i] * pairs[i].Y[j];
                }
            }
            if (pairs.Count > 0)
            {
                var (sl, yl, _) = pairs[^1];
                var gamma = DotOf(sl, yl) / DotOf(yl, yl);
                for (int j = 0; j < n; j++)
                {
                    q[j] *= gamma;
                }
            }
            for (int i = 0; i < pairs.Count; i++)
            {
                var beta = pairs[i].Rho * DotOf(pairs[i].Y, q);
                for (int j = 0; j < n; j++)
                {
                    q[j] += (alpha[i] - beta) * pairs[i].S[j];
                }
            }
            var p = new T[n];
            for (int j = 0; j < n; j++)
            {
                p[j] = -q[j];
            }

            if (DotOf(g, p) >= T.Zero)
            {
                pairs.Clear(); for (int j = 0; j < n; j++)
                {
                    p[j] = -g[j];
                }
            }
            var (xNew, fNew) = Backtrack(f, x, fx, g, p);
            var gNew = gradient(xNew);
            var s = new T[n];
            var y = new T[n];
            for (int j = 0; j < n; j++) { s[j] = xNew[j] - x[j]; y[j] = gNew[j] - g[j]; }
            var ys = DotOf(y, s);
            if (ys > T.Zero)
            {
                pairs.Add((s, y, T.One / ys));
                if (pairs.Count > memory)
                {
                    pairs.RemoveAt(0);
                }
            }
            if (s.All(v => T.IsZero(v)))
            {
                return new(ImmutableCollectionsMarshal.AsImmutableArray(xNew), fNew, k + 1, gNew.All(v => T.Abs(v) < tol), OptimizationMethod.LimitedMemoryBfgs);
            }

            (x, fx, g) = (xNew, fNew, gNew);
        }
        return new(ImmutableCollectionsMarshal.AsImmutableArray(x), fx, maxIterations, g.All(v => T.Abs(v) < tol), OptimizationMethod.LimitedMemoryBfgs);
    }

    /// <summary>
    /// Nonlinear conjugate gradients in <typeparamref name="T"/> (Polak–Ribière+):
    /// $d_{k+1}=-\nabla f_{k+1}+\beta_k d_k$ with $\beta_k=\max\left(0,\frac{\nabla f_{k+1}^{\top}(\nabla f_{k+1}-\nabla f_k)}{\|\nabla f_k\|^2}\right)$,
    /// restarted with $-\nabla f$ when $d$ is not a descent direction; Armijo backtracking along $d$. Converged means
    /// $\|\nabla f\|_\infty \lt$ tolerance (default $10^{-10}$).
    /// </summary>
    public static OptimizationResult<T> ConjugateGradient<T>(Func<T[], T> f, Func<T[], T[]> gradient, T[] start,
        T tolerance = default!, int maxIterations = 1000) where T : INumber<T>, IRootFunctions<T>
    {
        var tol = T.IsZero(tolerance) ? T.CreateChecked(1e-10) : T.Abs(tolerance);
        int n = start.Length;
        var x = (T[])start.Clone();
        T fx = f(x);
        var g = gradient(x);
        var d = new T[n];
        for (int j = 0; j < n; j++)
        {
            d[j] = -g[j];
        }

        for (int k = 0; k < maxIterations; k++)
        {
            if (g.All(v => T.Abs(v) < tol))
            {
                return new(ImmutableCollectionsMarshal.AsImmutableArray(x), fx, k, true, OptimizationMethod.ConjugateGradient);
            }

            if (DotOf(g, d) >= T.Zero)
            {
                for (int j = 0; j < n; j++)
                {
                    d[j] = -g[j];
                }
            }

            var (xNew, fNew) = Backtrack(f, x, fx, g, d);
            var gNew = gradient(xNew);
            bool stalled = true;
            for (int j = 0; j < n; j++)
            {
                if (xNew[j] != x[j]) { stalled = false; break; }
            }

            if (stalled)
            {
                return new(ImmutableCollectionsMarshal.AsImmutableArray(xNew), fNew, k + 1, gNew.All(v => T.Abs(v) < tol), OptimizationMethod.ConjugateGradient);
            }

            T num = T.Zero;
            for (int j = 0; j < n; j++)
            {
                num += gNew[j] * (gNew[j] - g[j]);
            }

            var beta = T.Max(T.Zero, num / DotOf(g, g));
            for (int j = 0; j < n; j++)
            {
                d[j] = -gNew[j] + beta * d[j];
            }

            (x, fx, g) = (xNew, fNew, gNew);
        }
        return new(ImmutableCollectionsMarshal.AsImmutableArray(x), fx, maxIterations, g.All(v => T.Abs(v) < tol), OptimizationMethod.ConjugateGradient);
    }

    private static T DotOf<T>(T[] a, T[] b) where T : INumber<T>
    {
        var s = T.Zero;
        for (int i = 0; i < a.Length; i++)
        {
            s += a[i] * b[i];
        }

        return s;
    }

    // Armijo backtracking from t = 1: f(x + t p) <= f(x) + 1e-4 t g.p, halving at most 60 times
    private static (T[] X, T F) Backtrack<T>(Func<T[], T> f, T[] x, T fx, T[] g, T[] p) where T : INumber<T>
    {
        T t = T.One, half = T.One / T.CreateChecked(2), c = T.CreateChecked(1e-4) * DotOf(g, p);
        for (int tries = 0; ; tries++)
        {
            var xNew = new T[x.Length];
            for (int i = 0; i < x.Length; i++)
            {
                xNew[i] = x[i] + t * p[i];
            }

            var fNew = f(xNew);
            if (fNew <= fx + t * c || tries >= 60)
            {
                return (xNew, fNew);
            }

            t *= half;
        }
    }
}
