using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class StabilityRegionTests
{
    private static readonly VariableExpression S = Expression.Variable("s");
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression L = Expression.Variable("l");

    private static StabilityRegion Region(string p) => Routh.StabilityRegion(Expression.Parse(p), S, K, L);

    [Theory]
    [InlineData("s^3 + 2 s^2 + k s + l")]
    [InlineData("s^4 + 2 s^3 + (k + 3) s^2 + (l + 1) s + k")]
    [InlineData("(k - 1) s^3 + (l + 2) s^2 + (k + l) s + 1")]
    [InlineData("s^3 + k s^2 + (l + 3) s + 2 k - 1")]
    public void PointsOfTheComplexBoundaryHaveAnImaginaryRoot(string p)
    {
        var region = Region(p);
        var boundary = region.ComplexRootBoundary!;
        foreach (var w in new[] { new Rational(1, 3), new Rational(5, 2), new Rational(7) })
        {
            var values = new Dictionary<string, Rational> { ["omega"] = w };
            Assert.True(boundary.Condition.Holds(values));
            values["k"] = boundary.First.Evaluate(values);
            values["l"] = boundary.Second.Evaluate(values);
            Assert.Equal(Rational.Zero, region.RealPart.Evaluate(values));
            Assert.Equal(Rational.Zero, region.ImaginaryPart.Evaluate(values));
            Assert.False(region.Contains(values["k"], values["l"]));
        }
    }

    [Fact]
    public void TheCubicRegion()
    {
        // Routh: stable exactly for l > 0 and 2 k > l
        var region = Region("s^3 + 2 s^2 + k s + l");
        for (int k = -3; k <= 3; k++)
        {
            for (int l = -3; l <= 7; l++)
            {
                Assert.Equal(l > 0 && 2 * k > l, region.Contains(k, l));
            }
        }

        Assert.Equal(Rational.Zero, region.RealRootBoundary.Evaluate(("k", 5), ("l", 0)));
    }

    [Fact]
    public void TheInfiniteRootBoundaryAndSingularCases()
    {
        var region = Region("(k - 1) s^2 + s + l");
        Assert.Equal(Rational.Zero, region.InfiniteRootBoundary.Evaluate(("k", 1)));
        Assert.False(region.Contains(1, 2));
        Assert.True(region.Contains(2, 2));

        // k and l enter the even part only: no parametrisation
        Assert.Null(Region("s^4 + s^3 + k s^2 + s + l").ComplexRootBoundary);

        // a product of parameters is not affine
        Assert.Null(Region("s^2 + k l s + 1").ComplexRootBoundary);
    }
}
