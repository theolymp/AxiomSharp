using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;
using Xunit;

namespace AxiomSharp.NumericalAnalysis.Tests;

/// <summary>
/// The error estimates of the fixed Newton-Cotes rules equal the true error for low-degree polynomials
/// (Richardson extrapolation is exact there), which the tests compare with the exact integral.
/// </summary>
public class NewtonCotesErrorTests
{
    private static Rational Square(Rational x) => x * x;

    private static Rational Fourth(Rational x) => x * x * x * x;

    private static void IsTrueError(NumericalIntegration.IntegrationResult result, Rational exact, int evaluations)
    {
        Assert.Equal(Rational.Abs(result.Value - exact), result.Error);
        Assert.Equal(evaluations, result.FunctionEvaluations);
    }

    [Theory]
    [InlineData(4, 5)]
    [InlineData(3, 7)]
    [InlineData(1, 3)]
    public void Trapezoid(int n, int evaluations) =>
        IsTrueError(NumericalIntegration.TrapezoidalRule(Square, 0, 1, n), new Rational(1, 3), evaluations);

    [Theory]
    [InlineData(6, 6)]
    [InlineData(4, 12)]
    public void Midpoint(int n, int evaluations) =>
        IsTrueError(NumericalIntegration.MidpointRule(Square, 0, 1, n), new Rational(1, 3), evaluations);

    [Theory]
    [InlineData(4, 5)]
    [InlineData(2, 5)]
    [InlineData(6, 13)]
    public void Simpson(int n, int evaluations) =>
        IsTrueError(NumericalIntegration.SimpsonsRule(Fourth, 0, 1, n), new Rational(1, 5), evaluations);

    [Theory]
    [InlineData(6, 7)]
    [InlineData(3, 7)]
    public void SimpsonThreeEighths(int n, int evaluations) =>
        IsTrueError(NumericalIntegration.Simpsons38Rule(Fourth, 0, 1, n), new Rational(1, 5), evaluations);

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void GenericRulesAgreeWithTheExactOnes(int n)
    {
        var exact = NumericalIntegration.TrapezoidalRule(Fourth, 0, 1, n);
        var generic = NumericalIntegration.TrapezoidalRule<double>(x => x * x * x * x, 0, 1, n);
        Assert.Equal(exact.Error.ToDouble(), generic.Error, 12);
        Assert.Equal(exact.FunctionEvaluations, generic.FunctionEvaluations);

        var simpson = NumericalIntegration.SimpsonsRule(Fourth, 0, 1, 2 * n);
        var genericSimpson = NumericalIntegration.SimpsonsRule<double>(x => x * x * x * x, 0, 1, 2 * n);
        Assert.Equal(simpson.Error.ToDouble(), genericSimpson.Error, 12);
    }
}
