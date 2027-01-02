using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Tests;

public class OpenSolutionListTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static EquationSolver.SolutionResult Solve(Expression f) => new EquationSolver().Solve(f, X);

    // the residual with 40 digits is zero up to 20
    private static void AssertRoot(Expression f, Expression root)
        => Assert.True(Rational.Abs(f.Substitute("x", root).Evaluate(40)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 20)), $"{f} at {root}");

    // cot u = c: u = pi/2 - arctan(c) + k pi; sec u = 2: cos u = 1/2; csc u = 2: sin u = 1/2
    public static TheoryData<string, Expression, int> Reciprocals => new()
    {
        { "cot", Fn.Cot(X) - 1, 1 },
        { "cot of -x", Fn.Cot(-X) - 1, 1 },
        { "cot = 0", Fn.Cot(X), 1 },
        { "sec", Fn.Sec(X) - 2, 2 },
        { "csc", Fn.Csc(X) - 2, 2 },
        { "cot squared", Fn.Cot(X) * Fn.Cot(X) - 3, 2 },
        { "cot and tan", Fn.Cot(X) - Fn.Tan(X), 2 },
    };

    [Theory]
    [MemberData(nameof(Reciprocals))]
    public void ReciprocalWavesAreSolvedExactly(string name, Expression f, int families)
    {
        var result = Solve(f);

        Assert.True(result.IsExact, name);
        Assert.Equal(families, result.Solutions.Length);
        foreach (var solution in result.Solutions)
        {
            foreach (int k in new[] { -2, 0, 3 })
            {
                AssertRoot(f, solution.Substitute("k", Expression.Constant(k)));
            }
        }
    }

    [Fact]
    public void ReciprocalWavesTakeLetters()
    {
        var a = Expression.Variable("a");
        foreach (var f in new Expression[] { Fn.Cot(X) - a, Fn.Sec(X) - a, Fn.Csc(X) - a })
        {
            foreach (var solution in Solve(f).Solutions)
            {
                var three = Expression.Constant(3);
                AssertRoot(f.Substitute("a", three), solution.Substitute("a", three).Substitute("k", Expression.Constant(1)));
            }
        }
    }

    [Fact]
    public void AListWithoutRootsThatExistIsNotAProof()
    {
        // gamma(3) = 2, so there are solutions
        var result = Solve(Fn.Gamma(X) - 2);

        Assert.Empty(result.Solutions);
        Assert.False(result.HasNoSolution);
        Assert.False(result.IsComplete);
        Assert.StartsWith("[?]", result.ToString(), StringComparison.Ordinal);
        Assert.Contains("may be more", result.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void AProvenEmptyListStaysPlain()
    {
        // |sec x| >= 1, and e^x + x^2 > 0
        foreach (var f in new Expression[] { Fn.Sec(X), Fn.Exp(X) + (X * X) })
        {
            var result = Solve(f);

            Assert.True(result.HasNoSolution);
            Assert.StartsWith("[] (", result.ToString(), StringComparison.Ordinal);
        }
    }
}
