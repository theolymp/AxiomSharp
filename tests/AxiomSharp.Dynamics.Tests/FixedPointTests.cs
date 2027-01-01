namespace AxiomSharp.Dynamics.Tests;

public class FixedPointTests
{
    private static readonly VariableExpression X = Var.New();
    private static readonly VariableExpression Y = Var.New();
    private static readonly VariableExpression Z = Var.New();

    private static Expression N(int n, int d = 1) => Expression.Constant(new Rational(n, d));

    private static void Same(Expression expected, Expression actual)
        => Assert.True((expected - actual).Simplify() is ConstantExpression { Value.IsZero: true }, $"expected {expected}, got {actual}");

    private static FixedPoint PointAt(FixedPointSet set, Expression x, Expression y)
        => Assert.Single(set.Points, p => (p[X] - x).Simplify() is ConstantExpression { Value.IsZero: true }
            && (p[Y] - y).Simplify() is ConstantExpression { Value.IsZero: true });

    [Fact]
    public void LotkaVolterraWithLettersKeepsBothPoints()
    {
        var a = Var.New(Domain.PositiveReals);
        var b = Var.New(Domain.PositiveReals);
        var c = Var.New(Domain.PositiveReals);
        var d = Var.New(Domain.PositiveReals);
        var system = new DynamicalSystem((X, a * X - b * X * Y), (Y, -c * Y + d * X * Y));
        var set = system.FixedPoints();

        // x (a - b y) = 0 and y (d x - c) = 0
        Assert.Equal(SolutionStatus.Complete, set.Status);
        Assert.Equal(2, set.Points.Length);

        // diag(a, -c): saddle
        var origin = PointAt(set, N(0), N(0));
        Assert.Equal((FixedPointShape.Saddle, FixedPointStability.Unstable), (origin.Shape, origin.Stability));

        // trace 0, determinant a c > 0: linearisation decides nothing
        var centre = PointAt(set, c / d, a / b);
        Assert.Equal((FixedPointShape.LinearCentre, FixedPointStability.Undecided), (centre.Shape, centre.Stability));
        Same(a * c, centre.Determinant!);

        // d x - c ln x + b y - a ln y has a strict minimum there
        var h = d * X - c * Fn.Ln(X) + b * Y - a * Fn.Ln(Y);
        Assert.Equal(FlowVerdict.Holds, system.Check(h).Verdict);
        var proved = centre.Decide(h);
        Assert.Equal((FixedPointShape.Centre, FixedPointStability.Stable), (proved.Shape, proved.Stability));
        Assert.Equal(FixedPointStability.Unstable, origin.Decide(h).Stability);
    }

    [Fact]
    public void DampedPendulumAlternates()
    {
        var system = new DynamicalSystem((X, Y), (Y, -Fn.Sin(X) - Y / 2));
        var set = system.FixedPoints();

        Assert.Equal(SolutionStatus.Complete, set.Status);
        var family = Assert.Single(set.Families);
        Assert.Equal(2, Assert.Single(family.Periods));

        // J = [[0, 1], [-cos(k pi), -1/2]]: det = (-1)^k, discriminant 1/4 - 4 (-1)^k
        Assert.Equal((FixedPointShape.Focus, FixedPointStability.AsymptoticallyStable), (family.Classes[0].Shape, family.Classes[0].Stability));
        Assert.Equal((FixedPointShape.Saddle, FixedPointStability.Unstable), (family.Classes[1].Shape, family.Classes[1].Stability));
        Assert.Equal(FixedPointShape.Saddle, family.At(-3).Shape);
    }

    [Fact]
    public void LineOfFixedPoints()
    {
        var set = new DynamicalSystem((X, X * Y), (Y, X * Y)).FixedPoints();

        // x y = 0: both axes
        Assert.Equal(SolutionStatus.Complete, set.Status);
        Assert.Empty(set.Points);
        Assert.Equal(2, set.Sets.Length);
    }

    [Fact]
    public void CircleOfFixedPointsIsSplitOff()
    {
        var r = 1 - X * X - Y * Y;
        var set = new DynamicalSystem((X, Y * r), (Y, -X * r)).FixedPoints();

        var origin = Assert.Single(set.Points);
        Same(N(0), origin[X]);
        Assert.Equal(FixedPointShape.LinearCentre, origin.Shape);
        Assert.Single(set.Sets);
    }

    [Fact]
    public void LinearSystemWithLettersStatesItsCondition()
    {
        var a = Var.New();
        var b = Var.New();
        var c = Var.New();
        var d = Var.New();
        var set = new DynamicalSystem((X, a * X + b * Y), (Y, c * X + d * Y)).FixedPoints();

        var origin = Assert.Single(set.Points);
        Same(N(0), origin[X]);
        // a d - b c != 0, both for the point and for the completeness of the list
        Assert.Equal(Assert.Single(set.Conditions), Assert.Single(origin.Conditions));
        Assert.Equal((FixedPointShape.Undecided, FixedPointStability.Undecided), (origin.Shape, origin.Stability));
    }

    [Fact]
    public void LinearCentreOfALinearSystemIsACentre()
    {
        var origin = Assert.Single(new DynamicalSystem((X, Y), (Y, -X)).FixedPoints().Points);
        Assert.Equal((FixedPointShape.Centre, FixedPointStability.Stable), (origin.Shape, origin.Stability));

        // eigenvalues +- i
        Same(N(-1), origin.Eigenvalues[0].Imaginary);
        Same(N(1), origin.Eigenvalues[1].Imaginary);
    }

