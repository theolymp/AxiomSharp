using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Methods that once returned invented or unfinished results.</summary>
public class FormerPlaceholderTests
{
    private static readonly Expression x = Expression.Variable("x");

    // the sum a_k y^(k) - f vanishes at several points
    private static void Solves(Rational[] a, Expression f)
    {
        var y = LinearODESolver.FindParticularSolution(new(a, f));
        Expression residual = -f, derivative = y;
        foreach (var c in a) { residual += Expression.Constant(c) * derivative; derivative = derivative.Differentiate("x"); }
        foreach (var at in new Rational[] { new(1, 3), new(-2, 5), new(7, 4) })
        {
            Assert.True(Rational.Abs(residual.Evaluate(new Dictionary<string, Rational> { ["x"] = at })) < new Rational(1, 1_000_000_000), $"{f}: {y}");
        }
    }

    [Fact]
    public void Particular_solutions_by_undetermined_coefficients()
    {
        Solves([2, -3, 1], 3 * x * x - 1);                                   // polynomial
        Solves([0, 0, 1, 1], x);                                             // 0 is a double root
        Solves([2, -3, 1], x * Expression.Exp(x));                           // 1 is a simple root
        Solves([-1, 3, -3, 1], (x + 2) * Expression.Exp(x));                 // 1 is a triple root
        Solves([4, 0, 1], Expression.Sin(2 * x) + x * Expression.Cos(x));    // 2i is a root
        Solves([5, 2, 1], Expression.Exp(-x) * Expression.Sin(2 * x));       // -1 + 2i is a root
        Solves([1, 1], Expression.Sin(x) * Expression.Cos(3 * x + 1));
        Solves([3, 0, 1], Expression.Sinh(x) + Expression.Sin(x) * Expression.Sin(x));
        // y'' - 3y' + 2y = e^{3x}: y = e^{3x}/(9 - 9 + 2)
        Assert.Equal(Expression.Exp(3).Evaluate() / 2, LinearODESolver.FindParticularSolution(new([2, -3, 1], Expression.Exp(3 * x))).Evaluate(new Dictionary<string, Rational> { ["x"] = 1 }));
        Assert.Throws<NotSupportedException>(() => LinearODESolver.FindParticularSolution(new([1, 1], Expression.Log(x))));
    }

    [Fact]
    public void Implicit_Euler_solves_the_implicit_equation()
    {
        // y' = -50y: y_{n+1} = y_n/(1 + 50h) exactly, h = 1/10 gives 6^{-n}
        var stiff = OrdinaryDifferentialEquations.SolveImplicitEuler(new(new(-50 * Expression.Variable("y")), 0, 1), new Rational(1, 2), new Rational(1, 10));
        Assert.Equal(new Rational(1, 7776), stiff.YValues[^1]);
        // y' = -y², h = 1: y₁ + y₁² = 1, the golden ratio minus 1
        var y = Expression.Variable("y");
        var root = OrdinaryDifferentialEquations.SolveImplicitEuler(new(new(-y * y), 0, 1), 1, 1).YValues[^1];
        Assert.Equal((Math.Sqrt(5) - 1) / 2, root.ToDouble(), 6);
    }

    [Fact]
    public void Integration_by_substitution_returns_to_the_old_variable()
    {
        // ∫ cos(x²) 2x dx = sin x²
        var u = Expression.Variable("u");
        Assert.Equal(Expression.Sin(x * x).Tidy(), IntegrationMethods.SubstitutionIntegration(Expression.Cos(u), x * x, "x").Tidy());
    }

    [Theory]
    [InlineData(4), InlineData(2), InlineData(9)]
    public void Integral_tables_take_the_root_of_the_constant(int c)
    {
        foreach (var f in new[] { 1 / (x * x + c), 1 / (c - x * x), 1 / (x * x - c), 1 / Expression.Sqrt(x * x + c), 1 / Expression.Sqrt(c - x * x), Expression.Sqrt(x * x + c) })
        {
            var result = IntegralTables.LookupIntegral(f, "x");
            if (result.Integral is not { } integral)
            {
                continue;
            }

            var difference = integral.Differentiate("x") - f;
            Assert.True(Rational.Abs(difference.Evaluate(new Dictionary<string, Rational> { ["x"] = new Rational(1, 3) })) < new Rational(1, 1_000_000_000), $"{f}: {integral}");
        }
    }

