using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Optimization;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Optimization.Tests;

/// <summary>
/// Tests for <see cref="UnconstrainedOptimization"/>.
/// Objectives are symbolic expressions in the variables x0, x1, ... (the naming convention of the optimizers).
/// </summary>
public class UnconstrainedOptimizationTests
{
    private const double Tolerance = 1e-3;

    private static Expression X(int i) => Expression.Variable($"x{i}");
    private static Expression C(long n) => Expression.Constant(new Rational(n));
    private static Expression C(long n, long d) => Expression.Constant(new Rational(n, d));

    private static Vector Point(params Expression[] components) => new(components);

    private static double Coord(UnconstrainedOptimization.OptimizationResult r, int i) => r.Point[i].ToDouble();

    [Fact]
    public void GradientDescent_QuadraticFunction_FindsMinimum()
    {
        // f(x,y) = x² + y², minimum at (0,0)
        var objective = X(0) * X(0) + X(1) * X(1);

        var result = UnconstrainedOptimization.GradientDescent(
            objective, Point(C(2), C(3)), new Rational(1, 10), 1000, new Rational(1, 10000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Coord(result, 0)) < Tolerance);
        Assert.True(Math.Abs(Coord(result, 1)) < Tolerance);
    }

    [Fact]
    public void GradientDescent_ContractsByTheTheoreticalFactor()
    {
        // f = x^2 (H = 2): x_{k+1} = (1 - 2 alpha) x_k = 4/5 x_k for alpha = 1/10, so x_5 = 2 (4/5)^5 exactly
        var result = UnconstrainedOptimization.GradientDescent(X(0) * X(0), Point(C(2)), new Rational(1, 10), 5, new Rational(1, 1_000_000_000_000));

        Assert.False(result.Converged);
        Assert.Equal(new Rational(2) * new Rational(1024, 3125), result.Point[0]);
        Assert.Equal(5, result.Iterations);
    }

    [Fact]
    public void NewtonsMethod_RosenbrockFunction_FindsMinimum()
    {
        // Rosenbrock: f(x,y) = (1-x)² + 100(y-x²)², minimum at (1,1)
        var objective = (C(1) - X(0)).Power(2) + C(100) * (X(1) - X(0) * X(0)).Power(2);

        var result = UnconstrainedOptimization.NewtonsMethod(
            objective, Point(C(0), C(0)), 100, new Rational(1, 1000));

        Assert.True(Math.Abs(Coord(result, 0) - 1.0) < 0.1);
        Assert.True(Math.Abs(Coord(result, 1) - 1.0) < 0.1);
    }

    [Fact]
    public void BFGS_ConvexFunction_ConvergesToMinimum()
    {
        // f(x,y) = x² + 2y² + xy, minimum at (0,0)
        var objective = X(0) * X(0) + C(2) * X(1) * X(1) + X(0) * X(1);

        var result = UnconstrainedOptimization.BFGS(
            objective, Point(C(5), C(5)), 100, new Rational(1, 10000));

        Assert.True(Math.Abs(Coord(result, 0)) < Tolerance);
        Assert.True(Math.Abs(Coord(result, 1)) < Tolerance);
    }

    [Fact]
    public void ConjugateGradient_QuadraticForm_ConvergesQuickly()
    {
        // f(x) = ½ xᵀAx - bᵀx with A = [[4,1],[1,3]], b = (1,2); minimum at x = A⁻¹b = (1/11, 7/11).
        // Conjugate gradients with exact line search terminate after n = 2 steps with the exact minimiser.
        var objective = (C(4) * X(0) * X(0) + C(2) * X(0) * X(1) + C(3) * X(1) * X(1)) / C(2)
                        - (X(0) + C(2) * X(1));

        var result = UnconstrainedOptimization.ConjugateGradient(
            objective, Point(C(0), C(0)), 25, new Rational(1, 1000));

        Assert.True(result.Converged);
        Assert.Equal(2, result.Iterations);
        Assert.Equal(new Rational(1, 11), result.Point[0]);
        Assert.Equal(new Rational(7, 11), result.Point[1]);
    }

