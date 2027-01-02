using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Tests;

public class GuaranteedSignTests
{
    private static Expression F(string name, Expression a) => new FunctionExpression(name, a);

    [Fact]
    public void A_tiny_exponential_is_positive()
        => Assert.True((F("exp", -1000) > Constant(0)).Decide());

    private static readonly Expression Tiny = F("exp", -200);   // 1.38e-87, far below the 30 digits of Evaluate

    [Fact]
    public void A_relation_holds_for_a_value_that_rounds_to_zero()
    {
        var x = AxiomSharp.Core.Expressions.Var.New();
        Assert.True((F("exp", x) > 0).Holds(x.Is(-1000)));
        Assert.False((F("exp", x) <= 0).Holds(x.Is(-1000)));
    }

    [Fact]
    public void A_tiny_denominator_is_not_zero()
    {
        var x = AxiomSharp.Core.Expressions.Var.New();
        Assert.Equal(false, EquationSolver.IsZeroAt(x, x.Name, F("exp", -1000)));
    }

    [Fact]
    public void A_tiny_constant_is_not_zero_in_a_system()
        => Assert.Equal(false, SystemDispatch.IsZero(Tiny));

    [Fact]
    public void Two_tiny_roots_are_not_merged()
    {
        var x = AxiomSharp.Core.Expressions.Var.New();
        Assert.Equal(2, new Problem().Equation(F("abs", x), Tiny).Find(VariableList.Of(x)).Solve().Solutions.Length);
    }

    [Fact]
    public void A_tiny_solution_passes_a_positivity_condition()
    {
        var x = AxiomSharp.Core.Expressions.Var.New();
        Assert.Single(new Problem().Equation(x, Tiny).Require(x > 0).Find(VariableList.Of(x)).Solve().Solutions);
    }

    [Fact]
    public void A_period_member_below_a_tiny_bound_is_left_out()
    {
        var x = AxiomSharp.Core.Expressions.Var.New();
        var members = new Problem().Equation(F("sin", x), 0).Require(x >= Tiny).Require(x <= 7).Find(VariableList.Of(x)).Solve().Solutions;
        Assert.Equal(2, members.Length);                        // pi and 2 pi, not 0
    }

    [Fact]
    public void The_end_of_the_domain_counts_by_the_sign_of_a_tiny_value()
    {
        var x = AxiomSharp.Core.Expressions.Var.New();
        var solution = (F("sqrt", x) + Tiny > 0).Solve(x);      // all x >= 0
        Assert.True(solution.Contains(0));
    }
}
