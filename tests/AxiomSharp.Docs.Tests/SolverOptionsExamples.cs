using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/articles/solving.md (solver options for production code).</summary>
public class SolverOptionsExamples
{
    [Fact]
    public void RecordStepsSwitch()
    {
        #region SolverOptions
        var x = Expression.Variable("x");
        var equation = x * x - 5 * x + 6;

        // the default records the worked steps
        var shown = new Problem().Equation(equation).Find(VariableList.Of(x)).Solve();
        Assert.True(shown.Steps.Count > 0);

        // production code that never shows the derivation skips building it; the answer is the same
        var quiet = new Problem().Equation(equation).Find(VariableList.Of(x)).Solve(new SolverOptions { RecordSteps = false });
        Assert.Equal(shown.Solutions.Select(s => s.ToString()), quiet.Solutions.Select(s => s.ToString()));
        Assert.Empty(quiet.Steps);
        #endregion
    }

    [Fact]
    public void WorkLimit()
    {
        #region SolverLimit
        var x = Expression.Variable("x");
        var equation = x * x - 5 * x + 6;
        var problem = new Problem().Equation(equation).Find(VariableList.Of(x));

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var solution = problem.Solve(new SolverOptions { WorkLimit = 1_000_000 }, timeout.Token);

        // the limit was not reached: the answer is the same as without it
        Assert.Null(solution.Limit);
        Assert.Equal(SolutionStatus.Complete, solution.Status);
        Assert.Equal(2, solution.Solutions.Length);
        #endregion
    }
}
