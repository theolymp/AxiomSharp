using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.NumericalAnalysis;

// Expression overloads: the function is compiled once (positional evaluation, no dictionary lookups) and all
// iterates are rounded to the accuracy of the context (see RootFinding remarks).
public static partial class RootFinding
{
    /// <summary>Bisection for a symbolic function $f(x)$ on $[a,b]$.</summary>
    /// <param name="function">The function.</param>
    /// <param name="variable">Its variable, e.g. <c>Expression.Variable("x")</c>.</param>
    /// <param name="a">Left end of the bracket.</param>
    /// <param name="b">Right end of the bracket.</param>
    /// <param name="context">Constants, user functions and accuracy (default <see cref="EvaluationContext.Empty"/>).</param>
    /// <param name="tolerance">Tolerance, default $10^{-6}$.</param>
    /// <param name="maxIterations">Iteration limit.</param>
    public static RootResult Bisection(Expression function, Expression variable, Rational a, Rational b,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100) =>
        Bisection(NumericHelpers.Func1(function, variable, context), a, b, tolerance, maxIterations);

    /// <summary>
    /// Newton's method for a symbolic function; the derivative is computed symbolically
    /// (<see cref="AxiomSharp.Calculus.DifferentialCalculus.Differentiate"/>) and compiled as well.
    /// </summary>
    /// <param name="function">The function $f$.</param>
    /// <param name="variable">Its variable.</param>
    /// <param name="initialGuess">Start value $x_0$.</param>
    /// <param name="context">Constants, user functions and accuracy.</param>
    /// <param name="tolerance">Tolerance, default $10^{-6}$.</param>
    /// <param name="maxIterations">Iteration limit.</param>
    public static RootResult NewtonRaphson(Expression function, Expression variable, Rational initialGuess,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100)
    {
        var derivative = NumericHelpers.Differentiate(function, variable);
        if (Steps.IsRecording)
        {
            Steps.Add("Differentiate symbolically: $f'(x)$", derivative, rule: "differentiation");
        }

        return NewtonRaphson(function, derivative, variable, initialGuess, context, tolerance, maxIterations);
    }

    /// <summary>Newton's method for a symbolic function with a given symbolic derivative.</summary>
    /// <param name="function">The function $f$.</param>
    /// <param name="derivative">Its derivative $f'$ as expression.</param>
    /// <param name="variable">The variable of both.</param>
    /// <param name="initialGuess">Start value $x_0$.</param>
    /// <param name="context">Constants, user functions and accuracy.</param>
    /// <param name="tolerance">Tolerance, default $10^{-6}$.</param>
    /// <param name="maxIterations">Iteration limit.</param>
    public static RootResult NewtonRaphson(Expression function, Expression derivative, Expression variable, Rational initialGuess,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100) =>
        NewtonCore(NumericHelpers.Func1(function, variable, context), NumericHelpers.Func1(derivative, variable, context),
            initialGuess, tolerance, maxIterations, NumericHelpers.Bits(context), CancellationToken.None, RootFindingMethod.NewtonRaphson);

    /// <summary>Secant method for a symbolic function.</summary>
    public static RootResult SecantMethod(Expression function, Expression variable, Rational x0, Rational x1,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100) =>
        SecantCore(NumericHelpers.Func1(function, variable, context), x0, x1, tolerance, maxIterations, NumericHelpers.Bits(context));

    /// <summary>Regula falsi for a symbolic function.</summary>
    public static RootResult RegulaFalsi(Expression function, Expression variable, Rational a, Rational b,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100) =>
        RegulaFalsiCore(NumericHelpers.Func1(function, variable, context), a, b, tolerance, maxIterations, NumericHelpers.Bits(context));

    /// <summary>Fixed-point iteration $x_{k+1}=g(x_k)$ for a symbolic map $g$.</summary>
    public static RootResult FixedPointIteration(Expression g, Expression variable, Rational initialGuess,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100) =>
        FixedPointCore(NumericHelpers.Func1(g, variable, context), initialGuess, tolerance, maxIterations, NumericHelpers.Bits(context));

    /// <summary>Müller's method for a symbolic function.</summary>
    public static RootResult MullerMethod(Expression function, Expression variable, Rational x0, Rational x1, Rational x2,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100) =>
        MullerMethod(NumericHelpers.Func1(function, variable, context), x0, x1, x2, tolerance, maxIterations, context);

    /// <summary>Brent's method for a symbolic function.</summary>
    public static RootResult BrentMethod(Expression function, Expression variable, Rational a, Rational b,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100) =>
        BrentMethod(NumericHelpers.Func1(function, variable, context), a, b, tolerance, maxIterations, context);

    /// <summary>Ridders' method for a symbolic function.</summary>
    public static RootResult Ridders(Expression function, Expression variable, Rational a, Rational b,
        EvaluationContext? context = null, Rational tolerance = default, int maxIterations = 100) =>
        Ridders(NumericHelpers.Func1(function, variable, context), a, b, tolerance, maxIterations, context);

    /// <summary>All roots of a symbolic function in $[a,b]$, also those without a sign change, proved by the interval Newton method
    /// (<see cref="CertifiedRoots"/>). Only where no proof is found, the scan of the delegate overload is used.</summary>
    public static IReadOnlyList<RootResult> FindAllRootsInInterval(Expression function, Expression variable, Rational a, Rational b,
        int subintervals = 100, EvaluationContext? context = null, Rational tolerance = default)
    {
        var f = NumericHelpers.Func1(function, variable, context);
        if (b < a)
        {
            (a, b) = (b, a);
        }

        try
        {
            var found = CertifiedRoots.Find(function, variable, a, b);
            if (found.IsComplete)
            {
                return [.. found.Roots.Select(r => new RootResult(r.Value, r.Exact is null ? f(r.Value) : Rational.Zero, 0, true, RootFindingMethod.IntervalNewton))];
            }
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException) { }
        return FindAllRootsInInterval(f, a, b, subintervals, tolerance, context);
    }
}
