using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;

namespace AxiomSharp.Optimization;

internal static partial class Solvers
{
    private static Rational[] LineMinimum(Smooth p, Rational[] x, Rational[] d, Rational tol, int digits, int bits)
    {
        Rational At(Rational t) => p.F(Limit(Add(x, d, t), bits));
        var f0 = At(Rational.Zero);
        var step = Rational.One;
        var fp = At(step);
        var fm = At(-step);
        Rational lo, hi;
        if (f0 <= fp && f0 <= fm) { lo = -step; hi = step; }
        else
        {
            var dir = fp < fm ? Rational.One : Rational.NegativeOne;
            var prev = Rational.Zero;
            var cur = step * dir;
            var fcur = dir == Rational.One ? fp : fm;
            lo = hi = Rational.Zero;
            bool bracketed = false;
            for (int i = 0; i < 60; i++)
            {
                var next = cur * 2;
                var fnext = At(next);
                if (fnext >= fcur) { lo = prev; hi = next; bracketed = true; break; }
                prev = cur; cur = next; fcur = fnext;
            }
            if (!bracketed)
            {
                return Limit(Add(x, d, cur), bits);
            }

            if (lo > hi)
            {
                (lo, hi) = (hi, lo);
            }
        }
        var phi = (RationalMath.Sqrt(new Rational(5), digits) - 1) / 2;
        var width = tol / 100;
        var x1 = hi - phi * (hi - lo);
        var x2 = lo + phi * (hi - lo);
        var f1 = At(x1);
        var f2 = At(x2);
        for (int i = 0; i < 400 && hi - lo > width; i++)
        {
            if (f1 < f2) { hi = x2; x2 = x1; f2 = f1; x1 = Limit(hi - phi * (hi - lo), bits); f1 = At(x1); }
            else { lo = x1; x1 = x2; f1 = f2; x2 = Limit(lo + phi * (hi - lo), bits); f2 = At(x2); }
        }
        return Limit(Add(x, d, (lo + hi) / 2), bits);
    }

    /// <summary>Powell's conjugate direction method (derivative free).</summary>
    public static Raw Powell(Smooth p, Rational[] x0, int maxIterations, Rational tol, int digits, int bits)
    {
        int n = x0.Length;
        var dirs = new Rational[n][];
        for (int i = 0; i < n; i++) { dirs[i] = Zeros(n); dirs[i][i] = Rational.One; }
        var x = x0;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Minimise along each direction of the set in turn, then along the net displacement, which replaces the oldest direction",
                @"d_{\mathrm{new}} = x_n - x_0", rule: "Powell's method");
        }

        int k = 0;
        bool converged = false;
        for (; k < maxIterations; k++)
        {
            var start = x;
            foreach (var d in dirs)
            {
                x = LineMinimum(p, x, d, tol, digits, bits);
            }

            var net = Add(x, start, Rational.NegativeOne);
            var moved = NormSquared(net);
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Cycle {k + 1}"))
                {
                    Values("Iterate", @"\mathbf{x}", x);
                    Value("Objective value", "f", p.F(x));
                    Steps.AddFormula(moved < tol * tol ? "Stopping criterion met" : "Stopping criterion not met",
                        $"\\|x_n-x_0\\|^2 = {Fmt(moved)} {(moved < tol * tol ? "<" : @"\ge")} \\text{{tol}}^2");
                }
            }

            if (moved < tol * tol) { converged = true; break; }
            x = LineMinimum(p, x, net, tol, digits, bits);
            for (int i = 0; i < n - 1; i++)
            {
                dirs[i] = dirs[i + 1];
            }

            dirs[n - 1] = net;
        }
        Rational[] g;
        try { g = p.G(x); } catch (Exception) { g = Zeros(n); }
        return new Raw(x, p.F(x), g, k, converged);
    }

    /// <summary>Simulated annealing with a geometric cooling schedule (floating-point acceptance test, seeded).</summary>
    public static Raw SimulatedAnnealing(Smooth p, Rational[] x0, int iterations, double temperature, double cooling, double stepSize, int? seed)
    {
        var rng = seed is { } s ? new Random(s) : new Random();
        int n = x0.Length;
        var x = x0;
        var fx = p.F(x);
        var best = x;
        var fbest = fx;
        double t = temperature;
        // steps are multiples of one power of two (about 1e-12 of the step size): the denominators of the points stay bounded
        int gridBits = stepSize > 0 ? Math.Max(0, 40 - Math.ILogB(stepSize)) : 40;
        var grid = new Rational(1, System.Numerics.BigInteger.One << gridBits);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Accept a worse neighbour with probability $e^{-\\Delta f/T}$ while the temperature $T$ falls", @"T_{k+1} = c\,T_k", rule: "simulated annealing");
        }

        for (int k = 0; k < iterations; k++)
        {
            var cand = new Rational[n];
            for (int i = 0; i < n; i++)
            {
                cand[i] = x[i] + grid * new Rational(new System.Numerics.BigInteger(Math.Round(Math.ScaleB((rng.NextDouble() * 2 - 1) * stepSize * Math.Max(Math.Sqrt(t), 1e-3), gridBits))));
            }

            var fc = p.F(cand);
            var delta = (fc - fx).ToDouble();
            if (delta < 0 || rng.NextDouble() < Math.Exp(-delta / Math.Max(t, 1e-300)))
            {
                x = cand; fx = fc;
                if (fx < fbest) { best = x; fbest = fx; }
            }
            t *= cooling;
            if (Steps.IsRecording && (k + 1) % Math.Max(iterations / 10, 1) == 0)
            {
                using (Steps.Section($"Iteration {k + 1}"))
                {
                    Value("Best value so far", @"f_{\min}", fbest);
                    Steps.AddFormula("Temperature", $"T = {t:G4}", approximate: true);
                }
            }
        }
        Rational[] g;
        try { g = p.G(best); } catch (Exception) { g = Zeros(n); }
        return new Raw(best, fbest, g, iterations, false);
    }
}

