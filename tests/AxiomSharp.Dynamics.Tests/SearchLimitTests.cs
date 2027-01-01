using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Dynamics.Tests;

public class SearchLimitTests
{
    // x' = x^3 - 2y^2 + x y - 3, y' = x^2 y - y^3 + x - a: coupled cubic rates that need elimination
    private static (DynamicalSystem System, VariableExpression Parameter) Coupled()
    {
        VariableExpression x = Var.New(), y = Var.New(), a = Var.New();
        var system = new DynamicalSystem((x, (x * x * x) - (2 * y * y) + (x * y) - 3), (y, (x * x * y) - (y * y * y) + x - a));
        return (system, a);
    }

    private static readonly SolverOptions Tiny = new() { WorkLimit = 1 };

    [Fact]
    public void FixedPoints_ReachedLimit_IsNotComplete()
    {
        var fixedPoints = Coupled().System.FixedPoints(Tiny);

        Assert.NotNull(fixedPoints.Limit);
        Assert.NotEqual(SolutionStatus.Complete, fixedPoints.Status);
        Assert.Contains("work limit", fixedPoints.ToString());
    }

    [Fact]
    public void Bifurcations_ReachedLimit_IsReportedInGaps()
    {
        var (system, a) = Coupled();

        var set = system.Bifurcations(a, Tiny);

        Assert.NotEqual(SolutionStatus.Complete, set.Status);
        Assert.Contains(set.Gaps, gap => gap.Contains("work limit"));
    }

    [Fact]
    public void Cancelled_Throws()
    {
        var (system, a) = Coupled();
        var cancelled = new CancellationToken(canceled: true);

        Assert.Throws<OperationCanceledException>(() => system.FixedPoints(SolverOptions.Default, cancelled));
        Assert.Throws<OperationCanceledException>(() => system.Bifurcations(a, SolverOptions.Default, cancelled));
    }
}
