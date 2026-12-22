using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Optimization;
using static AxiomSharp.Optimization.ConstrainedOptimization;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Optimization.Tests;

public class SecondOrderSufficiencyTests
{
    private static Expression X(int i) => Expression.Variable($"x{i}");
    private static Expression C(long n) => Expression.Constant(new Rational(n));
    private static Expression Q(long p, long q) => Expression.Constant(new Rational(p, q));
    private static Vector Point(params long[] v) => new(v.Select(C).ToArray());
    private static Constraint Eq(Expression e) => new(e, ConstraintType.Equality);

    [Fact]
    public void QuadraticOnALineHasAPositiveReducedHessian()
    {
        // minimise x0^2 + x1^2 on x0 + x1 = 1: the Lagrangian Hessian is 2I, the tangent (1, -1) gives 2 + 2 = 4 > 0
        var f = X(0) * X(0) + X(1) * X(1);
        var constraints = new List<Constraint> { Eq(X(0) + X(1) - 1) };
        var r = LagrangeMultipliers(f, constraints, Point(0, 0));
        Assert.True(IsSecondOrderSufficient(f, constraints, r.Solution, r.LagrangeMultipliers));
    }

    [Fact]
    public void MaximumOfAQuadraticOnALineIsRejected()
    {
        // -(x0^2 + x1^2) on x0 + x1 = 1 has its maximum at (1/2, 1/2): the Lagrangian Hessian is -2I, so the reduced value is -4
        var f = -(X(0) * X(0) + X(1) * X(1));
        var constraints = new List<Constraint> { Eq(X(0) + X(1) - 1) };
        // at (1/2, 1/2): grad f + lambda grad h = (-1, -1) + lambda (1, 1) = 0 gives lambda = 1; the constraint is linear, so only f curves
        Assert.False(IsSecondOrderSufficient(f, constraints, new Vector([Q(1, 2), Q(1, 2)]), new Vector([C(1)])));
    }

    [Fact]
    public void ConstraintCurvatureEntersTheLagrangian()
    {
        // minimise x0 + x1 on the circle x0^2 + x1^2 = 2. At (-1, -1): grad f + lambda grad h = 0 gives lambda = 1/2, and the
        // Hessian of the Lagrangian is lambda * 2I = I, so the tangent (1, -1) gives 2 > 0: a local minimum.
        // At (1, 1): lambda = -1/2, the Hessian is -I, and the tangent gives -2: not a minimum (it is the maximum).
        var f = X(0) + X(1);
        var circle = X(0) * X(0) + X(1) * X(1) - 2;
        var constraints = new List<Constraint> { Eq(circle) };
        Assert.True(IsSecondOrderSufficient(f, constraints, Point(-1, -1), new Vector([Q(1, 2)])));
        Assert.False(IsSecondOrderSufficient(f, constraints, Point(1, 1), new Vector([Q(-1, 2)])));
    }

    [Fact]
    public void SaddlePointIsRejected()
    {
        // f = x0^2 - x1^2 with the constraint x0 = 0: at the origin the tangent is (0, 1) and the reduced Hessian is -2
        var f = X(0) * X(0) - X(1) * X(1);
        var constraints = new List<Constraint> { Eq(X(0)) };
        Assert.False(IsSecondOrderSufficient(f, constraints, Point(0, 0), new Vector([C(0)])));
    }

    [Fact]
    public void InfeasiblePointIsRejectedAndTheUnconstrainedCaseWorks()
    {
        var f = X(0) + X(1);
        Assert.False(IsSecondOrderSufficient(f, new List<Constraint> { Eq(X(0) + X(1) - 1) }, Point(0, 0), new Vector([C(0)])));
        // no constraints: the tangent space is the whole plane, and f = x0^2 + x1^2 has the positive definite Hessian 2I
        var g = X(0) * X(0) + X(1) * X(1);
        Assert.True(IsSecondOrderSufficient(g, new List<Constraint>(), Point(0, 0), null));
    }

    [Fact]
    public void InequalityConstraintsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => IsSecondOrderSufficient(X(0), [new Constraint(X(0), ConstraintType.Inequality)], Point(0), new Vector([C(0)])));
    }
}
