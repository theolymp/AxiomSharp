using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class SeriesLerchTests
{
    private static readonly Expression N = Expression.Variable("n");

    // the value of the closed form against a partial sum whose tail is below the tolerance
    private static void Check(string term, int start, int terms, double tolerance)
    {
        var sum = SeriesAnalysis.Sum(Expression.Parse(term), N, start);
        Assert.NotNull(sum);
        var summand = Expression.Parse(term);
        double partial = 0, previous = 0;
        for (int k = start; k < start + terms; k++)
        {
            previous = partial;
            partial += summand.Evaluate(EvaluationContext.Empty.WithDigits(20).With("n", k)).ToDouble();
        }

        // alternating, monotone terms: the mean of two neighbouring partial sums has a much smaller error
        Assert.Equal((partial + previous) / 2, sum!.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble(), tolerance);
    }

    [Theory]
    [InlineData("(-1/2)^n / (4*n + 1)", 0, 60)]
    [InlineData("(-1/3)^n / (4*n + 3)", 0, 40)]
    [InlineData("(-1/2)^n / (6*n + 5)", 1, 60)]
    [InlineData("(-1/2)^n / (13*n + 2)", 0, 60)]
    [InlineData("(1/2)^n / (13*n + 1)", 0, 60)]
    public void LongShiftDenominatorsAndNegativeRatios(string term, int start, int terms) => Check(term, start, terms, 1e-12);

    [Theory]
    [InlineData("(-1)^n / (n^2 + 1)", 0)]
    [InlineData("(-1)^n / (n^2 + 1)", 3)]
    [InlineData("(-1)^n / (n^2 - 4*n + 6)", 1)]
    [InlineData("(-1)^n * (2*n + 1) / (n^2 + n + 1)", 0)]
    [InlineData("(-1)^n * (2*n - 5) / (n^2 - 5*n + 9)", -2)]
    [InlineData("(-1)^n / ((n^2 + 2) * (n^2 + 3))", 1)]
    public void AlternatingSumsOverConjugatePoles(string term, int start) => Check(term, start, 4000, 1e-6);

    [Theory]
    [InlineData("(-1)^n * n / (n^2 + 1)")]           // integer real part needs a constant numerator
    [InlineData("(-1)^n / (n^2 + n + 1)")]           // half-integer real part needs a multiple of 2n + 1
    [InlineData("(1/2)^n / (n^2 + 1)")]              // a Lerch function of a complex argument
    public void WithoutAnElementaryFormThereIsNoValue(string term) => Assert.Null(SeriesAnalysis.Sum(Expression.Parse(term), N, 1));

    [Fact]
    public void ADivergentPartMakesTheSumDiverge()
    {
        // n^2/2^n and 1/3^n converge by the ratio test, the harmonic series does not
        var result = SeriesAnalysis.Test(Expression.Parse("n^2/2^n + 1/n - 1/3^n"), N);
        Assert.Equal(Convergence.Divergent, result.Convergence);
        Assert.Equal(Convergence.Convergent, SeriesAnalysis.Test(Expression.Parse("n^2/2^n - 1/3^n"), N).Convergence);
        // 1/n - 1/(n+1) converges although both parts diverge
        Assert.NotEqual(Convergence.Divergent, SeriesAnalysis.Test(Expression.Parse("1/n - 1/(n + 1)"), N).Convergence);
    }
}
