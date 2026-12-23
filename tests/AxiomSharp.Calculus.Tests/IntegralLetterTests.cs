using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class IntegralLetterTests
{
    private static readonly VariableExpression x = Expression.Variable("x"), c = Expression.Variable("c");
    private readonly VariableExpression a, b;

    public IntegralLetterTests()
    {
        var scope = new SymbolScope();
        scope.Positive(out a);
        scope.Positive(out b);
    }

    // the value with letters and the value after inserting a = 2, b = 3/2 first
    private void Same(Expression f, Rational? lower, Rational? upper)
    {
        Expression Put(Expression e) => e.Substitute(a, 2).Substitute(b, new Rational(3, 2));
        var found = ImproperIntegrals.Evaluate(f, x, lower, upper);
        Assert.True(found.Converges, $"{f}: {found.Reason}");
        if (found.Exact!.GetVariables().Count > 0)
        {
            Assert.Null(found.Value);
        }

        var numbers = ImproperIntegrals.Evaluate(Put(f), x, lower, upper);
        Assert.Equal(numbers.Value!.Value.ToDouble(), Put(found.Exact!).Evaluate().ToDouble(), 1e-9);
    }

    [Fact]
    public void Improper_integrals_with_positive_letters()
    {
        Same(Expression.Exp(-a * x), 0, null);
        Same(x * x * Expression.Exp(-a * x), 0, null);
        Same(Expression.Exp(-a * x) * Expression.Cos(b * x), 0, null);
        Same(x * Expression.Exp(-a * x) * Expression.Sin(b * x), 0, null);
        Same(1 / (x * x + a * a), null, null);
        Same(1 / (x * x + a), 0, null);
        Same(1 / Expression.Pow(x * x + a * x + a * a, 2), null, null);
        Same(Expression.Pow(x, -a - 1), 1, null);
        Same(1 / Expression.Pow(x + a, 2), 0, null);
    }

    [Fact]
    public void Letters_as_bounds()
    {
        // each value against the integral with a = 2, b = 3/2 inserted before
        void Check(Expression f, Expression? lower, Expression? upper)
        {
            Expression Put(Expression? e) => e is null ? null! : e.Substitute(a, 2).Substitute(b, new Rational(3, 2));
            var found = ImproperIntegrals.EvaluateBetween(f, x, lower, upper);
            Assert.True(found.Converges, $"{f} from {lower} to {upper}: {found.Reason}");
            var numbers = ImproperIntegrals.Evaluate(Put(f), x, (Put(lower) as Expression)?.Evaluate(), (Put(upper) as Expression)?.Evaluate());
            Assert.Equal(numbers.Value!.Value.ToDouble(), Put(found.Exact!).Evaluate().ToDouble(), 1e-9);
        }
        Check(Expression.Exp(-x), a, null);                          // e^{-a}
        Check(1 / (x * x), a, null);                                  // 1/a, needs a > 0
        Check(1 / Expression.Sqrt(x), 0, a);                          // 2√a: singular at 0, letter at the other end
        Check(Expression.Exp(-b * x), a, null);                       // e^{-ab}/b
        Check(Expression.Exp(x), null, a);                            // e^{a}
        Check(1 / Expression.Sqrt(x - a), a, a + b);                  // 2√b: singular at the letter bound
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.EvaluateBetween(1 / x, x, a, null).Convergence);
        // a bound of unknown sign leaves 1/x² undecided (the pole at 0 may lie inside)
        Assert.Equal(Convergence.Undecided, ImproperIntegrals.EvaluateBetween(1 / (x * x), x, c, null).Convergence);
        // so does an order of the bounds that is not known
        Assert.Equal(Convergence.Undecided, ImproperIntegrals.EvaluateBetween(1 / Expression.Sqrt(x), x, a, b).Convergence);
        // rational bounds take the usual way
        Assert.Equal(new Rational(1), ImproperIntegrals.EvaluateBetween(1 / (x * x), x, 1, null).Value);
    }

    [Fact]
    public void Gaussian_and_Dirichlet_integrals()
    {
        for (int n = 0; n <= 3; n++)
        {
            Same(Expression.Pow(x, n) * Expression.Exp(-a * x * x), 0, null);
        }

        Same(Expression.Exp(-a * x * x + b * x + 1), null, null);
        Same(x * x * Expression.Exp(-a * x * x), null, null);
        Same(Expression.Sin(b * x) / x, 0, null);
        // also exact without letters
        Assert.Equal(Math.Sqrt(Math.PI), ImproperIntegrals.Evaluate(Expression.Exp(-x * x), x, null, null).Exact!.Evaluate().ToDouble(), 1e-12);
    }

    [Fact]
    public void Conditions_and_divergence()
    {
        var two = ImproperIntegrals.Evaluate(1 / ((x * x + a * a) * (x * x + b * b)), x, null, null);
        // π/(ab(a + b)); the partial fractions need a ≠ b
        Assert.Equal(Math.PI / (2 * 3 * 5), two.Exact!.Evaluate(a.Is(2), b.Is(3)).ToDouble(), 1e-12);
        Assert.NotEmpty(two.Requirements);
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(a / x, x, 1, null).Convergence);
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(Expression.Exp(a * x), x, 0, null).Convergence);
    }

    [Fact]
    public void Missing_signs_leave_the_integral_undecided()
    {
        Assert.Equal(Convergence.Undecided, ImproperIntegrals.Evaluate(Expression.Exp(-c * x), x, 0, null).Convergence);
        Assert.Equal(Convergence.Undecided, ImproperIntegrals.Evaluate(1 / (x * x + c), x, null, null).Convergence);
        // a pole inside: 1/(x - a)²
        Assert.Equal(Convergence.Undecided, ImproperIntegrals.Evaluate(1 / Expression.Pow(x - a, 2), x, 0, null).Convergence);
    }

    [Fact]
    public void Antiderivatives_by_cases()
    {
        var f = (x + 2) / (Expression.Pow(x * x + 2 * x + c, 2) * (x - 3));
        var cases = Antiderivatives.IntegrateCases(f, x);
        foreach (var value in new Rational[] { 5, -2, 1 })
        {
            var F = cases.For(c.Is(value));
            var at = new Rational(7, 3);
            Assert.Equal(f.Evaluate(c.Is(value), x.Is(at)).ToDouble(), F.Differentiate(x).Evaluate(x.Is(at)).ToDouble(), 1e-12);
        }
        // a quintic with a letter: the sum of ln(x - α)/f'(α) over the roots of f = x^5 + cx + 1, while they are simple
        var quintic = 1 / (Expression.Pow(x, 5) + c * x + 1);
        var sum = Antiderivatives.IntegrateCases(quintic, x);
        foreach (var value in new Rational[] { 2, -3 })
        {
            var at = new Rational(1, 2);
            Assert.Equal(quintic.Evaluate(c.Is(value), x.Is(at)).ToDouble(), sum.For(c.Is(value)).Differentiate(x).Evaluate(x.Is(at)).ToDouble(), 1e-10);
        }
        // its square: the sum over the roots of the residues of ln(x - s)/f(s)^2, which are a logarithm and a pole -c/(x - α) per root;
        // the derivative of the antiderivative must give back the integrand 1/(x^5 + cx + 1)^2 at x = 1/2
        var squared = 1 / Expression.Pow(Expression.Pow(x, 5) + c * x + 1, 2);
        var twice = Antiderivatives.IntegrateCases(squared, x);
        foreach (var value in new Rational[] { 2, -3 })
        {
            var at = new Rational(1, 2);
            Assert.Equal(squared.Evaluate(c.Is(value), x.Is(at)).ToDouble(), twice.For(c.Is(value)).Differentiate(x).Evaluate(x.Is(at)).ToDouble(), 1e-10);
        }
        Assert.NotNull(Antiderivatives.TryIntegrate(1 / (a * x * x + b), x));
        Assert.Null(Antiderivatives.TryIntegrate(1 / (x * x + c), x));
    }

    [Fact]
    public void Roots_of_squares()
    {
        Assert.Equal(a + b, Expression.Sqrt(a * a + 2 * a * b + b * b).Simplify());
        Assert.Equal(5, Expression.Sqrt(4 * a * a + 4 * a + 1).Simplify().Evaluate(a.Is(2)));
        // the sign of a - b is open: |a - b|
        Assert.Equal(1, Expression.Sqrt(a * a - 2 * a * b + b * b).Simplify().Evaluate(a.Is(2), b.Is(3)));
        var other = Expression.Sqrt(a * a + b * b);
        Assert.Equal(5, other.Simplify().Evaluate(a.Is(3), b.Is(4)));
    }
}
