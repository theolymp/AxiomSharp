using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Sums x^n P(n)/Q(n) with repeated poles. The closed forms are compared with partial sums: for |x| &lt; 1 the tail after N terms
/// is below |x|^N/(1 - |x|) times the term size, for the alternating series it is below the first omitted term of the averaged sums.
/// </summary>
public class SeriesPolyLogTests
{
    private static readonly Expression n = Expression.Variable("n");
    private static Rational R(long p, long q = 1) => new(p, q);
    private static Expression C(Rational r) => Expression.Constant(r);

    private static Rational Value(Expression sum) => sum.Evaluate(EvaluationContext.Of().WithDigits(45));

    private static void Close(Rational expected, Rational actual, int digits) =>
        Assert.True(Rational.Abs(expected - actual) < 1 / Rational.Pow(10, digits), $"{expected.ToDouble()} != {actual.ToDouble()}");

    private static Rational Partial(Func<int, Rational> term, int from, int to)
    {
        var s = Rational.Zero;
        for (int k = from; k <= to; k++)
        {
            s += term(k);
        }

        return s;
    }

    [Fact]
    public void Geometric_terms_with_repeated_poles()
    {
        // tail beyond 200 terms is below 2^-200 < 1e-60
        var cases = new (Rational X, Expression Factor, Func<int, Rational> F, int Start)[]
        {
            (R(1, 2), 1 / (n * n), k => R(1, k * k), 1),
            (R(1, 3), 1 / Expression.Pow(n + 2, C(3)), k => 1 / Rational.Pow(k + 2, 3), 0),
            (R(-1, 2), (n * n * n + 1) / (n * n * Expression.Pow(n + 1, C(2))), k => (Rational.Pow(k, 3) + 1) / Rational.Pow((long)k * (k + 1), 2), 1),
            (R(1, 4), 1 / Expression.Pow(2 * n + 1, C(2)), k => 1 / Rational.Pow(2 * k + 1, 2), 0),
            (R(1, 2), 1 / Expression.Pow(n - R(7, 2), C(2)), k => 1 / Rational.Pow(k - R(7, 2), 2), 2),
        };
        foreach (var (x, rest, f, start) in cases)
        {
            var sum = SeriesAnalysis.Sum(Expression.Pow(C(x), n) * rest, n, start);
            Assert.NotNull(sum);
            Close(Partial(k => Rational.Pow(x, k) * f(k), start, 200), Value(sum), 30);
        }
    }

    [Fact]
    public void Alternating_terms_with_repeated_poles()
    {
        // the mean of two successive partial sums of a smooth alternating series has an error of the size of the term differences;
        // repeated averaging over 30 partial sums after 60 terms gives far more than the 20 digits asked for
        static Rational Accelerated(Func<int, Rational> term, int from)
        {
            var sums = new Rational[31];
            var s = Partial(term, from, 59);
            for (int i = 0; i < sums.Length; i++)
            {
                s += term(60 + i);
                sums[i] = s;
            }

            for (int length = sums.Length - 1; length > 0; length--)
            {
                for (int i = 0; i < length; i++)
                {
                    sums[i] = RationalMath.Round((sums[i] + sums[i + 1]) / 2, 60);
                }
            }

            return sums[0];
        }

        var cases = new (Expression Factor, Func<int, Rational> F, int Start)[]
        {
            (1 / Expression.Pow(n + 1, C(3)), k => 1 / Rational.Pow(k + 1, 3), 0),
            (1 / Expression.Pow(2 * n + 1, C(3)), k => 1 / Rational.Pow(2 * k + 1, 3), 0),       // β(3) = π³/32
            (1 / Expression.Pow(2 * n + 1, C(2)), k => 1 / Rational.Pow(2 * k + 1, 2), 0),       // Catalan's constant
            (1 / (n * Expression.Pow(3 * n + 1, C(2))), k => 1 / (k * Rational.Pow(3 * k + 1, 2)), 1),
        };
        foreach (var (rest, f, start) in cases)
        {
            var sum = SeriesAnalysis.Sum(Expression.Pow(C(-1), n) * rest, n, start);
            Assert.NotNull(sum);
            Close(Accelerated(k => (k % 2 == 0 ? 1 : -1) * f(k), start), Value(sum), 20);
        }

        var beta = SeriesAnalysis.Sum(Expression.Pow(C(-1), n) / Expression.Pow(2 * n + 1, C(3)), n, 0)!;
        Close(Rational.Pow(RationalMath.Pi(45), 3) / 32, Value(beta), 40);
    }

    [Fact]
    public void Lerch_cases_stay_unevaluated()
    {
        // shift 1/3 needs polylogarithms at complex arguments, (-1/2)^n with shift 1/2 an inverse tangent integral
        Assert.Null(SeriesAnalysis.Sum(Expression.Pow(C(R(1, 2)), n) / Expression.Pow(3 * n + 1, C(2)), n, 0));
        Assert.Null(SeriesAnalysis.Sum(Expression.Pow(C(R(-1, 2)), n) / Expression.Pow(2 * n + 1, C(2)), n, 0));
    }
}
