using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class CreativeTelescopingTests
{
    private static readonly VariableExpression n = Expression.Variable("n");
    private static readonly VariableExpression k = Expression.Variable("k");

    private static Expression F(Expression a) => Expression.Function("factorial", a);

    private static Expression C(Expression a, Expression b) => F(a) / (F(b) * F(a - b));

    private static Expression Pow(Expression a, Expression b) => Expression.Pow(a, b);

    private static System.Numerics.BigInteger B(int a, int b) => Combinatorics.BinomialCoefficient(a, b);

    private static Rational Sum(int upper, Func<int, Rational> term)
        => Enumerable.Range(0, upper + 1).Aggregate(Rational.Zero, (s, i) => s + term(i));

    private static void CheckRecurrence(Expression f, int order, Func<int, Rational> sum)
    {
        var r = FiniteSums.Telescope(f, k, n);
        Assert.NotNull(r);
        Assert.Equal(order, r.Order);
        for (int m = r.ValidFrom; m < r.ValidFrom + 8; m++)
        {
            var total = Rational.Zero;
            for (int j = 0; j <= r.Order; j++)
            {
                total += r.Coefficients[j].Evaluate(m) * sum(m + j);
            }

            Assert.Equal(Rational.Zero, total);
        }
    }

    [Fact]
    public void SecondOrderSums()
    {
        // Franel numbers, sum of cubes of a binomial row; brute force from the binomial coefficients
        CheckRecurrence(Pow(C(n, k), 3), 2, m => Sum(m, i => new Rational(B(m, i) * B(m, i) * B(m, i))));
        CheckRecurrence(Pow(C(n, k), 2) * C(n + k, k), 2, m => Sum(m, i => new Rational(B(m, i) * B(m, i) * B(m + i, i))));
        // central trinomial coefficients: choose i pairs of +1 and -1
        CheckRecurrence(F(n) / (Pow(F(k), 2) * F(n - 2 * k)), 2, m => Sum(m / 2, i => new Rational(B(m, 2 * i) * B(2 * i, i))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CertificateHoldsInsideTheSupport(int kind)
    {
        // G(k+1) - G(k) = sum_j c_j F(n+j, k) with G = R F, evaluated away from the boundary of the support
        Expression f = kind == 0 ? Pow(C(n, k), 2) : kind == 1 ? Pow(C(n, k), 3) : k * C(n, k) * C(2 * n, k);
        Func<int, int, Rational> value = (m, i) => i < 0 || i > m ? Rational.Zero
            : kind == 0 ? new Rational(B(m, i) * B(m, i))
            : kind == 1 ? new Rational(B(m, i) * B(m, i) * B(m, i))
            : new Rational(i * B(m, i) * B(2 * m, i));
        var r = FiniteSums.Telescope(f, k, n)!;
        for (int m = 6; m <= 9; m++)
        {
            Rational R(int i) => r.Certificate.Evaluate(new Dictionary<string, Rational> { ["n"] = m, ["k"] = i });
            for (int i = 1; i < m - 1; i++)
            {
                var left = Rational.Zero;
                for (int j = 0; j <= r.Order; j++)
                {
                    left += r.Coefficients[j].Evaluate(m) * value(m + j, i);
                }

                Assert.Equal(left, R(i + 1) * value(m, i + 1) - R(i) * value(m, i));
            }
        }
    }

    public static TheoryData<int> ClosedCases => [0, 1, 2, 3, 4, 5];

    [Theory]
    [MemberData(nameof(ClosedCases))]
    public void FirstOrderRecurrencesGiveClosedForms(int kind)
    {
        (Expression f, Func<int, Rational> expected) = kind switch
        {
            // Vandermonde: sum C(n,k) C(2n,k) = C(3n,n)
            0 => (C(n, k) * C(2 * n, k), (Func<int, Rational>)(m => new Rational(B(3 * m, m)))),
            // Vandermonde: sum C(n,k) C(3n,k) = C(4n,n)
            1 => (C(n, k) * C(3 * n, k), m => new Rational(B(4 * m, m))),
            // sum C(2k,k) C(2n-2k,n-k) = 4^n
            2 => (C(2 * k, k) * C(2 * n - 2 * k, n - k), m => Rational.Pow(4, m)),
            3 => (Pow(k, 2) * Pow(C(n, k), 2), m => Sum(m, i => new Rational(i * i * B(m, i) * B(m, i)))),
            4 => (C(n, k) * C(n + k, k) * Pow(-1, k), m => m % 2 == 0 ? 1 : -1),
            _ => (Pow(C(n, k), 2) * Pow(3, n), m => Rational.Pow(3, m) * B(2 * m, m)),
        };
        var closed = FiniteSums.ClosedForm(f, k, 0, n);
        Assert.NotNull(closed);
        for (int m = Math.Max(closed.ValidFrom, 0); m < 9; m++)
        {
            Assert.Equal(expected(m), closed.Value.Evaluate(new Dictionary<string, Rational> { ["n"] = m }));
        }
    }

    [Fact]
    public void DixonHasOrderOne()
    {
        // sum (-1)^k C(2n,k)^3 = (-1)^n (3n)!/n!^3 runs up to 2n, so only the recurrence applies, not ClosedForm
        var dixon = Pow(-1, k) * Pow(C(2 * n, k), 3);
        CheckRecurrence(dixon, 1,
            m => Sum(2 * m, i => (i % 2 == 0 ? 1 : -1) * new Rational(B(2 * m, i) * B(2 * m, i) * B(2 * m, i))));
        Assert.Null(FiniteSums.ClosedForm(dixon, k, 0, n));
    }

    [Fact]
    public void NoRecurrenceWithoutNaturalBoundsOrOutsideTheForm()
    {
        // at k = -1 the quotient C(n,k)/(k+1) has the limit 1/(n+1), not 0
        Assert.Null(FiniteSums.Telescope(C(n, k) / (k + 1), k, n));
        // the same sum written so that it vanishes by itself includes k = -1, which is natural
        Assert.NotNull(FiniteSums.Telescope(F(n) / (F(k + 1) * F(n - k)), k, n));
        // no upper end of the support
        Assert.Null(FiniteSums.Telescope(C(n + k, k), k, n));
        // parameters other than n are not supported
        Assert.Null(FiniteSums.Telescope(C(n, k) * Pow(Expression.Variable("x"), k), k, n));
        // order 1 is not enough for the Franel numbers
        Assert.Null(FiniteSums.Telescope(Pow(C(n, k), 3), k, n, maxOrder: 1));
    }
}
