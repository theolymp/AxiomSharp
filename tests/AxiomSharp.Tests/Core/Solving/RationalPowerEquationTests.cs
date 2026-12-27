using AxiomSharp.Core;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Equations that are rational in one root $t = p(x)^{1/n}$.</summary>
public class RationalPowerEquationTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression A = Expression.Variable("a");
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = Rational.Pow(new Rational(1, 10), 30);

    private static Expression Power(Expression b, int p, int q) => Expression.Pow(b, new Rational(p, q));

    private static void Check(Expression f, params Rational[] expected)
    {
        var result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact);
        var values = result.Solutions.Select(s => s.Evaluate(Ctx)).Order().ToList();
        Assert.Equal(expected.Length, values.Count);
        foreach (var (value, wanted) in values.Zip(expected.Order()))
        {
            Assert.True(Rational.Abs(value - wanted) < Tol, $"{value} instead of {wanted}");
        }
    }

    [Fact]
    public void Two_powers_of_the_variable()
    {
        // t = x^(1/3): t^2 - t - 1 = 0, t = (1 +- sqrt 5)/2, and t^3 = 2t + 1 = 2 +- sqrt 5
        var root = RationalMath.Sqrt(5, 40);
        Check(Power(X, 2, 3) - Power(X, 1, 3) - 1, 2 + root, 2 - root);

        // t = x^(2/3): t^2 - 5t + 4 = 0, t = 1 or 4, x = +-1 or +-8
        Check(Power(X, 4, 3) - 5 * Power(X, 2, 3) + 4, Rational.One, Rational.NegativeOne, new Rational(8), new Rational(-8));
    }

    [Fact]
    public void Roots_with_different_indices()
    {
        // t = x^(1/6) >= 0: t^3 + t^2 = 2 only for t = 1, since the left side increases
        Check(Power(X, 1, 2) + Power(X, 1, 3) - 2, Rational.One);

        // both roots are never negative
        Check(Power(X, 1, 2) + Power(X, 1, 4) + 1);
    }

    [Fact]
    public void Powers_of_a_polynomial()
    {
        // t = (x^2 + 1)^(1/3): t^2 - t - 2 = 0, t = 2 or -1, x^2 = 7 or -2
        var root = RationalMath.Sqrt(7, 40);
        Check(Power(X * X + 1, 2, 3) - Power(X * X + 1, 1, 3) - 2, root, -root);

        // t = (2x + 1)^(1/3), x = (t^3 - 1)/2: t^3 - 2t^2 + 2t - 1 = (t - 1)(t^2 - t + 1) = 0, only t = 1 is real, x = 0
        Check(Power(2 * X + 1, 2, 3) - X - Power(2 * X + 1, 1, 3), Rational.Zero);
    }

    [Fact]
    public void Poles_are_discarded()
    {
        // t = x^(1/3): 1/(t - 1) = 1/(t^2 - 1) gives t + 1 = 1 or t = 1, and t = 1 is a pole
        Check(1 / (Power(X, 1, 3) - 1) - 1 / (Power(X, 2, 3) - 1), Rational.Zero);
    }

    [Fact]
    public void A_letter_next_to_a_radical()
    {
        // t = sqrt x: t^2 + t = a, t = (sqrt(4a + 1) - 1)/2; the other root is negative for every a and is dropped
        var result = new EquationSolver().Solve(A / (X + Fn.Sqrt(X)) - 1, "x");
        Assert.True(result.IsExact);
        var solution = Assert.Single(result.Solutions);

        // a = 6: t = 2, x = 4
        Assert.Equal(new Rational(4), solution.Evaluate(Ctx.With("a", new Rational(6))));

        // t >= 0 asks for a >= 0, and a = 0 is a pole
        var conditions = result.RequirementsOf(solution);
        bool Holds(Rational a) => conditions.All(c => c.Condition.Holds(Ctx.With("a", a)));
        Assert.True(Holds(new Rational(6)));
        Assert.False(Holds(Rational.Zero));
        Assert.False(Holds(new Rational(-3, 16)));
    }

    [Fact]
    public void A_letter_inside_the_radicand()
    {
        // t = (x + a)^(1/3): t = 2 or -1, x = 8 - a or -1 - a
        var result = new EquationSolver().Solve(Power(X + A, 2, 3) - Power(X + A, 1, 3) - 2, "x");
        Assert.Equal([new Rational(-4), new Rational(5)], result.Solutions.Select(s => s.Evaluate(Ctx.With("a", new Rational(3)))).Order());
    }
}
