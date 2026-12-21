using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class SymbolicPointLimitTests
{
    [Fact]
    public void Limit_at_pi_of_sin_over_distance()
    {
        var x = Variable("x");
        // x = pi + t: sin(pi + t) = -sin t, so sin(x)/(x - pi) = -sin(t)/t -> -1.
        var r = (Sin(x) / (x - Pi)).Limit(x, Pi);
        Assert.True(r.Exists);
        Assert.Equal(-1, r.Value);
    }

    [Fact]
    public void Limit_at_pi_of_one_minus_cos_over_square()
    {
        var x = Variable("x");
        // cos(pi + t) = -cos t, so (1 + cos x)/(x - pi)^2 = (1 - cos t)/t^2 -> 1/2.
        var r = ((1 + Cos(x)) / ((x - Pi) * (x - Pi))).Limit(x, Pi);
        Assert.Equal(new Rational(1, 2), r.Value);
    }

    [Fact]
    public void Rational_points_still_use_the_exact_overload()
    {
        var x = Variable("x");
        Assert.Equal(1, (Sin(x) / x).Limit(x, 0).Value);
    }
}
