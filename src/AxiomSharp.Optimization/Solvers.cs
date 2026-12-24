using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Optimization.OptimizationHelpers;

namespace AxiomSharp.Optimization;

internal readonly record struct Raw(Rational[] X, Rational F, Rational[] G, int Iterations, bool Converged);

/// <summary>Unconstrained solvers on exact vectors. Iterates with more than <c>bits</c> denominator bits are rounded.</summary>
internal static partial class Solvers
{
    private static readonly Rational ArmijoC = new(1, 10_000);

    private static Rational Armijo(Smooth p, Rational[] x, Rational fx, Rational[] g, Rational[] d, int bits)
    {
        var slope = Dot(g, d);
        if (slope >= Rational.Zero)
        {
            return Rational.Zero;
        }

        var a = Rational.One;
        for (int k = 0; k < 80; k++)
        {
            var xn = Limit(Add(x, d, a), bits);
            if (p.F(xn) <= fx + ArmijoC * a * slope)
            {
                return a;
            }

            a /= 2;
        }
        return Rational.Zero;
    }

    /// <summary>Exact minimising step $-g^{\top}d/d^{\top}Hd$ for a quadratic with constant Hessian, or 0 if $d^{\top}Hd\le0$.</summary>
    private static Rational ExactStep(Rational[,] h, Rational[] g, Rational[] d)
    {
        var dHd = Dot(d, MatVec(h, d));
        if (dHd <= Rational.Zero)
        {
            return Rational.Zero;
        }

        return -Dot(g, d) / dHd;
    }

    /// <summary>Generic loop: evaluates $f$, $\nabla f$ at the current point, reports, tests convergence, then calls <paramref name="step"/> to move.</summary>
    private static Raw Loop(Smooth p, Rational[] x, int maxIterations, Rational tol, string title, Func<int, Rational[], Rational, Rational[], Rational[]?> step,
        Rational divergenceLimit = default)
    {
        if (Steps.IsRecording)
        {
            Steps.Add(title);
        }

        Rational fx = p.F(x);
        var g = p.G(x);
        int k = 0;
        for (; ; k++)
        {
            var g2 = NormSquared(g);
            Iteration(k, x, fx, g2, tol);
            if (g2 < tol * tol)
            {
                return new Raw(x, fx, g, k, true);
            }

            if (k >= maxIterations)
            {
                return new Raw(x, fx, g, k, false);
            }

            var xn = step(k, x, fx, g);
            if (xn is null)
            {
                return new Raw(x, fx, g, k, false);
            }

            x = xn;
            fx = p.F(x);
            g = p.G(x);
            if (divergenceLimit != default && Diverged(x, divergenceLimit))
            {
                return new Raw(x, fx, g, k + 1, false);
            }
        }
    }

