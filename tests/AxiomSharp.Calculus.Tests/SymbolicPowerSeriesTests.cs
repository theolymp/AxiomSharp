using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class SymbolicPowerSeriesTests
{
    private static readonly Expression a = Expression.Variable("a");
    private static readonly Expression n = Expression.Variable("n");

    private static Rational At(Expression e, Rational value)
        => e.Evaluate(EvaluationContext.Empty.WithDigits(50).With("a", value));

    private static void Close(Rational expected, Rational actual)
        => Assert.True(Rational.Abs(expected - actual) < Rational.Pow(10, -12), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    // independent route: the partial sum, long enough for |x| <= 3/5
    private static Rational Partial(Func<int, Rational> coefficient, Rational x, int start)
    {
        Rational sum = 0, power = Rational.Pow(x, start);
        for (int k = start; k < start + 90; k++, power *= x)
        {
            sum += coefficient(k) * power;
        }

        return sum;
    }

    public static TheoryData<string, int> Terms => new() { { "log", 1 }, { "shifted", 0 }, { "polynomial", 2 }, { "mixed", 3 } };

    [Theory]
    [MemberData(nameof(Terms))]
    public void ParametricRatioWithIntegerPoles(string kind, int start)
    {
        var (term, coefficient) = kind switch
        {
            "log" => (Expression.Pow(a, n) / n, (Func<int, Rational>)(k => new Rational(1, k))),
            "shifted" => (Expression.Pow(a, n) / ((n + 1) * (n + 3)), k => new Rational(1, (k + 1) * (k + 3))),
            "polynomial" => (n * n * Expression.Pow(a, n), k => k * k),
            _ => ((n * n * n + 1) * Expression.Pow(a, n) / (n * (n - 1)), k => new Rational(k * k * k + 1, k * (k - 1))),
        };
        start = kind == "mixed" ? 2 : start;
        var sum = SeriesAnalysis.SumCases(term, n, start)!;
        Assert.Contains("convergence", sum.Requirements.Select(r => r.Reason));
        foreach (var value in new Rational[] { new(3, 5), new(-1, 2), new(1, 7) })
        {
            Close(Partial(coefficient, value, start), At(sum.Value, value));
        }
    }

    [Fact]
    public void HalfIntegerPolesNeedAPositiveParameter()
    {
        foreach (var start in new[] { 0, 3 })
        {
            var sum = SeriesAnalysis.SumCases(Expression.Pow(a, n) / ((2 * n - 1) * (2 * n + 3)), n, start)!;
            Assert.Equal(2, sum.Requirements.Length);
            Close(Partial(k => new Rational(1, (2 * k - 1) * (2 * k + 3)), new(2, 5), start), At(sum.Value, new(2, 5)));
        }
    }

    [Fact]
    public void IrrationalRatiosAreCheckedAndNeedNoCondition()
    {
        // x = sqrt(2) - 1 and x = -1/sqrt(3)
        foreach (var x in new Expression[] { Expression.Sqrt(2) - 1, -1 / Expression.Sqrt(3) })
        {
            var value = At(x, 0);
            var integer = SeriesAnalysis.Sum(Expression.Pow(x, n) / (n * (n + 2)), n, 1)!;
            Close(Partial(k => new Rational(1, k * (k + 2)), value, 1), At(integer, 0));
            var odd = SeriesAnalysis.Sum(Expression.Pow(x, n) / (2 * n + 1), n, 0)!;
            Close(Partial(k => new Rational(1, 2 * k + 1), value, 0), At(odd, 0));
        }
    }

    [Fact]
    public void NothingProvedStaysNull()
    {
        Assert.Null(SeriesAnalysis.Sum(Expression.Pow(a, n) / n, n, 1));                        // needs a condition
        Assert.Null(SeriesAnalysis.Sum(Expression.Pow(Expression.Sqrt(2), n) / n, n, 1));       // diverges
        Assert.Contains("polylog2", SeriesAnalysis.SumCases(Expression.Pow(a, n) / (n * n), n, 1)!.Value.ToString());   // dilogarithm
        Assert.Null(SeriesAnalysis.SumCases(Expression.Pow(a, n) / ((3 * n + 1) * (3 * n + 1)), n, 0));
        Assert.Null(SeriesAnalysis.SumCases(Expression.Pow(a, n) / (13 * n + 1), n, 0));
        Assert.Null(SeriesAnalysis.SumCases(Expression.Pow(a, n) / (n - 3), n, 1));             // pole in the range
    }
}
