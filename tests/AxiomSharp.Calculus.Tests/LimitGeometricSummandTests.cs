using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Limits and convergence tests whose terms contain geometric summands: the sample points go up to $k = 2^{50}$, where the exact value of
/// $(1/2)^k$ has $2^{50}$ bits. The allocation bounds fail if such a value is ever built.
/// </summary>
public class LimitGeometricSummandTests
{
    private static readonly VariableExpression K = Expression.Variable("k");

    private static Expression G(int q) => Expression.Pow(Expression.Constant(new Rational(1, q)), K);

    private static T Cheap<T>(Func<T> compute)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = compute();
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 200_000_000);
        return result;
    }

    private static void AssertZero(Expression f)
    {
        var limit = Cheap(() => Limits.LimitAtInfinity(f, K));
        Assert.True(limit.Exists);
        Assert.True(Rational.Abs(limit.Value!.Value) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void SumsWithGeometricSummandsAreCheap()
    {
        // every summand tends to 0
        Expression[] terms = [K * K * G(2) + 1 / K - G(3), 1 / K - G(3), K * G(2) - 1 / (K * K), G(2) - G(3), K * K * G(2)];
        foreach (var term in terms)
        {
            AssertZero(term);
        }

        // harmonic series plus convergent ones: the whole series must not be reported convergent
        Assert.NotEqual(Convergence.Convergent, Cheap(() => SeriesAnalysis.Test(terms[0], K)).Convergence);
        Assert.NotEqual(Convergence.Convergent, Cheap(() => SeriesAnalysis.Test(terms[1], K)).Convergence);
        // k/2^k - 1/k^2 and 2^-k - 3^-k are differences of convergent series
        Assert.NotEqual(Convergence.Divergent, Cheap(() => SeriesAnalysis.Test(terms[2], K)).Convergence);
        Assert.Equal(Convergence.Convergent, Cheap(() => SeriesAnalysis.Test(terms[3], K)).Convergence);
    }

    [Fact]
    public void GeometricTermsInsideFunctionsAreCheap()
    {
        // ln(1 + 2^-k) -> ln 1 = 0; |2^-k - 1/k|/k -> 0
        AssertZero(Expression.Function("ln", 1 + G(2)));
        AssertZero(Expression.Abs(G(2) - 1 / K) / K);
        // 1 - 2^-k lies below 1 for every k, however close: its floor is 0, not 1
        AssertZero(Expression.Function("floor", 1 - G(2)));
    }
}
