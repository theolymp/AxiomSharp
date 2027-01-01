using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.NumericalAnalysis.Tests;

// RootFinding.* with Func<Rational,Rational> and with symbolic Expression overloads.
public class RootFindingTests
{
    // The algorithms are called with tolerance 1e-6, so roots are only accurate to about that.
    private const double Tolerance = 1e-6;
    private static readonly Rational Tol = new(1, 1000000);
    private static readonly Expression X = Expression.Variable("x");

    private static Rational Close(double value) => Rational.FromDouble(value);

    [Fact]
    public void Bisection_LinearFunction_FindsRoot()
    {
        // f(x) = 2x - 4, root at x = 2
        var result = RootFinding.Bisection(x => x * 2 - 4, 0, 5, Tol);

        Assert.True(Math.Abs(result.Root.ToDouble() - 2.0) < Tolerance);
    }

    [Fact]
    public void Bisection_QuadraticFunction_FindsRoot()
    {
        // f(x) = x^2 - 4, root x = 2 in [0,3]
        var result = RootFinding.Bisection(x => x * x - 4, 0, 3, Tol);

        Assert.True(Math.Abs(result.Root.ToDouble() - 2.0) < Tolerance);
    }

    [Fact]
    public void NewtonRaphson_QuadraticFunction_FindsRoot()
    {
        var result = RootFinding.NewtonRaphson(x => x * x - 4, x => x * 2, 3, Tol, 100);

        Assert.True(Math.Abs(result.Root.ToDouble() - 2.0) < Tolerance);
        Assert.True(result.Converged);
    }

    [Fact]
    public void NewtonRaphson_CubicFunction_FindsRoot()
    {
        // f(x) = x^3 - 8, f'(x) = 3x^2
        var result = RootFinding.NewtonRaphson(x => Rational.Pow(x, 3) - 8, x => 3 * x * x, 3, Tol, 100);

        Assert.True(Math.Abs(result.Root.ToDouble() - 2.0) < Tolerance);
    }

    [Fact]
    public void Secant_ExponentialFunction_FindsRoot()
    {
        // f(x) = e^x - 2, root at ln 2
        var result = RootFinding.SecantMethod(x => Rational.Exp(x) - 2, 0, 1, Tol, 100);

        Assert.True(Math.Abs(result.Root.ToDouble() - Math.Log(2)) < 0.001);
    }

    [Fact]
    public void FixedPoint_SimpleFunction_FindsFixedPoint()
    {
        // g(x) = (x + 2/x)/2 has fixed point sqrt(2)
        var result = RootFinding.FixedPointIteration(x => (x + new Rational(2) / x) / 2, 1, Tol, 100);

        Assert.True(Math.Abs(result.Root.ToDouble() - Math.Sqrt(2)) < 0.001);
    }

    [Fact]
    public void Brent_CombinedMethod_Converges()
    {
        // f(x) = x^3 - 2x - 5, root ~ 2.094551
        Func<Rational, Rational> f = x => Rational.Pow(x, 3) - x * 2 - 5;
        var result = RootFinding.BrentMethod(f, 2, 3, Tol);

        Assert.True(result.Converged);
        Assert.True(Rational.Abs(result.FunctionValue) < Tol);
    }

    [Fact]
    public void Brent_CombinedMethod_FindsRoot()
    {
        // x^3 - 2x - 5 has its real root at 2.0945514815423265...
        var result = RootFinding.BrentMethod(x => Rational.Pow(x, 3) - x * 2 - 5, 2, 3, Tol);

        Assert.True(result.Converged);
        Assert.True(Rational.Abs(result.Root - Close(2.0945514815423265)) < new Rational(1, 100000));
        Assert.True(result.Iterations < 15, $"{result.Iterations} iterations");
        // the iterates stay small (they are rounded to the working precision)
        Assert.True(result.Root.Denominator.GetBitLength() <= 200);
    }

