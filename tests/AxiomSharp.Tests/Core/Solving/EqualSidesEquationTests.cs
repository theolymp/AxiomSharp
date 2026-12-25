#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Exponentials or logarithms on both sides: a^F = b^G and ln f = ln g.</summary>
public class EqualSidesEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    private static Expression Power(int a, Expression x) => Expression.Pow(a, x);

    private static Rational Ln(int x) => RationalMath.Ln(x, 40);

    private static void Check(Expression f, params Rational[] expected)
    {
        var result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact);
        Assert.Equal(expected.Length, result.Solutions.Length);
        var values = result.Solutions.Select(s => s.Evaluate(Ctx)).Order().ToList();
        foreach (var (value, want) in values.Zip(expected.Order()))
        {
            Assert.True(Rational.Abs(value - want) < Tol, $"{f}: {value.ToDouble()} instead of {want.ToDouble()}");
            Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", value))) < Tol, $"{value.ToDouble()} does not solve {f} = 0");
        }
    }

    [Fact]
    public void EqualBases()
    {
        // 2^(2x) = 2^(3x+3) => x = -3, a rational number
        var result = new EquationSolver().Solve(Power(4, X) - Power(8, X + 1), "x");
        Assert.Equal(new Rational(-3), Assert.IsType<ConstantExpression>(Assert.Single(result.Solutions)).Value);

        // x^2 = x + 2 => x in {-1, 2}
        Check(Fn.Exp(X * X) - Fn.Exp(X + 2), -Rational.One, 2);

        // 2^x = 2^(x+1) has no solution
        Assert.Empty(new EquationSolver().Solve(Power(2, X) - Power(2, X + 1), "x").Solutions);
    }

    [Fact]
    public void DifferentBasesThroughLogarithms()
    {
        // x ln 2 = (x - 1) ln 3 => x = ln 3 / (ln 3 - ln 2)
        Check(Power(2, X) - Power(3, X - 1), Ln(3) / (Ln(3) - Ln(2)));

        // ln 3 + x ln 2 = x ln 5 => x = ln 3 / (ln 5 - ln 2)
        Check(3 * Power(2, X) - Power(5, X), Ln(3) / (Ln(5) - Ln(2)));

        // x ln 2 = x + 1 => x = 1 / (ln 2 - 1)
        Check(Power(2, X) - Fn.Exp(X + 1), 1 / (Ln(2) - 1));

        // x^2 ln 2 = x ln 3 => x in {0, ln 3 / ln 2}
        Check(Power(2, X * X) - Power(3, X), Rational.Zero, Ln(3) / Ln(2));

        // x^2 ln 2 - x ln 3 + ln 2 = 0 has the discriminant ln^2 3 - 4 ln^2 2 < 0
        Assert.Empty(new EquationSolver().Solve(Power(2, X * X + 1) - Power(3, X), "x").Solutions);

        // equal bases with a factor: x^2 - x + ln 3 / ln 2 = 0 has the discriminant 1 - 4 ln 3 / ln 2 < 0
        Assert.Empty(new EquationSolver().Solve(3 * Power(2, X * X) - Power(2, X), "x").Solutions);

        // a sum of exponentials is positive
        Assert.Empty(new EquationSolver().Solve(Fn.Exp(X) + Power(2, X), "x").Solutions);
    }

    [Fact]
    public void EqualLogarithmsKeepTheDomain()
    {
        // x^2 - 2 = x => x in {2, -1}; at -1 the argument x^2 - 2 = -1 is negative
        Check(Fn.Ln(X * X - 2) - Fn.Ln(X), 2);

        // x - 3 = 1 - x => x = 2, where x - 3 < 0
        var none = new EquationSolver().Solve(Fn.Ln(X - 3) - Fn.Ln(1 - X), "x");
        Assert.True(none.IsExact);
        Assert.Empty(none.Solutions);
    }
}
