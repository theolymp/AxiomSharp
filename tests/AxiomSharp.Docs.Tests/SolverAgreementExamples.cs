using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Docs.Tests;

public class SolverAgreementExamples
{
    [Fact]
    public void SolverAndConditionAgree()
    {
        #region SolverAndCondition
        var x = Var.New();

        var identity = new EquationSolver().Solve(Expression.Sqrt(Expression.Pow(x, 2)) - x, x);   // every x with x >= 0
        var either = (Fn.Sin(x) > 0 | Fn.Cos(x) > 0).Solve(x);                                      // (-pi/2, pi) + 2k pi
        var both = (Fn.Sin(x).EqualTo(0) & Fn.Cos(x) > 0).Solve(x);                                 // 2k pi
        #endregion

        Assert.Equal("x ≥ 0", Assert.Single(identity.Requirements).Condition.ToString());
        Assert.Equal("(-1/2 * pi + 2 * k * pi, pi + 2 * k * pi), k ∈ ℤ", either.Periodic!.ToString());
        Assert.Equal("{2 * k * pi}, k ∈ ℤ", both.Periodic!.ToString());
    }
}
