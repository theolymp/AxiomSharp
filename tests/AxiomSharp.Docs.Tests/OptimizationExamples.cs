using AxiomSharp.LinearAlgebra;
using AxiomSharp.Optimization;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/optimization.md (unconstrained, constrained, linear programming).</summary>
public class OptimizationExamples
{
    // Optimizers name the coordinates x0, x1, ... in the objective expression.
    private static Expression X(int i) => Expression.Variable($"x{i}");
    private static Expression C(long n) => Expression.Constant(new Rational(n));
    private static Expression C(long n, long d) => Expression.Constant(new Rational(n, d));

    private static Rational Coord(Vector v, int i) => v[i].Evaluate();

    [Fact]
    public void GradientDescentQuadratic()
    {
        #region GradientDescent
        // f(x0, x1) = x0^2 + x1^2, minimum at the origin. Step: x <- x - alpha * grad f(x).
        Expression f = X(0) * X(0) + X(1) * X(1);

        var result = UnconstrainedOptimization.GradientDescent(
            f, new Vector([C(2), C(3)]), learningRate: 1.Over(10),
            maxIterations: 1000, tolerance: 1.Over(10000));

        double x0 = Coord(result.Solution, 0).ToDouble();   // ~ 0
        double x1 = Coord(result.Solution, 1).ToDouble();   // ~ 0
        #endregion

        Assert.True(result.Converged);
        Assert.InRange(x0, -1e-3, 1e-3);
        Assert.InRange(x1, -1e-3, 1e-3);
    }

    [Fact]
    public void NewtonsMethodExactOnQuadratic()
    {
        #region NewtonQuadratic
        // For a quadratic objective the Newton step x - H^-1 grad f(x) lands on the minimizer in one
        // iteration, and with exact rational arithmetic the result is exact:
        // f = (x0 - 1)^2 + 2 (x1 + 2)^2  ->  minimizer (1, -2).
        Expression f = (X(0) - C(1)).Power(2) + C(2) * (X(1) + C(2)).Power(2);

        var result = UnconstrainedOptimization.NewtonsMethod(f, new Vector([C(0), C(0)]));
        #endregion

        Assert.True(result.Converged);
        Assert.Equal(new Rational(1), Coord(result.Solution, 0));
        Assert.Equal(new Rational(-2), Coord(result.Solution, 1));
    }

    [Fact]
    public void NewtonWithCrossTerm()
    {
        #region NewtonCrossTerm
        // f = x0^2 + x0 x1 + x1^2 - 3 x0: gradient (2 x0 + x1 - 3, x0 + 2 x1), constant Hessian [[2,1],[1,2]].
        // The stationary point solves 2 x0 + x1 = 3, x0 + 2 x1 = 0  ->  (2, -1).
        Expression f = X(0) * X(0) + X(0) * X(1) + X(1) * X(1) - C(3) * X(0);

        var result = UnconstrainedOptimization.NewtonsMethod(f, new Vector([C(5), C(7)]));
        #endregion

        Assert.True(result.Converged);
        Assert.Equal(new Rational(2), Coord(result.Solution, 0));
        Assert.Equal(new Rational(-1), Coord(result.Solution, 1));
    }

    [Fact]
    public void BfgsConvexFunction()
    {
        #region BFGS
        // f = x0^2 + 2 x1^2 + x0 x1 is convex with minimum 0 at the origin.
        Expression f = X(0) * X(0) + C(2) * X(1) * X(1) + X(0) * X(1);

        var result = UnconstrainedOptimization.BFGS(
            f, new Vector([C(5), C(5)]), maxIterations: 100, tolerance: 1.Over(10000));

        double x0 = Coord(result.Solution, 0).ToDouble();
        double x1 = Coord(result.Solution, 1).ToDouble();
        #endregion

        Assert.InRange(x0, -1e-3, 1e-3);
        Assert.InRange(x1, -1e-3, 1e-3);
    }

