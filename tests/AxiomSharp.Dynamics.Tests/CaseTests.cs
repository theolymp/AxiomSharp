namespace AxiomSharp.Dynamics.Tests;

public class CaseTests
{
    private static Expression N(int n) => Expression.Constant(new Rational(n));

    private static bool Equal(Expression a, Expression b) => (a - b).Simplify() is ConstantExpression { Value.IsZero: true };

    [Fact]
    public void BrusselatorWithLettersOfUnknownSign()
    {
        var x = Var.New(); var y = Var.New(); var a = Var.New(); var b = Var.New();
        var set = new DynamicalSystem((x, a + x * x * y - (b + 1) * x), (y, b * x - x * x * y)).FixedPoints();

        // the sum of the rates is a - x, then a (b - a y) = 0
        Assert.Equal(SolutionStatus.Complete, set.Status);
        var point = Assert.Single(set.Points);
        Assert.Empty(set.Sets);
        Assert.True(Equal(point[x], a), point.ToString());
        Assert.True(Equal(point[y], b / a), point.ToString());

        // trace b - 1 - a^2, determinant a^2
        Assert.True(Equal(point.Trace!, b - 1 - a * a), $"{point.Trace}");
        Assert.True(Equal(point.Determinant!, a * a), $"{point.Determinant}");

        // for a = 0 the axis x = 0 consists of fixed points: the list must not claim that case
        var condition = Assert.IsType<Condition.Relation>(Assert.Single(set.Conditions));
        Assert.Equal((RelationKind.NotEqual, true), (condition.Kind, Equal(condition.Left, a)));
        Assert.Contains("if a", set.ToString());
    }

    [Fact]
    public void BrusselatorWithoutFeedHasALineOfFixedPoints()
    {
        var x = Var.New(); var y = Var.New(); var b = Var.New();
        var set = new DynamicalSystem((x, x * x * y - (b + 1) * x), (y, b * x - x * x * y)).FixedPoints();

        // the sum of the rates is -x, and at x = 0 both vanish for every y
        Assert.Equal(SolutionStatus.Complete, set.Status);
        Assert.Empty(set.Points);
        var axis = Assert.Single(set.Sets);
        Assert.True(Equal(Assert.Single(axis.Values).Value, N(0)));
    }

    [Fact]
    public void SquareDiscriminantGivesNoRootOfASquare()
    {
        var x = Var.New(); var a = Var.New(); var b = Var.New();
        var set = new DynamicalSystem((x, x * x - (a + b) * x + a * b)).FixedPoints();

        Assert.Equal(SolutionStatus.Complete, set.Status);
        Assert.Equal(2, set.Points.Length);
        Assert.Contains(set.Points, p => Equal(p[x], a));
        Assert.Contains(set.Points, p => Equal(p[x], b));
    }

    [Fact]
    public void PointInAFamilyIsListedOnceAndKeepsItsType()
    {
        var x = Var.New();
        var set = new DynamicalSystem((x, x * Fn.Sin(x))).FixedPoints();

        // derivative sin x + x cos x: 0 only at k = 0
        Assert.Empty(set.Points);
        var (k, point) = Assert.Single(Assert.Single(set.Families).SpecialMembers);
        Assert.Equal(0, Assert.Single(k));
        Assert.Equal(FixedPointShape.Degenerate, point.Shape);
        Assert.Contains("at 0: Degenerate", set.ToString());
    }

    [Fact]
    public void SetsInsideSetsAreDropped()
    {
        var x = Var.New(); var y = Var.New(); var z = Var.New();
        var a = Var.New(Domain.PositiveReals); var b = Var.New(Domain.PositiveReals);
        var set = new DynamicalSystem((x, -a * x * y), (y, a * x * y - b * y), (z, b * y)).FixedPoints();

        // b y = 0 gives y = 0, and then every rate vanishes
        Assert.Equal(SolutionStatus.Complete, set.Status);
        Assert.Empty(set.Points);
        var plane = Assert.Single(set.Sets);
        Assert.True(Equal(Assert.Single(plane.Values).Value, N(0)));
        Assert.Equal(2, plane.Free.Length);
    }

    [Fact]
    public void LorenzWithLettersShowsItsConditions()
    {
        var x = Var.New(); var y = Var.New(); var z = Var.New();
        var s = Var.New(Domain.PositiveReals); var r = Var.New(); var b = Var.New();
        var set = new DynamicalSystem((x, s * (y - x)), (y, x * (r - z) - y), (z, x * y - b * z)).FixedPoints();

        // x = y, x (r - 1 - z) = 0, x^2 = b z
        Assert.Equal(SolutionStatus.Complete, set.Status);
        Assert.Equal(3, set.Points.Length);
        Assert.Contains(set.Conditions, c => c is Condition.Relation { Kind: RelationKind.NotEqual } n && Equal(n.Left, b));
        var roots = set.Points.Where(p => !Equal(p[x], N(0))).ToList();
        Assert.All(roots, p => Assert.True(Equal(p[z], r - 1)));
        Assert.All(roots, p => Assert.Contains(p.Conditions, c => c is Condition.Relation { Kind: RelationKind.GreaterOrEqual } g && Equal(g.Left, b * r - b)));
        // sqrt(b r - b), not 1/2 sqrt(4 b r - 4 b)
        var text = set.ToString();
        Assert.Contains("sqrt(b * r - b)", text);
        Assert.DoesNotContain("1/2 *", text);
    }

    [Fact]
    public void RootsAreWrittenWithoutSquareFactors()
    {
        var x = Var.New(); var a = Var.New();
        var set = new DynamicalSystem((x, a - x * x)).FixedPoints();

        Assert.Equal(2, set.Points.Length);
        Assert.All(set.Points, p => Assert.DoesNotContain("4", p.ToString()));
        Assert.All(set.Points, p => Assert.True(Equal(p[x] * p[x], a) || Equal((p[x] * p[x]).Simplify(), a), p.ToString()));
    }
}
