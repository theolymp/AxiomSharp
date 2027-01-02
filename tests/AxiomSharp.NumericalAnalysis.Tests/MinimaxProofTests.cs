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
    public void The_lower_bound_is_proved_and_close_to_the_upper_one()
    {
        // for x^2 on [0, 1] the best line has the error 1/8 exactly
        var square = Interpolation.MinimaxPolynomial(X * X, X, 0, 1, degree: 1);
        var lower = square.ProveLowerBound();
        Assert.True(lower <= new Rational(1, 8) && lower > new Rational(1, 8) - Rational.Pow(10, -6));

        // for e^x on [0, 1] the best line has E = (2 - e + (e - 1) ln(e - 1)) / 2
        var exp = Interpolation.MinimaxPolynomial(Expression.Exp(X), X, 0, 1, degree: 1);
        double e = Math.E, best = (2 - e + (e - 1) * Math.Log(e - 1)) / 2;
        var (low, high) = (exp.ProveLowerBound()!.Value, exp.ProveError(6)!.Value);
        Assert.True(low <= high);
        Assert.InRange(low.ToDouble(), best - 1e-6, best + 1e-12);
        Assert.InRange(high.ToDouble(), best - 1e-12, best + 1e-6);
    }

    [Fact]
    public void Changed_alternation_points_prove_nothing()
    {
        // one point, or a repeated one, says nothing about lines: the best line for x on [0, 1] is x itself
        var line = Interpolation.MinimaxPolynomial(X * X, X, 0, 1, degree: 1);
        Assert.Null((line with { AlternationPoints = [1] }).ProveLowerBound());
        Assert.Null((line with { AlternationPoints = [0, 1, 1] }).ProveLowerBound());
        Assert.Null((line with { AlternationPoints = [0, 1, 2] }).ProveLowerBound());

        // two points say nothing about lines, also when the result was made for constants: x itself has the error 0
        var constant = Interpolation.MinimaxPolynomial(X, X, -1, 1, degree: 0);
        var steep = Interpolation.MinimaxPolynomial(100 * X, X, -1, 1, degree: 1).Polynomial;
        Assert.Null((constant with { Polynomial = steep, AlternationPoints = [-1, 1] }).ProveLowerBound());
    }

    [Fact]
    public void Points_give_no_lower_bound_proof()
    {
        var result = Interpolation.MinimaxPolynomial([0, 1, 2, 3], [0, 1, 4, 9], degree: 1);
        Assert.Null(result.ProveLowerBound());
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

        // the complementary error function has no interval arithmetic; 1/x is unbounded on [-1, 1]
        var unknown = Interpolation.MinimaxPolynomial(Expression.Function("erfc", X), X, 1, 2, degree: 1);
        Assert.Null(unknown.ProveError());

        // gamma has one: its best line on [1, 2] misses by half the depth of the dip below 1, which is (1 - 0.885603...)/2
        var gamma = Interpolation.MinimaxPolynomial(Expression.Function("gamma", X), X, 1, 2, degree: 1);
        var bound = gamma.ProveError();
        Assert.NotNull(bound);
        Assert.InRange(bound.Value.ToDouble(), 0.0571, 0.0580);

        // 1/(x - 1/3) has its pole between the samples, so an approximation is returned although none is good
        var pole = Interpolation.MinimaxPolynomial(1 / (X - new Rational(1, 3)), X, 0, 1, degree: 1);
        Assert.Null(pole.ProveError());
    }

    [Fact]
    public void An_error_below_the_rounding_of_double_is_proved()
    {
        // degree 5 on [0, h]: the best error is about e^(h/2) h^6 / (6! 2^11), the leading Chebyshev term; for h = 1/64 that is 9.95e-18
        var result = Interpolation.MinimaxPolynomial(Expression.Exp(X), X, 0, new Rational(1, 64), degree: 5);

        var bound = result.ProveError();

        Assert.NotNull(bound);
        Assert.True(bound >= result.LowerBound);
        Assert.InRange(bound.Value.ToDouble(), 9.9e-18, 1.01e-17);
    }

    public static TheoryData<string> Functions => new() { "sin", "cos", "tan", "sqrt", "ln", "sinh", "cosh", "tanh", "atan", "power", "quotient" };

    [Theory]
    [MemberData(nameof(Functions))]
    public void Tiny_errors_are_proved_for_elementary_functions(string name)
    {
        var u = X + 1;
        var f = name switch
        {
            "power" => new PowerExpression(u, Expression.Constant(new Rational(-3))) * new PowerExpression(u, Expression.Constant(new Rational(2, 3))),
            "quotient" => Expression.Exp(X * X) / (u * u),
            "sqrt" => Expression.Sqrt(u),
            _ => Expression.Function(name, u),
        };
        var result = Interpolation.MinimaxPolynomial(f, X, 0, new Rational(1, 256), degree: 5);

        var bound = result.ProveError();

        // LowerBound is an error that occurs (from the exchange algorithm, computed independently of the proof); the proof must not be far above it
        Assert.NotNull(bound);
        Assert.True(result.LowerBound < Rational.Pow(10, -13));
        Assert.InRange((bound.Value / result.LowerBound).ToDouble(), 1, 1.01);
    }

    [Fact]
    public void Cancellation_and_digits_are_checked()
    {
        var result = Interpolation.MinimaxPolynomial(Expression.Exp(X), X, 0, 1, degree: 1);

        Assert.Throws<OperationCanceledException>(() => result.ProveError(3, new CancellationToken(canceled: true)));
        Assert.Throws<ArgumentOutOfRangeException>(() => result.ProveError(0));
    }

    [Fact]
    public void The_rational_lower_bound_encloses_the_best_error()
    {
        var result = Interpolation.MinimaxRational(Expression.Exp(X), X, -1, 1, numeratorDegree: 2, denominatorDegree: 2);
        var (low, high) = (result.ProveLowerBound()!.Value, result.ProveError(6)!.Value);
        Assert.True(low <= high);
        // independent: the exchange brackets the optimum by a linear program
        Assert.True(low.ToDouble() > 0.999 * result.LowerBound.ToDouble());
        Assert.True(high.ToDouble() < 1.001 * low.ToDouble());
        Assert.Null((result with { AlternationPoints = [.. result.AlternationPoints.Take(5)] }).ProveLowerBound());
    }

    [Fact]
    public void The_rational_lower_bound_counts_the_defect()
    {
        // e^x on [0, 1] by a constant: E = (e - 1)/2
        var constant = Interpolation.MinimaxRational(Expression.Exp(X), X, 0, 1, numeratorDegree: 0, denominatorDegree: 0);
        double best = (Math.E - 1) / 2;
        Assert.InRange(constant.ProveLowerBound()!.Value.ToDouble(), best - 1e-6, best + 1e-12);

        // x^2 on [-1, 1] by a line: the constant 1/2 with the error 1/2; its defect for (1, 0) is 0, 3 points are needed
        var line = Interpolation.MinimaxRational(X * X, X, -1, 1, numeratorDegree: 1, denominatorDegree: 0);
        Assert.InRange(line.ProveLowerBound()!.Value.ToDouble(), 0.5 - 1e-6, 0.5);

        // a pole in the interval proves nothing
        Assert.Null((line with { Denominator = AxiomSharp.Core.Algebra.Polynomial.Of<Rational>(0, 1) }).ProveLowerBound());
    }

    [Fact]
    public void The_rational_lower_bound_cancels_common_factors()
    {
        var result = Interpolation.MinimaxRational(Expression.Exp(X), X, 0, 1, numeratorDegree: 1, denominatorDegree: 1);
        static AxiomSharp.Core.Algebra.Polynomial<Rational> Twice(AxiomSharp.Core.Algebra.Polynomial<Rational> p)
        {
            var c = p.Coefficients.ToArray();
            return AxiomSharp.Core.Algebra.Polynomial.Of([.. Enumerable.Range(0, c.Length + 1)
                .Select(k => (k < c.Length ? 2 * c[k] : Rational.Zero) + (k > 0 ? c[k - 1] : Rational.Zero))]);
        }

        var expanded = result with { Numerator = Twice(result.Numerator), Denominator = Twice(result.Denominator) };
        Assert.Equal(result.ProveLowerBound(), expanded.ProveLowerBound());
        Assert.NotNull(result.ProveLowerBound());
    }

    [Fact]
    public void A_delegate_gives_no_rational_lower_bound()
    {
        var result = Interpolation.MinimaxRational(t => t * t, 0, 1, numeratorDegree: 1, denominatorDegree: 0);
        Assert.Null(result.ProveLowerBound());
    }
}
