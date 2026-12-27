using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis.Tests;

public class MinimaxProofTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    // the bound must not be below the error at any point, which double arithmetic shows up to its own rounding
    private static void AssertAbove(Rational? bound, Func<double, double> error, double a, double b, double expected)
    {
        Assert.NotNull(bound);
        double proved = bound.Value.ToDouble();
        double sampled = Enumerable.Range(0, 2001).Max(i => Math.Abs(error(a + (b - a) * i / 2000)));
        Assert.True(proved >= sampled - 1e-14, $"{proved} < {sampled}");
        Assert.InRange(proved, expected * 0.999, expected * 1.002);
    }

    private static double Value(Polynomial<Rational> p, double x) =>
        Enumerable.Range(0, p.Degree + 1).Sum(k => p[k].ToDouble() * Math.Pow(x, k));

    [Fact]
    public void The_line_for_a_square_has_the_error_one_eighth()
    {
        // x^2 - (x - 1/8) = (x - 1/2)^2 - 1/8 takes the values 1/8, -1/8, 1/8 on [0, 1], so no line is better
        var result = Interpolation.MinimaxPolynomial(X * X, X, 0, 1, degree: 1);

        var bound = result.ProveError();

        Assert.True(bound >= new Rational(1, 8) - Rational.Pow(10, -10));
        AssertAbove(bound, x => x * x - Value(result.Polynomial, x), 0, 1, 0.125);
    }

    [Fact]
    public void The_line_for_the_exponential()
    {
        // the slope is e - 1, the inner extremum is at ln(e - 1), and equal heights give E = (2 - e + (e - 1) ln(e - 1)) / 2
        var result = Interpolation.MinimaxPolynomial(Expression.Exp(X), X, 0, 1, degree: 1);

        AssertAbove(result.ProveError(), x => Math.Exp(x) - Value(result.Polynomial, x), 0, 1,
            (2 - Math.E + (Math.E - 1) * Math.Log(Math.E - 1)) / 2);
    }

    [Fact]
    public void A_quintic_for_the_exponential()
    {
        // the known minimax error of degree 5 for e^x on [-1, 1] is 4.5205e-5 (the Chebyshev estimate 1/(2^5 6!) = 4.34e-5 is close to it)
        var result = Interpolation.MinimaxPolynomial(Expression.Exp(X), X, -1, 1, degree: 5);

        AssertAbove(result.ProveError(4), x => Math.Exp(x) - Value(result.Polynomial, x), -1, 1, 4.5205e-5);
    }

    [Fact]
    public void A_rational_function_for_the_exponential()
    {
        var result = Interpolation.MinimaxRational(Expression.Exp(X), X, -1, 1, numeratorDegree: 2, denominatorDegree: 2);

        var bound = result.ProveError();

        // LowerBound cannot be beaten by any p/q of these degrees, and the two ends agree to many digits
        Assert.True(bound >= result.LowerBound);
        AssertAbove(bound, x => Math.Exp(x) - Value(result.Numerator, x) / Value(result.Denominator, x), -1, 1, result.Error.ToDouble());
    }

    [Fact]
    public void A_function_with_an_infinite_derivative()
    {
        // the best constant for sqrt(x) on [0, 1] is 1/2 with error 1/2
        var result = Interpolation.MinimaxPolynomial(Expression.Sqrt(X), X, 0, 1, degree: 0);

        AssertAbove(result.ProveError(), x => Math.Sqrt(x) - Value(result.Polynomial, x), 0, 1, 0.5);
    }

    [Fact]
    public void A_kink_is_handled()
    {
        // the best line for |x| on [-1, 1] is 1/2 with error 1/2
        var result = Interpolation.MinimaxPolynomial(Expression.Function("abs", X), X, -1, 1, degree: 1);

        AssertAbove(result.ProveError(), x => Math.Abs(x) - Value(result.Polynomial, x), -1, 1, 0.5);
    }

    [Fact]
    public void An_exact_approximation_has_a_tiny_bound()
    {
        var result = Interpolation.MinimaxPolynomial(X * X + 1, X, 0, 1, degree: 2);

        var bound = result.ProveError();

        Assert.NotNull(bound);
        Assert.InRange(bound.Value.ToDouble(), 0, 1e-13);
    }

    [Fact]
    public void No_bound_without_an_expression()
    {
        var fromDelegate = Interpolation.MinimaxPolynomial(t => t * t, 0, 1, degree: 1);
        var fromData = Interpolation.MinimaxPolynomial([0, 1, 2], [0, 1, 4], degree: 1);
        var rationalFromData = Interpolation.MinimaxRational([0, 1, 2], [1, 2, 5], numeratorDegree: 1, denominatorDegree: 0);

        Assert.Null(fromDelegate.ProveError());
        Assert.Null(fromData.ProveError());
        Assert.Null(rationalFromData.ProveError());
    }

    [Fact]
    public void No_bound_for_a_pole()
    {
        // q = x - 1/2 has a zero inside [0, 1], so p/q is unbounded
        var result = Interpolation.MinimaxRational(Expression.Exp(X), X, 0, 1, numeratorDegree: 1, denominatorDegree: 1);
        var withPole = result with { Denominator = Polynomial.Of(new Rational(-1, 2), Rational.One) };

        Assert.Null(withPole.ProveError());
    }

    [Fact]
    public void No_bound_if_the_function_cannot_be_enclosed_or_is_not_bounded()
    {
        var line = Interpolation.MinimaxPolynomial(X, X, 1, 2, degree: 1);
        Assert.NotNull(line.ProveError());

        // the gamma function has no interval arithmetic; 1/x is unbounded on [-1, 1]
        var gamma = Interpolation.MinimaxPolynomial(Expression.Function("gamma", X), X, 1, 2, degree: 1);
        Assert.Null(gamma.ProveError());

        // 1/(x - 1/3) has its pole between the samples, so an approximation is returned although none is good
        var pole = Interpolation.MinimaxPolynomial(1 / (X - new Rational(1, 3)), X, 0, 1, degree: 1);
        Assert.Null(pole.ProveError());
    }

    [Fact]
    public void Cancellation_and_digits_are_checked()
    {
        var result = Interpolation.MinimaxPolynomial(Expression.Exp(X), X, 0, 1, degree: 1);

        Assert.Throws<OperationCanceledException>(() => result.ProveError(3, new CancellationToken(canceled: true)));
        Assert.Throws<ArgumentOutOfRangeException>(() => result.ProveError(0));
    }
}
