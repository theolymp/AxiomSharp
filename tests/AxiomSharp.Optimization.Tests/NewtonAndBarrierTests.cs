using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Optimization;
using Xunit;
using static AxiomSharp.Optimization.ConstrainedOptimization;

namespace AxiomSharp.Optimization.Tests;

/// <summary>Damped Newton and the barrier method with linear equalities; expected values are derived by hand.</summary>
public class NewtonAndBarrierTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");
    private static readonly Rational Tol = new(1, 1_000_000_000);

    private static double D(Rational r) => r.ToDouble();

    [Fact]
    public void Newton_DampingPreventsTheDivergenceOfThePureStep()
    {
        // f = sqrt(1 + x^2) has the pure step x -> -x^3, which diverges from 2; the minimum is at 0
        var result = UnconstrainedOptimization.NewtonsMethod(Expression.Sqrt(1 + X * X), [X], [2], tolerance: Tol);

        Assert.True(result.Converged);
        Assert.True(Math.Abs(D(result.Point[0])) < 1e-8);
    }

    [Fact]
    public void Newton_ShortensStepsThatLeaveTheDomain()
    {
        // f = x - ln x: the pure step from 3 goes to 2x - x^2 = -3; f' = 1 - 1/x vanishes at 1
        var result = UnconstrainedOptimization.NewtonsMethod(X - Expression.Log(X), [X], [3], tolerance: Tol);

        Assert.True(result.Converged);
        Assert.True(Math.Abs(D(result.Point[0]) - 1) < 1e-8);
    }

    [Fact]
    public void Newton_StillFindsAMaximum()
    {
        var result = UnconstrainedOptimization.NewtonsMethod(-Expression.Sqrt(1 + X * X), [X], [2], tolerance: Tol);

        Assert.True(result.Converged);
        Assert.True(Math.Abs(D(result.Point[0])) < 1e-8);
    }

    [Fact]
    public void Newton_SingularHessianUsesARegularisedStep()
    {
        // every point of the line x + y = 1 is a minimiser; the Hessian has rank 1
        var result = UnconstrainedOptimization.NewtonsMethod((X + Y - 1) * (X + Y - 1), [X, Y], [3, 5], tolerance: Tol);

        Assert.True(result.Converged);
        Assert.True(Math.Abs(D(result.Point[0] + result.Point[1]) - 1) < 1e-8);
    }

    [Fact]
    public void Newton_ReportsAStallInsteadOfClaimingConvergence()
    {
        // f = x^3/3 + x has no stationary point; at 0 the Hessian vanishes
        var result = UnconstrainedOptimization.NewtonsMethod(X * X * X / 3 + X, [X], [0]);

        Assert.False(result.Converged);
    }

    [Fact]
    public void Barrier_LinearEqualityAndActiveInequality()
    {
        // min x^2 + y^2, x + y = 1, x >= 4/5: solution (4/5, 1/5); KKT: (8/5, 2/5) + mu (-1, 0) + nu (1, 1) = 0
        var result = BarrierMethod(X * X + Y * Y,
            [new Constraint(X + Y - 1, ConstraintType.Equality), new Constraint(new Rational(4, 5) - X, ConstraintType.Inequality)],
            [X, Y], [0, 0], tolerance: new Rational(1, 100_000_000));
        var p = result.Solution;
        var x = D(p[0].Evaluate());
        var y = D(p[1].Evaluate());

        Assert.True(result.Converged);
        Assert.Equal(0.8, x, 6);
        Assert.Equal(Rational.One, p[0].Evaluate() + p[1].Evaluate());   // the equality holds exactly
        Assert.Equal(0.2, y, 6);
        Assert.Equal(-0.4, D(result.LagrangeMultipliers![0].Evaluate()), 5);
        Assert.Equal(1.2, D(result.LagrangeMultipliers![1].Evaluate()), 5);
    }

    [Fact]
    public void Barrier_EqualitiesOnly_RedundantRowsGetZeroMultipliers()
    {
        var result = BarrierMethod(X * X + Y * Y,
            [new Constraint(X + Y - 1, ConstraintType.Equality), new Constraint(2 * X + 2 * Y - 2, ConstraintType.Equality)],
            [X, Y], [5, -7]);

        Assert.Equal(new Rational(1, 2), result.Solution[0].Evaluate());
        Assert.Equal(new Rational(1, 2), result.Solution[1].Evaluate());
        Assert.Equal(new Rational(-1), result.LagrangeMultipliers![0].Evaluate());
        Assert.Equal(Rational.Zero, result.LagrangeMultipliers![1].Evaluate());
    }

    [Fact]
    public void Barrier_EqualitiesFixingEveryVariable()
    {
        var result = BarrierMethod(X * X, [new Constraint(X - 3, ConstraintType.Equality)], [X], [0]);

        Assert.Equal(new Rational(3), result.Solution[0].Evaluate());
        Assert.Equal(new Rational(-6), result.LagrangeMultipliers![0].Evaluate());
    }

    [Fact]
    public void Barrier_RejectsNonlinearAndInconsistentEqualities()
    {
        Assert.Throws<ArgumentException>(() => BarrierMethod(X + Y, [new Constraint(X * X + Y * Y - 1, ConstraintType.Equality)], [X, Y], [0, 0]));
        Assert.Throws<ArgumentException>(() => BarrierMethod(X + Y,
            [new Constraint(X + Y - 1, ConstraintType.Equality), new Constraint(X + Y - 2, ConstraintType.Equality)], [X, Y], [0, 0]));
    }
}
