using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class AlgebraicPoleSeriesTests
{
    private static readonly VariableExpression N = Expression.Variable("n");

    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    // Alternating series with terms decaying like 1/n^d: the mean of two neighbouring partial sums is off by about d/N^(d+1).
    private static void Check(string term, int start, double tolerance, bool elementary = false)
    {
        var f = Expression.Parse(term);
        var sum = SeriesAnalysis.Sum(f, N, start);
        Assert.NotNull(sum);
        Assert.Equal(!elementary, sum.ToString()!.Contains("gamma"));
        var compiled = f.Compile<double>(N);
        double partial = 0, previous = 0;
        for (int k = start; k <= start + 20_000; k++)
        {
            previous = partial;
            partial += compiled.Invoke(k);
        }

        Assert.Equal((partial + previous) / 2, Value(sum), tolerance);
    }

    [Theory]
    [InlineData("(-1)^n / (n^2 + n + 1)", 1)]
    [InlineData("(-1)^n * n / (n^2 + 1)", 1)]
    [InlineData("(-1)^n / (n^2 - 2)^2", 1)]
    [InlineData("(-1)^n / (n^2 + n - 1)^2", 0)]
    [InlineData("(-1)^n / (n^3 + 2)", 1)]
    [InlineData("(-1)^n / (n^4 + n + 1)^2", 3)]
    public void AlternatingSeriesOverAlgebraicPoles(string term, int start) => Check(term, start, 1e-7);

    [Theory]
    [InlineData("(-1)^n / (n^2 - 2)", 1)]
    [InlineData("(-1)^n / (n^2 - 2)", 5)]
    [InlineData("(-1)^n * (2*n + 1) / (n^2 + n - 1)", 0)]
    public void RealIrrationalPolePairsAlternatingAreElementary(string term, int start) => Check(term, start, 1e-7, elementary: true);

    // sum 1/(n^2 - t) = 1/(2t) - pi cot(pi sqrt t)/(2 sqrt t), sum 1/((2n+1)^2 - 4t) = pi tan(pi sqrt t)/(8 sqrt t) (partial fractions of cot and tan)
    [Theory]
    [InlineData("1/(n^2 - 2)", 1)]
    [InlineData("1/(n^2 - 3*n - 3/4)", 1)]
    [InlineData("1/(n^2 + n - 1)", 0)]
    public void RealIrrationalPolePairsAreElementary(string term, int start)
    {
        var f = Expression.Parse(term);
        var sum = SeriesAnalysis.Sum(f, N, start);
        Assert.NotNull(sum);
        Assert.DoesNotContain("gamma", sum.ToString());
        // tail sum over n > N of 1/(n^2 + b n + c) = 1/(N + (1 + b)/2) + O(N^-3)
        const int Terms = 20_000;
        var compiled = f.Compile<double>(N);
        double partial = 0;
        for (int k = start; k <= Terms; k++)
        {
            partial += compiled.Invoke(k);
        }

        double b = term.Contains("3*n") ? -3 : term.Contains("+ n") ? 1 : 0;
        Assert.Equal(partial + 1.0 / (Terms + (1 + b) / 2), Value(sum), 1e-9);
    }

    // geometric convergence: 200 terms are exact to far below the tolerance
    [Theory]
    [InlineData("1/n^2", 1)]
    [InlineData("1/n^3", 4)]
    [InlineData("1/(n + 3)^2", -1)]
    [InlineData("1/(2*n + 1)^2", 0)]
    [InlineData("n/(2*n - 3)^2", 4)]
    [InlineData("1/(2*n + 5)^3", -1)]
    public void PowerSeriesWithRepeatedPoles(string rational, int start)
    {
        var x = Expression.Variable("x");
        var f = Expression.Parse($"x^n * ({rational})");
        var cases = SeriesAnalysis.SumCases(f, N, start);
        Assert.NotNull(cases);
        foreach (var at in new[] { 0.3, 0.7 })
        {
            var compiled = Expression.Parse(rational).Compile<double>(N);
            double partial = 0;
            for (int k = start; k < start + 200; k++)
            {
                partial += compiled.Invoke(k) * Math.Pow(at, k);
            }

            var value = Value(cases.Value.Substitute(x, Expression.Constant(new Rational((int)Math.Round(at * 10), 10))));
            Assert.Equal(partial, value, 1e-9);
        }
    }
}