    [Fact]
    public void LagrangeConditionViaNewton()
    {
        #region LagrangeViaNewton
        // minimize x0^2 + x1^2 subject to h(x) = x0 + x1 - 1 = 0.
        // Lagrangian L(x0, x1, lambda) = f + lambda * h; its stationary point solves
        // 2 x0 + lambda = 0, 2 x1 + lambda = 0, x0 + x1 = 1  ->  x = (1/2, 1/2), lambda = -1.
        // L is quadratic, so one exact Newton step on L (variables x0, x1, x2 = lambda) finds it.
        Expression lagrangian = X(0) * X(0) + X(1) * X(1) + X(2) * (X(0) + X(1) - C(1));

        var result = UnconstrainedOptimization.NewtonsMethod(lagrangian, new Vector([C(0), C(0), C(0)]));
        #endregion

        Assert.True(result.Converged);
        Assert.Equal(new Rational(1, 2), Coord(result.Solution, 0));
        Assert.Equal(new Rational(1, 2), Coord(result.Solution, 1));
        Assert.Equal(new Rational(-1), Coord(result.Solution, 2));
    }

    private static Vector Pt(params long[] v) => new(v.Select(n => C(n)).ToArray());
    private static Rational Num(Expression e) => e.Evaluate();

    [Fact]
    public void ConjugateGradientIsExactOnQuadratics()
    {
        #region ConjugateGradient
        // f = 1/2 x^T A x - b^T x with A = [[4,1],[1,3]], b = (1,2). With the exact line search
        // alpha = -g.d / d.H.d conjugate gradients reach the exact minimiser A^-1 b = (1/11, 7/11) in n = 2 steps.
        Expression f = (C(4) * X(0) * X(0) + C(2) * X(0) * X(1) + C(3) * X(1) * X(1)) / C(2) - (X(0) + C(2) * X(1));

        var result = UnconstrainedOptimization.ConjugateGradient(f, Pt(0, 0));
        Rational[] minimiser = result.Point;       // 1/11, 7/11
        #endregion

        Assert.Equal(2, result.Iterations);
        Assert.Equal([new Rational(1, 11), new Rational(7, 11)], minimiser);
    }

    [Fact]
    public void LimitedMemoryBfgsAndTrustRegion()
    {
        #region LBFGSTrustRegion
        // Variables other than x0, x1, ... are passed explicitly. L-BFGS keeps only the last `memory` correction pairs.
        var (x, y) = Expression.Variables("x", "y");
        var quartic = (x - 1).Power(4) + (y + 2) * (y + 2);
        var lbfgs = UnconstrainedOptimization.LBFGS(quartic, [x, y], [3, 1],
            memory: 5, maxIterations: 300, tolerance: 1.Over(10000));

        // The Hessian of x^4 - 2x^2 + y^2 is indefinite at (0.1, 1); the trust region still makes progress to a minimum (+-1, 0).
        var doubleWell = x.Power(4) - 2 * x.Power(2) + y.Power(2);
        var trust = UnconstrainedOptimization.TrustRegion(doubleWell, [x, y], [1.Over(10), 1],
            maxIterations: 100, tolerance: 1.Over(10000));
        #endregion

        Assert.True(lbfgs.Converged);
        Assert.True(trust.Converged);
        Assert.InRange(Math.Abs(trust.Point[0].ToDouble()), 0.999, 1.001);
    }

    [Fact]
    public void CriticalSetOnASphere()
    {
        #region CriticalSet
        var (x, y, z) = (Expression.Variable("x"), Expression.Variable("y"), Expression.Variable("z"));
        var sphere = new ConstrainedOptimization.Constraint(x * x + y * y + z * z - 1, ConstrainedOptimization.ConstraintType.Equality);
        var set = ConstrainedOptimization.CriticalSet(x * x + y * y, [sphere], x, y, z)!;
        // value 0 at two points (dimension 0), value 1 on a circle (dimension 1)

        // on the disc x^2 + y^2 <= 1: the value -1 on the whole circle, with an irrational value in the next line
        var disc = new ConstrainedOptimization.Constraint(x * x + y * y - 1, ConstrainedOptimization.ConstraintType.Inequality);
        var onDisc = ConstrainedOptimization.CriticalSet(-(x * x) - y * y, [disc], x, y)!;
        var line = ConstrainedOptimization.CriticalSet(x + y, [disc], x, y)!;   // only the minimum -sqrt(2)
        #endregion

        Assert.Equal([0, 1], set.Select(c => c.Value));
        Assert.Equal([0, 1], set.Select(c => c.Dimension));
        Assert.Equal([-1, 0], onDisc.Select(c => c.Value.Evaluate()));
        Assert.Equal(-Math.Sqrt(2), Assert.Single(line).Value.Evaluate().ToDouble(), 12);
    }

