using AxiomSharp.Core.Expressions;
using AxiomSharp.Optimization;
using Xunit;
using static AxiomSharp.Optimization.ConstrainedOptimization;

namespace AxiomSharp.Optimization.Tests;

/// <summary>
/// Problems without a minimiser: x and -x^2 are unbounded below on x &lt;= 1 (x to minus infinity). The methods must stop and say so.
/// </summary>
public class DivergenceTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    [Theory(Timeout = 30_000)]
    [InlineData("barrier")]
    [InlineData("barrier, free second variable")]
    [InlineData("barrier, concave")]
    [InlineData("penalty")]
    [InlineData("penalty, concave")]
    [InlineData("augmented")]
    [InlineData("augmented, concave")]
    [InlineData("sqp")]
    public async Task UnboundedProblem_IsNotReportedAsConverged(string method)
    {
        List<Constraint> c = [new(X - 1, ConstraintType.Inequality)];
        Expression f = method.EndsWith("concave", StringComparison.Ordinal) ? -(X * X) : X;

        var result = await Task.Run(() => method switch
        {
            "barrier, free second variable" => BarrierMethod(f, c, [X, Y], [0, 0]),
            "barrier" or "barrier, concave" => BarrierMethod(f, c, [X], [0]),
            "penalty" or "penalty, concave" => PenaltyMethod(f, c, [X], [-1]),
            "augmented" or "augmented, concave" => AugmentedLagrangian(f, c, [X], [-1]),
            _ => SQP(f, c, [X], [-1]),
        });

        Assert.False(result.Converged);
    }
}
