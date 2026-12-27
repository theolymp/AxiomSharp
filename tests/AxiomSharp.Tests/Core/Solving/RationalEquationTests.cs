using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Equations with the variable in one denominator: multiply by it and solve the polynomial. Independent of any
/// state left by earlier tests (the equation used to be reported as unsolvable, whatever ran before).
/// </summary>
public class RationalEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    [Fact]
    public void Reciprocal_with_a_parameter_is_solved_symbolically()
    {
        // y - 1/x = 0  <=>  x*y = 1  =>  x = 1/y
        var r = new EquationSolver().Solve(Y - 1 / X, "x");
        var root = Assert.Single(r.Solutions);
        Assert.Equal(Rational.One, root.Evaluate(new Dictionary<string, Rational> { ["y"] = Rational.One }));
        Assert.Equal(new Rational(1, 4), root.Evaluate(new Dictionary<string, Rational> { ["y"] = new Rational(4) }));
    }

    [Fact]
    public void Irrational_root_of_a_denominator_is_discarded_as_pole()
    {
        // x/(x^2 - 2) - 2/(x^2 - 2) = 0: clearing gives (x - 2)(x^2 - 2) = 0 with the roots 2 and +-sqrt(2),
        // but x^2 - 2 vanishes at +-sqrt(2), so only x = 2 solves the original equation
        var d = X * X - 2;
        var r = new EquationSolver().Solve(X / d - 2 / d, "x");
        Assert.Equal(new Rational(2), Assert.Single(r.Solutions).Evaluate());
    }

    [Fact]
    public void Numerator_over_the_variable_is_solved_exactly()
    {
        // (x + 1)/x - 2 = 0  <=>  x + 1 = 2x  =>  x = 1
        var r = new EquationSolver().Solve((X + 1) / X - 2, "x");
        Assert.Equal("1", Assert.Single(r.Solutions).ToString());
    }

    [Fact]
    public void Constant_numerator_over_the_variable()
    {
        // 3/x + 1 = 0  <=>  3 + x = 0  =>  x = -3
        var r = new EquationSolver().Solve(3 / X + 1, "x");
        Assert.Equal("-3", Assert.Single(r.Solutions).ToString());
    }

    [Fact]
    public void Irrational_value_of_a_root_is_inverted_exactly()
    {
        // u = sqrt(x + 1): 1/(u - 1) = u  <=>  u^2 - u - 1 = 0 with u >= 0  =>  u = phi, x = phi^2 - 1 = phi.
        // The root must be the surd, not a fraction close to it.
        var u = Fn.Sqrt(X + 1);
        var r = new EquationSolver().Solve(1 / (u - 1) - u, "x");
        Assert.True(r.IsExact);
        var root = Assert.Single(r.Solutions);
        Assert.True((root * root - root - 1).ToReal() is { IsExact: true, IsZero: true });
    }

    [Fact]
    public void Denominator_with_a_radical()
    {
        // x + sqrt x = 1: s = sqrt x solves s^2 + s - 1 = 0, s = (sqrt5 - 1)/2, x = 1 - s = (3 - sqrt5)/2, a root of x^2 - 3x + 1
        var r = new EquationSolver().Solve(1 / (X + Fn.Sqrt(X)) - 1, "x");
        var root = Assert.Single(r.Solutions);
        Assert.True((root * root - 3 * root + 1).ToReal() is { IsExact: true, IsZero: true });
        Assert.True(root.Evaluate() < Rational.One);
    }

    [Fact]
    public void Denominator_with_a_sum_of_logarithms()
    {
        // ln x + ln(x + 1) = 1  <=>  x^2 + x = e with x > 0
        var r = new EquationSolver().Solve(1 / (Fn.Ln(X) + Fn.Ln(X + 1)) - 1, "x");
        var root = Assert.Single(r.Solutions).Evaluate(EvaluationContext.Empty.WithDigits(40));
        Assert.True(root > Rational.Zero);
        Assert.True(Rational.Abs(root * root + root - RationalMath.Exp(Rational.One, 40)) < new Rational(1, 1_000_000_000_000_000_000L));
    }

    [Fact]
    public void Root_of_the_numerator_that_is_a_pole_is_discarded()
    {
        // ln x + ln(x + 1) = 0  <=>  x^2 + x = 1 with x > 0, but there the denominator x^2 + x - 1 vanishes
        var r = new EquationSolver().Solve((Fn.Ln(X) + Fn.Ln(X + 1)) / (X * X + X - 1), "x");
        Assert.True(r.IsExact);
        Assert.Empty(r.Solutions);
    }

    [Fact]
    public void Two_different_denominators_are_cleared()
    {
        // 1/x + 1/(x+1) = 5/6  <=>  6(2x + 1) = 5x(x + 1)  <=>  5x^2 - 7x - 6 = 0  =>  x = 2 or x = -3/5
        var r = new EquationSolver().Solve(1 / X + 1 / (X + 1) - Expression.Constant(new Rational(5, 6)), "x");
        Assert.Equal(["-3/5", "2"], r.Solutions.Select(s => s.ToString()).Order().ToArray());
        Assert.Contains(r.TransformationSteps, t => t.Contains("product of the denominators"));
    }

    [Fact]
    public void Common_factors_with_letters_are_multiplied_once()
    {
        // 1/(x-a) + 1/(x+a) + 1/(x^2-a^2) = 0, times x^2-a^2:  2x + 1 = 0. The product of the denominators would give degree 3
        var a = Expression.Variable("a");
        var r = new EquationSolver().Solve(1 / (X - a) + 1 / (X + a) + 1 / (X * X - a * a), "x");
        Assert.Equal("-1/2", Assert.Single(r.Solutions).ToString());
        Assert.Contains(r.TransformationSteps, t => t.Contains("least common denominator"));
    }

    [Fact]
    public void Common_factors_of_the_denominators_are_multiplied_once()
    {
        // 1/(x-1) + 1/(x+1) + 1/(x^2-1) = 1, times x^2-1:  2x + 1 = x^2 - 1  <=>  x^2 - 2x - 2 = 0  =>  x = 1 +- sqrt(3)
        var r = new EquationSolver().Solve(1 / (X - 1) + 1 / (X + 1) + 1 / (X * X - 1) - 1, "x");
        Assert.Equal(2, r.Solutions.Length);
        Assert.Equal([1 - Math.Sqrt(3), 1 + Math.Sqrt(3)], r.Solutions.Select(s => s.Evaluate(30).ToDouble()).Order(), (a, b) => Math.Abs(a - b) < 1e-12);
        Assert.Contains(r.TransformationSteps, t => t.Contains("least common denominator"));

        // proportional denominators: 1/(2x+2) + 1/(3x+3) = 5/6 * 1/(x+1) = 5/12  =>  x + 1 = 2
        var p = new EquationSolver().Solve(1 / (2 * X + 2) + 1 / (3 * X + 3) - Expression.Constant(new Rational(5, 12)), "x");
        Assert.Equal("1", Assert.Single(p.Solutions).ToString());

        // x/(x-1) - 2/(x^2-1) = 0, times x^2-1: x(x+1) - 2 = (x-1)(x+2); x = 1 is a pole
        var q = new EquationSolver().Solve(X / (X - 1) - 2 / (X * X - 1), "x");
        Assert.Equal("-2", Assert.Single(q.Solutions).ToString());
    }

    [Fact]
    public void Two_different_denominators_give_irrational_roots()
    {
        // 1/x + 1/(x+1) = 1  <=>  x^2 - x - 1 = 0  =>  (1 ± sqrt 5)/2 (golden ratio and its conjugate)
        var r = new EquationSolver().Solve(1 / X + 1 / (X + 1) - 1, "x");
        Assert.Equal(2, r.Solutions.Length);
        var values = r.Solutions.Select(s => s.Evaluate(30).ToDouble()).Order().ToArray();
        Assert.Equal(-0.6180339887498949, values[0], 12);
        Assert.Equal(1.618033988749895, values[1], 12);
    }

    [Fact]
    public void Root_that_zeroes_a_denominator_is_discarded()
    {
        // 1/(x-1) + 1/(x-2) = 1/((x-1)(x-2)):  (x-2) + (x-1) = 1  =>  x = 2, but x = 2 is a pole
        var r = new EquationSolver().Solve(1 / (X - 1) + 1 / (X - 2) - 1 / ((X - 1) * (X - 2)), "x");
        Assert.Empty(r.Solutions);
    }

    private static string[] Roots(Expression e) => [.. new EquationSolver().Solve(e, "x").Solutions.Select(s => s.ToString()).Order(StringComparer.Ordinal)];

    [Fact]
    public void Nested_denominators_are_combined()
    {
        // (1/x)/(x+1) = 1/6  <=>  x^2 + x - 6 = 0  =>  x = 2 or x = -3
        Assert.Equal(["-3", "2"], Roots((1 / X) / (X + 1) - Expression.Constant(new Rational(1, 6))));
        // 1/(1 + 1/x) = 2  <=>  x/(x+1) = 2  =>  x = -2
        Assert.Equal(["-2"], Roots(1 / (1 + 1 / X) - 2));
        // 1/(1 + 1/x) = 0: the numerator x vanishes at 0, but 1/x has a pole there
        Assert.Empty(Roots(1 / (1 + 1 / X)));
    }

    [Fact]
    public void Products_and_powers_of_fractions_are_combined()
    {
        // (1/x)(1/(x+1)) = 1/2  <=>  x^2 + x - 2 = 0  =>  x = 1 or x = -2
        Assert.Equal(["-2", "1"], Roots((1 / X) * (1 / (X + 1)) - Expression.Constant(new Rational(1, 2))));
        // (1 + 1/x)^2 = 4  =>  1 + 1/x = 2 or -2  =>  x = 1 or x = -1/3
        Assert.Equal(["-1/3", "1"], Roots(Expression.Pow(1 + 1 / X, 2) - 4));
    }

    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    // the roots at k = 0 are exactly 'expected', and f vanishes at every member k = -2..2
    private static void CheckFunction(Expression f, params Rational[] expected)
    {
        var result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact, $"{f}: {result.Method}");
        var values = result.Solutions.Select(s => s.Evaluate(Ctx.With("k", Rational.Zero))).Order().ToList();
        Assert.True(values.Count == expected.Length, $"{f}: {result.Method} [{string.Join(", ", result.Solutions)}]");
        foreach (var (value, want) in values.Zip(expected.Order()))
        {
            Assert.True(Rational.Abs(value - want) < Tol, $"{f}: {value.ToDouble()} instead of {want.ToDouble()}");
        }

        foreach (var s in result.Solutions)
        {
            for (int k = -2; k <= 2; k++)
            {
                var at = s.Evaluate(Ctx.With("k", new Rational(k)));
                Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", at))) < Tol, $"{s} (k = {k}) does not solve {f} = 0");
            }
        }
    }

    [Fact]
    public void Denominators_in_one_exponential_or_trigonometric_function()
    {
        // t = e^x: 1/(t + 1) = 1/3 => t = 2 => x = ln 2
        CheckFunction(1 / (Fn.Exp(X) + 1) - Expression.Constant(new Rational(1, 3)), RationalMath.Ln(2, 40));

        // t = 2^x: t + 1 = 3 (t - 1) => t = 2 => x = 1
        CheckFunction((Expression.Pow(2, X) + 1) / (Expression.Pow(2, X) - 1) - 3, Rational.One);

        // sin x + cos x = 0 away from the poles => x = -pi/4 + k pi
        CheckFunction(1 / Fn.Sin(X) + 1 / Fn.Cos(X), -RationalMath.Pi(40) / 4);
    }

    [Fact]
    public void Denominators_in_one_radical()
    {
        // t = sqrt x: 1/(t + 1) = 1/3 => t = 2 => x = 4
        CheckFunction(1 / (Fn.Sqrt(X) + 1) - Expression.Constant(new Rational(1, 3)), new Rational(4));

        // t = x^(1/3): 1/(t - 2) = 1 => t = 3 => x = 27
        var cube = Expression.Pow(X, new Rational(1, 3));
        CheckFunction(1 / (cube - 2) - 1, new Rational(27));

        // t = sqrt x: 1/t + t = 5/2 => t in {2, 1/2} => x in {4, 1/4}
        CheckFunction(1 / Fn.Sqrt(X) + Fn.Sqrt(X) - Expression.Constant(new Rational(5, 2)), new Rational(1, 4), new Rational(4));
    }

    [Fact]
    public void A_pole_in_the_radical_is_discarded()
    {
        // t = sqrt x: (t - 1)(t - 2)/(t - 1) = 0: t = 1 is a pole, t = 2 => x = 4
        var t = Fn.Sqrt(X);
        CheckFunction((t - 1) * (t - 2) / (t - 1), new Rational(4));

        // t = sqrt x: 1/(t - 3) = -1 => t = 2 => x = 4; 1/(t + 1) = 2 => t = -1/2 < 0 has no solution
        CheckFunction(1 / (t - 3) + 1, new Rational(4));
        Assert.Empty(new EquationSolver().Solve(1 / (t + 1) - 2, "x").Solutions);
    }

    [Fact]
    public void Radicals_of_one_function()
    {
        // t = sqrt(e^x - 1) = 2 => e^x = 5
        CheckFunction(Fn.Sqrt(Fn.Exp(X) - 1) - 2, RationalMath.Ln(5, 40));

        // 1/(t + 1) = 1/3 => the same t
        CheckFunction(1 / (Fn.Sqrt(Fn.Exp(X) - 1) + 1) - Expression.Constant(new Rational(1, 3)), RationalMath.Ln(5, 40));
    }
}
