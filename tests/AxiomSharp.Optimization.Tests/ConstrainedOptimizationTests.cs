using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Optimization;
using static AxiomSharp.Optimization.ConstrainedOptimization;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Optimization.Tests;

/// <summary>Constrained solvers; reference solutions from the KKT conditions.</summary>
public class ConstrainedOptimizationTests
{
    private static Expression X(int i) => Expression.Variable($"x{i}");
    private static Expression C(long n) => Expression.Constant(new Rational(n));
    private static Vector Point(params long[] v) => new(v.Select(C).ToArray());
    private static double Near(Rational r) => r.ToDouble();
    private static Rational Multiplier(ConstrainedOptimizationResult r, int i) => OptimizationHelpersAccess.Eval(r.LagrangeMultipliers![i]);

    private static Constraint Eq(Expression e) => new(e, ConstraintType.Equality);
    private static Constraint Le(Expression e) => new(e, ConstraintType.Inequality);

    [Fact]
    public void LagrangeMultipliers_SumConstraint_ExactSolutionAndMultiplier()
    {
        // min x0^2 + x1^2 s.t. x0 + x1 = 1 -> (1/2, 1/2), lambda = -1 (2x + lambda = 0)
        var result = LagrangeMultipliers(X(0) * X(0) + X(1) * X(1), [Eq(X(0) + X(1) - 1)], Point(0, 0));

        Assert.True(result.Converged);
        Assert.Equal(new Rational[] { new(1, 2), new(1, 2) }, result.Point);
        Assert.Equal(new Rational(-1), Multiplier(result, 0));
        Assert.Null(result.SlackVariables);
    }

    [Fact]
    public void LagrangeMultipliers_TwoConstraintsThreeVariables()
    {
        // min x^2+y^2+z^2 s.t. x+y+z = 3, x - y = 0 -> (1,1,1), lambda = (-2, 0)
        var f = X(0) * X(0) + X(1) * X(1) + X(2) * X(2);
        var result = LagrangeMultipliers(f, [Eq(X(0) + X(1) + X(2) - 3), Eq(X(0) - X(1))], Point(0, 0, 0));

        Assert.True(result.Converged);
        Assert.Equal(new Rational[] { 1, 1, 1 }, result.Point);
        Assert.Equal(new Rational(-2), Multiplier(result, 0));
        Assert.Equal(Rational.Zero, Multiplier(result, 1));
    }

