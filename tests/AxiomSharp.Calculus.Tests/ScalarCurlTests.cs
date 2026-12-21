using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ScalarCurlTests
{
    private static readonly VariableExpression x = new("x");
    private static readonly VariableExpression y = new("y");

    [Fact]
    public void Plane_fields_have_a_scalar_curl()
    {
        // F = (-y, x): ∂Q/∂x - ∂P/∂y = 1 - (-1) = 2 (rigid rotation, twice the angular velocity)
        var rotation = new VectorField([-y, x], ["x", "y"]);
        Assert.Equal(new Rational(2), rotation.ScalarCurl().Evaluate(EvaluationContext.Empty.With("x", 3).With("y", 5)));
        // F = (x²y, xy²): y² - x²; at (1, 2): 4 - 1 = 3
        var f = new VectorField([x * x * y, x * y * y], ["x", "y"]);
        Assert.Equal(new Rational(3), f.ScalarCurl().Evaluate(EvaluationContext.Empty.With("x", 1).With("y", 2)));
        // the same through VectorCalculus
        var v = new Vector([x * x * y, x * y * y]);
        Assert.Equal(new Rational(3), VectorCalculus.Curl(v, x, y).Evaluate(EvaluationContext.Empty.With("x", 1).With("y", 2)));
        // a gradient field (2x, 2y) is curl-free
        Assert.True(new VectorField([2 * x, 2 * y], ["x", "y"]).ScalarCurl().IsZero);
        Assert.Throws<InvalidOperationException>(() => new VectorField([x, y, x], ["x", "y", "z"]).ScalarCurl());
    }
}
