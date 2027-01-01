using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class SeriesPolePairAndGeometricTests
{
    private static readonly Expression K = Expression.Variable("k");
    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 20));

    private static Expression H(int p, int q) => Expression.Pow(new Rational(p, q), K);

    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(40));

    private static Rational Term(Expression f, int k) => f.Evaluate(EvaluationContext.Empty.With("k", k));

    private static void Close(Rational expected, Expression? actual) =>
        Assert.True(actual is not null && Rational.Abs(expected - Value(actual)) < Tolerance, $"expected {expected.ToDouble()}, got {actual}");

    // The tail of a rational series has an expansion in powers of 1/(N + 1/2), so Richardson extrapolation (Neville's scheme
    // at 0) of exact partial sums S_N at N = 60, 66, …, 180 gives the value to far more than 20 digits.
    private static Rational Extrapolated(Expression f, int start)
    {
        var (nodes, values) = (new List<Rational>(), new List<Rational>());
        var sum = Rational.Zero;
        for (int k = start; k <= 180; k++)
        {
            sum += Term(f, k);
            if (k >= 60 && k % 6 == 0)
            {
                nodes.Add(1 / (k + new Rational(1, 2)));
                values.Add(sum);
            }
        }

        for (int level = 1; level < nodes.Count; level++)
        {
            for (int i = 0; i < nodes.Count - level; i++)
            {
                values[i] = (nodes[i + level] * values[i] - nodes[i] * values[i + 1]) / (nodes[i + level] - nodes[i]);
            }
        }

        return values[0];
    }

    // |x| ≤ 1/2 and |P/Q| ≤ 200 for k ≤ 200: the tail after k = 200 is below 1e-55
    private static Rational Partial(Expression f, int start) =>
        Enumerable.Range(start, 200 - start).Aggregate(Rational.Zero, (s, k) => s + Term(f, k));

    // Euler's transformation: Σ_{m≥0} (-1)^m/(m + a) = Σ_{j≥0} j!/(2^{j+1} a (a+1) ⋯ (a+j)) for a > 0, terms below 2^-j
    private static Rational Alternating(Rational a)
    {
        var term = 1 / (2 * a);
        var sum = term;
        for (int j = 1; j < 90; j++)
        {
            term *= j / (2 * (a + j));
            sum += term;
        }

        return sum;
    }

    [Fact]
    public void PolePairsWhoseRealPartsCancel()
    {
        var k2 = K * K;
        foreach (var (f, start) in new (Expression, int)[]
        {
            (1 / (k2 * k2 + 4), 1), (k2 / (k2 * k2 + 4), 1), (1 / (k2 * k2 + k2 + 1), 1), (1 / Expression.Pow(k2 + 1, 2), 1),
            (1 / Expression.Pow(k2 + 1, 3), 0), (1 / Expression.Pow(k2 + K + 1, 2), 3), (1 / ((k2 + 1) * (k2 + 4)), -3),
            (1 / (k2 * k2 - 1), 2),
        })
        {
            var sum = SeriesAnalysis.Sum(f, K, start);
            Assert.DoesNotContain("RootSum", sum!.ToString());
            Assert.DoesNotContain("gamma", sum.ToString());
            Close(Extrapolated(f, start), sum);
        }

        // k⁴ + 4 = (k² + 2k + 2)(k² - 2k + 2) with the poles ∓1 ± i: the value is (π coth π - 1)/8
        var pi = RationalMath.Pi(45);
        var e = RationalMath.Exp(2 * pi, 45);
        Close((pi * (e + 1) / (e - 1) - 1) / 8, SeriesAnalysis.Sum(1 / (K * K * K * K + 4), K, 1));
    }

    // Poles x0 ± iω and 1 - x0 ± iω with a rational x0: the reflection formula gives the sum when the numerators are mirrored
    [Fact]
    public void MirroredPolePairs()
    {
        var a = Expression.Pow(K + new Rational(1, 4), 2) + 1;
        var b = Expression.Pow(K + new Rational(3, 4), 2) + 1;
        var c = Expression.Pow(3 * K + 1, 2) + 6;
        var d = Expression.Pow(3 * K + 2, 2) + 6;
        foreach (var (f, start) in new (Expression, int)[]
        {
            (1 / a + 1 / b, 0), (1 / a + 1 / b, 3), (1 / Expression.Pow(a, 2) + 1 / Expression.Pow(b, 2), 0),
            (1 / Expression.Pow(c, 3) + 1 / Expression.Pow(d, 3), 1),
        })
        {
            var sum = SeriesAnalysis.Sum(f.Simplify(), K, start);
            Assert.DoesNotContain("RootSum", sum!.ToString());
            Assert.DoesNotContain("gamma", sum.ToString());
            Close(Extrapolated(f, start), sum);
        }

        // one of the two alone keeps a digamma value
        Assert.Contains("RootSum", SeriesAnalysis.Sum(1 / a, K, 0)!.ToString());
    }

    [Fact]
    public void PolePairsWithoutAClosedForm()
    {
        // Re ψ(1 + i) remains: a sum over the poles
        Assert.Contains("digamma", SeriesAnalysis.Sum(1 / (K * (K * K + 1)), K, 1)!.ToString());
        // the real parts of the poles of different frequency do not cancel
        Assert.Contains("RootSum", SeriesAnalysis.Sum(1 / ((K * K + 1) * (K + 1) * (K + 2)), K, 1)!.ToString());
        Assert.Null(SeriesAnalysis.Sum(K / (K * K + 1), K, 1));                       // diverges
        Assert.Null(SeriesAnalysis.Sum(1 / ((K * K + 1) * (K - 3)), K, 1));           // pole at k = 3
        Close(Extrapolated(1 / ((K * K + 1) * (K * K + 1) * (K - 3) * (K - 3)), 4),
            SeriesAnalysis.Sum(1 / ((K * K + 1) * (K * K + 1) * (K - 3) * (K - 3)), K, 4));
    }

    [Fact]
    public void GeometricTermsOverLinearFactors()
    {
        foreach (var (f, start) in new (Expression, int)[]
        {
            (H(1, 2) / K, 1), (H(1, 3) / (K * (K + 1)), 1), (H(1, 4) / (2 * K + 1), 0), (H(-1, 3) / (2 * K - 3), 0),
            (H(1, 2) / (3 * K + 2), 0), (H(-1, 2) / (3 * K + 1), 1), (H(1, 2) / (4 * K + 1), 0), (H(1, 2) / (6 * K + 1), 2),
            (K * K * H(1, 2) / (K + 1), 2), (H(1, 2) / (K - 3), 5), (H(1, 2) / (K + 7), -2), ((2 * K + 1) * H(-1, 2) / (K * (K + 2)), 1),
        })
        {
            Close(Partial(f, start), SeriesAnalysis.Sum(f, K, start));
        }

        // Σ_{k≥1} x^k/(k(k+1)) = 1 + (1 - x) ln(1 - x)/x at x = 1/2 is 1 - ln 2
        Close(1 - RationalMath.Ln(2, 45), SeriesAnalysis.Sum(H(1, 2) / (K * (K + 1)), K, 1));
    }

    [Fact]
    public void AlternatingTermsWithRationalShifts()
    {
        var minus = Expression.Pow(-1, K);
        // Σ_{k≥s} (-1)^k/(qk + p) = (-1)^s/q · Σ_{m≥0} (-1)^m/(m + s + p/q)
        foreach (var (q, p, s) in new[] { (3, 1, 0), (4, 3, 2), (1, 5, -2), (2, 1, 0), (5, 2, 1), (3, -7, 1) })
        {
            var a = s + new Rational(p, q);
            var shift = Rational.Zero;
            var sign = s % 2 == 0 ? 1 : -1;
            for (; a.IsNegative; a += 1, sign = -sign)
            {
                shift += sign / (q * a);
            }

            Close(shift + sign * Alternating(a) / q, SeriesAnalysis.Sum(minus / (q * K + p), K, s));
        }

        // (k+1)/(k(k+2)) = (1/k + 1/(k+2))/2
        Close(-(Alternating(1) + Alternating(3)) / 2, SeriesAnalysis.Sum((K + 1) * minus / (K * (K + 2)), K, 1));
    }

    [Fact]
    public void GeometricTermsThatStayUnevaluated()
    {
        Assert.Null(SeriesAnalysis.Sum(H(1, 2) / (K - 3), K, 1));             // pole at k = 3
        Assert.Null(SeriesAnalysis.Sum(Expression.Pow(2, K) / K, K, 1));      // diverges
        Assert.Null(SeriesAnalysis.Sum(Expression.Pow(-1, K) * K / (K + 1), K, 1)); // terms do not tend to 0
        Assert.Null(SeriesAnalysis.Sum(H(1, 2) / Expression.Pow(3 * K + 1, 2), K, 0));   // a Lerch function
        Assert.Null(SeriesAnalysis.Sum(H(1, 2) / (K * K + 1), K, 1));         // complex poles
        Assert.Null(SeriesAnalysis.Sum(H(1, 2) / (61 * K + 1), K, 0));        // denominator of the shift above 60
    }

    [Fact]
    public void ConvergenceTestWithAGeometricFactorIsCheap()
    {
        // the ratio of successive terms tends to 1/2; the exact value of (1/2)^k at the far sample points would need gigabytes
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = SeriesAnalysis.Test(K * K * H(1, 2) / (K + 1), K);
        Assert.Equal(Convergence.Convergent, result.Convergence);
        Assert.Equal(ConvergenceTest.RatioTest, result.Test);
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 100_000_000);
        Assert.Equal(Convergence.Divergent, SeriesAnalysis.Test(K * K * H(3, 2) / (K + 1), K).Convergence);
    }
}
