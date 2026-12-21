using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>The short function class <c>Fn</c> and the canonical natural-log name <c>ln</c> (legacy alias <c>log</c>).</summary>
public class FnAndLogNameTests
{
    private static readonly VariableExpression X = new("x");
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000L);

    [Fact]
    public void Fn_BuildsTheSameTreesAsExpression()
    {
        Assert.Equal(Expression.Sin(X), Fn.Sin(X));
        Assert.Equal(Expression.Cos(X), Fn.Cos(X));
        Assert.Equal(Expression.Exp(X), Fn.Exp(X));
        Assert.Equal(Expression.Sqrt(X), Fn.Sqrt(X));
        Assert.Equal(Expression.Abs(X), Fn.Abs(X));
        Assert.Equal(Expression.Pow(X, 3), Fn.Pow(X, 3));
        Assert.Equal(Expression.Pi, Fn.Pi);
        Assert.Equal(Expression.E, Fn.E);
        Assert.Equal(Expression.Log(X), Fn.Ln(X));
        Assert.Equal(Fn.Ln(X), Fn.Log(X));
    }

    [Fact]
    public void Fn_ConstantsEvaluate()
    {
        // e = 2.718281828459045235..., pi = 3.141592653589793238... (independent reference digits)
        Assert.True(Rational.Abs(Fn.E.Evaluate(20, []) - new Rational(System.Numerics.BigInteger.Parse("2718281828459045235"), System.Numerics.BigInteger.Pow(10, 18))) < Tol);
        Assert.True(Rational.Abs(Fn.Pi.Evaluate(20, []) - new Rational(System.Numerics.BigInteger.Parse("3141592653589793238"), System.Numerics.BigInteger.Pow(10, 18))) < Tol);
    }

    [Fact]
    public void Fn_ExactValues()
    {
        var none = new Dictionary<string, Rational>();
        Assert.Equal(new Rational(3), Fn.Floor(new Rational(7, 2)).Evaluate(none));
        Assert.Equal(new Rational(4), Fn.Ceiling(new Rational(7, 2)).Evaluate(none));
        Assert.Equal(Rational.NegativeOne, Fn.Sign(-5).Evaluate(none));
        Assert.Equal(new Rational(5), Fn.Abs(-5).Evaluate(none));
        Assert.Equal(Rational.Zero, Fn.Asin(0).Simplify().Evaluate(none));
        Assert.Equal(Rational.Zero, Fn.Sinh(0).Simplify().Evaluate(none));
        Assert.Equal(Rational.One, Fn.Cosh(0).Simplify().Evaluate(none));
        // log_2 8 = 3 (ln 8 / ln 2 to 30 digits)
        Assert.True(Rational.Abs(Fn.Log(8, 2).Evaluate(30, []) - 3) < Tol);
    }

    [Fact]
    public void LogAndLn_AreTheSameFunction()
    {
        var legacy = new FunctionExpression("log", X);
        var canonical = Fn.Ln(X);
        Assert.Equal("ln", ((FunctionExpression)canonical).FunctionName);
        Assert.Equal(canonical, legacy.Simplify());

        Assert.Equal(canonical.Evaluate(25, [X.Is(2)]), legacy.Evaluate(25, [X.Is(2)]));
        Assert.Equal(canonical.ToLatex(), legacy.ToLatex());
        Assert.Equal(Rational.Zero, new FunctionExpression("log", 1).Simplify().Evaluate(new Dictionary<string, Rational>()));
    }

    [Fact]
    public void LogAndLn_DifferentiateToOneOverX()
    {
        // d/dx ln x = 1/x for both names (the legacy name used to differentiate as log10)
        var at4 = new Dictionary<string, Rational> { ["x"] = 4 };
        Assert.Equal(new Rational(1, 4), Fn.Ln(X).Differentiate(X).Evaluate(at4));
        Assert.Equal(new Rational(1, 4), new FunctionExpression("log", X).Differentiate(X).Evaluate(at4));
        // chain rule: d/dx ln(x^2) = 2x / x^2 = 8/16 = 1/2 at x = 4
        Assert.Equal(new Rational(1, 2), Fn.Ln(X * X).Differentiate(X).Evaluate(at4));
    }
}