    [Fact]
    public void Convergence_tests_say_when_they_do_not_decide()
    {
        InfiniteSeries.Series harmonic = InfiniteSeries.StandardSeries.Harmonic(), squares = InfiniteSeries.StandardSeries.PSeries(2);
        // the n-th root of 1/n tends to 1: no decision (an average of roots below 1 once gave "converges")
        Assert.Null(InfiniteSeries.ConvergenceTests.RootTest(harmonic).Converges);
        Assert.True(InfiniteSeries.ConvergenceTests.RootTest(new(n => Rational.Power(new Rational(1, 2), n) * n)).Converges);
        Assert.False(InfiniteSeries.ConvergenceTests.RootTest(new(n => Rational.Power(2, n) / n)).Converges);
        // 1/(n²+n) < 1/n² converges; 1/n against 1/n² says nothing; 1/(n+1) behaves like 1/n
        InfiniteSeries.Series telescope = new(n => new Rational(1, n * n + n)), shifted = new(n => new Rational(1, n + 1));
        Assert.True(InfiniteSeries.ConvergenceTests.ComparisonTest(telescope, squares).Converges);
        Assert.Null(InfiniteSeries.ConvergenceTests.ComparisonTest(harmonic, squares).Converges);
        Assert.Null(InfiniteSeries.ConvergenceTests.LimitComparisonTest(harmonic, squares).Converges);
        Assert.False(InfiniteSeries.ConvergenceTests.LimitComparisonTest(shifted, harmonic).AbsolutelyConverges);
    }

    // f(phi(t)) phi'(t) at t, computed from the definition with the numerical derivative of phi
    private static void Substitutes(Expression f, (Expression Result, Expression Substitution) change, Rational at, string t = "t")
    {
        Rational Value(Expression e, string name, Rational v) => e.Evaluate(new Dictionary<string, Rational> { [name] = v });
        var expected = Value(f, "x", Value(change.Substitution, t, at)) * Value(change.Substitution.Differentiate(t), t, at);
        var actual = Value(change.Result, t, at);
        Assert.True(Rational.Abs(expected - actual) < new Rational(1, 1_000_000_000), $"{f} -> {change.Result}: {expected.ToDouble()} / {actual.ToDouble()}");
    }

    [Fact]
    public void Substitutions_keep_the_value_of_the_integrand()
    {
        Rational third = new(1, 3);
        Expression circle = Expression.Sqrt(5 - x * x), up = Expression.Sqrt(x * x + 4), right = Expression.Sqrt(x * x - 3);
        Substitutes(x * x * circle, TransformationRules.TrigonometricSubstitution(x * x * circle, "x", TransformationRules.TrigSubstitutionType.SineSubstitution), third, "θ");
        Substitutes(1 / (x + up), TransformationRules.TrigonometricSubstitution(1 / (x + up), "x", TransformationRules.TrigSubstitutionType.TangentSubstitution), third, "θ");
        Substitutes(right / x, TransformationRules.TrigonometricSubstitution(right / x, "x", TransformationRules.TrigSubstitutionType.SecantSubstitution), third, "θ");
        Substitutes(x / up, TransformationRules.HyperbolicSubstitution(x / up, "x"), third);
        Substitutes(x * right, TransformationRules.HyperbolicSubstitution(x * right, "x"), third);

        // x² + 3x + 2 = (x + 1)(x + 2): all three substitutions of Euler apply; t = 5 keeps the square root positive
        var f = 1 / (x * Expression.Sqrt(x * x + 3 * x + 2));
        Substitutes(f, TransformationRules.EulerSubstitution(f, "x", 1), 5);
        Substitutes(f, TransformationRules.EulerSubstitution(f, "x", 2), third);
        Substitutes(f, TransformationRules.EulerSubstitution(f, "x", 3), third);

        // t = tan(x/2): the new integrand at t = tan(1/3) is f(2/3) dx/dt with dx/dt = 2/(1 + t²)
        var g = 1 / (2 + Expression.Sin(x));
        double half = Math.Tan(1.0 / 3), rational = TransformationRules.WeierstrassSubstitution(g, "x").Result.Evaluate(new Dictionary<string, Rational> { ["t"] = Rational.FromDouble(half) }).ToDouble();
        Assert.Equal(1 / (2 + Math.Sin(2.0 / 3)) * 2 / (1 + half * half), rational, 9);

        Assert.Throws<ArgumentException>(() => TransformationRules.HyperbolicSubstitution(circle, "x"));
        Assert.Throws<ArgumentException>(() => TransformationRules.EulerSubstitution(circle, "x", 1));
        // 2x² + 4x + 5 = 2(x + 1)² + 3
        Assert.Equal((2 * Expression.Pow(x + 1, 2) + 3).ToString(), TransformationRules.CompleteSquare(2 * x * x + 4 * x + 5, "x").ToString());
    }
}
