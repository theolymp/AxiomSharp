#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// <see cref="SolverOptions.RecordSteps"/>: switching the worked steps off must not change anything but the step list.
/// </summary>
public class SolverOptionsTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");

    private static ProblemSolution Quadratic(SolverOptions? options)
    {
        var problem = new Problem().Equation(X * X - 5 * X + 6).Find(VariableList.Of(X));
        return options is null ? problem.Solve() : problem.Solve(options);
    }

    [Fact]
    public void Default_options_equal_plain_Solve_and_record_steps()
    {
        var plain = Quadratic(null);
        var explicitDefault = Quadratic(SolverOptions.Default);
        Assert.True(SolverOptions.Default.RecordSteps);
        Assert.Equal(plain.Solutions.Select(s => s.ToString()), explicitDefault.Solutions.Select(s => s.ToString()));
        Assert.True(explicitDefault.Steps.Count > 0);
    }

    [Fact]
    public void Without_steps_the_solutions_and_status_are_unchanged_and_the_derivation_is_empty()
    {
        // x^2 - 5x + 6 = (x - 2)(x - 3): the roots 2 and 3, a complete list
        var off = Quadratic(new SolverOptions { RecordSteps = false });
        var on = Quadratic(null);
        Assert.Equal(on.Solutions.Select(s => s.ToString()), off.Solutions.Select(s => s.ToString()));
        Assert.Equal(["2", "3"], off.Solutions.Select(s => s.ToString()).OrderBy(s => s, StringComparer.Ordinal));
        Assert.Equal(on.Status, off.Status);
        Assert.Equal(on.Method, off.Method);
        Assert.Empty(off.Steps);
    }

    [Fact]
    public void Without_steps_discarded_points_and_requirements_are_unchanged()
    {
        // sqrt(x) = -1 has no real solution; the root of x = 4 is kept when the radicand must be non-negative
        var equation = Expression.Sqrt(X) - 2;
        var on = new Problem().Equation(equation).Find(VariableList.Of(X)).Solve();
        var off = new Problem().Equation(equation).Find(VariableList.Of(X)).Solve(new SolverOptions { RecordSteps = false });
        Assert.Equal(on.Solutions.Select(s => s.ToString()), off.Solutions.Select(s => s.ToString()));
        Assert.Equal(on.Discarded.Length, off.Discarded.Length);
        Assert.Equal(on.Requirements.Length, off.Requirements.Length);
        Assert.Equal(on.Warnings.Length, off.Warnings.Length);
    }

    [Fact]
    public void Without_steps_a_two_unknown_system_gives_the_same_points()
    {
        // x + y = 10 and x * y = 21: (7, 3) and (3, 7)
        Problem Build() => new Problem().Equation(X + Y - 10).Equation(X * Y - 21).Find(VariableList.Of(X, Y));
        var on = Build().Solve();
        var off = Build().Solve(new SolverOptions { RecordSteps = false });
        var pointsOn = on.Points.Select(p => p.ToString()).Order(StringComparer.Ordinal).ToArray();
        var pointsOff = off.Points.Select(p => p.ToString()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(pointsOn, pointsOff);
        Assert.Equal(on.Points.Length, off.Points.Length);
        Assert.Empty(off.Steps);
    }

    [Fact]
    public void Null_options_are_rejected()
        => Assert.Throws<ArgumentNullException>(() => new Problem().Equation(X - 1).Find(VariableList.Of(X)).Solve(null!));
}
