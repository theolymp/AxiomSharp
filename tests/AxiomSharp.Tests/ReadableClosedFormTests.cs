using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Extensions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

public class ReadableClosedFormTests
{
    private static readonly Expression Half = Expression.Constant(new Rational(1, 2));

    [Fact]
    public void Products_of_numbers_and_reciprocals_are_one_quotient()
    {
        Expression one = 1, minusOne = -1;
        Expression two = Expression.Sqrt(2), five = Expression.Sqrt(5);
        Assert.Equal("-3 / (sqrt(2) * sqrt(5))", (3 * (minusOne / two) / five).Simplify().ToString());
        Assert.Equal("3 / (sqrt(2) * sqrt(5))", (9 * (one / two) / (3 * five)).Simplify().ToString());
        Assert.Equal("1 / ln(2)", (minusOne / -Fn.Ln(2)).Simplify().ToString());
    }

    [Fact]
    public void A_variable_is_not_cancelled_against_its_reciprocal()
    {
        var x = Var.New();
        Expression one = 1;
        var product = (x * (one / x)).Simplify();
        Assert.Throws<DivideByZeroException>(() => product.Evaluate(x.Is(0)));
    }

    [Fact]
    public void Periodic_families_are_sums_over_the_index()
    {
        var x = Var.New();

        // -2x = pi/6 + 2k pi gives x = -pi/12 - k pi, the same set as -pi/12 + k pi
        var solved = new EquationSolver().Solve(Fn.Sin(-2 * x) - Half, x);

        Assert.Equal(["-1/12 * pi + k * pi", "-5/12 * pi + k * pi"], solved.Solutions.Select(s => s.ToString()));
    }

    [Fact]
    public void A_factor_of_a_numeric_sum_is_distributed()
    {
        var x = Var.New();

        // 1 - x/2 - pi = 0 gives x = 2 - 2 pi
        var solved = new EquationSolver().Solve(1 - x / 2 - Expression.Pi, x);

        Assert.Equal("-2 * pi + 2", Assert.Single(solved.Solutions).ToString());
    }

    [Fact]
    public void A_square_in_a_logarithm_plus_one_has_no_real_solution()
    {
        var x = Var.New();

        // log2(x) is real for x > 0, so its square is not -1
        var solved = new EquationSolver().Solve(Expression.Pow(Fn.Log2(x), 2) + 1, x);

        Assert.Empty(solved.Solutions);
        Assert.True(solved.IsExact);
        Assert.Contains("no real root", Assert.Single(solved.TransformationSteps), StringComparison.Ordinal);
        Assert.DoesNotContain('\u2063', solved.TransformationSteps[0]);
    }

    [Fact]
    public void A_negative_summand_is_written_as_a_difference_in_latex()
    {
        var r = Var.New("r");
        Expression minusOne = -1;

        Assert.Equal("r - 1 - \\frac{1}{r}", (r + (minusOne + minusOne / r)).ToLatex());
    }

    [Fact]
    public void A_divisor_with_pi_divides_a_family_term_by_term()
    {
        var x = Var.New();
        var pi = Expression.Pi;
        var third = Expression.Constant(new Rational(1, 3));
        string[] Solve(Expression equation) => [.. new EquationSolver().Solve(equation, x).Solutions.Select(s => s.ToString()!)];

        // -pi x/3 + 1 = -pi/2 + 2 k pi, so x = 3/2 + 3/pi - 6 k, and -k runs over the same integers
        Assert.Equal(["6 * k + 3 / pi + 3/2"], Solve(Fn.Sin(-third * pi * x + 1) + 1));

        // 4 pi x - 2/3 = pi/4 + k pi
        Assert.Equal(["1/4 * k + 1 / (6 * pi) + 1/16"], Solve(Fn.Tan(4 * pi * x - 2 * third) - 1));

        // 3 pi x - 3 = arctan(1/2) + k pi
        Assert.Equal(["arctan(1/2) / (3 * pi) + 1/3 * k + 1 / pi"], Solve(Fn.Tan(3 * pi * x - 3) - Half));

        // 2 pi x - 3/2 = +-arccos(1/3) + 2 k pi
        Assert.Equal(["arccos(1/3) / (2 * pi) + k + 3 / (4 * pi)", "-arccos(1/3) / (2 * pi) + k + 3 / (4 * pi)"],
            Solve(Fn.Cos(2 * pi * x - 3 * Half) - third));

        // x / pi + pi = +-pi/2 + 2 k pi
        Assert.Equal(["-1/2 * pi^2 + 2 * k * pi^2", "-3/2 * pi^2 + 2 * k * pi^2"], Solve(Fn.Cos(x / pi + pi)));
    }

    [Fact]
    public void The_condition_of_a_tangent_quotes_the_solution_in_brackets()
    {
        var x = Var.New();
        var solved = new EquationSolver().Solve(Fn.Tan(4 * Expression.Pi * x - 1) - 1, x);

        var solution = Assert.Single(solved.Solutions).ToString();
        Assert.Equal("1/4 * k + 1 / (4 * pi) + 1/16", solution);
        Assert.Contains($"cos(4 * pi * ({solution}) - 1)", solved.TransformationSteps[^1], StringComparison.Ordinal);
    }
}
