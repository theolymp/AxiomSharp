using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Tests;

// The index of a periodic family must not be a letter of the problem: every solution is checked by putting numbers in the
// letters and several integers in the index.
public class PeriodIndexNameTests
{
    private static readonly Rational Tolerance = new(1, System.Numerics.BigInteger.Pow(10, 20));

    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");

    // f(x) = 0 at every member: letters take a few values, the index runs from -3 to 3
    private static void AssertRoots(Expression f, VariableExpression unknown, IEnumerable<Expression> roots, IReadOnlyList<VariableExpression> parameters)
    {
        var index = Assert.Single(parameters);
        Assert.DoesNotContain(index.Name, f.GetVariables());
        foreach (var root in roots)
        {
            foreach (var value in new[] { new Rational(2, 7), new Rational(3), new Rational(-5, 3) })
            {
                var letters = f.GetVariables().Union(root.GetVariables()).Where(v => v != unknown.Name && v != index.Name).Order().ToList();
                for (int j = -3; j <= 3; j++)
                {
                    var (member, equation) = (root.Substitute(index.Name, Expression.Constant(new Rational(j))), f);
                    for (int i = 0; i < letters.Count; i++)
                    {
                        var number = Expression.Constant(value + i);
                        (member, equation) = (member.Substitute(letters[i], number), equation.Substitute(letters[i], number));
                    }

                    var at = equation.Substitute(unknown.Name, member).Evaluate(40);
                    Assert.True(Rational.Abs(at) < Tolerance, $"{f} at {root}, {index} = {j}: {at}");
                }
            }
        }
    }

    private static void Check(Expression f, VariableExpression unknown, string index)
    {
        var result = new EquationSolver().Solve(f, unknown);
        Assert.NotEmpty(result.Solutions);
        Assert.Equal(index, Assert.Single(result.Parameters).Name);
        AssertRoots(f, unknown, result.Solutions, result.Parameters);
    }

    [Fact]
    public void TheIndexIsAFreeLetter()
    {
        Check(Fn.Sin(X), X, "k");
        Check(Fn.Sin(X - K), X, "n");
        Check(Fn.Tan(X) - K, X, "n");
        Check(Fn.Sin(X - K - N), X, "m");
        // the unknown itself may be called k
        Check(Fn.Sin(K), K, "n");
    }

    [Fact]
    public void AFrequencyCalledKIsDividedByAndListed()
    {
        var f = Fn.Cos(K * X) - new Rational(1, 2);
        Check(f, X, "n");
        var requirement = Assert.Single(new EquationSolver().Solve(f, X).Requirements);
        Assert.Equal("k ≠ 0", requirement.Condition.ToString());
    }

    [Fact]
    public void ConditionsAndUnionsNameTheIndexOnly()
    {
        var result = (Fn.Sin(X - K).EqualTo(0) | X.EqualTo(K)).Solve(X);
        Assert.Equal("n", Assert.Single(result.Parameters).Name);
        Assert.EndsWith(" : n ∈ ℤ}", result.ToString());

        var two = (Fn.Sin(X - K - N).EqualTo(0) | Fn.Cos(X - Expression.Variable("m")).EqualTo(0)).Solve(X);
        Assert.Equal("j", Assert.Single(two.Parameters).Name);
    }

    [Fact]
    public void PeriodicInequalitiesNameTheIndex()
    {
        var result = (Fn.Sin(K) > 0).Solve(K);
        Assert.Equal("(2 * n * pi, pi + 2 * n * pi), n ∈ ℤ", result.ToString());
        Assert.Equal("n", result.Periodic!.Index.Name);
        Assert.Equal("n", Assert.Single(result.Parameters).Name);
        Assert.True(result.Contains(1));
        Assert.False(result.Contains(4));
        // a letter inside the function is decided by cases, not guessed
        Assert.Equal(3, (Fn.Sin(K * X) > 0).Solve(X).Parametric!.Cases.Length);
    }

    [Fact]
    public void ProblemsUseTheSameName()
    {
        var solution = Solver.Solve(Fn.Sin(X - K), X);
        Assert.NotEmpty(solution.Points);
        Assert.All(solution.Points, p => Assert.Equal("n", Assert.Single(p.Parameters).Name));
        AssertRoots(Fn.Sin(X - K), X, solution.Points.Select(p => p.Values.Single()), solution.Points[0].Parameters);
    }

    [Theory]
    // sin u = 0 at u = n pi, printed as two turns of 2 pi; u = x + k moves both by -k
    [InlineData(1, "-k + 2 * n * pi")]
    // u = x - k moves them by +k
    [InlineData(-1, "k + 2 * n * pi")]
    public void FamiliesWithLettersArePlainSums(int sign, string expected)
    {
        var solution = Solver.Solve(Fn.Sin(X + sign * K), X);
        var values = solution.Points.Select(p => p.Values.Single().ToString()).ToArray();
        Assert.Contains(expected, values);
        Assert.All(values, v => Assert.DoesNotContain("(", v));
        AssertRoots(Fn.Sin(X + sign * K), X, solution.Points.Select(p => p.Values.Single()), solution.Points[0].Parameters);
    }
}
