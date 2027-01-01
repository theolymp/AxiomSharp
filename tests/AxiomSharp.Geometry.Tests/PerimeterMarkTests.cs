using AxiomSharp.Core.Expressions;
using AxiomSharp.Geometry.Shapes;

namespace AxiomSharp.Geometry.Tests;

public class PerimeterMarkTests
{
    // docs/modules/geometry.md: Ramanujan's formula with numbers gives a marked value
    [Fact]
    public void The_perimeter_approximation_is_marked()
    {
        var perimeter = new Ellipse2D(2, 1, 0, 0).PerimeterApproximation();

        Assert.True(Assert.IsType<ConstantExpression>(perimeter).IsApproximate);
    }
}