public static partial class UnconstrainedOptimization
{
    /// <summary>
    /// Powell's conjugate direction method (derivative free)
    /// </summary>
    /// <remarks>
    /// Minimises along each direction of a set (initially the coordinate axes) with a bracketing step and golden-section search (the golden ratio is evaluated to context accuracy),
    /// then along the net displacement $x_n-x_0$ of the cycle, which replaces the oldest direction; for a quadratic objective the directions become conjugate. Stops when a cycle moves the point by less than the tolerance.
    /// Needs only function values, so non-smooth objectives are allowed, but the iterates are only as precise as the line searches (tolerance/100). <c>Gradient</c> is informational (zero if not available).
    /// </remarks>
    public static OptimizationResult Powell(Expression objective, Vector initialPoint, int maxIterations = 200,
        Rational tolerance = default, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return Powell(objective, v, s, maxIterations, tolerance, context);
    }

    /// <summary>Powell's method for an objective in the given variables.</summary>
    public static OptimizationResult Powell(Expression objective, Expression[] variables, Rational[] start,
        int maxIterations = 200, Rational tolerance = default, EvaluationContext? context = null) =>
        Wrap(Solvers.Powell(Smooth.ValueOnly(objective, variables, context), start, maxIterations, Tol(tolerance),
            (context ?? EvaluationContext.Empty).Digits, Bits(context)), OptimizationMethod.Powell);

    /// <summary>
    /// Simulated annealing (global, stochastic)
    /// </summary>
    /// <remarks>
    /// Inherently a floating-point heuristic: a random neighbour (uniform step of size $\propto\max(\sqrt T,10^{-3})$) is accepted if it lowers $f$ or with probability $e^{-\Delta f/T}$; the temperature falls geometrically,
    /// $T_{k+1}=cT_k$. It can leave local minima that trap the other methods. Pass a <paramref name="seed"/> for reproducible runs. The result is the best point seen; <c>Converged</c> is always <c>false</c> (there is no convergence test):
    /// polish the result with a local method such as <see cref="BFGS(Expression, Vector, int, Rational, EvaluationContext?)"/>.
    /// </remarks>
    public static OptimizationResult SimulatedAnnealing(Expression objective, Vector initialPoint, int iterations = 5000,
        double initialTemperature = 1.0, double cooling = 0.999, double stepSize = 1.0, int? seed = null, EvaluationContext? context = null)
    {
        var (v, s) = Default(initialPoint, context);
        return Wrap(Solvers.SimulatedAnnealing(Smooth.ValueOnly(objective, v, context), s, iterations, initialTemperature, cooling, stepSize, seed), OptimizationMethod.SimulatedAnnealing);
    }
}
