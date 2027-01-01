using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Optimization;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Optimization.Tests;

/// <summary>Linear programming; all optima computed by hand (vertex enumeration / duality).</summary>
public class LinearProgrammingTests
{
    private static Expression C(Rational r) => Expression.Constant(r);
    private static Vector V(params Rational[] v) => new(v.Select(C).ToArray());
    private static Matrix M(Rational[][] rows) => new(rows.Select(r => r.Select(C).ToArray()).ToArray());
    private static Rational[] Dual(LinearProgramming.LPResult r) => r.DualVariables is { } d ? Enumerable.Range(0, d.Dimension).Select(i => OptimizationHelpersAccess.Eval(d[i])).ToArray() : [];

    // maximise 3x + 5y  s.t.  x <= 4, 2y <= 12, 3x + 2y <= 18  ->  (2, 6), value 36, shadow prices (0, 3/2, 1)
    private static readonly Rational[][] Textbook = [[1, 0], [0, 2], [3, 2]];

    [Fact]
    public void SolveInequalityForm_TextbookExample_OptimumAndShadowPrices()
    {
        var r = LinearProgramming.SolveInequalityForm(V(3, 5), M(Textbook), V(4, 12, 18));

        Assert.True(r.Optimal);
        Assert.Equal(ProgramStatus.Optimal, r.Status);
        Assert.Equal(new Rational[] { 2, 6 }, r.Point);
        Assert.Equal(new Rational(36), r.ObjectiveValue);
        Assert.Equal(new Rational[] { 0, new(3, 2), 1 }, Dual(r));
    }

    [Fact]
    public void SimplexMethod_StandardForm_MatchesHandComputation()
    {
        // minimise -3x - 5y with slacks s1..s3
        var A = M([[1, 0, 1, 0, 0], [0, 2, 0, 1, 0], [3, 2, 0, 0, 1]]);
        var r = LinearProgramming.SimplexMethod(V(-3, -5, 0, 0, 0), A, V(4, 12, 18));

        Assert.True(r.Optimal);
        Assert.Equal(new Rational[] { 2, 6, 2, 0, 0 }, r.Point);
        Assert.Equal(new Rational(-36), r.ObjectiveValue);
        // strong duality: b^T y = c^T x
        var y = Dual(r);
        Assert.Equal(r.ObjectiveValue, 4 * y[0] + 12 * y[1] + 18 * y[2]);
    }

    [Fact]
    public void SimplexMethod_NeedsPhaseOne()
    {
        // min 2x + 3y s.t. x + y - s = 4 (no identity basis available): optimum x = 4, y = 0, value 8
        var r = LinearProgramming.SimplexMethod(V(2, 3, 0), M([[1, 1, -1]]), V(4));

        Assert.True(r.Optimal);
        Assert.Equal(new Rational[] { 4, 0, 0 }, r.Point);
        Assert.Equal(new Rational(8), r.ObjectiveValue);
    }

    [Fact]
    public void SimplexMethod_Infeasible_IsDetected()
    {
        // x + y = 1 and x + y = 3
        var r = LinearProgramming.SimplexMethod(V(1, 1), M([[1, 1], [1, 1]]), V(1, 3));

        Assert.False(r.Optimal);
        Assert.Equal(ProgramStatus.Infeasible, r.Status);
    }

    [Fact]
    public void SimplexMethod_Unbounded_IsDetected()
    {
        // min -x s.t. x - y = 0, x,y >= 0: x = y -> infinity
        var r = LinearProgramming.SimplexMethod(V(-1, 0), M([[1, -1]]), V(0));

        Assert.False(r.Optimal);
        Assert.Equal(ProgramStatus.Unbounded, r.Status);
    }

    [Fact]
    public void SimplexMethod_NegativeRightHandSide_IsNormalised()
    {
        // -x - y = -2  (same as x + y = 2), min x + 2y -> (2, 0)
        var r = LinearProgramming.SimplexMethod(V(1, 2), M([[-1, -1]]), V(-2));

        Assert.True(r.Optimal);
        Assert.Equal(new Rational[] { 2, 0 }, r.Point);
        Assert.Equal(new Rational(2), r.ObjectiveValue);
        Assert.Equal(new Rational(-1), Dual(r)[0]);   // dual: max -2y s.t. -y <= 1, -y <= 2 -> y = -1, value 2 = primal
    }

    [Fact]
    public void SimplexMethod_BealeCyclingExample_Terminates()
    {
        // Beale's example: Dantzig's rule alone cycles. min -3/4 x4 + 20 x5 - 1/2 x6 + 6 x7, optimum -5/4 at (3/4,0,0,1,0,1,0)
        var A = M([
            [1, 0, 0, new(1, 4), -8, -1, 9],
            [0, 1, 0, new(1, 2), -12, new(-1, 2), 3],
            [0, 0, 1, 0, 0, 1, 0]]);
        var r = LinearProgramming.SimplexMethod(V(0, 0, 0, new(-3, 4), 20, new(-1, 2), 6), A, V(0, 0, 1));

        Assert.True(r.Optimal);
        Assert.Equal(new Rational(-5, 4), r.ObjectiveValue);
    }

    [Fact]
    public void DualSimplex_DualFeasibleStart_RepairsPrimalInfeasibility()
    {
        // min 2x + 3y s.t. x + y >= 4, x + 3y >= 6  (rows multiplied by -1 with slacks): optimum (3, 1), value 9
        var A = M([[-1, -1, 1, 0], [-1, -3, 0, 1]]);
        var r = LinearProgramming.DualSimplex(V(2, 3, 0, 0), A, V(-4, -6));

        Assert.True(r.Optimal);
        Assert.Equal(new Rational[] { 3, 1, 0, 0 }, r.Point);
        Assert.Equal(new Rational(9), r.ObjectiveValue);
    }

