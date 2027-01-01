using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Dynamics.Tests;

/// <summary>Upper bounds for the adaptive integrator: the stage buffers are reused.</summary>
public class AllocationTests
{
    // the states and their times are the result; before: 1.2 MB
    [Fact]
    public void TrajectoryReusesTheStageBuffers()
    {
        var (x, y, z) = (Expression.Variable("x"), Expression.Variable("y"), Expression.Variable("z"));
        var lorenz = new DynamicalSystem((x, 10 * (y - x)), (y, x * (28 - z) - y), (z, x * y - new Rational(8, 3) * z)).Compile<double>();
        _ = lorenz.Trajectory(5.0, (x, 1.0), (y, 1.0), (z, 1.0));
        Assert.InRange(Allocated.Bytes(() => _ = lorenz.Trajectory(5.0, (x, 1.0), (y, 1.0), (z, 1.0))), 0, 750_000);
    }
}
