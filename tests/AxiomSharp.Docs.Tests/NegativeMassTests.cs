using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class NegativeMassTests
{
    [Fact]
    public void A_certainly_negative_mass_is_refused()
    {
        var mass = PhysicsVariables.Mass;
        foreach (var value in new Expression[] { -2, -Expression.Sqrt(2), Expression.Constant(1) - Expression.Pi })
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => mass.Is(value));
            Assert.Contains("A mass cannot be negative", error.Message, StringComparison.Ordinal);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => mass.Is((-200).Grams()));
    }

    [Fact]
    public void Zero_positive_and_letters_stay_allowed()
    {
        var mass = PhysicsVariables.Mass;
        Assert.Equal((Rational)0, mass.Is(0).Value.Evaluate(20));
        Assert.Equal(new Rational(1, 5), mass.Is(200.Grams()).Value.Evaluate(20));
        Assert.Equal((Rational)(-3), mass.Is(-Expression.Variable("M")).Value.Evaluate(20, ("M", 3)));
    }
}
