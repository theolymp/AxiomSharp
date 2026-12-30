using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Functions of several arguments keep every argument.</summary>
public class SeveralArgumentFunctionTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    [Fact]
    public void HypergeometricKeepsItsParametersApart()
    {
        var f = SpecialFunctions.Hypergeometric.F2_1(1, 1, 2, X);
        Assert.Equal(4, f.GetChildren().Count);
        // 2F1(1, 1; 2; x) = -ln(1 - x)/x, so 2 ln 2 = 1.386294361119890… at x = 1/2
        Assert.Equal(1.3862943611198906, f.Evaluate(X.Is(Rational.Half)).ToDouble(), 1e-12);
        // 1F1(1; 1; x) = e^x
        Assert.Equal(Math.E, SpecialFunctions.Hypergeometric.F1_1(1, 1, X).Evaluate(X.Is(1)).ToDouble(), 1e-12);
    }

    [Fact]
    public void Atan2KeepsTheQuadrant()
    {
        var phi = VectorCalculus.CoordinateTransforms.CartesianToSpherical(X, Y, 1).phi;
        // the point (-1, 1) lies at 3π/4, while atan(y/x) would give -π/4
        Assert.Equal(3 * Math.PI / 4, phi.Evaluate(X.Is(-1), Y.Is(1)).ToDouble(), 1e-12);
    }

    [Fact]
    public void Atan2Derivative()
    {
        var phi = VectorCalculus.CoordinateTransforms.CartesianToSpherical(X, Y, 1).phi;
        // ∂/∂x = -y/(x² + y²) = -2/5 and ∂/∂y = x/(x² + y²) = 1/5 at (1, 2)
        Assert.Equal(new Rational(-2, 5), SymbolicDifferentiation.Differentiate(phi, "x").Evaluate(X.Is(1), Y.Is(2)));
        Assert.Equal(new Rational(1, 5), SymbolicDifferentiation.Differentiate(phi, "y").Evaluate(X.Is(1), Y.Is(2)));
    }
}