    [Fact]
    public void DualSimplex_NotDualFeasible_FallsBackToPrimal()
    {
        var A = M([[1, 0, 1, 0, 0], [0, 2, 0, 1, 0], [3, 2, 0, 0, 1]]);
        var r = LinearProgramming.DualSimplex(V(-3, -5, 0, 0, 0), A, V(4, 12, 18));

        Assert.True(r.Optimal);
        Assert.Equal(new Rational(-36), r.ObjectiveValue);
    }

    [Fact]
    public void DualSimplex_DetectsInfeasibility()
    {
        // x - s = 4 and x + s = 2 -> x = 3, s = -1: infeasible
        var r = LinearProgramming.DualSimplex(V(1, 1), M([[-1, 1], [1, 1]]), V(-4, 2));

        Assert.False(r.Optimal);
        Assert.Equal(ProgramStatus.Infeasible, r.Status);
    }

    [Fact]
    public void RevisedSimplex_MatchesTableauSimplex()
    {
        var A = M([[1, 0, 1, 0, 0], [0, 2, 0, 1, 0], [3, 2, 0, 0, 1]]);
        var c = V(-3, -5, 0, 0, 0);
        var tableau = LinearProgramming.SimplexMethod(c, A, V(4, 12, 18));
        var revised = LinearProgramming.RevisedSimplex(c, A, V(4, 12, 18));

        Assert.True(revised.Optimal);
        Assert.Equal(tableau.Point, revised.Point);
        Assert.Equal(tableau.ObjectiveValue, revised.ObjectiveValue);
        Assert.Equal(Dual(tableau), Dual(revised));
    }

    [Fact]
    public void RevisedSimplex_PhaseOneAndBeale()
    {
        var phase1 = LinearProgramming.RevisedSimplex(V(2, 3, 0), M([[1, 1, -1]]), V(4));
        Assert.Equal(new Rational(8), phase1.ObjectiveValue);

        var A = M([
            [1, 0, 0, new(1, 4), -8, -1, 9],
            [0, 1, 0, new(1, 2), -12, new(-1, 2), 3],
            [0, 0, 1, 0, 0, 1, 0]]);
        var beale = LinearProgramming.RevisedSimplex(V(0, 0, 0, new(-3, 4), 20, new(-1, 2), 6), A, V(0, 0, 1));
        Assert.Equal(new Rational(-5, 4), beale.ObjectiveValue);

        Assert.Equal(ProgramStatus.Infeasible, LinearProgramming.RevisedSimplex(V(1, 1), M([[1, 1], [1, 1]]), V(1, 3)).Status);
        Assert.Equal(ProgramStatus.Unbounded, LinearProgramming.RevisedSimplex(V(-1, 0), M([[1, -1]]), V(0)).Status);
    }

    [Fact]
    public void InteriorPointMethod_TextbookExample_ConvergesToOptimum()
    {
        var A = M([[1, 0, 1, 0, 0], [0, 2, 0, 1, 0], [3, 2, 0, 0, 1]]);
        var r = LinearProgramming.InteriorPointMethod(V(-3, -5, 0, 0, 0), A, V(4, 12, 18), tolerance: new Rational(1, 100_000));

        Assert.True(r.Optimal);
        Assert.True(Math.Abs(r.ObjectiveValue.ToDouble() + 36) < 1e-3);
        Assert.True(Math.Abs(r.Point[0].ToDouble() - 2) < 1e-3);
        Assert.True(Math.Abs(r.Point[1].ToDouble() - 6) < 1e-3);
    }

    [Fact]
    public void InteriorPointMethod_DetectsInfeasibleAndUnboundedProblems()
    {
        // x1 + x2 = 1 and x1 + x2 = 3 contradict each other (A also lacks full row rank): Phase I of the simplex proves infeasibility
        var infeasible = LinearProgramming.InteriorPointMethod(V(1, 1), M([[1, 1], [1, 1]]), V(1, 3), maxIterations: 30);
        Assert.Equal(ProgramStatus.Infeasible, infeasible.Status);
        Assert.False(infeasible.Optimal);
        // x1 + x2 = -1 with x ≥ 0 has no solution (full row rank)
        Assert.Equal(ProgramStatus.Infeasible, LinearProgramming.InteriorPointMethod(V(1, 1), M([[1, 1]]), V(-1), maxIterations: 30).Status);
        // min -x1 subject to x1 - x2 = 0: the ray x1 = x2 = t, t -> ∞ decreases the objective without bound
        var unbounded = LinearProgramming.InteriorPointMethod(V(-1, 0), M([[1, -1]]), V(0), maxIterations: 30);
        Assert.Equal(ProgramStatus.Unbounded, unbounded.Status);
    }

    [Fact]
    public void Steps_Simplex_OneSectionPerPivot()
    {
        var solution = Steps.Capture(() => LinearProgramming.SolveInequalityForm(V(3, 5), M(Textbook), V(4, 12, 18)));

        var pivots = solution.Steps.Count(s => s.Description.StartsWith("Pivot"));
        Assert.Equal(solution.Value.Iterations, pivots);
        Assert.True(pivots >= 2);
        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Leaving variable"));
    }
}