    [Fact]
    public void Brent_TightTolerance_ReachesIt()
    {
        var result = RootFinding.BrentMethod(x => Rational.Pow(x, 3) - x * 2 - 5, 2, 3, new Rational(1, 1_000_000_000_000_000));

        Assert.True(result.Converged);
        Assert.True(Rational.Abs(result.Root - Close(2.0945514815423265)) < new Rational(1, 1_000_000_000_000));
    }

    [Fact]
    public void RegulaFalsi_LinearFunction_FindsRoot()
    {
        var result = RootFinding.RegulaFalsi(x => x * 3 - 6, 0, 5, Tol, 100);

        Assert.True(Math.Abs(result.Root.ToDouble() - 2.0) < Tolerance);
    }

    [Fact]
    public void Muller_QuadraticApproximation_FindsRoot()
    {
        // f(x) = x^2 - 9, root 3
        var result = RootFinding.MullerMethod(x => x * x - 9, 0, 1, 4, Tol, 100);

        Assert.True(result.Converged);
        Assert.True(Math.Abs(result.Root.ToDouble() - 3.0) < 1e-4);
    }

    [Fact]
    public void Muller_QuadraticApproximation_ReachesTolerance()
    {
        // The parabola through (0,-9), (1,-8), (4,7) is x^2 - 9 itself, so one step lands on the root 3
        // (the discriminant is a perfect square, the square root is exact)
        var result = RootFinding.MullerMethod(x => x * x - 9, 0, 1, 4, Tol, 100);

        Assert.True(result.Converged);
        Assert.Equal(new Rational(3), result.Root);
        Assert.True(result.Iterations <= 2);
    }

