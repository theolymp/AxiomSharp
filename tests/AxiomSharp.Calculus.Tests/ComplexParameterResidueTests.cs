using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Calculus.ComplexAnalysis;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Residues with i and letters in the coefficients. Expected values: partial fractions by hand, and the residues after inserting numbers.</summary>
public class ComplexParameterResidueTests
{
    private static readonly VariableExpression z = Expression.Variable("z"), a = Expression.Variable("a"), b = Expression.Variable("b"), i = Expression.Variable("i");

    private static string[] Conditions(Expression f) => [.. ResidueCalculus.ResidueCases(f, z).Select(c => string.Join(", ", c.Requirements.Select(r => r.Condition)))];

    // exactly one case holds, and it has the poles and residues of the function with the numbers inserted
    private static void CheckNumbers(Expression f, params Binding[] values)
    {
        Expression Insert(Expression e) => values.Aggregate(e, (x, v) => x.Substitute(v.Name, Expression.Constant(v.Value))).Tidy();
        static (double, double) Number(ComplexExpression e) => (Math.Round(e.Real.Evaluate(30).ToDouble(), 9) + 0.0, Math.Round(e.Imaginary.Evaluate(30).ToDouble(), 9) + 0.0);
        ComplexExpression Both(ComplexExpression e) => new(Insert(e.Real), Insert(e.Imaginary));
        var actual = ResidueCalculus.ResidueCases(f, z).For(values).Select(p => (Number(Both(p.Location)), p.Order, Number(Both(p.Residue)))).Order().ToList();
        var expected = ResidueCalculus.Residues(Insert(f), z).Select(p => (Number(p.Location), p.Order, Number(p.Residue))).Order().ToList();

        // the order belongs to general values: where the numerator vanishes, too, it is lower, or a point with residue 0 remains
        actual.RemoveAll(p => p.Item3 == (0, 0) && expected.All(e => e.Item1 != p.Item1));
        Assert.Equal(expected.Select(p => (p.Item1, p.Item3)), actual.Select(p => (p.Item1, p.Item3)));
        Assert.All(expected.Zip(actual), p => Assert.True(p.First.Order <= p.Second.Order));
    }

    [Fact]
    public void One_imaginary_pole()
    {
        // 1/(z - ia) has the residue 1 at ia, for every a
        var only = Assert.Single(ResidueCalculus.ResidueCases(1 / (z - i * a), z));
        Assert.Empty(only.Requirements);
        var pole = Assert.Single(only.Value);
        Assert.Equal(("0", "a", 1, "1", "0"), (pole.Location.Real.ToString(), pole.Location.Imaginary.ToString(), pole.Order, pole.Residue.Real.ToString(), pole.Residue.Imaginary.ToString()));
    }

    [Fact]
    public void A_real_and_an_imaginary_pole_never_meet()
        => Assert.Equal([""], Conditions(1 / ((z - i) * (z - a))));

    [Fact]
    public void Poles_that_meet_give_a_case()
    {
        var f = 1 / ((z - i * a) * (z - i));
        Assert.Equal(["a ≠ 1", "a = 1"], Conditions(f));
        CheckNumbers(f, a.Is(3));
        CheckNumbers(f, a.Is(1));

        // the pole ia is double, because z^2 + a^2 has it, too; for a = 0 there is a triple pole
        var g = 1 / ((z - i * a) * (z * z + a * a));
        Assert.Equal(["a ≠ 0", "a = 0"], Conditions(g));
        Assert.Equal([1, 2], ResidueCalculus.ResidueCases(g, z)[0].Value.Select(p => p.Order).Order());
        Assert.Equal(3, Assert.Single(ResidueCalculus.ResidueCases(g, z)[1].Value).Order);
        CheckNumbers(g, a.Is(-2));
    }

    [Fact]
    public void Every_case_agrees_with_the_residues_for_numbers()
    {
        var f = (z + i * b) / ((z - a - i * b) * (z - i) * z);
        foreach (var (p, q) in new[] { (2, 3), (0, 1), (0, 0), (0, 5), (1, 0), (-1, 1) })
        {
            CheckNumbers(f, a.Is(p), b.Is(q));
        }

        var g = (i * z + 1) / ((z * z + a) * (z - i * b));                 // roots ±i√a or ±√(-a)
        foreach (var (p, q) in new[] { (4, 1), (4, 2), (4, -2), (-9, 1), (-9, 0), (0, 1), (0, 0), (1, 1), (1, 3) })
        {
            CheckNumbers(g, a.Is(p), b.Is(q));
        }

        var h = 1 / ((a * z - i) * (z - b));                               // for a = 0 a pole goes to infinity
        foreach (var (p, q) in new[] { (2, 3), (0, 3), (-1, 0) })
        {
            CheckNumbers(h, a.Is(p), b.Is(q));
        }
    }

    [Fact]
    public void The_numerator_can_remove_a_pole()
    {
        // (z - i)/(z^2 + 1) = 1/(z + i)
        var pole = Assert.Single(Assert.Single(ResidueCalculus.ResidueCases(a * (z - i) / (z * z + 1), z)).Value);
        Assert.Equal(("-1", "a"), (pole.Location.Imaginary.ToString(), pole.Residue.Real.ToString()));
    }

    [Fact]
    public void Exponential_with_imaginary_rate()
    {
        // e^{ibz}/(z^2 + a^2) at ia: e^{-ab}/(2ia), the integrand of the Fourier integral
        var c = ResidueCalculus.ResidueCases(Expression.Exp(i * b * z) / (z * z + a * a), z).For(a.Is(2), b.Is(3));
        var up = c.Single(p => p.Location.Imaginary.Evaluate(a.Is(2)) == new Rational(2)).Residue;
        double At(Expression e) => e.Substitute("a", Expression.Constant(2)).Substitute("b", Expression.Constant(3)).Evaluate(30).ToDouble();
        Assert.Equal(0, At(up.Real), 12);
        Assert.Equal(-Math.Exp(-6) / 4, At(up.Imaginary), 12);

        // e^{iz}/(z - a)^2: the residue is the derivative i e^{ia}
        var twice = Assert.Single(Assert.Single(ResidueCalculus.ResidueCases(Expression.Exp(i * z) / Expression.Pow(z - a, 2), z)).Value);
        Assert.Equal(-Math.Sin(2), At(twice.Residue.Real), 12);
        Assert.Equal(Math.Cos(2), At(twice.Residue.Imaginary), 12);
    }

    [Fact]
    public void Unsupported_forms_are_rejected()
    {
        Assert.Throws<NotSupportedException>(() => ResidueCalculus.ResidueCases(1 / (z * z - i * a), z));               // roots of z^4 + a^2
        Assert.Throws<NotSupportedException>(() => ResidueCalculus.ResidueCases(1 / (z - Expression.Sqrt(i * a)), z));
        Assert.Throws<NotSupportedException>(() => LaurentCases(1 / (z - Expression.Sqrt(i * a)), z, Expression.Constant(0), -1, 1));
    }
}
