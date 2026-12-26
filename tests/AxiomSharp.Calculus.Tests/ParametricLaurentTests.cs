using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Calculus.ComplexAnalysis;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Laurent series with letters. Expected values: geometric and binomial series by hand, and the series with the numbers inserted first.</summary>
public class ParametricLaurentTests
{
    private static readonly VariableExpression z = Expression.Variable("z"), a = Expression.Variable("a"), b = Expression.Variable("b"), i = Expression.Variable("i");
    private static readonly Expression Zero = Expression.Constant(Rational.Zero);

    private static string Conditions<T>(ParameterCase<T> c) => string.Join(", ", c.Requirements.Select(r => r.Condition));

    // the coefficients with numbers for the letters against the series of the function with these numbers
    private static void CheckNumbers(Expression f, Expression center, params Binding[] values)
    {
        Expression Insert(Expression e) => values.Aggregate(e, (x, v) => x.Substitute(v.Name, Expression.Constant(v.Value))).Tidy();
        var series = LaurentCases(f, z, center, -4, 4).For(values);
        var expected = Laurent(Insert(f), z, new ComplexOf<Rational>(Insert(center).Evaluate(), Rational.Zero), -4, 4);
        for (int n = -4; n <= 4; n++)
        {
            Assert.Equal(expected.Coefficient(n).Evaluate(), series.Coefficient(n).Evaluate());
        }
    }

    [Fact]
    public void Simple_and_double_pole()
    {
        // 1/(z(z - a)) = -1/(a z) - 1/a^2 - z/a^3 - ... ; for a = 0 it is 1/z^2
        var cases = LaurentCases(1 / (z * (z - a)), z, Zero, -2, 1);
        Assert.Equal(2, cases.Count);
        Assert.Equal(["a ≠ 0", "a = 0"], cases.Select(Conditions));
        Assert.Equal([1, 2], cases.Select(c => c.Value.PoleOrder));
        Assert.Equal([-1, 0, 1], cases[0].Value.Terms.Select(t => t.Power));
        foreach (var (n, power) in new[] { (-1, 1), (0, 2), (1, 3) })
        {
            Assert.True(SymbolicEqual(-1 / Expression.Pow(a, power), cases[0].Value.Coefficient(n).Real));
        }

        var only = Assert.Single(cases[1].Value.Terms);
        Assert.Equal((-2, Rational.One), (only.Power, only.Coefficient.Real.Evaluate()));
        Assert.Throws<ArgumentOutOfRangeException>(() => cases[0].Value.Coefficient(2));
    }

    [Fact]
    public void Letter_as_centre_and_imaginary_centre()
    {
        // z/(z - a)^2 = a/(z - a)^2 + 1/(z - a), for every a
        var shifted = Assert.Single(LaurentCases(z / Expression.Pow(z - a, 2), z, a, -3, 3));
        Assert.Empty(shifted.Requirements);
        Assert.Equal(["a", "1"], shifted.Value.Terms.Select(t => t.Coefficient.Real.ToString()));

        // 1/(z^2 + a^2) at ia: with w = z - ia, 1/(w(w + 2ia)) = 1/(2ia w) + 1/(4a^2) + ...; for a = 0 a double pole
        var cases = LaurentCases(1 / (z * z + a * a), z, i * a, -2, 0);
        Assert.Equal(["a ≠ 0", "a = 0"], cases.Select(Conditions));
        var c = cases.For(a.Is(3));
        Assert.Equal(new ComplexOf<Rational>(Rational.Zero, new Rational(-1, 6)), c.Coefficient(-1).Evaluate());
        Assert.Equal(new ComplexOf<Rational>(new Rational(1, 36), Rational.Zero), c.Coefficient(0).Evaluate());
        Assert.Equal(2, cases[1].Value.PoleOrder);
    }

    [Fact]
    public void Root_as_centre()
    {
        // 1/(z^2 - a) at sqrt a: residue 1/(2 sqrt a), constant term -1/(4a)
        var c = LaurentCases(1 / (z * z - a), z, Expression.Sqrt(a), -1, 0).For(a.Is(9));
        Assert.Equal(new Rational(1, 6), c.Coefficient(-1).Real.Evaluate());
        Assert.Equal(new Rational(-1, 36), c.Coefficient(0).Real.Evaluate());
    }

    [Fact]
    public void Every_case_agrees_with_the_series_for_numbers()
    {
        var two = 1 / ((z - a) * (z - b) * z);
        CheckNumbers(two, Zero, a.Is(2), b.Is(-3));
        CheckNumbers(two, Zero, a.Is(0), b.Is(5));
        CheckNumbers(two, Zero, a.Is(0), b.Is(0));
        CheckNumbers(two, a, a.Is(2), b.Is(-3));
        CheckNumbers(two, a, a.Is(2), b.Is(2));
        CheckNumbers(two, a, a.Is(0), b.Is(4));

        // the numerator vanishes together with the denominator: (z + a)/(z^2 + b z + a) at 0 for a = 0 is 1/(z + b)
        var both = (z + a) / (z * z + b * z + a);
        CheckNumbers(both, Zero, a.Is(3), b.Is(1));
        CheckNumbers(both, Zero, a.Is(0), b.Is(7));
        CheckNumbers(both, Zero, a.Is(0), b.Is(0));
    }

    [Fact]
    public void Denominators_of_the_coefficients_are_conditions()
    {
        // for b = 0 the function 1/(z - a/b) has no meaning, although b/(bz - a) has
        var cases = LaurentCases(1 / (z - a / b), z, Zero, -1, 1);
        Assert.All(cases, c => Assert.Contains("b ≠ 0", Conditions(c)));
        Assert.Throws<InvalidOperationException>(() => cases.For(a.Is(1), b.Is(0)));
    }

    [Fact]
    public void Other_functions_are_rejected()
    {
        Assert.Throws<NotSupportedException>(() => LaurentCases(Expression.Exp(z) / (z - a), z, a, -1, 1));
        Assert.Throws<ArgumentException>(() => LaurentCases(1 / z, z, z, -1, 1));
        Assert.Contains("LaurentCases", Assert.Throws<NotSupportedException>(() => Laurent(1 / (z - a), z, ComplexOf<Rational>.Zero, -1, 1)).Message);
    }

    private static bool SymbolicEqual(Expression x, Expression y) => (x - y).Simplify().IsZero;
}
