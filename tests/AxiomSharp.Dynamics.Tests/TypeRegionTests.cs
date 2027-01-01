namespace AxiomSharp.Dynamics.Tests;

// the regions are compared with the classification of the same system with numbers
public class TypeRegionTests
{
    [Theory]
    [InlineData(1, 3)]
    [InlineData(1, -3)]
    [InlineData(1, 1)]
    [InlineData(1, -1)]
    [InlineData(1, 2)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    public void RegionsAgreeWithTheClassificationOfNumbers(int stiffness, int damping)
    {
        var x = Var.New();
        var y = Var.New();
        var k = Var.New();
        var c = Var.New();
        var regions = new DynamicalSystem((x, y), (y, -k * x - c * y)).At((x, 0), (y, 0)).Regions();

        var region = Assert.Single(regions, g => g.Condition.Holds((k.Name, stiffness), (c.Name, damping)));
        var direct = new DynamicalSystem((x, y), (y, -stiffness * x - damping * y));
        var point = direct.At((x, 0), (y, 0));
        Assert.Equal((point.Shape, point.Stability), (region.Shape, region.Stability));
    }

    [Fact]
    public void RegionsOfOneAndThreeStates()
    {
        var x = Var.New();
        var y = Var.New();
        var z = Var.New();
        var a = Var.New();
        var b = Var.New();
        var c = Var.New();

        var line = new DynamicalSystem((x, a * x)).At((x, 0)).Regions();
        Assert.Equal(3, line.Length);
        Assert.Equal(FixedPointStability.AsymptoticallyStable, Assert.Single(line, g => g.Condition.Holds((a.Name, -2))).Stability);

        // s^3 + a s^2 + b s + c is stable iff a > 0, c > 0 and a b > c
        var stable = Assert.Single(new DynamicalSystem((x, y), (y, z), (z, -c * x - b * y - a * z)).At((x, 0), (y, 0), (z, 0)).Regions());
        foreach (var (p, q, r) in new[] { (1, 2, 1), (1, 1, 2), (2, 3, 1), (-1, 1, 1), (1, 1, -1) })
        {
            Assert.Equal(p > 0 && r > 0 && p * q > r, stable.Condition.Holds((a.Name, p), (b.Name, q), (c.Name, r)));
        }
    }

    [Fact]
    public void RegionsDecidedByTheDomains()
    {
        var x = Var.New();
        var y = Var.New();
        var k = Var.New(Domain.PositiveReals);
        var c = Var.New(Domain.PositiveReals);

        var regions = new DynamicalSystem((x, y), (y, -k * x - c * y)).At((x, 0), (y, 0)).Regions();

        // determinant k > 0 and trace -c < 0: only the three stable types remain
        Assert.Equal(3, regions.Length);
        Assert.All(regions, g => Assert.Equal(FixedPointStability.AsymptoticallyStable, g.Stability));
    }
}