    [Fact]
    public void LagrangeMultipliersDirectly()
    {
        #region LagrangeMultipliers
        // minimize x0^2 + x1^2 subject to x0 + x1 = 1: Newton on the KKT system, solved exactly.
        var constraint = new ConstrainedOptimization.Constraint(X(0) + X(1) - C(1), ConstrainedOptimization.ConstraintType.Equality);
        var result = ConstrainedOptimization.LagrangeMultipliers(X(0) * X(0) + X(1) * X(1), [constraint], Pt(0, 0));

        Rational[] point = result.Point;                       // (1/2, 1/2)
        Rational lambda = Num(result.LagrangeMultipliers![0]); // -1
        #endregion

        Assert.Equal([new Rational(1, 2), new Rational(1, 2)], point);
        Assert.Equal(new Rational(-1), lambda);
    }

    [Fact]
    public void KarushKuhnTucker()
    {
        #region KktActiveSets
        // minimize (x0 - 2)^2 + (x1 - 1)^2 subject to x0 + x1 <= 2: the free minimum (2, 1) is infeasible.
        var g = new ConstrainedOptimization.Constraint(X(0) + X(1) - C(2), ConstrainedOptimization.ConstraintType.Inequality);
        var result = ConstrainedOptimization.LagrangeMultipliers((X(0) - C(2)) * (X(0) - C(2)) + (X(1) - C(1)) * (X(1) - C(1)), [g], Pt(0, 0));

        Rational[] point = result.Point;                   // (3/2, 1/2)
        Rational mu = Num(result.LagrangeMultipliers![0]); // 1
        #endregion

        // 2(x0 - 2) + mu = 0, 2(x1 - 1) + mu = 0 and x0 + x1 = 2 give x0 = x1 + 1.
        Assert.Equal([new Rational(3, 2), new Rational(1, 2)], point);
        Assert.Equal(new Rational(1), mu);
    }

    [Fact]
    public void KktPointsAwayFromTheStart()
    {
        #region KktAllPoints
        // minimize x0 + x1 on the disc x0^2 + x1^2 <= 1. Newton's method from (1, 1) would run to the maximiser.
        var disc = new ConstrainedOptimization.Constraint(X(0) * X(0) + X(1) * X(1) - 1, ConstrainedOptimization.ConstraintType.Inequality);
        var result = ConstrainedOptimization.LagrangeMultipliers(X(0) + X(1), [disc], Pt(1, 1));

        Expression x0 = result.Solution[0];                // -sqrt(2)/2, exact
        Expression mu = result.LagrangeMultipliers![0];    // sqrt(2)/2
        #endregion

        // 1 + 2 mu x = 0 = 1 + 2 mu y on the circle with mu >= 0 gives x = y = -sqrt(2)/2 and mu = sqrt(2)/2.
        Assert.Equal(-Math.Sqrt(2) / 2, x0.Evaluate().ToDouble(), 14);
        Assert.Equal(Math.Sqrt(2) / 2, mu.Evaluate().ToDouble(), 14);
    }

    [Fact]
    public void EveryKktPointWithItsVerdict()
    {
        #region EveryKktPoint
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var circle = new ConstrainedOptimization.Constraint(x * x + y * y - 2, ConstrainedOptimization.ConstraintType.Equality);

        var points = ConstrainedOptimization.KktPoints(x * y, [circle], x, y)!;   // f = -1, -1, 1, 1
        var verdict = points[0].Verdict;                                          // Minimum
        #endregion

        // x y >= -(x^2 + y^2) / 2 = -1 and <= 1
        Assert.Equal([-1, -1, 1, 1], points.Select(p => p.Value.Evaluate()));
        Assert.Equal(SecondOrderVerdict.Minimum, verdict);
    }

    [Fact]
    public void SequentialQuadraticProgramming()
    {
        #region SQP
        // minimize x0^2 + x1^2 subject to x0 + x1 >= 1, written as g(x) = 1 - x0 - x1 <= 0, from an infeasible start.
        var g = new ConstrainedOptimization.Constraint(C(1) - X(0) - X(1), ConstrainedOptimization.ConstraintType.Inequality);
        var result = ConstrainedOptimization.SQP(X(0) * X(0) + X(1) * X(1), [g], Pt(3, -2));

        Rational[] point = result.Point;                         // (1/2, 1/2)
        Rational multiplier = Num(result.LagrangeMultipliers![0]); // 1 (the constraint is active)
        Rational slack = Num(result.SlackVariables![0]);         // 0
        #endregion

        Assert.Equal([new Rational(1, 2), new Rational(1, 2)], point);
        Assert.Equal(Rational.One, multiplier);
        Assert.Equal(Rational.Zero, slack);
    }