    [Fact]
    public void LagrangeMultipliers_NonlinearConstraint_ConvergesToKnownPoint()
    {
        // min x + y s.t. x^2 + y^2 = 2: stationary points (+-1, +-1) with x = y; start near (-1,-1) -> (-1,-1), lambda = 1/2
        var result = LagrangeMultipliers(X(0) + X(1), [Eq(X(0) * X(0) + X(1) * X(1) - 2)], new Vector([Expression.Constant(new Rational(-3, 2)), Expression.Constant(new Rational(-1, 2))]),
            tolerance: new Rational(1, 1_000_000_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) + 1) < 1e-8);
        Assert.True(Math.Abs(Near(result.Point[1]) + 1) < 1e-8);
        Assert.True(Math.Abs(Near(Multiplier(result, 0)) - 0.5) < 1e-8);
    }

    [Fact]
    public void LagrangeMultipliers_UnboundedBelow_HasNoKktPoint()
    {
        // min x s.t. x <= 1: inactive gives gradient 1 != 0, active gives 1 + mu = 0, so mu = -1 < 0
        Assert.False(LagrangeMultipliers(X(0), [Le(X(0) - 1)], Point(0)).Converged);
    }

    [Fact]
    public void LagrangeMultipliers_Inequalities_ExactKktPoint()
    {
        // min (x-2)^2 + (y-1)^2 s.t. x + y <= 2, -x <= 0: the free minimum (2,1) violates the first constraint.
        // Active: 2(x-2) + mu = 0, 2(y-1) + mu = 0, x + y = 2, so x = y + 1 = 3/2, y = 1/2, mu = 1; -x <= 0 stays inactive.
        var f = (X(0) - 2) * (X(0) - 2) + (X(1) - 1) * (X(1) - 1);
        var result = LagrangeMultipliers(f, [Le(X(0) + X(1) - 2), Le(-X(0))], Point(0, 0));

        Assert.True(result.Converged);
        Assert.Equal([new Rational(3, 2), new Rational(1, 2)], result.Point);
        Assert.Equal(Rational.One, Multiplier(result, 0));
        Assert.Equal(Rational.Zero, Multiplier(result, 1));
    }

    [Fact]
    public void LagrangeMultipliers_EqualityAndInequality()
    {
        // min x^2 + y^2 s.t. x + y = 1, x >= 3/4 (3/4 - x <= 0): y = 1/4; 2x + l - mu = 0 and 2y + l = 0 give l = -1/2, mu = 1.
        var result = LagrangeMultipliers(X(0) * X(0) + X(1) * X(1),
            [Eq(X(0) + X(1) - 1), Le(Expression.Constant(new Rational(3, 4)) - X(0))], Point(0, 0));

        Assert.True(result.Converged);
        Assert.Equal([new Rational(3, 4), new Rational(1, 4)], result.Point);
        Assert.Equal(new Rational(-1, 2), Multiplier(result, 0));
        Assert.Equal(Rational.One, Multiplier(result, 1));
    }

    [Fact]
    public void PenaltyMethod_EqualityConstraint_ApproachesSolution()
    {
        // minimiser of P_mu is x = y = mu / (2 + 2 mu), violation 1/(1 + mu)
        var result = PenaltyMethod(X(0) * X(0) + X(1) * X(1), [Eq(X(0) + X(1) - 1)], Point(0, 0), tolerance: new Rational(1, 10_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) - 0.5) < 1e-3);
        Assert.True(Math.Abs(Near(result.Point[1]) - 0.5) < 1e-3);
    }

    [Fact]
    public void PenaltyMethod_InequalityConstraint_UsesNoAbs()
    {
        // min (x-2)^2 s.t. x <= 1 -> x = 1; P_mu minimiser x = (4+mu)/(2+mu), violation 2/(2+mu); multiplier mu * violation -> 2
        var result = PenaltyMethod((X(0) - 2) * (X(0) - 2), [Le(X(0) - 1)], Point(0), tolerance: new Rational(1, 10_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) - 1) < 1e-3);
        Assert.True(Math.Abs(Near(Multiplier(result, 0)) - 2) < 0.01);
        Assert.NotNull(result.SlackVariables);
    }

    [Fact]
    public void BarrierMethod_ActiveInequality_ApproachesBoundary()
    {
        // min (x-2)^2 s.t. x <= 1 from x = 0: x = 1, KKT multiplier 2
        var result = BarrierMethod((X(0) - 2) * (X(0) - 2), [Le(X(0) - 1)], Point(0), tolerance: new Rational(1, 1_000_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) - 1) < 1e-5);
        Assert.True(Math.Abs(Near(Multiplier(result, 0)) - 2) < 1e-3);
        Assert.True(Near(OptimizationHelpersAccess.Eval(result.SlackVariables![0])) >= 0);
    }

    [Fact]
    public void BarrierMethod_InactiveInequality_FindsUnconstrainedMinimum()
    {
        // min (x-1)^2 + (y-1)^2 s.t. x + y <= 5: inactive at (1,1)
        var result = BarrierMethod((X(0) - 1).Power(2) + (X(1) - 1).Power(2), [Le(X(0) + X(1) - 5)], Point(0, 0));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) - 1) < 1e-4);
        Assert.True(Math.Abs(Near(result.Point[1]) - 1) < 1e-4);
    }

    [Fact]
    public void BarrierMethod_InfeasibleStart_PhaseOneFindsTheInterior()
    {
        // min (x-2)^2 s.t. x <= 1 from x = 3 (infeasible): phase I moves into x < 1, then the solution is x = 1 with multiplier 2
        var result = BarrierMethod((X(0) - 2) * (X(0) - 2), [Le(X(0) - 1)], Point(3), tolerance: new Rational(1, 1_000_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) - 1) < 1e-5);
        Assert.True(Math.Abs(Near(Multiplier(result, 0)) - 2) < 1e-3);
    }

    [Fact]
    public void BarrierMethod_NoStrictlyFeasiblePoint_Throws()
    {
        // x <= 0 and x >= 1 have no common point: the phase I minimum of the slack is 1/2 > 0
        Assert.Throws<ArgumentException>(() => BarrierMethod(X(0), [Le(X(0)), Le(-X(0) + 1)], Point(5)));
    }

    [Fact]
    public void AugmentedLagrangian_EqualityConstraint_FindsExactMultiplier()
    {
        var result = AugmentedLagrangian(X(0) * X(0) + X(1) * X(1), [Eq(X(0) + X(1) - 1)], Point(0, 0), tolerance: new Rational(1, 1_000_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) - 0.5) < 1e-5);
        Assert.True(Math.Abs(Near(Multiplier(result, 0)) + 1) < 1e-4);
    }

    [Fact]
    public void AugmentedLagrangian_ActiveInequality()
    {
        // min (x-2)^2 + (y-2)^2 s.t. x + y <= 2 -> (1,1), multiplier 2 (2(x-2) + mu = 0)
        var f = (X(0) - 2).Power(2) + (X(1) - 2).Power(2);
        var result = AugmentedLagrangian(f, [Le(X(0) + X(1) - 2)], Point(0, 0), tolerance: new Rational(1, 100_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) - 1) < 1e-4);
        Assert.True(Math.Abs(Near(result.Point[1]) - 1) < 1e-4);
        Assert.True(Math.Abs(Near(Multiplier(result, 0)) - 2) < 1e-3);
    }

    [Fact]
    public void SQP_InequalityFromInfeasibleStart_FindsKktPoint()
    {
        // min x^2 + y^2 s.t. 1 - x - y <= 0 -> (1/2, 1/2), multiplier 1; exact for a QP
        var result = SQP(X(0) * X(0) + X(1) * X(1), [Le(1 - X(0) - X(1))], Point(3, -2));

        Assert.True(result.Converged);
        Assert.Equal(new Rational[] { new(1, 2), new(1, 2) }, result.Point);
        Assert.Equal(Rational.One, Multiplier(result, 0));
        Assert.True(result.Iterations <= 4);
    }

    [Fact]
    public void SQP_InactiveInequality_IsIgnored()
    {
        // min (x-1)^2 + (y-1)^2 s.t. x + y <= 5
        var result = SQP((X(0) - 1).Power(2) + (X(1) - 1).Power(2), [Le(X(0) + X(1) - 5)], Point(0, 0));

        Assert.True(result.Converged);
        Assert.Equal(new Rational[] { 1, 1 }, result.Point);
        Assert.Equal(Rational.Zero, Multiplier(result, 0));
    }

    [Fact]
    public void SQP_NonlinearEquality_ConvergesQuadratically()
    {
        // min x + y s.t. x^2 + y^2 = 2 -> (-1,-1), lambda = 1/2
        var result = SQP(X(0) + X(1), [Eq(X(0) * X(0) + X(1) * X(1) - 2)],
            new Vector([Expression.Constant(new Rational(-2)), Expression.Constant(new Rational(-1, 2))]), tolerance: new Rational(1, 1_000_000_000));

        Assert.True(result.Converged);
        Assert.True(Math.Abs(Near(result.Point[0]) + 1) < 1e-8);
        Assert.True(Math.Abs(Near(result.Point[1]) + 1) < 1e-8);
        Assert.True(Math.Abs(Near(Multiplier(result, 0)) - 0.5) < 1e-6);
        Assert.True(result.Iterations <= 12);
    }

    [Fact]
    public void SQP_MixedConstraints_KnownSolution()
    {
        // min x^2 + y^2 + z^2 s.t. x + y + z = 3, x <= 0.5 -> x = 1/2, y = z = 5/4
        var f = X(0) * X(0) + X(1) * X(1) + X(2) * X(2);
        var result = SQP(f, [Eq(X(0) + X(1) + X(2) - 3), Le(X(0) - new Rational(1, 2))], Point(0, 0, 0));

        Assert.True(result.Converged);
        Assert.Equal(new Rational[] { new(1, 2), new(5, 4), new(5, 4) }, result.Point);
    }

    [Fact]
    public void Variables_OverloadWithNamedVariables()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var result = SQP(x * x + y * y, [Eq(x + y - 1)], [x, y], [0, 0]);

        Assert.Equal(new Rational[] { new(1, 2), new(1, 2) }, result.Point);
    }

    [Fact]
    public void Steps_SQP_OneSectionPerIteration()
    {
        var solution = Steps.Capture(() => SQP(X(0) * X(0) + X(1) * X(1), [Le(1 - X(0) - X(1))], Point(3, -2)));

        Assert.True(solution.Steps.Count(s => s.Description.StartsWith("Iteration")) >= 2);
        Assert.Contains(solution.Steps, s => s.Description == "Multipliers");
    }
}

internal static class OptimizationHelpersAccess
{
    public static Rational Eval(Expression e) => e is ConstantExpression c ? c.Value : e.Evaluate(new Dictionary<string, Rational>());
}