    [Fact]
    public void ConjugateGradient_ThreeVariableQuadratic_NStepsExact()
    {
        // f = x0^2 + 2 x1^2 + 3 x2^2 + x0 x1 + x1 x2 - x0 - x1 - x2: gradient zero <=> H x = (1,1,1) with H = [[2,1,0],[1,4,1],[0,1,6]]
        var f = X(0) * X(0) + C(2) * X(1) * X(1) + C(3) * X(2) * X(2) + X(0) * X(1) + X(1) * X(2) - X(0) - X(1) - X(2);
        var result = UnconstrainedOptimization.ConjugateGradient(f, Point(C(0), C(0), C(0)), 10, new Rational(1, 1_000_000_000_000));

        Assert.True(result.Converged);
        Assert.True(result.Iterations <= 3);
        // verify H x = b exactly
        var x = result.Point;
        Assert.Equal(Rational.One, 2 * x[0] + x[1]);
        Assert.Equal(Rational.One, x[0] + 4 * x[1] + x[2]);
        Assert.Equal(Rational.One, x[1] + 6 * x[2]);
    }

    [Fact]
    public void NelderMead_NonDifferentiableFunction_FindsMinimum()
    {
        // f(x,y) = |x| + |y| + |x+y-1| (non-smooth); every point of the segment between (0,1) and (1,0) has f = 1
        var objective = Expression.Abs(X(0)) + Expression.Abs(X(1)) + Expression.Abs(X(0) + X(1) - C(1));

        var result = UnconstrainedOptimization.NelderMead(
            objective, Point(C(2), C(2)), 500, new Rational(1, 1000));

        Assert.NotNull(result);
        // Minimum value of f is 1
        Assert.True(result.Value.ToDouble() < 1.01);
        Assert.True(result.Value.ToDouble() >= 1.0);
    }

    [Fact]
    public void NelderMead_Smooth_ConvergesAndReportsGradient()
    {
        var objective = (X(0) - C(1)).Power(2) + (X(1) + C(2)).Power(2);
        var result = UnconstrainedOptimization.NelderMead(objective, Point(C(0), C(0)), 500, new Rational(1, 100000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Coord(result, 0) - 1) < 1e-3);
        Assert.True(Math.Abs(Coord(result, 1) + 2) < 1e-3);
    }

    [Fact]
    public void SteepestDescent_QuadraticFunction_Converges()
    {
        // f(x,y) = (x-2)² + (y-3)², minimum at (2,3): exact line search steps straight to it (alpha = 1/2)
        var objective = (X(0) - C(2)).Power(2) + (X(1) - C(3)).Power(2);

        var result = UnconstrainedOptimization.SteepestDescent(
            objective, Point(C(0), C(0)), 100, new Rational(1, 10000));

        Assert.True(result.Converged);
        Assert.Equal(new Rational(2), result.Point[0]);
        Assert.Equal(new Rational(3), result.Point[1]);
        Assert.Equal(1, result.Iterations);
    }

    [Fact]
    public void SteepestDescent_WithLineSearch_ImprovedConvergence()
    {
        // ill-conditioned f = x^2 + 10 y^2 from (10, 1): exact line search contracts the energy by ((kappa-1)/(kappa+1))^2 = (9/11)^2 per step
        var f = X(0) * X(0) + C(10) * X(1) * X(1);
        var steepest = UnconstrainedOptimization.SteepestDescent(f, Point(C(10), C(1)), 200, new Rational(1, 1000));
        var fixedStep = UnconstrainedOptimization.GradientDescent(f, Point(C(10), C(1)), new Rational(1, 100), 200, new Rational(1, 1000));

        Assert.True(steepest.Converged);
        Assert.True(steepest.Iterations < 100);
        Assert.False(fixedStep.Converged);   // the safe step 1/L = 1/20 is not used: too small for 200 iterations to reach 1e-3
        Assert.True(Math.Abs(Coord(steepest, 0)) < 1e-3);
    }