    [Fact]
    public void BarrierAndAugmentedLagrangian()
    {
        #region BarrierAugmented
        // minimize (x0 - 2)^2 subject to x0 <= 1: the constrained minimum is x0 = 1 with multiplier 2.
        var bound = new ConstrainedOptimization.Constraint(X(0) - C(1), ConstrainedOptimization.ConstraintType.Inequality);
        Expression f = (X(0) - C(2)) * (X(0) - C(2));

        // Barrier: stays strictly inside, B_mu = f - mu ln(1 - x0), mu = 10, 1, 0.1, ...; multipliers are estimated as -mu / g.
        var barrier = ConstrainedOptimization.BarrierMethod(f, [bound], Pt(0), tolerance: 1.Over(1_000_000));

        // Augmented Lagrangian: no strict feasibility needed, multipliers converge to the exact value without a huge penalty weight.
        var augmented = ConstrainedOptimization.AugmentedLagrangian(f, [bound], Pt(0), tolerance: 1.Over(100_000));
        #endregion

        Assert.InRange(barrier.Point[0].ToDouble(), 0.99999, 1.00001);
        Assert.InRange(Num(augmented.LagrangeMultipliers![0]).ToDouble(), 1.999, 2.001);
    }

    [Fact]
    public void LinearProgramTextbookExample()
    {
        #region LinearProgram
        // maximize 3x + 5y subject to x <= 4, 2y <= 12, 3x + 2y <= 18, x, y >= 0.
        var c = Pt(3, 5);
        var A = new Matrix([[C(1), C(0)], [C(0), C(2)], [C(3), C(2)]]);
        var b = Pt(4, 12, 18);

        var result = LinearProgramming.SolveInequalityForm(c, A, b);

        Rational[] optimum = result.Point;                              // (2, 6)
        Rational value = result.ObjectiveValue;                         // 36
        Rational[] shadowPrices = [.. Enumerable.Range(0, 3).Select(i => Num(result.DualVariables[i]))];   // 0, 3/2, 1
        #endregion

        Assert.Equal([new Rational(2), new Rational(6)], optimum);
        Assert.Equal(new Rational(36), value);
        Assert.Equal([Rational.Zero, new Rational(3, 2), Rational.One], shadowPrices);
    }

    [Fact]
    public void QuadraticProgramExample()
    {
        #region QuadraticProgram
        // the point of the triangle x + y <= 1, x, y >= 0 closest to (1, 2)
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        var nearest = QuadraticProgramming.Minimize((x - 1) * (x - 1) + (y - 2) * (y - 2),
            [
                new(x + y - 1, ConstrainedOptimization.ConstraintType.Inequality),
                new(-x, ConstrainedOptimization.ConstraintType.Inequality),
                new(-y, ConstrainedOptimization.ConstraintType.Inequality),
            ], [x, y]);
        var point = nearest.Point;                   // (0, 1)
        var squared = nearest.ObjectiveValue;        // 2

        // smallest x^2 + 2y^2 + 3z^2 with x + y + z = 1, as matrices
        var split = QuadraticProgramming.Minimize(Matrix.Parse("[[2,0,0],[0,4,0],[0,0,6]]"), Pt(0, 0, 0),
            E: Matrix.Parse("[[1,1,1]]"), d: Pt(1));
        var shares = split.Point;                    // 6/11, 3/11, 2/11
        #endregion

        Assert.Equal([0, 1], point);
        Assert.Equal(2, squared);
        Assert.Equal([new Rational(6, 11), new Rational(3, 11), new Rational(2, 11)], shares);
    }

    [Fact]
    public void GlobalQuadraticProgramExample()
    {
        #region GlobalQuadraticProgram
        // x * y + 5 on the segment x + y = 1, -1 <= x <= 2
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        var least = QuadraticProgramming.MinimizeGlobally(x * y + 5,
            [
                new(x + y - 1, ConstrainedOptimization.ConstraintType.Equality),
                new(x - 2, ConstrainedOptimization.ConstraintType.Inequality),
                new(-x - 1, ConstrainedOptimization.ConstraintType.Inequality),
            ], [x, y]);
        var value = least.ObjectiveValue;            // 3, at (2, -1) and (-1, 2)
        #endregion

        Assert.Equal(3, value);
    }

