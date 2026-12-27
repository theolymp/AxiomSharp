using AxiomSharp.Core.Algebra;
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
        // order 1 is not enough for the Franel numbers
        Assert.Null(FiniteSums.Telescope(Pow(C(n, k), 3), k, n, maxOrder: 1));
    }

    private static readonly VariableExpression x = Expression.Variable("x");
    private static readonly VariableExpression a = Expression.Variable("a");
    private static readonly VariableExpression b = Expression.Variable("b");

    // C(t, m) = t (t-1) ... (t-m+1) / m!, the polynomial in t
    private static Rational Falling(Rational t, int m)
        => Enumerable.Range(0, m).Aggregate(Rational.One, (p, i) => p * (t - i) / (i + 1));

    public static TheoryData<int> ParameterCases => [0, 1, 2, 3, 4];

    [Theory]
    [MemberData(nameof(ParameterCases))]
    public void RecurrencesWithParameters(int kind)
    {
        // each sum is recomputed term by term at several parameter values, among them 0, negative and fractional ones
        (Expression f, int order, Func<int, Rational, Rational, Rational> term) = kind switch
        {
            // binomial theorem: (1+x)^n
            0 => (C(n, k) * Pow(x, k), 1, (Func<int, Rational, Rational, Rational>)((m, u, v) => Falling(m, 0)
                * Sum(m, i => Falling(m, i) * Rational.Pow(u, i)))),
            // Vandermonde: C(a+b, n)
            1 => (C(a, k) * C(b, n - k), 1, (m, u, v) => Sum(m, i => Falling(u, i) * Falling(v, m - i))),
            // (p + (1-p))^n = 1
            2 => (C(n, k) * Pow(x, k) * Pow(1 - x, n - k), 1,
                (m, u, v) => Sum(m, i => Falling(m, i) * Rational.Pow(u, i) * Rational.Pow(1 - u, m - i))),
            // Legendre-type sum with a recurrence of order two
            3 => (Pow(C(n, k), 2) * Pow(x, k), 2, (m, u, v) => Sum(m, i => Falling(m, i) * Falling(m, i) * Rational.Pow(u, i))),
            // a parameter in the polynomial part
            _ => ((k + a) * C(n, k), 1, (m, u, v) => Sum(m, i => (i + u) * Falling(m, i))),
        };

        var r = FiniteSums.Telescope(f, k, n);
        Assert.NotNull(r);
        Assert.Equal(order, r.Order);
        Assert.NotEmpty(r.Parameters);
        foreach (var (u, v) in new (Rational, Rational)[] { (3, 4), (0, -2), (new Rational(-5, 3), new Rational(1, 2)), (1, 7) })
        {
            for (int m = r.ValidFrom; m < r.ValidFrom + 6; m++)
            {
                Binding[] values = [n.Is(m), x.Is(u), a.Is(u), b.Is(v)];
                var total = Rational.Zero;
                for (int j = 0; j <= r.Order; j++)
                {
                    total += r.ParameterCoefficients[j].ToExpression().Evaluate(values) * term(m + j, u, v);
                }

                Assert.Equal(Rational.Zero, total);
            }
        }
    }

    [Fact]
    public void CertificateWithParametersHoldsInsideTheSupport()
    {
        // G(k+1) - G(k) = sum_j c_j F(n+j, k) with G = R F for F = C(n,k)^2 x^k
        var r = FiniteSums.Telescope(Pow(C(n, k), 2) * Pow(x, k), k, n)!;
        var u = new Rational(7, 3);
        Rational F(int m, int i) => Falling(m, i) * Falling(m, i) * Rational.Pow(u, i);
        for (int m = 6; m <= 8; m++)
        {
            Rational R(int i) => r.Certificate.Evaluate([n.Is(m), k.Is(i), x.Is(u)]);
            for (int i = 1; i < m - 1; i++)
            {
                var left = Rational.Zero;
                for (int j = 0; j <= r.Order; j++)
                {
                    left += r.ParameterCoefficients[j].ToExpression().Evaluate([n.Is(m), x.Is(u)]) * F(m + j, i);
                }

                Assert.Equal(left, R(i + 1) * F(m, i + 1) - R(i) * F(m, i));
            }
        }
    }

    [Fact]
    public void ParametersAndCoefficients()
    {
        var r = FiniteSums.Telescope(C(n, k) * Pow(x, k), k, n)!;
        Assert.Equal(["x"], r.Parameters);
        // Coefficients are univariate in n and therefore empty with parameters
        Assert.Empty(r.Coefficients);
        var plain = FiniteSums.Telescope(C(n, k), k, n)!;
        Assert.Empty(plain.Parameters);
        Assert.Equal(2, plain.Coefficients.Count);
        Assert.Equal(2, plain.ParameterCoefficients.Count);
        // a parameter in the exponent of the parameter base has no form here
        Assert.Null(FiniteSums.Telescope(C(n, k) * Pow(x, k + a), k, n));
    }

    [Fact]
    public void ALetterAsAMultipleInAnExponentIsANewParameter()
    {
        // binomial theorem: sum_k C(n,k) x^(ak) = (1 + x^a)^n, so S(n+1) = (1 + x^a) S(n);
        // with x^(2ak+1) it is x (1 + x^(2a))^n. Checked at x = 2/5 and a = 3.
        (Expression, Rational)[] cases =
        [
            (C(n, k) * Pow(x, a * k), 1 + Rational.Pow(2.Over(5), 3)),
            (C(n, k) * Pow(x, 2 * a * k + 1), 1 + Rational.Pow(2.Over(5), 6)),
        ];
        foreach (var (f, ratio) in cases)
        {
            var r = FiniteSums.Telescope(f, k, n)!;
            Assert.Equal(1, r.Order);
            var (parameter, value) = Assert.Single(r.Substitutions);
            Assert.Contains(parameter, r.Parameters); // x itself too where a factor x is left, as for x^(2ak+1)
            Assert.Equal(Pow(x, a), value);
            Binding[] at = [x.Is(2.Over(5)), a.Is(3), n.Is(4)];
            Assert.Equal(-ratio, r.Coefficient(0).Evaluate(at) / r.Coefficient(1).Evaluate(at));
        }

        // a numeric base: sum_k C(n,k) 2^(ak) = (1 + 2^a)^n, the ratio is 9 at a = 3
        var two = FiniteSums.Telescope(C(n, k) * Pow(2, a * k), k, n)!;
        Assert.Equal(-9, two.Coefficient(0).Evaluate(a.Is(3)) / two.Coefficient(1).Evaluate(a.Is(3)));
    }

    private static readonly VariableExpression m = Expression.Variable("m");

    // the parameter values: integers, negative and fractional ones; (u, v) stands for (a, b) and (m, x)
    private static readonly (Rational, Rational)[] GammaValues =
        [(7, 9), (12, 4), (new Rational(5, 3), new Rational(1, 2)), (new Rational(-7, 3), new Rational(22, 7))];

    // t (t-1) ... (t-j+1) / j! = C(t, j)
    private static Rational Choose(Rational t, int j) => Falling(t, j);

    public static TheoryData<int> ParametricClosedCases => [0, 1, 2, 3, 4];

    [Theory]
    [MemberData(nameof(ParametricClosedCases))]
    public void RecurrencesWithParametersGiveClosedForms(int kind)
    {
        AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        (Expression f, int from, Func<int, Rational, Rational, Rational> expected) = kind switch
        {
            // Vandermonde: sum C(n,k) C(m,n-k) = C(m+n, n)
            0 => (C(n, k) * C(a, n - k), 0, (Func<int, Rational, Rational, Rational>)((j, u, v) => Choose(u + j, j))),
            // Vandermonde: sum C(n,k) C(m,k) = sum C(n,k) C(m,m-k) = C(m+n, n)
            1 => (C(n, k) * C(a, k), 0, (j, u, v) => Choose(u + j, j)),
            // Vandermonde with two parameters: sum C(a,k) C(b,n-k) = C(a+b, n)
            2 => (C(a, k) * C(b, n - k), 0, (j, u, v) => Choose(u + v, j)),
            // k C(n,k) = n C(n-1,k-1), then Vandermonde: n C(n+m-1, m) = n C(n+m-1, n-1)
            3 => (k * C(n, k) * C(a, n - k), 0, (j, u, v) => j == 0 ? 0 : j * Choose(u + j - 1, j - 1)),
            // the parameter x as a base that does not depend on k: x^n C(n+m, n)
            _ => (C(n, k) * C(a, n - k) * Pow(b, n), 0, (j, u, v) => Rational.Pow(v, j) * Choose(u + j, j)),
        };

        var closed = FiniteSums.ClosedForm(f, k, from, n);
        Assert.NotNull(closed);
        var context = EvaluationContext.Empty.WithDigits(30);
        foreach (var (u, v) in GammaValues)
        {
            for (int j = Math.Max(closed.ValidFrom, 0); j < 7; j++)
            {
                Rational value;
                try
                {
                    value = closed.Value.Evaluate(context.With(n.Is(j), a.Is(u), b.Is(v)));
                }
                catch (ArgumentException) when (u.IsInteger && v.IsInteger)
                {
                    // a pole of a gamma function
                    continue;
                }

                var sum = expected(j, u, v);
                Assert.True(Rational.Abs(value - sum) <= (Rational.Abs(sum) + 1) * Rational.Pow(10, -20), $"n={j}, {u}, {v}: {value} != {sum}");
            }
        }
    }

    [Fact]
    public void SumsWithoutHypergeometricClosedFormStayNull()
    {
        // recurrence of order two
        Assert.Null(FiniteSums.ClosedForm(Pow(C(n, k), 2) * Pow(x, k), k, 0, n));
        // the parameter factorial has no partner: the initial value is not rational in a
        Assert.Null(FiniteSums.ClosedForm(C(n, k) / F(a + k), k, 0, n));
    }

    [Fact]
    public void ConstantExponentPartsOfParameterBases()
    {
        // sum C(n,k) x^(k-1) = (1+x)^n / x, the same recurrence as for x^k
        var shifted = FiniteSums.Telescope(C(n, k) * Pow(x, k - 1), k, n);
        var plain = FiniteSums.Telescope(C(n, k) * Pow(x, k), k, n)!;
        Assert.NotNull(shifted);
        Assert.Equal(plain.ParameterCoefficients, shifted.ParameterCoefficients);
        CheckParametric(C(n, k) * Pow(x, k - 2) * Pow(x + 1, n - 3),
            (j, u) => Sum(j, i => Falling(j, i) * Rational.Pow(u, i - 2) * Rational.Pow(u + 1, j - 3)));
        CheckParametric(C(n, k) * Pow(x / (x + 1), k + 2),
            (j, u) => Sum(j, i => Falling(j, i) * Rational.Pow(u / (u + 1), i + 2)));
        // terms with different constant parts share the factorials: x^(k-1) + x^k
        CheckParametric(C(n, k) * (Pow(x, k - 1) + Pow(x, k)),
            (j, u) => Sum(j, i => Falling(j, i) * (Rational.Pow(u, i - 1) + Rational.Pow(u, i))));
        CheckParametric(C(n, k) / Pow(x, k + 2), (j, u) => Sum(j, i => Falling(j, i) * Rational.Pow(u, -i - 2)));
    }

    // Falling(j, i) is C(j, i)
    private static void CheckParametric(Expression f, Func<int, Rational, Rational> sum)
    {
        var r = FiniteSums.Telescope(f, k, n);
        Assert.NotNull(r);
        foreach (var u in new Rational[] { 3, new Rational(-5, 3), new Rational(1, 7) })
        {
            for (int j = r.ValidFrom; j < r.ValidFrom + 6; j++)
            {
                var total = Rational.Zero;
                for (int i = 0; i <= r.Order; i++)
                {
                    total += r.ParameterCoefficients[i].ToExpression().Evaluate([n.Is(j), x.Is(u)]) * sum(j + i, u);
                }

                Assert.Equal(Rational.Zero, total);
            }
        }
    }

    [Fact]
    public void ParametricClosedFormOfAShiftedBase()
    {
        // sum C(n,k) C(a,n-k) x^(-2) = C(a+n, n) / x^2, defined for x != 0
        AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
        var closed = FiniteSums.ClosedForm(C(n, k) * C(a, n - k) * Pow(x, n - 2), k, 0, n);
        Assert.NotNull(closed);
        Assert.NotEmpty(closed.Requirements);
        // a = 4, x = 3, n = 2: C(6, 2) = 15, times 3^0
        Assert.Equal(15, closed.Value.Evaluate([n.Is(2), a.Is(4), x.Is(3)]));
    }

    [Fact]
    public void OrderFour()
    {
        // S(n) = sum C(n,4k) 2^k = sum over the fourth roots t of 2 of (1+t)^n / 4, so (r-1)^4 = 2 is the
        // characteristic equation: S(n+4) - 4 S(n+3) + 6 S(n+2) - 4 S(n+1) - S(n) = 0, and no lower order
        var f = F(n) / (F(4 * k) * F(n - 4 * k)) * Pow(2, k);
        Assert.Null(FiniteSums.Telescope(f, k, n, maxOrder: 3));
        CheckRecurrence(f, 4, j => Sum(j / 4, i => new Rational(B(j, 4 * i)) * Rational.Pow(2, i)));
        Assert.Equal([-1, -4, 6, -4, 1], FiniteSums.Telescope(f, k, n)!.Coefficients.Select(c => c.Evaluate(0)));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    public void MultipleOfTheIndexInAFactorial(int c, int order)
        => CheckRecurrence(Pow(-1, k) * C(n, k) * C(c * k, n), order,
            // sum_k (-1)^k binom(n, k) binom(ck, n) = (-c)^n
            m => Rational.Pow(-c, m));

    [Fact]
    public void SumOverTheRangeOfTheDenominators()
    {
        // sum_{0 <= k <= n/2} binom(n - k, k) = F(n + 1), a Fibonacci number
        CheckRecurrence(C(n - k, k), 2, m => Sum(m / 2, i => B(m - i, i)));
        // sum_{0 <= k <= n/2} binom(n - k, k) 2^k = (2^(n+1) + (-1)^n)/3
        CheckRecurrence(C(n - k, k) * Pow(2, k), 2, m => (Rational.Pow(2, m + 1) + Rational.Pow(-1, m)) / 3);
        // sum_{0 <= k <= n/3} binom(n - 2k, k): S(n + 3) = S(n + 2) + S(n)
        CheckRecurrence(C(n - 2 * k, k), 3, m => Sum(m / 3, i => B(m - 2 * i, i)));
    }

    [Fact]
    public void RangeWithoutVanishingBoundaryIsRejected()
    {
        // without the factor at the upper end the certificate does not vanish there
        Assert.Null(FiniteSums.Telescope(F(n - k) / F(n - 2 * k), k, n));
        Assert.Null(FiniteSums.Telescope(C(n - k, k) / (k + 1), k, n));
    }
}
