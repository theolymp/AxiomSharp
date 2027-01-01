using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core;

public class LogarithmEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 40));

    private static Expression Ln(Expression u) => Expression.Log(u);

    private static Expression Log2(Expression u) => Expression.Log(u, 2);

    private static Expression C(int n) => Expression.Constant(new Rational(n));

    // the roots must have the expected values and satisfy the equation to 40 digits
    private static void Solves(Expression f, params Rational[] expected)
    {
        var result = f.Solve(X);
        Assert.True(result.IsExact);
        var values = result.Solutions.Select(s => s.Evaluate(60)).OrderBy(v => v).ToList();
        Assert.Equal(expected.Length, values.Count);
        foreach (var (want, got) in expected.OrderBy(v => v).Zip(values))
        {
            Assert.True(Rational.Abs(want - got) < Tolerance, $"{got} instead of {want}");
        }

        foreach (var root in result.Solutions)
        {
            Assert.True(Rational.Abs(f.Substitute("x", root).Evaluate(60)) < Tolerance, $"{root} does not solve {f}");
        }
    }

    [Fact]
    public void LogarithmsWithABase()
    {
        var half = new Rational(1, 2);
        Solves(Log2((1 - X) / X), half);                                   // (1 - x)/x = 1
        Solves((1 - Expression.Exp(C(1))) * Log2((1 - X) / X), half);      // the factor is not zero
        Solves(2 * Log2((1 - X) / X), half);                               // (1 - x)^2 = x^2
        Solves(Log2(1 - X) - Log2(X), half);
        Solves(Log2(X * X) - 4, 4, -4);                                    // x^2 = 2^4
        Solves(Expression.Log(X, 3) + Expression.Log(X, 9) - 3, 9);        // (1 + 1/2) log3 x = 3
        Solves(Log2(X) + Log2(X - 2) - 3, 4);                              // x (x - 2) = 8, x = -2 is extraneous
    }

    [Fact]
    public void SumsOfLogarithmsAndExtraneousRoots()
    {
        Solves(Ln(X) + Ln(X - 3) - Ln(C(4)), 4);                           // x (x - 3) = 4, x = -1 is rejected
        Solves(2 * Ln(X) - Ln(X + 2), 2);                                  // x^2 = x + 2, x = -1 is rejected
        var result = (Ln(X) + Ln(X - 3) - Ln(C(4))).Solve(X);
        Assert.Contains(result.TransformationSteps, s => s.StartsWith("Discard x = -1", StringComparison.Ordinal));

        // (x + 1)/(x - 1) = e^2
        var root = Assert.Single((Ln(X + 1) - Ln(X - 1) - 2).Solve(X).Solutions);
        Assert.True(Rational.Abs((Ln(root + 1) - Ln(root - 1) - 2).Evaluate(60)) < Tolerance);

        // 2 x^2 = e^-200: a root of size e^-100 is still proved positive
        var tiny = Assert.Single((Ln(X) + Ln(2 * X) + 200).Solve(X).Solutions);
        Assert.True(tiny.Evaluate(100) > Rational.Zero);
    }

    [Fact]
    public void DerivativeOfTheBinaryEntropyVanishesAtOneHalf()
    {
        // the derivative with its uncancelled quotients x/x and (1 - x)/(1 - x)
        var derivative = -(Log2(X) + X * ((1 / X) / Ln(C(2))) - Log2(1 - X) - (1 - X) * ((1 / (1 - X)) / Ln(C(2))));
        Solves(derivative, new Rational(1, 2));
    }

    [Fact]
    public void NoSolution()
    {
        Assert.Empty((Ln(X) - Ln(X + 1)).Solve(X).Solutions);
        var negative = (Ln(X) - Ln(C(-2))).Solve(X);
        Assert.Empty(negative.Solutions);
        Assert.True(negative.IsExact);
        Assert.Contains(negative.TransformationSteps, s => s.Contains("not real", StringComparison.Ordinal));
        Assert.Empty((Log2(X) + Log2(-X)).Solve(X).Solutions);             // x and -x are never both positive
    }

    [Fact]
    public void AnIdentityNamesItsDomain()
    {
        var result = (Ln(X * X) - 2 * Ln(X)).Solve(X);
        Assert.Equal(SolutionMethod.Identity, result.Method);
        Assert.Empty(result.Solutions);
        Assert.Contains(result.Requirements, q => q.Condition.ToString()!.Contains('>', StringComparison.Ordinal));
        Assert.Contains(result.TransformationSteps, s => s.Contains("every x with", StringComparison.Ordinal));
    }

    [Fact]
    public void SumsOfLogarithmsOfNumbersAreDecidedExactly()
    {
        Assert.True((Ln(C(6)) - Ln(C(2)) - Ln(C(3))).Simplify().IsZero);
        Assert.True((2 * Ln(C(2)) - Ln(C(4))).Simplify().IsZero);
        Assert.True(((Ln(C(6)) - Ln(C(2))) / Ln(C(2)) - Ln(C(3)) / Ln(C(2))).Simplify().IsZero);
        Assert.True((Ln(Expression.Constant(new Rational(3, 4))) + Ln(C(4)) - Ln(C(3))).Simplify().IsZero);
        Assert.True((Ln(C(9)) / Ln(C(4)) - Ln(C(3)) / Ln(C(2))).Simplify().IsZero);
        Assert.Equal(Ln(C(3)).Simplify(), (Ln(C(8)) + Ln(C(3)) - 3 * Ln(C(2))).Simplify());

        // nothing is rewritten where it would not get shorter
        Assert.Equal(Ln(C(6)), Ln(C(6)).Simplify());
        Assert.Equal(Ln(C(12)) - Ln(C(2)), (Ln(C(12)) - Ln(C(2))).Simplify());
    }

    [Fact]
    public void RationalValuesOfLogarithmsWithABase()
    {
        static Expression Log(int n, Rational b) => Expression.Log(C(n), Expression.Constant(b));
        static void Is(Rational expected, Expression e) => Assert.Equal(Expression.Constant(expected), e.Simplify());

        Is(3, Log(8, 2));
        Is(2, Log(12, 2) - Log(3, 2));
        Is(0, Log(12, 2) - Log(3, 2) - 2);
        Is(0, Log(8, 4) - Expression.Constant(new Rational(3, 2)));
        Is(2, Log(4, 6) + Log(9, 6));
        Is(0, Log(4, 6) + Log(9, 6) - 2);
        Is(-3, Log(8, new Rational(1, 2)));
        Is(2, Expression.Log(Expression.Constant(new Rational(9, 4)), Expression.Constant(new Rational(3, 2))));
        Is(6, 2 * Log(8, 2));

        // not rational and not shorter: as written
        Assert.Equal(Ln(C(6)) / Ln(C(2)), Log(6, 2).Simplify());
    }

    [Fact]
    public void HugeNumbersOffByOneAreNotARationalValue()
    {
        var n = BigInteger.Pow(10, 30);
        static Expression L(BigInteger k) => Log2(Expression.Constant(new Rational(k)));

        Assert.True((L(4 * n) - L(n) - 2).Simplify().IsZero);
        Assert.False((L(4 * n + 1) - L(n) - 2).Simplify().IsZero);
        Assert.False((L(4 * n) - L(n + 1) - 2).Simplify().IsZero);
    }

    [Fact]
    public void NumbersThatDifferInTheThirtiethDigitAreNotEqual()
    {
        var n = BigInteger.Pow(10, 30) + 1;
        var a = Ln(Expression.Constant(new Rational(n)));
        var b = Ln(Expression.Constant(new Rational(n + 1)));
        var doubled = Ln(Expression.Constant(new Rational(2 * n)));
        Assert.False((a - b).Simplify().IsZero);
        Assert.False((doubled - Ln(C(2)) - b).Simplify().IsZero);
        Assert.True((doubled - Ln(C(2)) - a).Simplify().IsZero);           // no factorisation of n is needed
    }
}
