using AxiomSharp.Core.Expressions;
using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

public class MechanicsMassTests
{
    // a letter mass is only known when the simulation gets its value: a negative one is refused there
    [Fact]
    public void A_negative_value_for_a_letter_mass_is_refused_in_the_simulation()
    {
        var a = Expression.Variable("a");
        var m = Expression.Variable("m");
        var pendulum = Mechanics.Particles([a], [new PointMass(m, Fn.Sin(a), -Fn.Cos(a))], -10 * Fn.Cos(a));

        Assert.Throws<ArgumentOutOfRangeException>(() => pendulum.Simulate(10.Milliseconds(), m.Is(-2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => pendulum.Hamiltonian().Simulate(10.Milliseconds(), m.Is(-2)));
        Assert.NotNull(pendulum.Simulate(10.Milliseconds(), m.Is(2)));
    }
}
