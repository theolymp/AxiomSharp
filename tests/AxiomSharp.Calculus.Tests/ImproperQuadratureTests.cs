using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Arbitrary-precision double-exponential quadrature, checked against values from independent closed forms.</summary>
public class ImproperQuadratureTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly Rational Pi = RationalMath.Pi(60);
    private static readonly Rational Half = new(1, 2);

    private static void Agrees(Rational expected, Rational actual, int places = 35)
        => Assert.True(Rational.Abs(expected - actual) < new Rational(1, BigInteger.Pow(10, places)),
            $"expected {expected.ToDouble()}, got {actual.ToDouble()}, difference {(expected - actual).ToDouble()}");

    private static Rational Integral(Expression f, Rational? a, Rational? b, int digits = 40)
        => ImproperIntegrals.Quadrature(f, X, a, b, digits);

    [Fact]
    public void Gaussian_over_the_whole_line_is_root_pi()
        => Agrees(RationalMath.Sqrt(Pi, 50), Integral(Expression.Exp(-X * X), null, null));

    [Fact]
    public void Arctangent_integrals()
    {
        // arctan has the limits -pi/2 and pi/2
        Agrees(Pi, Integral(1 / (1 + X * X), null, null));
        Agrees(Pi / 2, Integral(1 / (1 + X * X), 0, null));
        Agrees(Pi / 4, Integral(1 / (1 + X * X), null, -1));
        Agrees(Pi / 4, Integral(1 / (1 + X * X), 0, 1));
    }

    [Fact]
    public void Beta_and_Gamma_integrals_with_endpoint_singularities()
    {
        // B(1/2, 1/2) = pi; B(1/2, 3/2) = pi/2 (Gamma(1/2) Gamma(3/2) / Gamma(2))
        Agrees(Pi, Integral(1 / Expression.Sqrt(X * (1 - X)), 0, 1));
        Agrees(Pi / 2, Integral(Expression.Sqrt((1 - X) / X), 0, 1));
        // Gamma(1/2) = sqrt(pi), Gamma(3/2) = sqrt(pi)/2
        Agrees(RationalMath.Sqrt(Pi, 50), Integral(Expression.Exp(-X) / Expression.Sqrt(X), 0, null));
        Agrees(RationalMath.Sqrt(Pi, 50) / 2, Integral(Expression.Exp(-X) * Expression.Sqrt(X), 0, null));
        // integral of ln x over (0, 1) is x ln x - x, hence -1
        Agrees(-1, Integral(Expression.Ln(X), 0, 1));
        // x^(-9/10) has the antiderivative 10 x^(1/10)
        Agrees(10, Integral(Expression.Pow(X, Expression.Constant(new Rational(-9, 10))), 0, 1, 30), 27);
    }

    [Fact]
    public void Interior_singularities_are_split_and_odd_integrals_vanish()
    {
        // 2 * 2 sqrt(1) from both sides of 0
        Agrees(4, Integral(1 / Expression.Sqrt(Expression.Abs(X)), -1, 1, 30), 27);
        Assert.Equal(Rational.Zero, Integral(X * Expression.Exp(-X * X), null, null, 30));
    }

    [Fact]
    public void Tiny_results_keep_their_digits()
    {
        // e^(-x-100) integrates to e^(-100), about 3.7e-44
        var expected = RationalMath.Exp(-100, 100);
        var actual = Integral(Expression.Exp(-X - 100), 0, null, 30);
        Assert.True(Rational.Abs(actual / expected - 1) < new Rational(1, BigInteger.Pow(10, 28)));
    }

    [Theory]
    [InlineData("reciprocal at 0")]
    [InlineData("reciprocal at infinity")]
    [InlineData("constant")]
    [InlineData("growth")]
    [InlineData("pole inside")]
    [InlineData("Dirichlet")]
    [InlineData("oscillation")]
    public void Divergent_and_oscillating_integrals_are_refused(string name)
    {
        var (f, a, b) = name switch
        {
            "reciprocal at 0" => (1 / X, (Rational?)0, (Rational?)1),
            "reciprocal at infinity" => (1 / X, 1, null),
            "constant" => (Expression.Constant(Rational.One), 0, null),
            "growth" => (Expression.Exp(X), 0, null),
            "pole inside" => (1 / X, -1, 1),
            "Dirichlet" => (Expression.Sin(X) / X, 1, null),
            _ => (Expression.Sin(X) / (1 + X * X), 0, null),
        };
        Assert.Throws<ArithmeticException>(() => Integral(f, a, b, 20));
    }

    [Fact]
    public void Evaluate_with_digits_computes_a_value_without_closed_form()
    {
        // ln x / (x - 1) = sum of -ln x * x^n over (0, 1), and each term integrates to 1/(n+1)^2: pi^2/6
        var result = ImproperIntegrals.Evaluate(Expression.Ln(X) / (X - 1), X, 0, 1, 35);
        Assert.True(result.Converges, result.Convergence + ": " + result.Reason);
        Assert.False(result.IsExact);
        Agrees(Pi * Pi / 6, result.Value!.Value, 33);
    }

    [Fact]
    public void Evaluate_with_digits_evaluates_the_exact_value_and_keeps_divergence()
    {
        var exact = ImproperIntegrals.Evaluate(1 / (1 + X * X), X, 0, null, 45);
        Assert.True(exact.IsExact);
        Agrees(Pi / 2, exact.Value!.Value, 44);
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(1 / X, X, 1, null, 30).Convergence);
    }
}
