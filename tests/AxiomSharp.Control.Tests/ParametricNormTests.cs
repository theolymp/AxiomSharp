using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class ParametricNormTests
{
    private static readonly VariableExpression S = Expression.Variable("s");

    private static ParametricTransferFunction G(string numerator, string denominator) =>
        new(Expression.Parse(numerator), Expression.Parse(denominator), S);

    private static double Number(Expression e) => Real.FromExpression(e).ToDouble();

    [Theory]
    [InlineData("1", "s + k")]
    [InlineData("s + 2", "s^2 + k s + 3")]
    [InlineData("k s + 1", "s^3 + 2 s^2 + (k + 1) s + 1")]
    [InlineData("s^3 + k", "s^4 + 4 s^3 + 6 s^2 + 4 s + k")]
    public void TheNormAgreesWithTheRationalOne(string numerator, string denominator)
    {
        var result = G(numerator, denominator).H2NormSquared();
        var k = new Rational(3, 4);
        var at = G(numerator, denominator).At(("k", k));
        Assert.Equal(at.H2NormSquared(), result.Value.Evaluate(("k", k)));
        Assert.True(result.Stability.Holds(new Dictionary<string, Rational> { ["k"] = k }));
    }

    [Fact]
    public void TheIntegralOfTheSquaredStepErrorIsMinimisedAtHalfDamping()
    {
        // unit step, closed loop 1/(s^2 + 2 z s + 1): E(s) = (s + 2z)/(s^2 + 2 z s + 1), ISE = z + 1/(4z), minimal at z = 1/2
        var minimum = G("s + 2 z", "s^2 + 2 z s + 1").MinimizeH2Norm()!;
        Assert.Equal("1/2", minimum.Parameter.ToString()); // a rational place is a number, not a RootOf
        Assert.Equal("1", minimum.NormSquared.ToString());
        Assert.Equal(0.5, Number(minimum.Parameter), 12);
        Assert.Equal(1.0, Number(minimum.NormSquared), 12);
    }

    [Theory]
    [InlineData("k", "s^2 + k s + 2")]        // k/4: the infimum 0 is at the end of the stability range
    [InlineData("s + 3", "s^2 + k s + 1")]    // 5/k: decreasing
    [InlineData("1", "s + k + 1")]            // 1/(2k + 2)
    public void AnInfimumThatIsNotAttainedGivesNull(string numerator, string denominator) =>
        Assert.Null(G(numerator, denominator).MinimizeH2Norm());

    [Fact]
    public void ARadicalMinimiser()
    {
        var minimum = G("k s + 1", "s^2 + k s + 2").MinimizeH2Norm()!;
        // (1 + 2 k^2)/(4 k) is minimal at k = 1/sqrt 2 with value 1/sqrt 2
        Assert.Equal(Math.Sqrt(0.5), Number(minimum.Parameter), 12);
        Assert.Equal(Math.Sqrt(0.5), Number(minimum.NormSquared), 12);
    }

    [Fact]
    public void AnImproperFunctionIsRejected() => Assert.Throws<InvalidOperationException>(() => G("s", "s + k").H2NormSquared());
}