    public static Raw GradientDescent(Smooth p, Rational[] x0, Rational rate, int maxIterations, Rational tol, int bits)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Move against the gradient with a fixed step length", @"x_{k+1} = x_k - \alpha\,\nabla f(x_k)", rule: "gradient descent");
        }

        return Loop(p, x0, maxIterations, tol, "Gradient descent", (k, x, fx, g) => Limit(Add(x, g, -rate), bits));
    }

    public static Raw SteepestDescent(Smooth p, Rational[] x0, int maxIterations, Rational tol, int bits)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(p.ConstantHessian is null ? "Steepest descent with Armijo backtracking" : "Steepest descent with the exact line search of a quadratic",
                p.ConstantHessian is null ? @"x_{k+1} = x_k - \alpha_k\nabla f(x_k)" : @"\alpha_k = \frac{g_k^{\top}g_k}{g_k^{\top}Hg_k}", rule: "steepest descent");
        }

        return Loop(p, x0, maxIterations, tol, "Steepest descent", (k, x, fx, g) =>
        {
            var d = Negate(g);
            var a = p.ConstantHessian is { } h ? ExactStep(h, g, d) : Armijo(p, x, fx, g, d, bits);
            if (a.IsZero)
            {
                return null;
            }

            if (Steps.IsRecording)
            {
                Value("Step length", @"\alpha", a);
            }

            return Limit(Add(x, d, a), bits);
        });
    }

    public static Raw ConjugateGradient(Smooth p, Rational[] x0, int maxIterations, Rational tol, int bits)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(p.ConstantHessian is null ? "Nonlinear conjugate gradients (Polak-Ribiere with restart, Armijo step)" : "Conjugate gradients with exact line search on a quadratic (Fletcher-Reeves)",
                @"d_{k+1} = -g_{k+1} + \beta_k d_k,\quad \beta_k^{FR} = \frac{\|g_{k+1}\|^2}{\|g_k\|^2}", rule: "conjugate gradients");
        }

        Rational[]? d = null;
        int n = x0.Length;
        return Loop(p, x0, maxIterations, tol, "Conjugate gradient", (k, x, fx, g) =>
        {
            d ??= Negate(g);
            if (Dot(g, d) >= Rational.Zero)
            {
                d = Negate(g);
            }

            var a = p.ConstantHessian is { } h ? ExactStep(h, g, d) : Armijo(p, x, fx, g, d, bits);
            if (a.IsZero)
            {
                d = Negate(g); a = p.ConstantHessian is { } h2 ? ExactStep(h2, g, d) : Armijo(p, x, fx, g, d, bits); if (a.IsZero)
                {
                    return null;
                }
            }
            var xn = Limit(Add(x, d, a), bits);
            var gn = p.G(xn);
            Rational beta;
            if (p.ConstantHessian is not null)
            {
                beta = NormSquared(gn) / NormSquared(g);
            }
            else
            {
                beta = Dot(gn, Add(gn, g, Rational.NegativeOne)) / NormSquared(g);
                if (beta < Rational.Zero)
                {
                    beta = Rational.Zero;
                }
            }
            d = (k + 1) % n == 0 && p.ConstantHessian is null ? Negate(gn) : Add(Negate(gn), d, beta);
            if (Steps.IsRecording) { Value("Step length", @"\alpha", a); Value("Conjugation coefficient", @"\beta", beta); }
            return xn;
        });
    }

    public static Raw Newton(Smooth p, Rational[] x0, int maxIterations, Rational tol, int bits)
    {
        if (p.H is null)
        {
            throw new InvalidOperationException("Newton's method needs the Hessian.");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Solve the Newton system for the step and damp it if necessary", @"H_f(x_k)\,p = \nabla f(x_k),\quad x_{k+1} = x_k - \alpha_k p", rule: "Newton's method");
        }

        return Loop(p, x0, maxIterations, tol, "Newton's method", (k, x, fx, g) =>
        {
            var h = p.H(x);
            bool positive = IsPositiveDefinite(h);
            var step = Solve(h, g);
            if (step is null)
            {
                Steps.Add("The Hessian is singular: a regularised (Levenberg-Marquardt) step is used");
                step = Regularised(h, g);
            }

            var next = DampedStep(p, x, fx, g, h, step, positive, bits);
            if (next is null)
            {
                Steps.Add("No step length decreases the objective or the gradient norm: Newton's method cannot continue");
            }

            return next;
        });
    }

    // (H^2 + mu I) p = H g with mu = |g|_1: a descent direction of |grad f|^2 for every mu > 0 (H is symmetric)
    private static Rational[] Regularised(Rational[,] h, Rational[] g)
    {
        int n = g.Length;
        var mu = Rational.Zero;
        foreach (var v in g)
        {
            mu += Rational.Abs(v);
        }

        var a = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                for (int l = 0; l < n; l++)
                {
                    a[i, j] += h[i, l] * h[l, j];
                }
            }

            a[i, i] += mu;
        }

        return Solve(a, MatVec(h, g)) ?? g;
    }

    // Accepts x - alpha p, alpha = 1, 1/2, ..., if the gradient norm decreases sufficiently (finds every kind of stationary
    // point) or, where the Hessian is positive definite, if the objective satisfies the Armijo condition (minimisation).
    private static Rational[]? DampedStep(Smooth p, Rational[] x, Rational fx, Rational[] g, Rational[,] h, Rational[] step, bool positive, int bits)
    {
        var g2 = NormSquared(g);
        var residualSlope = Dot(MatVec(h, g), step);   // equals |g|^2 for the Newton step
        var slope = Dot(g, step);
        var alpha = Rational.One;
        for (int k = 0; k < 60; k++, alpha /= 2)
        {
            var candidate = Limit(Add(x, step, -alpha), bits);
            try
            {
                var value = p.F(candidate);
                bool accept = residualSlope.IsPositive && NormSquared(p.G(candidate)) <= g2 - 2 * ArmijoC * alpha * residualSlope;
                accept = accept || (positive && slope.IsPositive && value <= fx - ArmijoC * alpha * slope);
                if (accept)
                {
                    if (k > 0 && Steps.IsRecording)
                    {
                        Value("Damped step length", @"\alpha", alpha);
                    }

                    return candidate;
                }
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException)
            {
                // the trial point lies outside the domain of f: shorten the step
            }
        }

        return null;
    }

    public static Raw Bfgs(Smooth p, Rational[] x0, int maxIterations, Rational tol, int bits, Rational divergenceLimit = default)
    {
        int n = x0.Length;
        var H = Identity(n);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Update the inverse Hessian approximation by the BFGS formula (skipped if $y^{\\top}s\\le0$)",
                @"H_{k+1} = \left(I-\rho s y^{\top}\right)H_k\left(I-\rho y s^{\top}\right)+\rho s s^{\top},\quad \rho = \frac{1}{y^{\top}s}", rule: "BFGS");
        }

        return Loop(p, x0, maxIterations, tol, "BFGS", (k, x, fx, g) =>
        {
            var d = Negate(MatVec(H, g));
            var a = Armijo(p, x, fx, g, d, bits);
            if (a.IsZero)
            {
                H = Identity(n);
                d = Negate(g);
                a = Armijo(p, x, fx, g, d, bits);
                if (a.IsZero)
                {
                    return null;
                }
            }
            var s = Scale(d, a);
            var xn = Limit(Add(x, s, Rational.One), bits);
            s = Add(xn, x, Rational.NegativeOne);
            var y = Add(p.G(xn), g, Rational.NegativeOne);
            var sy = Dot(s, y);
            if (sy > Rational.Zero)
            {
                var rho = Rational.One / sy;
                var Hy = MatVec(H, y);
                var coef = (Rational.One + rho * Dot(y, Hy)) * rho;
                var Hn = new Rational[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        Hn[i, j] = Limit(H[i, j] + coef * s[i] * s[j] - rho * (s[i] * Hy[j] + Hy[i] * s[j]), bits);
                    }
                }

                H = Hn;
            }
            else if (Steps.IsRecording)
            {
                Steps.Add("The curvature condition $y^{\\top}s>0$ fails: the update is skipped");
            }

            if (Steps.IsRecording)
            {
                Value("Step length", @"\alpha", a);
            }

            return xn;
        }, divergenceLimit);
    }

    public static Raw LBfgs(Smooth p, Rational[] x0, int maxIterations, Rational tol, int memory, int bits)
    {
        var ss = new List<Rational[]>();
        var ys = new List<Rational[]>();
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Two-loop recursion with the last {memory} correction pairs $(s_i,y_i)$ gives $H_k\\nabla f$ without storing a matrix",
                @"d_k = -H_k\nabla f(x_k)", rule: "L-BFGS");
        }

        return Loop(p, x0, maxIterations, tol, "L-BFGS", (k, x, fx, g) =>
        {
            var q = g;
            int m = ss.Count;
            var alpha = new Rational[m];
            for (int i = m - 1; i >= 0; i--)
            {
                alpha[i] = Dot(ss[i], q) / Dot(ys[i], ss[i]);
                q = Add(q, ys[i], -alpha[i]);
            }
            var r = m > 0 ? Scale(q, Dot(ss[m - 1], ys[m - 1]) / Dot(ys[m - 1], ys[m - 1])) : q;
            for (int i = 0; i < m; i++)
            {
                var beta = Dot(ys[i], r) / Dot(ys[i], ss[i]);
                r = Add(r, ss[i], alpha[i] - beta);
            }
            var d = Negate(r);
            var a = Armijo(p, x, fx, g, d, bits);
            if (a.IsZero)
            {
                ss.Clear(); ys.Clear();
                d = Negate(g);
                a = Armijo(p, x, fx, g, d, bits);
                if (a.IsZero)
                {
                    return null;
                }
            }
            var xn = Limit(Add(x, d, a), bits);
            var s = Add(xn, x, Rational.NegativeOne);
            var y = Add(p.G(xn), g, Rational.NegativeOne);
            if (Dot(s, y) > Rational.Zero)
            {
                ss.Add(Limit(s, bits)); ys.Add(Limit(y, bits));
                if (ss.Count > memory) { ss.RemoveAt(0); ys.RemoveAt(0); }
            }
            if (Steps.IsRecording)
            {
                Value("Step length", @"\alpha", a);
            }

            return xn;
        });
    }

    /// <summary>Trust-region Newton method with the dogleg step.</summary>
    public static Raw TrustRegion(Smooth p, Rational[] x0, int maxIterations, Rational tol, Rational initialRadius, int digits, int bits)
    {
        if (p.H is null)
        {
            throw new InvalidOperationException("The trust-region method needs the Hessian.");
        }

        var delta = initialRadius;
        var eta = new Rational(1, 10_000);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Minimise the quadratic model inside the trust region, compare actual and predicted decrease",
                @"m(p) = f + g^{\top}p + \tfrac12 p^{\top}Hp,\ \|p\|\le\Delta,\quad \rho = \frac{f(x)-f(x+p)}{m(0)-m(p)}", rule: "trust-region method (dogleg)");
        }

        return Loop(p, x0, maxIterations, tol, "Trust region", (k, x, fx, g) =>
        {
            var H = p.H(x);
            var pStep = Dogleg(H, g, delta, digits);
            var predicted = -(Dot(g, pStep) + Dot(pStep, MatVec(H, pStep)) / 2);
            var xn = Limit(Add(x, pStep, Rational.One), bits);
            var fn = p.F(xn);
            var ratio = predicted.IsZero ? Rational.Zero : (fx - fn) / predicted;
            var norm2 = NormSquared(pStep);
            bool atBoundary = norm2 >= delta * delta * new Rational(99, 100) * new Rational(99, 100);
            if (ratio < new Rational(1, 4))
            {
                delta /= 4;
            }
            else if (ratio > new Rational(3, 4) && atBoundary)
            {
                delta *= 2;
            }

            if (Steps.IsRecording) { Value("Predicted-to-actual ratio", @"\rho", ratio); Value("Trust radius", @"\Delta", delta); }
            if (ratio > eta)
            {
                return xn;
            }

            if (delta < new Rational(1, 1_000_000_000_000_000_000))
            {
                return null;
            }

            return x;   // step rejected, radius shrunk
        });
    }

    private static Rational[] Dogleg(Rational[,] H, Rational[] g, Rational delta, int digits)
    {
        var pb = Solve(H, Negate(g));
        var gHg = Dot(g, MatVec(H, g));
        bool pdDirection = gHg > Rational.Zero;
        Rational[] pu;
        if (pdDirection)
        {
            pu = Scale(g, -Dot(g, g) / gHg);
        }
        else
        {
            pu = Scale(g, -delta / RationalMath.Sqrt(Dot(g, g), digits));   // negative curvature: go to the boundary along -g
        }

        if (!pdDirection)
        {
            return pu;
        }

        if (pb is not null && IsPositiveDefinite(H) && NormSquared(pb) <= delta * delta)
        {
            return pb;
        }

        if (NormSquared(pu) >= delta * delta)
        {
            return Scale(pu, delta / RationalMath.Sqrt(NormSquared(pu), digits));
        }

        if (pb is null || !IsPositiveDefinite(H))
        {
            return Scale(pu, Rational.One);
        }
        // |pu + t (pb - pu)| = delta, t in (0,1)
        var diff = Add(pb, pu, Rational.NegativeOne);
        var a = Dot(diff, diff);
        var b = 2 * Dot(pu, diff);
        var c = Dot(pu, pu) - delta * delta;
        var t = (-b + RationalMath.Sqrt(b * b - 4 * a * c, digits)) / (2 * a);
        return Add(pu, diff, t);
    }

    private static bool IsPositiveDefinite(Rational[,] H)
    {
        // Sylvester criterion via Cholesky-like elimination (exact): all pivots > 0 without row exchanges
        int n = H.GetLength(0);
        var m = (Rational[,])H.Clone();
        for (int k = 0; k < n; k++)
        {
            if (m[k, k] <= Rational.Zero)
            {
                return false;
            }

            for (int i = k + 1; i < n; i++)
            {
                var f = m[i, k] / m[k, k];
                for (int j = k; j < n; j++)
                {
                    m[i, j] -= f * m[k, j];
                }
            }
        }
        return true;
    }

    public static Raw NelderMead(Smooth p, Rational[] x0, int maxIterations, Rational tol, Rational edge, int bits)
    {
        int n = x0.Length;
        var simplex = new Rational[n + 1][];
        simplex[0] = x0;
        for (int i = 0; i < n; i++)
        {
            var v = (Rational[])x0.Clone();
            v[i] += edge;
            simplex[i + 1] = v;
        }
        var values = simplex.Select(p.F).ToArray();
        var two = new Rational(2);
        var half = new Rational(1, 2);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Reflect the worst vertex through the centroid of the others; expand, contract or shrink depending on the new value",
                @"x_r = c + (c - x_w),\quad x_e = c + 2(x_r - c),\quad x_c = c + \tfrac12(x_{r|w} - c)", rule: "Nelder-Mead simplex");
        }

        Rational[] Combine(Rational[] c, Rational[] q, Rational t)
        {
            var r = new Rational[n];
            for (int j = 0; j < n; j++)
            {
                r[j] = Limit(c[j] + t * (q[j] - c[j]), bits);
            }

            return r;
        }

        int k = 0;
        bool converged = false;
        for (; k < maxIterations; k++)
        {
            var order = Enumerable.Range(0, n + 1).OrderBy(i => values[i]).ToArray();
            simplex = order.Select(i => simplex[i]).ToArray();
            values = order.Select(i => values[i]).ToArray();
            var spread = values[n] - values[0];
            var diameter = Rational.Zero;
            for (int i = 1; i <= n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    var dd = Rational.Abs(simplex[i][j] - simplex[0][j]);
                    if (dd > diameter)
                    {
                        diameter = dd;
                    }
                }
            }

            if (spread < tol && diameter < tol) { converged = true; break; }

            var centroid = Zeros(n);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    centroid[j] += simplex[i][j];
                }
            }

            for (int j = 0; j < n; j++)
            {
                centroid[j] /= n;
            }

            var worst = simplex[n];
            var reflected = Combine(centroid, worst, Rational.NegativeOne);
            var fr = p.F(reflected);
            string action;
            if (fr >= values[0] && fr < values[n - 1]) { simplex[n] = reflected; values[n] = fr; action = "reflection"; }
            else if (fr < values[0])
            {
                var expanded = Combine(centroid, reflected, two);
                var fe = p.F(expanded);
                if (fe < fr) { simplex[n] = expanded; values[n] = fe; action = "expansion"; }
                else { simplex[n] = reflected; values[n] = fr; action = "reflection"; }
            }
            else
            {
                bool outside = fr < values[n];
                var contracted = Combine(centroid, outside ? reflected : worst, half);
                var fc = p.F(contracted);
                if (outside ? fc <= fr : fc < values[n]) { simplex[n] = contracted; values[n] = fc; action = outside ? "outside contraction" : "inside contraction"; }
                else
                {
                    for (int i = 1; i <= n; i++) { simplex[i] = Combine(simplex[0], simplex[i], half); values[i] = p.F(simplex[i]); }
                    action = "shrink";
                }
            }
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Iteration {k + 1}"))
                {
                    Steps.Add($"Step: {action}");
                    Value("Best value", "f_{\\min}", values.Min());
                    Value("Spread of the vertex values", @"f_{\max}-f_{\min}", values.Max() - values.Min());
                    Steps.AddFormula(spread < tol ? "Value criterion met" : "Value criterion not met", $"f_{{\\max}}-f_{{\\min}} {(spread < tol ? "<" : @"\ge")} \\text{{tol}}");
                }
            }
        }
        int best = Enumerable.Range(0, n + 1).OrderBy(i => values[i]).First();
        Rational[] grad;
        try { grad = p.G(simplex[best]); } catch { grad = Zeros(n); }
        return new Raw(simplex[best], values[best], grad, k, converged);
    }
}
