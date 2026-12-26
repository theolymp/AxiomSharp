#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Periodic families with a parameter on the right-hand side. The requirements say for which values of the parameter and
/// of $k$ the members are real roots; they are checked with numbers for both, and every allowed member is substituted
/// into the original equation.
/// </summary>
public class ParameterFamilyTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression A = Expression.Variable("a");
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    private static EvaluationContext At(Rational a, int k)
        => EvaluationContext.Empty.WithDigits(40).With("a", a).With("k", new Rational(k));

    // the number of requirements that fail for these values
    private static int Failing(EquationSolver.SolutionResult result, Rational a, int k)
        => result.Requirements.Count(r => !Holds(r, a, k));

    // a condition that cannot be evaluated, such as arcsin 2 >= 0, does not hold
    private static bool Holds(Requirement requirement, Rational a, int k)
    {
        try { return requirement.Condition.Holds(At(a, k)); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException) { return false; }
    }

    private static void CheckMembers(Expression f, EquationSolver.SolutionResult result, Rational a, int fromK)
    {
        for (int k = fromK; k <= fromK + 3; k++)
        {
            Assert.Equal(0, Failing(result, a, k));
            foreach (var s in result.Solutions)
            {
                var x = s.Evaluate(At(a, k));
                Assert.True(Rational.Abs(f.Evaluate(At(a, k).With("x", x))) < Tol, $"{s} (a = {a}, k = {k})");
            }
        }
    }

    [Fact]
    public void SineOfASquare()
    {
        // x^2 = arcsin a + 2k pi or pi - arcsin a + 2k pi must be >= 0, and |a| <= 1
        var f = Fn.Sin(X * X) - A;
        var result = new EquationSolver().Solve(f, "x");
        Assert.Equal(4, result.Solutions.Length);
        CheckMembers(f, result, new Rational(1, 2), 0);
        CheckMembers(f, result, new Rational(-1, 2), 1);

        // a = -1/2, k = 0: arcsin a = -pi/6 < 0 fails, pi - arcsin a = 7 pi/6 holds
        Assert.Equal(1, Failing(result, new Rational(-1, 2), 0));
        Assert.True(Failing(result, new Rational(2), 1) > 0);
    }

    [Fact]
    public void SineOfARoot()
    {
        // sqrt x = arcsin a + 2k pi needs a value >= 0: squaring a negative value would give a wrong root
        var f = Fn.Sin(Fn.Sqrt(X)) - A;
        var result = new EquationSolver().Solve(f, "x");
        CheckMembers(f, result, new Rational(-1, 2), 1);
        Assert.True(Failing(result, new Rational(-1, 2), 0) > 0);
    }

    [Fact]
    public void SineOfAnExponential()
    {
        // e^x = arcsin a + 2k pi needs a value > 0
        var f = Fn.Sin(Fn.Exp(X)) - A;
        var result = new EquationSolver().Solve(f, "x");
        CheckMembers(f, result, new Rational(1, 2), 0);
        Assert.True(Failing(result, new Rational(-1, 2), 0) > 0);
        Assert.True(Failing(result, Rational.Zero, 0) > 0);        // e^x = 0 has no root
    }

    [Fact]
    public void LinearArgumentNeedsOnlyTheRangeOfTheParameter()
    {
        // cos x = a has real roots exactly for |a| <= 1
        var result = new EquationSolver().Solve(Fn.Cos(X) - A, "x");
        Assert.Equal(0, Failing(result, new Rational(1, 2), -3));
        Assert.True(Failing(result, new Rational(3, 2), 0) > 0);
        Assert.True(Failing(result, new Rational(-3, 2), 0) > 0);
    }
}
