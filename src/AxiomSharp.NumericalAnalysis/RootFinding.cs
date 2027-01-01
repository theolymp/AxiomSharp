using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Root finding algorithms: zeros of scalar functions.
/// </summary>
/// <remarks>
/// <para>
/// Every method exists in two forms: with a delegate <c>Func&lt;Rational, Rational&gt;</c>, and with a symbolic
/// <see cref="Expression"/> plus its variable (compiled once, evaluated positionally; an optional
/// <see cref="EvaluationContext"/> supplies constants, user functions and the accuracy for roots and
/// transcendental functions). <see cref="NewtonRaphson(Expression, Expression, Rational, EvaluationContext?, Rational, int)"/>
/// derives the derivative symbolically.
/// </para>
/// <para>
/// All iterations run in exact <see cref="Rational"/> arithmetic. The iterates of Newton, secant, bisection and
/// false position are exact fractions whose size grows with every step (Newton roughly doubles the number of
/// digits), so keep <c>maxIterations</c> small or the tolerance moderate. The Expression overloads, Müller, Brent
/// and Ridders round iterates with more than about <c>Digits</c> decimal digits to that accuracy (the default
/// context accuracy is 30 digits), which bounds the cost of long runs and is far below any usable tolerance.
/// </para>
/// <para>
/// Every iteration is reported through <see cref="Steps"/>: one section per iteration with the iterate, the
/// function value and the stopping criterion (use <c>Steps.Capture(() =&gt; RootFinding.Newton...)</c>).
/// </para>
/// </remarks>
public static partial class RootFinding
{
    /// <summary>
    /// Result of a root-finding operation
    /// </summary>
    /// <remarks><c>FunctionValue</c> is $f$ at <c>Root</c> (for fixed-point iteration $|x-g(x)|$).</remarks>
    public record RootResult(
        Rational Root,
        Rational FunctionValue,
        int Iterations,
        bool Converged,
        RootFindingMethod Method)
    {
        /// <summary>The method as readable text.</summary>
        public string Description { get => _description ?? Method.Describe(); init => _description = value; }

        private readonly string? _description;
    }

