using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>Conditions of the equation as written stay, although simplifying removes the part that asks for them.</summary>
public class DefinitionOfEquationTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    // (x+3)(x-1) has the roots 1 and -3; only 1 is in the domain of the added terms
    private static readonly Expression P = (X + 3) * (X - 1);

    public static TheoryData<string> Terms => ["ln", "log2", "sqrt", "asin", "zero times ln"];

    [Theory]
    [MemberData(nameof(Terms))]
    public void RootsOutsideTheDomainOfACancelledTermAreDropped(string term)
    {
        var added = term switch
        {
            "ln" => Fn.Ln(X) - Fn.Ln(X),
            "log2" => Fn.Log2(X) - Fn.Log2(X),
            "sqrt" => Fn.Sqrt(X) - Fn.Sqrt(X),
            "asin" => Fn.Asin(X) - Fn.Asin(X),
            _ => 0 * Fn.Ln(X),
        };
        var result = new EquationSolver().Solve(P + added, X);
        Assert.Equal(Expression.Constant(1), Assert.Single(result.Solutions));
        Assert.Equal(Expression.Constant(-3), Assert.Single(result.Discarded).Solution);
    }

    // x/x - 1 = 0 holds for every x except 0; ln x - ln x = 0 for every x > 0
    [Fact]
    public void IdentitiesListTheConditionsOfCancelledParts()
    {
        var quotient = new EquationSolver().Solve(X / X - 1, X);
        var logarithm = new EquationSolver().Solve(Fn.Ln(X) - Fn.Ln(X), X);
        Assert.Equal(SolutionMethod.Identity, quotient.Method);
        Assert.False(Assert.Single(quotient.Requirements).Condition.Holds(X.Is(0)));
        Assert.Equal("(0, ∞)", Assert.Single(logarithm.Requirements).Condition.ToIntervals(X)!.ToString());
    }

    // (x+3)(x-1) < 0 on (-3, 1), and the logarithm needs x > 0
    [Fact]
    public void InequalitiesKeepTheDomain()
        => Assert.Equal("(0, 1)", InequalitySolver.Solve(P + Fn.Ln(X) - Fn.Ln(X), InequalityKind.Less, 0, X).Solution.ToString());

    [Fact]
    public void SystemsKeepTheDomain()
    {
        var y = Expression.Variable("y");
        var result = new EquationSolver().SolveSystem([P + Fn.Ln(X) - Fn.Ln(X), y - X], VariableList.Of(X, y));
        Assert.All(result.Solutions, s => Assert.Equal(Expression.Constant(1), s.Simplify()));
        Assert.Equal(2, result.Solutions.Length);
    }
}

/// <summary>An empty list of solutions is never a claim that there is none, unless it is proved.</summary>
public class LogarithmPlusLinearTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    // ln x + x = 3 means x e^x = e^3, so x = W(e^3) = 2.2079400315...
    [Fact]
    public void LogarithmPlusLinearTermIsSolvedByLambertW()
    {
        var root = Assert.Single(new EquationSolver().Solve(Fn.Ln(X) + X - 3, X).Solutions);
        Assert.Equal(2.2079400315693230, root.Evaluate(30).ToDouble(), 1e-14);
    }

    // x - ln x = 3 has one root below 1 and one above
    [Fact]
    public void BothBranchesAreFound()
    {
        var result = new EquationSolver().Solve(Fn.Ln(X) - X + 3, X);
        Assert.Equal(2, result.Solutions.Length);
        Assert.All(result.Solutions, r => Assert.Equal(0, Math.Log(r.Evaluate(30).ToDouble()) - r.Evaluate(30).ToDouble() + 3, 1e-12));
    }

    [Fact]
    public void RootsWithoutClosedFormAreIsolatedNotDenied()
    {
        var f = Fn.Ln(X) + Fn.Sin(X) + X * X - 3;
        var exact = new EquationSolver().Solve(f, X);
        Assert.Equal(SolutionMethod.RootsIsolated, exact.Method);
        Assert.False(exact.IsExact);
        Assert.False(exact.IsComplete);
        var values = new EquationSolver().Solve(f, X, EquationSolver.SolutionGoal.NumericalSolution);
        Assert.Equal(1.3230860532, Assert.Single(values.Solutions).Evaluate(30).ToDouble(), 1e-9);
    }
}