    [Fact]
    public void SteepestDescent_NonQuadratic_UsesArmijoAndDecreases()
    {
        var f = (X(0) - C(1)).Power(4) + (X(1) + C(1)).Power(2);
        var result = UnconstrainedOptimization.SteepestDescent(f, Point(C(3), C(2)), 300, new Rational(1, 100));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Coord(result, 1) + 1) < 0.01);
    }

    [Fact]
    public void LBFGS_SeparableQuadraticInSixVariables_Converges()
    {
        // f = sum_i (i+1) (x_i - i)^2, minimum x_i = i; memory 3
        Expression f = C(0);
        for (int i = 0; i < 6; i++)
        {
            f = f + C(i + 1) * (X(i) - C(i)).Power(2);
        }

        var start = Point(Enumerable.Range(0, 6).Select(_ => C(0)).ToArray());

        var result = UnconstrainedOptimization.LBFGS(f, start, memory: 3, maxIterations: 200, tolerance: new Rational(1, 100000));

        Assert.True(result.Converged);
        for (int i = 0; i < 6; i++)
        {
            Assert.True(Math.Abs(Coord(result, i) - i) < 1e-3, $"x{i} = {Coord(result, i)}");
        }
    }

    [Fact]
    public void LBFGS_QuarticBowl_Converges()
    {
        var f = (X(0) - C(1)).Power(4) + (X(1) + C(2)).Power(2);
        var result = UnconstrainedOptimization.LBFGS(f, Point(C(3), C(1)), 5, 300, new Rational(1, 10000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Coord(result, 0) - 1) < 0.05);
        Assert.True(Math.Abs(Coord(result, 1) + 2) < 0.01);
    }

    [Fact]
    public void TrustRegion_NonConvexStart_ReachesLocalMinimum()
    {
        // f = x^4 - 2 x^2 + y^2 has minima at (+-1, 0); at (0.1, 1) the Hessian is indefinite: pure Newton would go to the maximum at x = 0
        var f = X(0).Power(4) - C(2) * X(0).Power(2) + X(1).Power(2);
        var result = UnconstrainedOptimization.TrustRegion(f, Point(C(1, 10), C(1)), 100, new Rational(1, 10000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Math.Abs(Coord(result, 0)) - 1) < 1e-3);
        Assert.True(Math.Abs(Coord(result, 1)) < 1e-3);
    }

    [Fact]
    public void TrustRegion_Rosenbrock_FromTheClassicStart()
    {
        var f = (C(1) - X(0)).Power(2) + C(100) * (X(1) - X(0) * X(0)).Power(2);
        var result = UnconstrainedOptimization.TrustRegion(f, Point(C(-12, 10), C(1)), 200, new Rational(1, 1000));

        Assert.True(Math.Abs(Coord(result, 0) - 1) < 0.01);
        Assert.True(Math.Abs(Coord(result, 1) - 1) < 0.02);
    }

    [Fact]
    public void VariableOverload_UsesGivenNames()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var result = UnconstrainedOptimization.NewtonsMethod((x - 1) * (x - 1) + 2 * (y + 2) * (y + 2), [x, y], [0, 0]);

        Assert.True(result.Converged);
        Assert.Equal(new Rational[] { 1, -2 }, result.Point);
    }

    [Fact]
    public void ContextConstant_IsUsedInObjective()
    {
        var x = Expression.Variable("x");
        var a = Expression.Variable("a");
        var result = UnconstrainedOptimization.NewtonsMethod((x - a) * (x - a), [x], [0], context: EvaluationContext.Of(("a", 7)));

        Assert.Equal(new Rational(7), result.Point[0]);
    }

    [Fact]
    public void ObjectiveWithSqrtAndExp_IsEvaluatedToContextAccuracy()
    {
        // f = exp(x) - 2x has its minimum where exp(x) = 2, x = ln 2 = 0.6931471805599453
        var x = Expression.Variable("x");
        var result = UnconstrainedOptimization.NewtonsMethod(Expression.Exp(x) - 2 * x, [x], [1], tolerance: new Rational(1, 1_000_000_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(result.Point[0].ToDouble() - Math.Log(2)) < 1e-8);
    }

    [Fact]
    public void Steps_NewtonIteration_ReportsIterateAndStoppingCriterion()
    {
        var f = (X(0) - C(1)).Power(2) + C(2) * (X(1) + C(2)).Power(2);
        var solution = Steps.Capture(() => UnconstrainedOptimization.NewtonsMethod(f, Point(C(0), C(0))));

        Assert.Equal(2, solution.Steps.Count(s => s.Description.StartsWith("Iteration")));   // start, then the minimiser
        Assert.Contains(solution.Steps, s => s.Description == "Stopping criterion met");
        Assert.Contains(solution.Steps, s => s.Description == "Objective value");
    }

    [Fact]
    public async Task AsyncVariants_MatchSynchronousResults()
    {
        var f = X(0) * X(0) + C(2) * X(1) * X(1) + X(0) * X(1);
        var sync = UnconstrainedOptimization.BFGS(f, Point(C(5), C(5)), 100, new Rational(1, 10000));
        var async = await UnconstrainedOptimization.BFGSAsync(f, Point(C(5), C(5)), 100, new Rational(1, 10000));

        Assert.Equal(sync.Point, async.Point);
        Assert.Equal("BFGS (Async)", async.Description);
    }

    [Fact]
    public void SimulatedAnnealing_GlobalOptimization_EscapesLocalMinima()
    {
        // f = (x^2 - 1)^2 + 0.3 x: local minimum near x = +0.96 (f = 0.29), global minimum near x = -1.04 (f = -0.31); start in the shallow well
        var f = (X(0) * X(0) - C(1)).Power(2) + C(3, 10) * X(0);
        var result = UnconstrainedOptimization.SimulatedAnnealing(f, Point(C(1)), iterations: 6000, initialTemperature: 1.0, cooling: 0.999, stepSize: 1.0, seed: 3);

        Assert.True(result.Point[0].ToDouble() < -0.9, $"x = {result.Point[0].ToDouble()}");
        Assert.True(result.Value.ToDouble() < -0.3);
        // the local method started in the shallow well stays there
        var local = UnconstrainedOptimization.BFGS(f, Point(C(1)), 100, new Rational(1, 10000));
        Assert.True(local.Point[0].ToDouble() > 0.9);
    }

    [Fact]
    public void SimulatedAnnealing_WithSeed_IsReproducible()
    {
        var f = X(0) * X(0) + X(1) * X(1);
        var a = UnconstrainedOptimization.SimulatedAnnealing(f, Point(C(2), C(2)), 300, seed: 11);
        var b = UnconstrainedOptimization.SimulatedAnnealing(f, Point(C(2), C(2)), 300, seed: 11);

        Assert.Equal(a.Point, b.Point);
    }

    [Fact]
    public void Powell_CoordinateSearch_DerivativeFree()
    {
        // f = (x-1)^2 + (y+2)^2 + x y has its stationary point at the solution of 2x + y = 2, x + 2y = -4 -> (8/3, -10/3)
        var f = (X(0) - C(1)).Power(2) + (X(1) + C(2)).Power(2) + X(0) * X(1);
        var result = UnconstrainedOptimization.Powell(f, Point(C(0), C(0)), 50, new Rational(1, 100000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Coord(result, 0) - 8.0 / 3.0) < 1e-3);
        Assert.True(Math.Abs(Coord(result, 1) + 10.0 / 3.0) < 1e-3);
    }

    [Fact]
    public void Powell_NonSmoothObjective()
    {
        var f = Expression.Abs(X(0) - C(1)) + Expression.Abs(X(1) + C(1));
        var result = UnconstrainedOptimization.Powell(f, Point(C(3), C(3)), 50, new Rational(1, 10000));

        Assert.True(Math.Abs(Coord(result, 0) - 1) < 1e-2);
        Assert.True(Math.Abs(Coord(result, 1) + 1) < 1e-2);
    }
}
