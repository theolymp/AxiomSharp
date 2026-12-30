#nullable enable

using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Expressions;

// Fluent solving on expressions: f.Solve(x) solves f = 0, f.Solve(x, rhs) solves f = rhs.
public abstract partial record Expression
{
    /// <summary>
    /// Solves $f = 0$ for the variable (shortest form of <see cref="EquationSolver.Solve(Expression, VariableExpression, EquationSolver.SolutionGoal)"/>):
    /// <c>(x * x - 4).Solve(x)</c> has the solutions $-2$ and $2$. Solutions outside the domain of <paramref name="variable"/>
    /// are discarded and the conditions the solutions need are reported in <see cref="EquationSolver.SolutionResult.Requirements"/>.
    /// </summary>
    /// <example><code>
    /// var x = Expression.Variable("x");
    /// var roots = (x * x - 5 * x + 6).Solve(x).Solutions;   // 2 and 3
    /// </code></example>
    public EquationSolver.SolutionResult Solve(Expression variable,
        EquationSolver.SolutionGoal goal = EquationSolver.SolutionGoal.IsolateVariable)
        => new EquationSolver().Solve(this, Var(variable), goal);

    /// <summary>Solves $f = \mathit{rhs}$ for the variable: <c>(2 * x + 1).Solve(x, 7)</c> is $x = 3$.</summary>
    public EquationSolver.SolutionResult Solve(Expression variable, Expression rhs)
        => new EquationSolver().Solve(this - rhs, Var(variable));

    internal static VariableExpression Var(Expression e) => e as VariableExpression
        ?? throw new ArgumentException($"Expected a variable, got {e}", nameof(e));
}
