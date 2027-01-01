using System.Diagnostics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class SearchLimitTests
{
    // x^n + 2 y^(n-1) + x y = 3 and x^(n-1) y - 5 y^n + x = 7: n^2 complex solutions; for n = 6 isolating the 36 roots
    // of the eliminant takes minutes
    private static Problem Coupled(int n)
    {
        Expression x = Var.New(), y = Var.New();
        var (a, b) = (Expression.Constant(n), Expression.Constant(n - 1));
        return new Problem()
            .Equation(Expression.Pow(x, a) + 2 * Expression.Pow(y, b) + x * y, 3)
            .Equation(Expression.Pow(x, b) * y - 5 * Expression.Pow(y, a) + x, 7)
            .Find(VariableList.Of((VariableExpression)x, (VariableExpression)y));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    [InlineData(100_000)]
    public void ReachedLimit_IsNeverReportedAsNoSolution(long limit)
    {
        var solution = Coupled(6).Solve(new SolverOptions { WorkLimit = limit });

        Assert.NotNull(solution.Limit);
        Assert.Equal(limit, solution.Limit.Limit);
        Assert.NotEqual(SolutionStatus.Complete, solution.Status);
        Assert.False(solution.HasNoSolution);
        Assert.Contains("work limit", solution.ToString());
    }

    [Fact]
    public void Limit_IsDeterministic()
    {
        var options = new SolverOptions { WorkLimit = 50_000, RecordSteps = false };

        Assert.Equal(Coupled(6).Solve(options).Limit, Coupled(6).Solve(options).Limit);
    }

    [Fact]
    public void LargeLimit_ChangesNothing()
    {
        // n = 3 has a finite number of solutions that the exact method finds completely
        var free = Coupled(3).Solve();
        var limited = Coupled(3).Solve(new SolverOptions { WorkLimit = long.MaxValue });

        Assert.Null(limited.Limit);
        Assert.Equal(free.Status, limited.Status);
        Assert.Equal(free.ToString(), limited.ToString());
    }

    [Fact]
    public void Cancellation_StopsALongSearch()
    {
        using var source = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var watch = Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(() => Coupled(6).Solve(source.Token));

        // one unit of work after the cancellation; the bound leaves room for a loaded machine
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), watch.Elapsed.ToString());
    }

    [Fact]
    public void NonPositiveLimit_Throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => Coupled(3).Solve(new SolverOptions { WorkLimit = 0 }));
}