/// <summary>Polynomials in one logarithm with a base have exact roots $b^{t_i}$.</summary>
public class PolynomialInBaseLogarithmTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static Rational[] Roots(Expression f)
    {
        var result = new EquationSolver().Solve(f, X);
        Assert.True(result.IsExact);
        return [.. result.Solutions.Select(r => Assert.IsType<ConstantExpression>(r).Value).OrderBy(v => v)];
    }

    // log2 x = ±2; (t-1)(t-2) = 0 for t = log2 x; log10 x = ±1; t^3 = 8 has the one real root 2 for t = log3 x
    [Fact]
    public void RootsArePowersOfTheBase()
    {
        var l = Fn.Log2(X);
        Assert.Equal([new Rational(1, 4), 4], Roots(l * l - 4));
        Assert.Equal([2, 4], Roots(l * l - 3 * l + 2));
        Assert.Equal([new Rational(1, 10), 10], Roots(Fn.Log10(X) * Fn.Log10(X) - 1));
        Assert.Equal([9], Roots(Expression.Pow(Fn.Log(X, 3), 3) - 8));
    }
}

/// <summary>Logarithms of quotients in inequalities and systems.</summary>
public class LogarithmIsolationTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    // (1-x)/x > 1 means x < 1/2, and (1-x)/x > 0 means 0 < x < 1; log2((1-x)/x) < 1 means (1-x)/x < 2, x > 1/3
    [Fact]
    public void InequalitiesCompareTheArguments()
    {
        var q = (1 - X) / X;
        string Solve(Expression f, InequalityKind kind) => InequalitySolver.Solve(f, kind, 0, X).Solution.ToString();
        Assert.Equal("(0, 1/2)", Solve(Fn.Ln(q), InequalityKind.Greater));
        Assert.Equal("[1/2, 1)", Solve(Fn.Ln(q), InequalityKind.LessOrEqual));
        Assert.Equal("(0, 1/2)", Solve(Fn.Log2(q), InequalityKind.Greater));
        Assert.Equal("(1/3, 1)", Solve(Fn.Log(q, 2) - 1, InequalityKind.Less));
        Assert.Equal("(0, 1/100)", Solve(Fn.Log10(1 / X) - 2, InequalityKind.Greater));
    }

    // x = y + 2 and x y = 8 give y = 2 (y = -4 is outside the domain); ln x + ln y = 3 gives y = sqrt(1 + e^3) - 1
    [Fact]
    public void SystemsIsolateTheEquationThatAllowsIt()
    {
        var y = Expression.Variable("y");
        double[] Solve(Expression first)
        {
            var result = new EquationSolver().SolveSystem([first, X - y - 2], VariableList.Of(X, y));
            return [.. result.Solutions.Select(v => v.Evaluate(30).ToDouble())];
        }

        Assert.Equal([4.0, 2.0], Solve(Fn.Log2(X) + Fn.Log2(y) - 3));
        double root = Math.Sqrt(1 + Math.Exp(3)) - 1;
        var natural = Solve(Fn.Ln(X) + Fn.Ln(y) - 3);
        Assert.Equal(root + 2, natural[0], 1e-12);
        Assert.Equal(root, natural[1], 1e-12);
    }

    // x^2 + y^2 = 25 and x - y = 1: y^2 + y - 12 = 0, so (4, 3) is a solution; the values come out as plain numbers
    [Fact]
    public void SystemsSolvedBySubstitutionGiveSimplifiedValues()
    {
        var y = Expression.Variable("y");
        var result = new EquationSolver().SolveSystem([X * X + y * y - 25, X - y - 1], VariableList.Of(X, y));
        Assert.Equal(Expression.Constant(4), result.Solutions[0]);
        Assert.Equal(Expression.Constant(3), result.Solutions[1]);
    }
}