    private static void StepIteration(int k, Rational x, Rational fx, string criterion, bool done, string xSymbol = "x")
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        using (Steps.Section($"Iteration {k}"))
        {
            NumericHelpers.Value("Iterate", $"{xSymbol}_{{{k}}}", x);
            NumericHelpers.Value("Function value", $"f({xSymbol}_{{{k}}})", fx);
            Steps.AddFormula(done ? "Stopping criterion met" : "Stopping criterion not met", criterion);
        }
    }

    private static string Less(string quantity, Rational value, Rational tolerance) =>
        $"{quantity} = {NumericHelpers.Fmt(value)} {(value < tolerance ? "<" : @"\ge")} {NumericHelpers.Fmt(tolerance)}";

    // ------------------------------------------------------------------ bisection

    /// <summary>
    /// Bisection method for finding roots
    /// </summary>
    /// <remarks>
    /// Interval halving on $[a,b]$ with $f(a)f(b) \le 0$: after $n$ steps $|x_n-\xi| \le \frac{b-a}{2^{n}}$ (linear convergence, one bit per step).
    /// Stops when $|f(m)| \lt$ tolerance or $b-a \lt$ tolerance.
    /// </remarks>
    public static RootResult Bisection(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        Rational tolerance = default,
        int maxIterations = 100) =>
        BisectionCore(function, a, b, tolerance, maxIterations, CancellationToken.None, RootFindingMethod.Bisection);

    private static RootResult BisectionCore(Func<Rational, Rational> function, Rational a, Rational b,
        Rational tolerance, int maxIterations, CancellationToken ct, RootFindingMethod name)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        var fa = function(a);
        var fb = function(b);

        if (fa * fb > Rational.Zero)
        {
            throw new ArgumentException("Function must have opposite signs at endpoints");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Halve the bracket $[a,b]$ where $f$ changes sign", @"m = \frac{a+b}{2}", rule: "bisection");
            NumericHelpers.Value("Left end", "a", a);
            NumericHelpers.Value("Right end", "b", b);
        }
        if (fa.IsZero)
        {
            return new RootResult(a, fa, 0, true, name);
        }

        if (fb.IsZero)
        {
            return new RootResult(b, fb, 0, true, name);
        }

        int iterations = 0;
        Rational mid = (a + b) / new Rational(2);
        Rational fmid = function(mid);

        while (Rational.Abs(b - a) > tolerance && iterations < maxIterations)
        {
            ct.ThrowIfCancellationRequested();
            mid = (a + b) / new Rational(2);
            fmid = function(mid);

            if (Rational.Abs(fmid) < tolerance)
            {
                StepIteration(iterations + 1, mid, fmid, Less(@"|f(m)|", Rational.Abs(fmid), tolerance), true, "m");
                break;
            }

            if (fa * fmid < Rational.Zero) { b = mid; fb = fmid; }
            else { a = mid; fa = fmid; }

            iterations++;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Iteration {iterations}"))
                {
                    NumericHelpers.Value("Midpoint", "m", mid);
                    NumericHelpers.Value("Function value", "f(m)", fmid);
                    Steps.AddFormula("New bracket", $"[a,b] = [{NumericHelpers.Fmt(a)},\\ {NumericHelpers.Fmt(b)}]");
                    Steps.AddFormula(Rational.Abs(b - a) > tolerance ? "Stopping criterion not met" : "Stopping criterion met",
                        Less("b-a", b - a, tolerance));
                }
            }
        }

        bool converged = Rational.Abs(fmid) < tolerance || Rational.Abs(b - a) < tolerance;
        return new RootResult(mid, fmid, iterations, converged, name);
    }

    /// <summary>
    /// Asynchronous bisection method for finding roots
    /// </summary>
    /// <param name="function">Function to find root for</param>
    /// <param name="a">Left endpoint of interval</param>
    /// <param name="b">Right endpoint of interval</param>
    /// <param name="tolerance">Convergence tolerance</param>
    /// <param name="maxIterations">Maximum number of iterations</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task representing the root finding computation</returns>
    public static Task<RootResult> BisectionAsync(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        Rational tolerance = default,
        int maxIterations = 100,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => BisectionCore(function, a, b, tolerance, maxIterations, cancellationToken, RootFindingMethod.Bisection) with { Description = "Bisection (Async)" }, cancellationToken);

    // ------------------------------------------------------------------ Newton

    /// <summary>
    /// Newton-Raphson method for finding roots
    /// </summary>
    /// <remarks>
    /// Iteration $x_{k+1}=x_k-\frac{f(x_k)}{f'(x_k)}$; for a simple root and a start near it the convergence is quadratic, $|x_{k+1}-\xi| \approx \frac{|f''(\xi)|}{2|f'(\xi)|}|x_k-\xi|^2$. Stops with <c>Converged = false</c> if $f'(x_k)=0$.
    /// Converged means $|f(x)| \lt$ tolerance or a step shorter than the tolerance. With exact rational arithmetic the iterates are exact fractions whose size grows with every step (Newton roughly doubles the number of digits), so keep <c>maxIterations</c> small or the tolerance moderate.
    /// </remarks>
    public static RootResult NewtonRaphson(
        Func<Rational, Rational> function,
        Func<Rational, Rational> derivative,
        Rational initialGuess,
        Rational tolerance = default,
        int maxIterations = 100) =>
        NewtonCore(function, derivative, initialGuess, tolerance, maxIterations, 0, CancellationToken.None, RootFindingMethod.NewtonRaphson);

    private static RootResult NewtonCore(Func<Rational, Rational> function, Func<Rational, Rational> derivative,
        Rational initialGuess, Rational tolerance, int maxIterations, int bits, CancellationToken ct, RootFindingMethod name)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Replace $f$ by its tangent at the current iterate and take its zero", @"x_{k+1} = x_k - \frac{f(x_k)}{f'(x_k)}", rule: "Newton's method");
        }

        var x = initialGuess;
        var fx = function(x);
        int iterations = 0;
        bool stepSmall = false;
        if (Steps.IsRecording)
        {
            StepIteration(0, x, fx, Less("|f(x_0)|", Rational.Abs(fx), tolerance), Rational.Abs(fx) <= tolerance);
        }

        while (Rational.Abs(fx) > tolerance && iterations < maxIterations)
        {
            ct.ThrowIfCancellationRequested();
            var fpx = derivative(x);

            if (fpx.IsZero)
            {
                Steps.Add($"The derivative vanishes at the iterate: Newton's method cannot continue");
                return new RootResult(x, fx, iterations, false, name);
            }

            var xNew = x - fx / fpx;
            if (bits > 0)
            {
                xNew = NumericHelpers.Limit(xNew, bits);
            }

            var fxNew = function(xNew);
            iterations++;
            var step = Rational.Abs(xNew - x);
            x = xNew;
            fx = fxNew;
            if (Steps.IsRecording)
            {
                StepIteration(iterations, x, fx, Less("|x_{k+1}-x_k|", step, tolerance) + @",\quad " + Less("|f(x)|", Rational.Abs(fx), tolerance), step < tolerance || Rational.Abs(fx) <= tolerance);
            }

            if (step < tolerance) { stepSmall = true; break; }
        }

        bool converged = Rational.Abs(fx) < tolerance || stepSmall;
        return new RootResult(x, fx, iterations, converged, name);
    }

    /// <summary>
    /// Asynchronous Newton-Raphson method for finding roots
    /// </summary>
    /// <param name="function">Function to find root for</param>
    /// <param name="derivative">Derivative of the function</param>
    /// <param name="initialGuess">Starting point for iteration</param>
    /// <param name="tolerance">Convergence tolerance</param>
    /// <param name="maxIterations">Maximum number of iterations</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task representing the root finding computation</returns>
    public static Task<RootResult> NewtonRaphsonAsync(
        Func<Rational, Rational> function,
        Func<Rational, Rational> derivative,
        Rational initialGuess,
        Rational tolerance = default,
        int maxIterations = 100,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => NewtonCore(function, derivative, initialGuess, tolerance, maxIterations, 0, cancellationToken, RootFindingMethod.NewtonRaphson) with { Description = "Newton-Raphson (Async)" }, cancellationToken);

    // ------------------------------------------------------------------ secant

    /// <summary>
    /// Secant method for finding roots
    /// </summary>
    /// <remarks>
    /// Iteration $x_{k+1}=x_k-f(x_k)\frac{x_k-x_{k-1}}{f(x_k)-f(x_{k-1})}$; order of convergence $\frac{1+\sqrt{5}}{2}\approx 1.618$, no derivative needed.
    /// </remarks>
    public static RootResult SecantMethod(
        Func<Rational, Rational> function,
        Rational x0,
        Rational x1,
        Rational tolerance = default,
        int maxIterations = 100) =>
        SecantCore(function, x0, x1, tolerance, maxIterations, 0);

    private static RootResult SecantCore(Func<Rational, Rational> function, Rational x0, Rational x1,
        Rational tolerance, int maxIterations, int bits)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Replace $f$ by the secant through the last two iterates and take its zero",
                @"x_{k+1} = x_k - f(x_k)\,\frac{x_k-x_{k-1}}{f(x_k)-f(x_{k-1})}", rule: "secant method");
        }

        var f0 = function(x0);
        var f1 = function(x1);
        int iterations = 0;
        bool stepSmall = false;

        while (Rational.Abs(f1) > tolerance && iterations < maxIterations)
        {
            if (f1 == f0)
            {
                Steps.Add("The two function values coincide: the secant is horizontal, the method cannot continue");
                return new RootResult(x1, f1, iterations, false, RootFindingMethod.Secant);
            }

            var x2 = x1 - f1 * (x1 - x0) / (f1 - f0);
            if (bits > 0)
            {
                x2 = NumericHelpers.Limit(x2, bits);
            }

            var f2 = function(x2);
            iterations++;
            var step = Rational.Abs(x2 - x1);
            x0 = x1; f0 = f1; x1 = x2; f1 = f2;
            if (Steps.IsRecording)
            {
                StepIteration(iterations, x1, f1, Less("|x_{k+1}-x_k|", step, tolerance) + @",\quad " + Less("|f(x)|", Rational.Abs(f1), tolerance), step < tolerance || Rational.Abs(f1) <= tolerance);
            }

            if (step < tolerance && IsRootAfterSmallStep(function, x1, f1, tolerance)) { stepSmall = true; break; }
        }

        bool converged = Rational.Abs(f1) < tolerance || stepSmall;
        return new RootResult(x1, f1, iterations, converged, RootFindingMethod.Secant);
    }

    // ------------------------------------------------------------------ regula falsi

    /// <summary>
    /// Regula Falsi (False Position) method
    /// </summary>
    /// <remarks>
    /// Like the secant method but keeps a bracket $[a,b]$: $c=\frac{af(b)-bf(a)}{f(b)-f(a)}$. Linear convergence; one endpoint may stay fixed for many steps.
    /// </remarks>
    public static RootResult RegulaFalsi(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        Rational tolerance = default,
        int maxIterations = 100) =>
        RegulaFalsiCore(function, a, b, tolerance, maxIterations, 0);

    private static RootResult RegulaFalsiCore(Func<Rational, Rational> function, Rational a, Rational b,
        Rational tolerance, int maxIterations, int bits)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        var fa = function(a);
        var fb = function(b);

        if (fa * fb > Rational.Zero)
        {
            throw new ArgumentException("Function must have opposite signs at endpoints");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Zero of the chord through $(a,f(a))$ and $(b,f(b))$ inside the bracket", @"c = \frac{a f(b) - b f(a)}{f(b)-f(a)}", rule: "regula falsi");
        }

        if (fa.IsZero)
        {
            return new RootResult(a, fa, 0, true, RootFindingMethod.RegulaFalsi);
        }

        if (fb.IsZero)
        {
            return new RootResult(b, fb, 0, true, RootFindingMethod.RegulaFalsi);
        }

        int iterations = 0;
        Rational c = a;
        Rational fc = fa;

        while (iterations < maxIterations)
        {
            c = (a * fb - b * fa) / (fb - fa);
            if (bits > 0)
            {
                c = NumericHelpers.Limit(c, bits);
            }

            fc = function(c);
            StepIteration(iterations + 1, c, fc, Less("|f(c)|", Rational.Abs(fc), tolerance), Rational.Abs(fc) < tolerance, "c");

            if (Rational.Abs(fc) < tolerance)
            {
                break;
            }

            if (fa * fc < Rational.Zero) { b = c; fb = fc; }
            else { a = c; fa = fc; }

            iterations++;
        }

        bool converged = Rational.Abs(fc) < tolerance;
        return new RootResult(c, fc, iterations, converged, RootFindingMethod.RegulaFalsi);
    }

    // ------------------------------------------------------------------ fixed point

    /// <summary>
    /// Fixed-point iteration
    /// </summary>
    /// <remarks>
    /// Iteration $x_{k+1}=g(x_k)$. If $|g'(x)| \le q \lt 1$ on an interval containing the iterates (Banach), then $|x_k-\xi| \le \frac{q^k}{1-q}|x_1-x_0|$. <c>FunctionValue</c> of the result holds $|x-g(x)|$.
    /// </remarks>
    public static RootResult FixedPointIteration(
        Func<Rational, Rational> g,
        Rational initialGuess,
        Rational tolerance = default,
        int maxIterations = 100) =>
        FixedPointCore(g, initialGuess, tolerance, maxIterations, 0);

    private static RootResult FixedPointCore(Func<Rational, Rational> g, Rational initialGuess, Rational tolerance, int maxIterations, int bits)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Iterate the map until two successive values agree", @"x_{k+1} = g(x_k)", rule: "fixed-point iteration");
        }

        var x = initialGuess;
        int iterations = 0;

        while (iterations < maxIterations)
        {
            var xNew = g(x);
            if (bits > 0)
            {
                xNew = NumericHelpers.Limit(xNew, bits);
            }

            var diff = Rational.Abs(xNew - x);
            iterations++;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Iteration {iterations}"))
                {
                    NumericHelpers.Value("Iterate", $"x_{{{iterations}}}", xNew);
                    Steps.AddFormula(diff < tolerance ? "Stopping criterion met" : "Stopping criterion not met", Less("|x_{k+1}-x_k|", diff, tolerance));
                }
            }

            x = xNew;
            if (diff < tolerance)
            {
                break;
            }
        }

        var error = Rational.Abs(x - g(x));
        bool converged = error < tolerance;
        return new RootResult(x, error, iterations, converged, RootFindingMethod.FixedPoint);
    }

    // ------------------------------------------------------------------ Müller

    /// <summary>
    /// Müller's method for finding real roots
    /// </summary>
    /// <remarks>
    /// Fits a parabola through the last three iterates and takes its zero closest to the newest one:
    /// $x_{k+1}=x_k-\frac{2f(x_k)}{b\pm\sqrt{b^2-4f(x_k)d}}$ with the sign chosen to maximise the denominator; order of convergence $\approx 1.84$.
    /// The square root is evaluated with <see cref="RationalMath.Sqrt"/> (exact if the discriminant is a rational square, e.g. for a quadratic $f$), the iterates are rounded to <paramref name="context"/> accuracy (default 30 digits).
    /// If the discriminant is negative the parabola has only complex zeros; complex roots are not supported and the method stops with <c>Converged = false</c>.
    /// </remarks>
    public static RootResult MullerMethod(
        Func<Rational, Rational> function,
        Rational x0,
        Rational x1,
        Rational x2,
        Rational tolerance = default,
        int maxIterations = 100,
        EvaluationContext? context = null)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        int digits = (context ?? EvaluationContext.Empty).Digits;
        int bits = NumericHelpers.Bits(context);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Parabola through the last three iterates, zero nearest to $x_k$",
                @"x_{k+1} = x_k - \frac{2 f(x_k)}{b \pm \sqrt{b^2 - 4 f(x_k)\, d}}", rule: "Müller's method");
        }

        int iterations = 0;
        var f0 = function(x0);
        var f1 = function(x1);
        var f2 = function(x2);

        while (iterations < maxIterations)
        {
            if (f2.IsZero)
            {
                return new RootResult(x2, f2, iterations, true, RootFindingMethod.Muller);
            }

            var h1 = x1 - x0;
            var h2 = x2 - x1;
            if (h1.IsZero || h2.IsZero)
            {
                return new RootResult(x2, f2, iterations, false, RootFindingMethod.Muller);
            }

            var d1 = (f1 - f0) / h1;
            var d2 = (f2 - f1) / h2;
            var d = (d2 - d1) / (h2 + h1);

            var b = d2 + h2 * d;
            var discriminant = b * b - new Rational(4) * f2 * d;

            if (discriminant < Rational.Zero)
            {
                Steps.Add("The parabola has no real zero (negative discriminant): complex roots are not supported");
                return new RootResult(x2, f2, iterations, false, RootFindingMethod.Muller);
            }

            var sqrtDisc = RationalMath.Sqrt(discriminant, digits);
            var denominator = b >= Rational.Zero ? b + sqrtDisc : b - sqrtDisc;
            if (denominator.IsZero)
            {
                return new RootResult(x2, f2, iterations, false, RootFindingMethod.Muller);
            }

            var x3 = NumericHelpers.Limit(x2 - new Rational(2) * f2 / denominator, bits);
            var f3 = function(x3);
            iterations++;
            var step = Rational.Abs(x3 - x2);
            if (Steps.IsRecording)
            {
                StepIteration(iterations, x3, f3, Less("|x_{k+1}-x_k|", step, tolerance), step < tolerance);
            }

            if (step < tolerance && IsRootAfterSmallStep(function, x3, f3, tolerance))
            {
                return new RootResult(x3, f3, iterations, true, RootFindingMethod.Muller);
            }

            x0 = x1; f0 = f1;
            x1 = x2; f1 = f2;
            x2 = x3; f2 = f3;
        }

        return new RootResult(x2, f2, iterations, false, RootFindingMethod.Muller);
    }

    // A short step alone does not show a root: a secant or parabola through a huge function value is so steep that the step
    // is tiny although |f| is large. Accept only if |f| is small or the Newton step |f/f'| (f' from a difference over the
    // tolerance h) is at most sqrt(h), that is f^2 h <= (f(x + h) - f(x))^2.
    private static bool IsRootAfterSmallStep(Func<Rational, Rational> function, Rational x, Rational fx, Rational tolerance)
    {
        if (Rational.Abs(fx) <= tolerance)
        {
            return true;
        }

        Rational next;
        try
        {
            next = function(x + tolerance);
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException)
        {
            next = function(x - tolerance);
        }

        var difference = next - fx;
        return fx * fx * tolerance <= difference * difference;
    }

    // ------------------------------------------------------------------ Brent

    /// <summary>
    /// Brent's method: bisection, secant and inverse quadratic interpolation with a guaranteed bracket
    /// </summary>
    /// <remarks>
    /// Keeps a bracket $[b,c]$ with $f(b)f(c)\le0$ and tries an inverse quadratic (or secant) step; the step is accepted only if it lies well inside the bracket and shrinks fast enough, otherwise a bisection step is taken. It converges superlinearly for smooth $f$ and never worse than bisection.
    /// Stops when $|f(b)|\lt$ tolerance or the bracket is shorter than the tolerance. The iterates are rounded to <paramref name="context"/> accuracy (default 30 digits).
    /// </remarks>
    public static RootResult BrentMethod(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        Rational tolerance = default,
        int maxIterations = 100,
        EvaluationContext? context = null) =>
        BrentCore(function, a, b, tolerance, maxIterations, NumericHelpers.Bits(context), CancellationToken.None, RootFindingMethod.Brent);

    private static RootResult BrentCore(Func<Rational, Rational> function, Rational a, Rational b,
        Rational tolerance, int maxIterations, int bits, CancellationToken ct, RootFindingMethod name)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        var fa = function(a);
        var fb = function(b);
        if (fa * fb > Rational.Zero)
        {
            throw new ArgumentException("Function must have opposite signs at endpoints");
        }

        if (Steps.IsRecording)
        {
            Steps.Add("Keep a bracket; use inverse quadratic interpolation or the secant step if it is safe, bisection otherwise", rule: "Brent's method");
        }

        var c = a;
        var fc = fa;
        var d = b - a;
        var e = d;
        var half = new Rational(1, 2);
        int iterations = 0;

        while (iterations < maxIterations)
        {
            ct.ThrowIfCancellationRequested();
            if (fb * fc > Rational.Zero)
            {
                c = a; fc = fa;
                d = b - a; e = d;
            }
            if (Rational.Abs(fc) < Rational.Abs(fb))
            {
                a = b; b = c; c = a;
                fa = fb; fb = fc; fc = fa;
            }

            var tol1 = tolerance * half;
            var xm = (c - b) * half;
            if (fb.IsZero || Rational.Abs(fb) < tolerance || Rational.Abs(xm) <= tol1)
            {
                StepIteration(iterations, b, fb, Less("|f(b)|", Rational.Abs(fb), tolerance) + @",\quad " + Less("|c-b|/2", Rational.Abs(xm), tol1), true, "b");
                return new RootResult(b, fb, iterations, true, name);
            }

            string kind = "bisection";
            if (Rational.Abs(e) >= tol1 && Rational.Abs(fa) > Rational.Abs(fb))
            {
                Rational p, q;
                var s = fb / fa;
                if (a == c)
                {
                    p = new Rational(2) * xm * s;
                    q = Rational.One - s;
                    kind = "secant";
                }
                else
                {
                    q = fa / fc;
                    var r = fb / fc;
                    p = s * (new Rational(2) * xm * q * (q - r) - (b - a) * (r - Rational.One));
                    q = (q - Rational.One) * (r - Rational.One) * (s - Rational.One);
                    kind = "inverse quadratic interpolation";
                }
                if (p > Rational.Zero)
                {
                    q = -q;
                }

                p = Rational.Abs(p);
                var min1 = new Rational(3) * xm * q - Rational.Abs(tol1 * q);
                var min2 = Rational.Abs(e * q);
                if (new Rational(2) * p < (min1 < min2 ? min1 : min2))
                {
                    e = d;
                    d = NumericHelpers.Limit(p / q, bits);
                }
                else { d = xm; e = d; kind = "bisection"; }
            }
            else { d = xm; e = d; }

            a = b; fa = fb;
            b = Rational.Abs(d) > tol1 ? b + d : b + (xm.IsNegative ? -tol1 : tol1);
            b = NumericHelpers.Limit(b, bits);
            fb = function(b);
            iterations++;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Iteration {iterations}"))
                {
                    Steps.Add($"Step type: {kind}");
                    NumericHelpers.Value("Iterate", "b", b);
                    NumericHelpers.Value("Function value", "f(b)", fb);
                    Steps.AddFormula("Stopping criterion", Less("|f(b)|", Rational.Abs(fb), tolerance));
                }
            }
        }

        return new RootResult(b, fb, iterations, false, name);
    }

    /// <summary>
    /// Asynchronous Brent's method
    /// </summary>
    /// <param name="function">Function to find root for</param>
    /// <param name="a">Left endpoint of interval</param>
    /// <param name="b">Right endpoint of interval</param>
    /// <param name="tolerance">Convergence tolerance</param>
    /// <param name="maxIterations">Maximum number of iterations</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Task representing the root finding computation</returns>
    public static Task<RootResult> BrentMethodAsync(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        Rational tolerance = default,
        int maxIterations = 100,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => BrentCore(function, a, b, tolerance, maxIterations, NumericHelpers.Bits(null), cancellationToken, RootFindingMethod.Brent) with { Description = "Brent (Async)" }, cancellationToken);

    // ------------------------------------------------------------------ Ridders

    /// <summary>
    /// Ridders' method
    /// </summary>
    /// <remarks>
    /// Bracketing method with quadratic convergence per step (two function evaluations): from the midpoint $m$ of $[x_l,x_h]$ it takes
    /// $x=m+(m-x_l)\frac{\operatorname{sgn}(f_l-f_h)\,f_m}{\sqrt{f_m^2-f_lf_h}}$, the zero of the exponential-corrected secant, and keeps the sub-bracket that still changes sign.
    /// The square root is evaluated to <paramref name="context"/> accuracy (default 30 digits).
    /// </remarks>
    public static RootResult Ridders(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        Rational tolerance = default,
        int maxIterations = 100,
        EvaluationContext? context = null)
    {
        tolerance = NumericHelpers.Tol(tolerance);
        int digits = (context ?? EvaluationContext.Empty).Digits;
        int bits = NumericHelpers.Bits(context);
        var xl = a; var xh = b;
        var fl = function(xl); var fh = function(xh);
        if (fl * fh > Rational.Zero)
        {
            throw new ArgumentException("Function must have opposite signs at endpoints");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Exponential-corrected secant step from the midpoint",
                @"x = m + (m-x_l)\,\frac{\operatorname{sgn}(f_l-f_h)\, f_m}{\sqrt{f_m^2 - f_l f_h}}", rule: "Ridders' method");
        }

        if (fl.IsZero)
        {
            return new RootResult(xl, fl, 0, true, RootFindingMethod.Ridders);
        }

        if (fh.IsZero)
        {
            return new RootResult(xh, fh, 0, true, RootFindingMethod.Ridders);
        }

        Rational? ans = null;
        Rational fans = Rational.Zero;
        for (int k = 1; k <= maxIterations; k++)
        {
            var xm = (xl + xh) / new Rational(2);
            var fm = function(xm);
            var s = RationalMath.Sqrt(fm * fm - fl * fh, digits);
            if (s.IsZero)
            {
                return new RootResult(ans ?? xm, ans is null ? fm : fans, k - 1, ans is not null, RootFindingMethod.Ridders);
            }

            var xnew = NumericHelpers.Limit(xm + (xm - xl) * ((fl >= fh ? Rational.One : Rational.NegativeOne) * fm / s), bits);
            var fnew = function(xnew);
            bool done = (ans is { } prev && Rational.Abs(xnew - prev) <= tolerance) || fnew.IsZero || Rational.Abs(fnew) < tolerance;
            ans = xnew; fans = fnew;
            StepIteration(k, xnew, fnew, Less("|f(x)|", Rational.Abs(fnew), tolerance), done);
            if (done)
            {
                return new RootResult(xnew, fnew, k, true, RootFindingMethod.Ridders);
            }

            if ((fm > Rational.Zero) != (fnew > Rational.Zero)) { xl = xm; fl = fm; xh = xnew; fh = fnew; }
            else if ((fl > Rational.Zero) != (fnew > Rational.Zero)) { xh = xnew; fh = fnew; }
            else { xl = xnew; fl = fnew; }

            if (Rational.Abs(xh - xl) <= tolerance)
            {
                return new RootResult(xnew, fnew, k, true, RootFindingMethod.Ridders);
            }
        }
        return new RootResult(ans ?? xl, fans, maxIterations, false, RootFindingMethod.Ridders);
    }

    // ------------------------------------------------------------------ all roots in an interval

    /// <summary>
    /// Finds the roots of $f$ in $[a,b]$ by scanning and refining sign changes.
    /// </summary>
    /// <remarks>
    /// $f$ is sampled at <paramref name="subintervals"/>+1 equidistant points; sample points where $f=0$ are roots, every subinterval with a sign change is refined with <see cref="BrentMethod"/>.
    /// Roots of even multiplicity (no sign change) and several roots within one subinterval are missed: choose more subintervals if in doubt.
    /// </remarks>
    public static IReadOnlyList<RootResult> FindAllRootsInInterval(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int subintervals = 100,
        Rational tolerance = default,
        EvaluationContext? context = null)
    {
        if (subintervals < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(subintervals));
        }

        if (b < a)
        {
            (a, b) = (b, a);
        }

        tolerance = NumericHelpers.Tol(tolerance);
        var roots = new List<RootResult>();
        var h = (b - a) / new Rational(subintervals);
        var xPrev = a;
        var fPrev = function(a);
        if (fPrev.IsZero)
        {
            Steps.Add($"$f({NumericHelpers.Fmt(a)}) = 0$: exact root");
            roots.Add(new RootResult(a, fPrev, 0, true, RootFindingMethod.Scan));
        }
        for (int i = 1; i <= subintervals; i++)
        {
            var x = i == subintervals ? b : a + h * new Rational(i);
            var fx = function(x);
            if (fx.IsZero)
            {
                Steps.Add($"$f({NumericHelpers.Fmt(x)}) = 0$: exact root");
                roots.Add(new RootResult(x, fx, 0, true, RootFindingMethod.Scan));
            }
            else if (!fPrev.IsZero && (fPrev > Rational.Zero) != (fx > Rational.Zero))
            {
                using (Steps.Section($"Sign change in [{NumericHelpers.Decimal(xPrev, 4)}, {NumericHelpers.Decimal(x, 4)}]"))
                {
                    roots.Add(BrentMethod(function, xPrev, x, tolerance, 200, context));
                }
            }
            xPrev = x;
            fPrev = fx;
        }
        return roots;
    }
}