    [Fact]
    public void SimplexStepsPerPivot()
    {
        #region SimplexSteps
        var A = new Matrix([[C(1), C(0)], [C(0), C(2)], [C(3), C(2)]]);

        // One Steps section per pivot: entering variable with its reduced cost, leaving variable with the ratio, objective value.
        var solution = Steps.Capture(() => LinearProgramming.SolveInequalityForm(Pt(3, 5), A, Pt(4, 12, 18)));

        int pivots = solution.Steps.Count(step => step.Description.StartsWith("Pivot"));   // 3 (Phase I replaces the artificial variables, Phase II optimises)
        #endregion

        Assert.Equal(solution.Value.Iterations, pivots);
        Assert.Equal(3, pivots);
    }

    [Fact]
    public void BFGSApproximate()
    {
        #region BFGSApproximate
        // Rosenbrock f = (1 - x)^2 + 100 (y - x^2)^2 with its gradient, minimum f = 0 at (1, 1)
        var result = UnconstrainedOptimization.BFGS(
            v => (1 - v[0]) * (1 - v[0]) + 100 * (v[1] - v[0] * v[0]) * (v[1] - v[0] * v[0]),
            v => [-2 * (1 - v[0]) - 400 * v[0] * (v[1] - v[0] * v[0]), 200 * (v[1] - v[0] * v[0])],
            [-1.2, 1.0]);

        // the same objective with L-BFGS (memory 5) and Polak-Ribiere conjugate gradients
        Func<double[], double> f = v => (1 - v[0]) * (1 - v[0]) + 100 * (v[1] - v[0] * v[0]) * (v[1] - v[0] * v[0]);
        Func<double[], double[]> grad = v => [-2 * (1 - v[0]) - 400 * v[0] * (v[1] - v[0] * v[0]), 200 * (v[1] - v[0] * v[0])];
        var lbfgs = UnconstrainedOptimization.LBFGS(f, grad, [-1.2, 1.0]);                 // (1, 1)
        var cg = UnconstrainedOptimization.ConjugateGradient(f, grad, [-1.2, 1.0], 1e-8, 20000);   // (1, 1)
        #endregion

        Assert.True(lbfgs.Converged);
        Assert.Equal(1.0, lbfgs.Point[0], 8);
        Assert.Equal(1.0, lbfgs.Point[1], 8);
        Assert.True(cg.Converged);
        Assert.Equal(1.0, cg.Point[0], 6);
        Assert.Equal(1.0, cg.Point[1], 6);
        Assert.True(result.Converged);
        Assert.Equal(1.0, result.Point[0], 8);
        Assert.Equal(1.0, result.Point[1], 8);
        Assert.True(result.Iterations < 100);
    }

    [Fact]
    public void DampedNewton()
    {
        #region DampedNewton
        var x = Expression.Variable("x");
        // The undamped step for sqrt(1 + x^2) is x -> -x^3, which diverges from 2; damping reaches the minimum at 0.
        var result = UnconstrainedOptimization.NewtonsMethod(Expression.Sqrt(1 + x * x), [x], [2]);
        #endregion

        Assert.True(result.Converged);
        Assert.True(Math.Abs(result.Point[0].ToDouble()) < 1e-6);
    }

    [Fact]
    public void BarrierWithLinearEquality()
    {
        #region BarrierEquality
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        // min x^2 + y^2 with x + y = 1 (eliminated exactly) and 4/5 - x <= 0
        var result = ConstrainedOptimization.BarrierMethod(x * x + y * y,
            [new(x + y - 1, ConstrainedOptimization.ConstraintType.Equality), new(4.Over(5) - x, ConstrainedOptimization.ConstraintType.Inequality)],
            [x, y], [0, 0]);
        // solution (4/5, 1/5) with multipliers -2/5 for the equality and 6/5 for the inequality
        #endregion

        Assert.True(result.Converged);
        Assert.Equal(0.8, result.Solution[0].Evaluate().ToDouble(), 4);
        Assert.Equal(-0.4, result.LagrangeMultipliers![0].Evaluate().ToDouble(), 3);
        Assert.Equal(1.2, result.LagrangeMultipliers![1].Evaluate().ToDouble(), 3);
    }
}
