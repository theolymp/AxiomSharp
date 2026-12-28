using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class ReviewRegressionTests
{
    private static readonly VariableExpression S = Expression.Variable("s");

    private static ParametricTransferFunction G(string numerator, string denominator) =>
        new(Expression.Parse(numerator), Expression.Parse(denominator), S);

    private static double Number(Expression e) => Real.FromExpression(e).ToDouble();

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(10)]
    public void AnIrrationalStabilityEndDoesNotHideTheMinimum(int c)
    {
        // stable for k^3 > c; norm squared k^4 / (2 (k^3 - c)), minimal at k^3 = 4 c
        var minimum = G("k^2", $"s + k^3 - {c}").MinimizeH2Norm();
        Assert.NotNull(minimum);
        double k = Math.Cbrt(4 * c);
        Assert.Equal(k, Number(minimum.Parameter), 9);
        Assert.Equal(Math.Pow(k, 4) / (2 * (Math.Pow(k, 3) - c)), Number(minimum.NormSquared), 9);
    }

    [Fact]
    public void AValueWhereTheDegreeDropsCanBeTheMinimum()
    {
        // at k = 0 the function is 1/(2 s + 1) with squared norm 1/4; for k != 0 the infimum is larger
        var minimum = G("k s + 1", "k^2 s^2 + (2 + 2 k - k^2) s + 1").MinimizeH2Norm()!;
        Assert.Equal(0, Number(minimum.Parameter), 12);
        Assert.Equal(0.25, Number(minimum.NormSquared), 12);
    }

    [Fact]
    public void AnIrrationalValueWhereTheDegreeDrops()
    {
        // With e = (k^2 - 2)^2 the function is (e s + 1) / (e s^2 + s + 1) with squared norm (e^2 / e + 1) / 2 = (e + 1) / 2 for e > 0;
        // at k = +-sqrt(2) it is 1/(s + 1) with 1/2. That value is also the infimum, attained only there; the smaller k is reported.
        var minimum = G("(k^2 - 2)^2 s + 1", "(k^2 - 2)^2 s^2 + s + 1").MinimizeH2Norm()!;
        Assert.Equal(-Math.Sqrt(2), Number(minimum.Parameter), 12);
        Assert.Equal(0.5, Number(minimum.NormSquared), 12);
    }

    [Fact]
    public void TheConditionOfTheFormulaExcludesAVanishingLeadingCoefficient()
    {
        var result = G("k s + 1", "k^2 s^2 + (2 + 2 k - k^2) s + 1").H2NormSquared();
        Assert.False(result.Stability.Holds(new Dictionary<string, Rational> { ["k"] = 0 }));
        Assert.True(result.Stability.Holds(new Dictionary<string, Rational> { ["k"] = 1 }));
    }

    [Fact]
    public void AHamiltonianRootAtZeroHasNoStabilisingSolution()
    {
        var system = new StateSpace(Matrix.Parse("[[0]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"));
        Assert.Throws<InvalidOperationException>(() => Lqr.Continuous(system, Matrix.Parse("[[0]]"), 1));
        Assert.Throws<InvalidOperationException>(() => Lqr.ContinuousRational(system, Matrix.Parse("[[0]]"), Matrix.Parse("[[1]]")));
    }

    [Fact]
    public void TheDeterminantHasTheSignOfTheSystem()
    {
        var (a, k) = (Expression.Variable("a"), Expression.Variable("k"));
        var result = Lyapunov.ContinuousSymbolic(new Matrix(new Expression[,] { { 0, 1 }, { -k, -a } }), Matrix.Identity(2));
        Assert.Equal(new Rational(-24), result.Determinant.Evaluate(("a", 2), ("k", 3)));
    }

    [Fact]
    public void AnEliminationThatWouldNotEndIsRejected()
    {
        var a = new Expression[4, 4];
        for (int i = 0; i < 16; i++)
        {
            a[i / 4, i % 4] = Expression.Variable($"a{i}");
        }

        var error = Assert.Throws<NotSupportedException>(() => Lyapunov.ContinuousSymbolic(new Matrix(a), Matrix.Identity(4)));
        Assert.Contains("fewer letters", error.Message, StringComparison.Ordinal);
    }
}
