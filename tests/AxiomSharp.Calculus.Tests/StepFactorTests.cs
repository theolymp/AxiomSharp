using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class StepFactorTests
{
    private static readonly E t = E.Variable("t");

    private static Rational At(E f, Rational value) => f.Evaluate(("t", value));

    [Fact]
    public void A_vanishing_step_switches_off_a_factor_which_is_not_defined_there()
    {
        var u = Transforms.Heaviside(t - 2);
        E[] forms = [u / E.Sqrt(E.Pi * (t - 2)), u * (1 / E.Sqrt(t - 2)), E.Ln(t - 2) * u, 3 * u * E.Sqrt(t - 2) / (t - 1), -u / (t - 1)];
        foreach (var f in forms)
        {
            Assert.Equal(0, At(f, 1));      // left of the jump, also at the zero t = 1 of a denominator
        }

        // right of the jump the factor counts: u(1)/sqrt(4) = 1/2 at t = 6
        Assert.Equal(new Rational(1, 2), At(u / E.Sqrt(t - 2), 6));
        // at the jump u = 1, so the pole stays a pole
        Assert.Throws<DivideByZeroException>(() => At(u / E.Sqrt(t - 2), 2));
        // a step in the denominator is not a switch
        Assert.Throws<DivideByZeroException>(() => At(1 / u, 1));
    }

    [Fact]
    public void Inverse_transform_with_a_delay_is_zero_before_the_delay()
    {
        var (s, time) = (new VariableExpression("s"), new VariableExpression("t"));
        var f = Transforms.Laplace.InverseTransform(E.Exp(-2 * s) / E.Sqrt(s), s, time);
        Assert.Equal(0, At(f, 1));
        // u(t-2)/sqrt(π(t-2)) at t = 3 is 1/sqrt(π)
        Assert.Equal(1 / Math.Sqrt(Math.PI), At(f, 3).ToDouble(), 1e-12);
    }
}
