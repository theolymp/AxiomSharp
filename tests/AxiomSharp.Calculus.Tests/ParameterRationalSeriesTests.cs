using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ParameterRationalSeriesTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression A = Expression.Variable("a");

    // exact psi and its derivatives up to a constant of the residue class: psi^(m)(x) - psi^(m)(x - floor x) is the sum of
    // (-1)^m m! / y^(m+1) over the steps y between them
    private static readonly EvaluationContext Recurrence = Enumerable.Range(0, 4).Aggregate(EvaluationContext.Empty, (context, m) =>
        context.WithFunction(m == 0 ? "digamma" : $"polygamma{m}", x =>
        {
            var value = Rational.Zero;
            var start = x - Rational.Floor(x);
            var (low, high, sign) = x < start ? (x, start, -1) : (start, x, 1);
            for (var y = low; y < high; y += 1)
            {
                value += y.IsZero ? Rational.Zero : sign * (m % 2 == 0 ? 1 : -1) * new[] { 1, 1, 2, 6 }[m] * Rational.Pow(y, -(m + 1));
            }

            return value;
        }));

    // S(from) - S(from + n) is the sum of the first n terms, whatever constants psi has on a residue class
    private static void CheckTail(Expression f, params Rational[] parameters)
    {
        var whole = SeriesAnalysis.Sum(f, K, 1);
        Assert.NotNull(whole);
        var tails = new[] { 2, 4, 7 }.ToDictionary(n => n, n => SeriesAnalysis.Sum(f, K, n));
        foreach (var a in parameters)
        {
            var context = Recurrence.With("a", a);
            foreach (var (start, tail) in tails)
            {
                var partial = Enumerable.Range(1, start - 1).Aggregate(Rational.Zero, (sum, n) => sum + f.Evaluate(context.With(K.Is(n))));
                Assert.NotNull(tail);
                Assert.Equal(partial, whole.Evaluate(context) - tail.Evaluate(context));
            }
        }
    }

    // k/(k+a)^3 = 1/(k+a)^2 - a/(k+a)^3 and similar decompositions; the term tends to 0 like 1/k^2 or faster
    [Fact]
    public void RationalTermsWithAParameterInTheDenominator()
    {
        Rational[] values = [new(3, 7), new(-2, 9), 5];
        CheckTail(1 / Expression.Pow(K + A, 2), values);
        CheckTail(K / Expression.Pow(K + A, 3), values);
        CheckTail(K / ((K + A) * (K + 1) * (K + 2)), values);
        CheckTail(K * K / Expression.Pow(2 * K + A, 4), values);
    }

    // zeta(2) = pi^2/6: at a = 0 the sum of 1/(k+a)^2 is polygamma1(1)
    [Fact]
    public void ValueWithDigits()
    {
        var sum = SeriesAnalysis.Sum(1 / Expression.Pow(K + A, 2), K, 1)!;
        AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        var value = sum.Evaluate(EvaluationContext.Empty.WithDigits(30).With("a", 0));
        var pi = RationalMath.Pi(40);
        Assert.True(Rational.Abs(value - pi * pi / 6) < Rational.Pow(10, -25));
    }

    // the term tends to 1/2, or behaves like 1/k: the series diverges and no sum is given
    [Fact]
    public void DivergentSeriesHaveNoSum()
    {
        Assert.Null(SeriesAnalysis.Sum(K / (2 * K + A), K, 1));
        Assert.Null(SeriesAnalysis.Sum(K / Expression.Pow(A * K + 1, 2), K, 1));
        Assert.Null(SeriesAnalysis.Sum(1 / (K + A), K, 1));
    }
}
