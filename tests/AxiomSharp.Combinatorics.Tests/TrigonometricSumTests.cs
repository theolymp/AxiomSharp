using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class TrigonometricSumTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression A = Expression.Variable("a");

    private static Expression Sin(Expression e) => Fn.Sin(e);

    private static Expression Cos(Expression e) => Fn.Cos(e);

    private static double At(Expression e, params (VariableExpression Variable, Rational Value)[] values) =>
        e.Evaluate(values.Aggregate(EvaluationContext.Empty.WithDigits(30), (c, v) => c.With(v.Variable.Name, v.Value))).ToDouble();

    private static void Near(double expected, double actual) =>
        Assert.True(Math.Abs(expected - actual) < 1e-9 * Math.Max(1, Math.Abs(expected)), $"{actual} instead of {expected}");

    // reference: the sum added term by term
    private static ClosedSum Check(Expression f, int from = 1, params (VariableExpression, Rational)[] values)
    {
        var sum = FiniteSums.ClosedForm(f, K, from, N);
        Assert.NotNull(sum);
        Assert.Equal(from - 1, sum.ValidFrom);
        double expected = 0;
        for (int n = from - 1; n <= from + 6; n++)
        {
            if (n >= from)
            {
                expected += At(f, [.. values, (K, n)]);
            }

            Near(expected, At(sum.Value, [.. values, (N, n)]));
        }

        return sum;
    }

    [Fact]
    public void WeightsAmplitudesAndFrequencies()
    {
        var x = (X, new Rational(7, 10));
        Check(K * Sin(K * X) + 3 * Cos(2 * K * X), 1, x);
        Check(Expression.Pow(K, 3) * Cos(K * X + 2) - Sin(X - 3 * K * X) / 5, -2, x);
        Check(A * Expression.Pow(K, 2) * Sin(K * X) + K * K, 0, x, (A, new Rational(-5, 3)));
        Check(Sin(K * X + A), 1, x, (A, new Rational(1, 3)));
    }

    [Fact]
    public void ProductsAndPowers()
    {
        var x = (X, new Rational(9, 10));
        Check(Expression.Pow(Sin(K * X), 2), 1, x);
        Check(K * Sin(K * X) * Cos(K * A) * Sin(2 * K * X), 1, x, (A, new Rational(1, 4)));
        Check(Expression.Pow(Cos(K), 3), 1);
    }

    [Fact]
    public void NumericFrequencies()
    {
        Check(K * Sin(K), 1);
        Check(Sin(K * Expression.Pi / 3) + Cos(K * Expression.Sqrt(Expression.Constant(2))), 0);
        // a multiple of 2 pi makes the wave constant: sum k cos(2 pi k) = n (n + 1)/2
        var whole = FiniteSums.ClosedForm(K * Cos(2 * Expression.Pi * K), K, 1, N)!;
        Assert.Equal(new Rational(55), whole.Value.Evaluate(N.Is(10)));
        Assert.Empty(whole.AngleCases);
        // sin^2 = (1 - cos 2x)/2 has a constant part
        Check(Expression.Pow(Sin(K * Expression.Pi / 4), 2), 1);
    }

    [Fact]
    public void OddMultiplesOfPiAlternate()
    {
        // cos(pi k) = (-1)^k: the sum from 0 to n is 1 for even n and 0 for odd n
        var sum = Check(Cos(Expression.Pi * K), 0);
        Assert.Contains("(-1)^", sum.Value.ToString());
        Assert.DoesNotContain("sin", sum.Value.ToString());
        Check(K * K * Cos(3 * Expression.Pi * K + 1) + K * Sin(K), -1);
        Check(Sin(Expression.Pi * K), 1);
    }

    [Fact]
    public void MultiplesOfTwoPiAreSeparateCases()
    {
        var sum = FiniteSums.ClosedForm(K * Cos(K * X) + Cos(2 * K * X), K, 1, N)!;
        Assert.Equal(3, sum.AngleCases.Count);
        // x = 0: sum (k + 1) = n (n + 3)/2
        var both = Assert.Single(sum.AngleCases, c => c.Frequencies.Count == 2);
        Near(65, At(both.Value, (N, 10), (X, 0)));
        // x = pi: only 2x is a multiple of 2 pi: sum (k (-1)^k + 1) over k <= 10 is 5 + 10
        var doubled = Assert.Single(sum.AngleCases, c => c.Frequencies.Count == 1 && !c.Frequencies[0].Equals(X));
        Near(15, At(doubled.Value.Substitute(X, Expression.Pi), (N, 10)));
    }

    [Fact]
    public void AffineUpperBoundAndForeignNames()
    {
        var sum = FiniteSums.ClosedForm(Sin(K * X), K, 1, 2 * N)!;
        Near(Enumerable.Range(1, 8).Sum(k => Math.Sin(k * 0.3)), At(sum.Value, (N, 4), (X, new Rational(3, 10))));
        var j = Expression.Variable("j");
        var other = FiniteSums.ClosedForm(K * Sin(j * X) + K, j, 1, N)!;
        Near((2 * (Math.Sin(0.3) + Math.Sin(0.6))) + 4,
            At(other.Value, (N, 2), (X, new Rational(3, 10)), (K, 2)));
    }

    [Fact]
    public void Unsupported()
    {
        // not a polynomial in k times waves, or a frequency that cannot be told from a multiple of 2 pi
        Assert.Null(FiniteSums.ClosedForm(Sin(K) / K, K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Sin(K * K), K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(2, K) * Sin(K), K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Sin(K * (Expression.Pi + 1)), K, 1, N));
    }
}
