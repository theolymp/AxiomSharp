#nullable enable

using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Short forms of <see cref="Problem"/>: <c>Solver.Solve([(x + y, 10), (x * y, 21)], [x, y], x &gt; y)</c>.
/// The method is chosen automatically; the result tells which one was used and whether all solutions were found.
/// </summary>
public static class Solver
{
    /// <summary>Solves the equations (left side, right side) for the unknowns; solutions that violate a condition are discarded.</summary>
    public static ProblemSolution Solve((Expression Left, Expression Right)[] equations, VariableList unknowns, params Condition[] conditions)
    {
        var problem = new Problem().Find(unknowns);
        foreach (var (left, right) in equations)
        {
            problem.Equation(left, right);
        }

        foreach (var c in conditions)
        {
            Add(problem, c);
        }

        return problem.Solve();
    }

    /// <summary>Solves $f = 0$: <c>Solver.Solve(x * x - 2, x)</c>.</summary>
    public static ProblemSolution Solve(Expression zero, params VariableList unknowns)
        => new Problem().Equation(zero).Find(unknowns).Solve();

    /// <summary>
    /// Solves a condition; its equations and inequalities may be joined with <c>&amp;</c>:
    /// <c>Solver.Solve((x * x).EqualTo(4) &amp; x &gt; 0, x)</c>, <c>Solver.Solve(x * x &lt; 4, x)</c>.
    /// </summary>
    public static ProblemSolution Solve(Condition condition, params VariableList unknowns)
    {
        var problem = new Problem().Find(unknowns);
        Add(problem, condition);
        return problem.Solve();
    }

    /// <summary>The global minimum of the expression under the conditions: <c>Solver.Minimize(x + 1 / x, [x], x &gt; 0)</c>.</summary>
    public static ProblemSolution Minimize(Expression objective, VariableList unknowns, params Condition[] conditions)
        => Optimize(new Problem().Minimize(objective), unknowns, conditions);

    /// <summary>The global maximum of the expression under the conditions: <c>Solver.Maximize(x * y, [x, y], (x + y).EqualTo(20))</c>.</summary>
    public static ProblemSolution Maximize(Expression objective, VariableList unknowns, params Condition[] conditions)
        => Optimize(new Problem().Maximize(objective), unknowns, conditions);

    private static ProblemSolution Optimize(Problem problem, VariableList unknowns, Condition[] conditions)
    {
        problem.Find(unknowns);
        foreach (var c in conditions)
        {
            Add(problem, c);
        }

        return problem.Solve();
    }

    internal static void Add(Problem problem, Condition condition)
    {
        switch (condition)
        {
            case Condition.Conjunction both:
                Add(problem, both.Left);
                Add(problem, both.Right);
                break;
            case Condition.Relation { Kind: RelationKind.Equal } e: problem.Equation(e.Left, e.Right); break;
            default: problem.Require(condition); break;
        }
    }
}