    [Fact]
    public void IrrationalPoints()
    {
        var set = new DynamicalSystem((X, Y), (Y, X * X - 2 - Y)).FixedPoints();

        // J = [[0, 1], [2 x, -1]]: det = -2 x
        Assert.Equal(SolutionStatus.Complete, set.Status);
        Assert.Equal(FixedPointShape.Saddle, PointAt(set, Fn.Sqrt(N(2)), N(0)).Shape);
        Assert.Equal((FixedPointShape.Focus, FixedPointStability.AsymptoticallyStable),
            (PointAt(set, -Fn.Sqrt(N(2)), N(0)).Shape, PointAt(set, -Fn.Sqrt(N(2)), N(0)).Stability));
    }

    [Fact]
    public void OneState()
    {
        var set = new DynamicalSystem((X, X * (1 - X))).FixedPoints();
        Assert.Equal(FixedPointStability.Unstable, set.Points.Single(p => p[X].Equals(N(0))).Stability);
        Assert.Equal(FixedPointStability.AsymptoticallyStable, set.Points.Single(p => p[X].Equals(N(1))).Stability);

        // x' = x^2: derivative 0
        var half = Assert.Single(new DynamicalSystem((X, X * X)).FixedPoints().Points);
        Assert.Equal((FixedPointShape.Degenerate, FixedPointStability.Undecided), (half.Shape, half.Stability));
    }

    [Fact]
    public void Lorenz()
    {
        var system = new DynamicalSystem((X, 10 * (Y - X)), (Y, X * (28 - Z) - Y), (Z, X * Y - N(8, 3) * Z));
        var set = system.FixedPoints();

        // x = y, x (27 - z) = 0, x^2 = 8 z / 3: origin and (+-6 sqrt 2, +-6 sqrt 2, 27), all unstable at r = 28
        Assert.Equal(SolutionStatus.Complete, set.Status);
        Assert.Equal(3, set.Points.Length);
        Assert.All(set.Points, p => Assert.Equal(FixedPointStability.Unstable, p.Stability));
    }

    [Fact]
    public void ThreeStatesStableAndSpiralling()
    {
        // eigenvalues -1 +- i and -2
        var origin = Assert.Single(new DynamicalSystem((X, -X - Y), (Y, X - Y), (Z, -2 * Z)).FixedPoints().Points);
        Assert.Equal((FixedPointShape.Focus, FixedPointStability.AsymptoticallyStable), (origin.Shape, origin.Stability));
    }

    [Fact]
    public void RatesMustBeDefined()
    {
        var set = new DynamicalSystem((X, X * (X - 1) / X)).FixedPoints();
        Assert.Equal(N(1), Assert.Single(set.Points)[X]);

        // ln x (x + 1): x = -1 lies outside the domain
        var log = new DynamicalSystem((X, Fn.Ln(X) * (X + 1))).FixedPoints();
        Assert.DoesNotContain(log.Points, p => p[X].Equals(N(-1)));
    }

    [Fact]
    public void NonSmoothPointIsUndecided()
    {
        var point = new DynamicalSystem((X, -Fn.Sqrt(Fn.Abs(X)))).At((X, N(0)));
        Assert.Equal(FixedPointStability.Undecided, point.Stability);
        Assert.Null(point.Jacobian);
    }

    [Fact]
    public void ApproximatePointsAreNotClassified()
    {
        // cos x = x has one real solution and no closed form
        var point = Assert.Single(new DynamicalSystem((X, Fn.Cos(X) - X)).FixedPoints().Points);
        Assert.False(point.IsExact);
        Assert.Equal((FixedPointShape.Undecided, FixedPointStability.Undecided), (point.Shape, point.Stability));
    }

    [Fact]
    public void FirstIntegralsAndHamiltonian()
    {
        var pendulum = new DynamicalSystem((X, Y), (Y, -Fn.Sin(X)));
        var test = pendulum.Hamiltonian();

        // x' = dH/dy = y, y' = -dH/dx = -sin x: H = y^2/2 - cos x
        Assert.Equal(FlowVerdict.Holds, test.Verdict);
        Same(Y * Y / 2 - Fn.Cos(X), test.Hamiltonian!);
        Assert.Equal(FlowVerdict.Holds, pendulum.Check(test.Hamiltonian!).Verdict);
        Assert.Equal(FlowVerdict.Fails, pendulum.Check(X * X + Y * Y).Verdict);
        Assert.Equal(FlowVerdict.Fails, pendulum.Check(N(3)).Verdict);
        Assert.Equal(FlowVerdict.Fails, new DynamicalSystem((X, Y), (Y, -X - Y)).Hamiltonian().Verdict);

        // divergence 0 on the punctured plane only: no conclusion
        var vortex = new DynamicalSystem((X, -Y / (X * X + Y * Y)), (Y, X / (X * X + Y * Y)));
        Assert.Equal(FlowVerdict.Undecided, vortex.Hamiltonian().Verdict);
    }

    [Fact]
    public void Misuse()
    {
        var t = Var.New();
        Assert.Contains("autonomous", Assert.Throws<ArgumentException>(() => new DynamicalSystem((X, X + t))).Message);
        Assert.Contains("two equations", Assert.Throws<ArgumentException>(() => new DynamicalSystem((X, X), (X, Y))).Message);
        Assert.Throws<ArgumentException>(() => new DynamicalSystem());
        var system = new DynamicalSystem((X, Y), (Y, -X));
        Assert.Contains("not a proved fixed point", Assert.Throws<ArgumentException>(() => system.At((X, N(1)), (Y, N(0)))).Message);
        Assert.Throws<ArgumentException>(() => system.At((X, N(0))));
        Assert.Throws<KeyNotFoundException>(() => system[Z]);
        Assert.Throws<InvalidOperationException>(() => new DynamicalSystem((X, X)).Hamiltonian());
    }
}
