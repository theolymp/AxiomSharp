using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core;

/// <summary>Conditions on complex solutions: what the imaginary unit certainly satisfies is not a condition.</summary>
public class ComplexSolutionConditionTests
{
    private static readonly Expression X = Expression.Variable("x"), Y = Expression.Variable("y"), I = Expression.Variable("i");

    [Fact]
    public void SolutionsWithTheImaginaryUnit_NeedNoConditionOnIt()
    {
        // (x^2 + 1)/x = 0 has the roots i and -i, which are not 0
        var single = new EquationSolver().Solve((X * X + 1) / X, "x", EquationSolver.SolutionGoal.AllSolutions);
        Assert.Equal(2, single.Solutions.Length);
        Assert.Empty(single.Requirements);
        Assert.All(single.Solutions, s => Assert.Empty(single.RequirementsOf(s)));

        // 1/(x^2 + 1) = 2: x^2 = -1/2, so the denominator x^2 + 1 = 1/2 is not 0
        var radical = new EquationSolver().Solve(1 / (X * X + 1) - 2, "x", EquationSolver.SolutionGoal.AllSolutions);
        Assert.Equal(2, radical.Solutions.Length);
        Assert.Empty(radical.Requirements);

        // x y = 1, x + y = 0: x = 1/i
        var system = new EquationSolver().SolveSystem([X * Y - 1, X + Y], ["x", "y"]);
        Assert.Equal(2, system.Solutions.Length);
        Assert.Empty(system.Requirements);
    }

    [Fact]
    public void ALetterIOfTheEquation_KeepsItsCondition()
    {
        // x i = 1 with a current i: x = 1/i needs i != 0
        var result = new EquationSolver().Solve(X * I - 1, "x");
        Assert.Contains(result.Requirements, r => r.Condition.ToString().Contains('i'));
    }
}
