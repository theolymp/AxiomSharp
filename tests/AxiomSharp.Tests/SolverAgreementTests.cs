using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Tests;

/// <summary>The equation solver and conditions must give the same solutions, with the same domain.</summary>
public class SolverAgreementTests
{
    private static readonly VariableExpression X = Var.New("x");

    [Fact]
    public void CosineOfTheReciprocal()
    {
        // cos(1/x) = 0 means 1/x = ±π/2 + 2kπ
        var equation = Expression.Cos(1 / X);
        var solved = new EquationSolver().Solve(equation, X);
        var condition = equation.EqualTo(0).Solve(X);

        Assert.True(solved.IsExact);
        Assert.True(solved.IsComplete);
        Assert.Equal(2, solved.Solutions.Length);
        Assert.Equal(condition.Families.Select(f => f.ToString()), solved.Solutions.Select(f => f.ToString()));
    }

    [Fact]
    public void ProductWithAnExponential()
    {
        // e^x is never 0, so only x^2 = 0 remains
        var equation = Expression.Pow(X, 2) * Expression.Exp(X);
        Assert.Equal("[0]", "[" + string.Join(", ", new EquationSolver().Solve(equation - 0, X).Solutions) + "]");
        Assert.Equal("{0}", equation.EqualTo(0).Solve(X).Solution.ToString());
    }

    [Theory]
    [InlineData(1, "[0, ∞)", "x ≥ 0")]
    [InlineData(-1, "(-∞, 0]", "x ≤ 0")]
    public void RootOfTheSquare(int sign, string set, string bound)
    {
        // sqrt(x^2) = |x|, so sqrt(x^2) = x holds exactly for x ≥ 0 and sqrt(x^2) = -x for x ≤ 0
        var equation = Expression.Sqrt(Expression.Pow(X, 2)) - sign * X;
        var solved = new EquationSolver().Solve(equation, X);

        Assert.Equal(SolutionMethod.Identity, solved.Method);
        Assert.True(solved.IsExact);
        Assert.Equal(bound, Assert.Single(solved.Requirements).Condition.ToString());
        Assert.Equal(set, equation.EqualTo(0).Solve(X).Solution.ToString());
    }

    [Fact]
    public void CasesRespectWhereTheEquationIsDefined()
    {
        // |x|/x = 1 is fulfilled for x > 0 only, at 0 the quotient is not defined
        var quotient = Expression.Abs(X) / X - 1;
        Assert.Equal("(0, ∞)", quotient.EqualTo(0).Solve(X).Solution.ToString());
        Assert.Equal("x > 0", Assert.Single(new EquationSolver().Solve(quotient, X).Requirements).Condition.ToString());

        // |x| = x for x ≥ 0, without the zero of the denominator
        var hole = (Expression.Abs(X) - X) / (X - 2);
        Assert.Equal("[0, 2) ∪ (2, ∞)", hole.EqualTo(0).Solve(X).Solution.ToString());
        Assert.Equal(["x ≠ 2", "x ≥ 0"], new EquationSolver().Solve(hole, X).Requirements.Select(r => r.Condition.ToString()));
    }

    [Fact]
    public void OrOfTwoPeriodicEquationsListsBothFamilies()
    {
        var result = (Fn.Sin(X).EqualTo(0) | Fn.Cos(X).EqualTo(0)).Solve(X);

        // sin: 2kπ and π + 2kπ; cos: ±π/2 + 2kπ
        Assert.True(result.IsExact);
        Assert.Equal(4, result.Families.Length);
    }

    [Fact]
    public void OrOfPeriodicInequalitiesJoinsTheIntervals()
    {
        // sin > 0 on (0, π), cos > 0 on (-π/2, π/2): together (-π/2, π)
        var result = (Fn.Sin(X) > 0 | Fn.Cos(X) > 0).Solve(X);

        Assert.Equal("(-1/2 * pi + 2 * k * pi, pi + 2 * k * pi), k ∈ ℤ", result.Periodic!.ToString());
    }

    [Fact]
    public void AndOfAPeriodicEquationAndInequality()
    {
        // of the zeros kπ of the sine, the cosine is positive at the even ones
        var result = (Fn.Sin(X).EqualTo(0) & Fn.Cos(X) > 0).Solve(X);

        Assert.Equal("{2 * k * pi}, k ∈ ℤ", result.Periodic!.ToString());
    }

    [Fact]
    public void WithoutACommonPeriodTheConditionIsRefused()
    {
        // periods 2π and 2 have no common multiple
        var condition = Fn.Sin(X).EqualTo(0) | Fn.Sin(Expression.Pi * X) > 0;
        var error = Assert.Throws<NotSupportedException>(() => condition.Solve(X));

        Assert.Contains("Cannot solve", error.Message);
    }
}