    [Fact]
    public void Muller_Cubic_ConvergesSuperlinearly()
    {
        // x^3 - 2 has the real root 2^(1/3) = 1.2599210498948732...
        var result = RootFinding.MullerMethod(x => Rational.Pow(x, 3) - 2, 1, new Rational(3, 2), 2, new Rational(1, 1_000_000_000));

        Assert.True(result.Converged);
        Assert.True(result.Iterations <= 9, $"{result.Iterations} iterations");
        Assert.True(Rational.Abs(result.Root - Close(1.2599210498948732)) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void Muller_NegativeDiscriminant_ReportsNoConvergence()
    {
        // x^2 + 1: only complex roots
        var result = RootFinding.MullerMethod(x => x * x + 1, 0, 1, 2, Tol, 20);

        Assert.False(result.Converged);
    }

    [Fact]
    public void Ridders_ImprovedFalsePosition_FindsRoot()
    {
        // sin(x) - 1/2 on [0,1]: root pi/6
        var f = Expression.Sin(X) - Expression.Constant(new Rational(1, 2));
        var result = RootFinding.Ridders(f, X, 0, 1, tolerance: new Rational(1, 1_000_000_000));

        Assert.True(result.Converged);
        Assert.True(Rational.Abs(result.Root - RationalMath.Pi(30) / 6) < new Rational(1, 100_000_000));
    }

    [Fact]
    public void FindAllRootsInInterval_MultipleRoots_FindsAll()
    {
        // (x-1)(x-2)(x-3) on [0,4]: roots 1, 2, 3 (the sample points hit them exactly with 100 subintervals)
        var roots = RootFinding.FindAllRootsInInterval(x => (x - 1) * (x - 2) * (x - 3), 0, 4);

        Assert.Equal(new Rational[] { 1, 2, 3 }, roots.Select(r => r.Root).ToArray());
    }

    [Fact]
    public void FindAllRootsInInterval_Symbolic_FindsDoubleRoots()
    {
        // 1 - cos x touches 0 at 0 and 2 pi without a sign change
        var x = AxiomSharp.Core.Expressions.Expression.Variable("x");
        var roots = RootFinding.FindAllRootsInInterval(1 - AxiomSharp.Core.Expressions.Expression.Cos(x), x, -1, 7);
        Assert.Equal([0.0, 2 * Math.PI], roots.Select(r => r.Root.ToDouble()), (p, q) => Math.Abs(p - q) < 1e-14);
    }

    [Fact]
    public void FindAllRootsInInterval_RootsBetweenSamples_AreRefined()
    {
        // (x^2 - 2)(3x + 1) on [-1, 2]: roots -1/3 and sqrt 2 (-sqrt 2 lies outside)
        var roots = RootFinding.FindAllRootsInInterval(x => (x * x - 2) * (x * 3 + 1), -1, 2, 30, new Rational(1, 1_000_000_000));

        Assert.Equal(2, roots.Count);
        Assert.True(Rational.Abs(roots[0].Root + new Rational(1, 3)) < new Rational(1, 100_000_000));
        Assert.True(Rational.Abs(roots[1].Root - Close(Math.Sqrt(2))) < new Rational(1, 100_000_000));
    }

    [Fact]
    public void Bisection_NoRootInInterval_ThrowsException()
    {
        // f(x) = x^2 + 1 has no real roots: same sign at both endpoints. The library throws ArgumentException.
        Assert.Throws<ArgumentException>(() => RootFinding.Bisection(x => x * x + 1, -2, 2, Tol));
    }

    [Fact]
    public void NewtonRaphson_BadInitialGuess_MayDiverge()
    {
        // f(x) = x^3 - 2x + 2 from x0 = 0 cycles 0 -> 1 -> 0 -> ... and never converges
        var result = RootFinding.NewtonRaphson(
            x => Rational.Pow(x, 3) - x * 2 + 2, x => 3 * x * x - 2, 0, Tol, 10);

        Assert.NotNull(result);
        Assert.False(result.Converged);
    }

    [Fact]
    public void NewtonRaphson_ZeroDerivative_StopsWithoutConvergence()
    {
        var result = RootFinding.NewtonRaphson(x => x * x + 1, x => x * 2, 0, Tol, 10);

        Assert.False(result.Converged);
    }

    [Fact]
    public void Bisection_RootAtEndpoint_IsReturnedExactly()
    {
        var result = RootFinding.Bisection(x => x - 2, 2, 5, Tol);

        Assert.Equal(new Rational(2), result.Root);
        Assert.True(result.Converged);
    }

    // ---------------------------------------------------------------- Expression overloads

    [Fact]
    public void NewtonRaphson_Expression_UsesSymbolicDerivativeAndIsExact()
    {
        // x^2 - 2: 1 -> 3/2 -> 17/12 -> 577/408 (continued-fraction convergents of sqrt 2)
        var result = RootFinding.NewtonRaphson(X * X - 2, X, 1, maxIterations: 3);

        Assert.Equal(new Rational(577, 408), result.Root);
        Assert.Equal(3, result.Iterations);
    }

    [Fact]
    public void NewtonRaphson_ExpressionWithSqrt_ConvergesToSolution()
    {
        // sqrt(x) = 3 - x has the solution x = (7 - sqrt 13)/2 = 1.6972243622680054...
        var f = Expression.Sqrt(X) + X - 3;
        var result = RootFinding.NewtonRaphson(f, X, 2, tolerance: new Rational(1, 1_000_000_000_000));

        Assert.True(result.Converged);
        Assert.True(Rational.Abs(result.Root - Close(1.6972243622680054)) < new Rational(1, 10_000_000_000));
    }

    [Fact]
    public void NewtonRaphson_ExplicitDerivativeExpression()
    {
        var result = RootFinding.NewtonRaphson(X * X - 2, X * 2, X, 1, maxIterations: 3);

        Assert.Equal(new Rational(577, 408), result.Root);
    }

    [Fact]
    public void Bisection_ExpressionWithContextConstant_UsesBinding()
    {
        // x^2 - c with c bound in the context
        var c = Expression.Variable("c");
        var result = RootFinding.Bisection(X * X - c, X, 0, 5, EvaluationContext.Of(("c", 9)), Tol);

        Assert.True(Math.Abs(result.Root.ToDouble() - 3.0) < Tolerance);
    }

    [Fact]
    public void Secant_Expression_FindsRoot()
    {
        var result = RootFinding.SecantMethod(X * X * X - X - 1, X, 1, 2, tolerance: new Rational(1, 1_000_000_000));

        // plastic number 1.324717957244746...
        Assert.True(result.Converged);
        Assert.True(Rational.Abs(result.Root - Close(1.324717957244746)) < new Rational(1, 100_000_000));
    }

    [Fact]
    public void RegulaFalsi_And_FixedPoint_Expression()
    {
        var rf = RootFinding.RegulaFalsi(X * X - 2, X, 1, 2, tolerance: new Rational(1, 100_000));
        Assert.True(Rational.Abs(rf.Root - Close(Math.Sqrt(2))) < new Rational(1, 10_000));

        // x = (x + 2/x)/2 has the fixed point sqrt 2
        var fp = RootFinding.FixedPointIteration((X + Expression.Constant(2) / X) / 2, X, 1, tolerance: new Rational(1, 1_000_000_000));
        Assert.True(fp.Converged);
        Assert.True(Rational.Abs(fp.Root - Close(Math.Sqrt(2))) < new Rational(1, 100_000_000));
    }

    [Fact]
    public void Brent_And_Muller_Expression()
    {
        var f = X * X * X - X * 2 - 5;
        var brent = RootFinding.BrentMethod(f, X, 2, 3, tolerance: new Rational(1, 1_000_000_000));
        var muller = RootFinding.MullerMethod(f, X, 2, new Rational(5, 2), 3, tolerance: new Rational(1, 1_000_000_000));

        Assert.True(Rational.Abs(brent.Root - Close(2.0945514815423265)) < new Rational(1, 100_000_000));
        Assert.True(Rational.Abs(muller.Root - Close(2.0945514815423265)) < new Rational(1, 100_000_000));
    }

    [Fact]
    public void ContextDigits_ControlSqrtAccuracyInFunction()
    {
        // f(x) = sqrt(x) - 3/2 -> root 9/4; sqrt of rational squares is exact
        var f = Expression.Sqrt(X) - Expression.Constant(new Rational(3, 2));
        var result = RootFinding.NewtonRaphson(f, X, 2, EvaluationContext.Empty.WithDigits(40), new Rational(1, 1_000_000_000_000_000_000));

        Assert.True(result.Converged);
        Assert.True(Rational.Abs(result.Root - new Rational(9, 4)) < new Rational(1, 1_000_000_000));
    }

    // ---------------------------------------------------------------- steps

    [Fact]
    public void Steps_OneSectionPerIteration_WithIterateAndStoppingCriterion()
    {
        var solution = Steps.Capture(() => RootFinding.NewtonRaphson(X * X - 2, X, 1, maxIterations: 3));

        var titles = solution.Steps.Where(s => s.Description.StartsWith("Iteration")).ToList();
        Assert.Equal(4, titles.Count);   // iteration 0 (start) and 1..3
        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Differentiate symbolically"));
        Assert.Contains(solution.Steps, s => s.Formula != null && s.Formula.Contains("577"));
        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Stopping criterion"));
    }

    [Fact]
    public void Steps_Bisection_ShowsBracketPerIteration()
    {
        var solution = Steps.Capture(() => RootFinding.Bisection(x => x * x - 2, 1, 2, Tol));

        Assert.True(solution.Steps.Count(s => s.Description.StartsWith("Iteration")) >= 15);
        Assert.Contains(solution.Steps, s => s.Description == "New bracket");
    }

    [Fact]
    public void Steps_Brent_ReportsStepType()
    {
        var solution = Steps.Capture(() => RootFinding.BrentMethod(x => Rational.Pow(x, 3) - x * 2 - 5, 2, 3, Tol));

        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Step type:"));
    }

    [Fact]
    public async Task BisectionAsync_MatchesSynchronousResult()
    {
        var sync = RootFinding.Bisection(x => x * x - 2, 1, 2, Tol);
        var async = await RootFinding.BisectionAsync(x => x * x - 2, 1, 2, Tol);

        Assert.Equal(sync.Root, async.Root);
        Assert.Equal("Bisection (Async)", async.Description);
    }
}
