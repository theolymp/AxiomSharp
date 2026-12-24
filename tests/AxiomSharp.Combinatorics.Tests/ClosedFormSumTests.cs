using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class ClosedFormSumTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression A = Expression.Variable("a");

    private static Expression Fact(Expression e) => Expression.Function("factorial", e);

    // reference: the sum added term by term
    private static void Check(Expression f, int from = 1, int count = 12, params (string, Rational)[] parameters)
    {
        var sum = FiniteSums.ClosedForm(f, K, from, N);
        Assert.NotNull(sum);
        for (int n = sum.ValidFrom; n <= sum.ValidFrom + count; n++)
        {
            var expected = Rational.Zero;
            for (int k = from; k <= n; k++)
            {
                expected += f.Evaluate([.. parameters.Select(p => Var(p)), K.Is(k), N.Is(n)]);
            }

            Assert.Equal(expected, sum.Value.Evaluate([.. parameters.Select(p => Var(p)), N.Is(n)]));
        }

        static Binding Var((string Name, Rational Value) p) => Expression.Variable(p.Name).Is(p.Value);
    }

    [Fact]
    public void PowerSums()
    {
        Check(Expression.Pow(K, 8));
        Check(K * K - 3 * K + 2, from: -4);
        Check(A * K + N, parameters: ("a", new Rational(3, 7)));
        // 1 + 2 + ... + 100
        Assert.Equal(new Rational(5050), FiniteSums.ClosedForm(K, K, 1, N)!.Value.Evaluate(N.Is(100)));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 3)]
    public void GeometricWithNumber(int p, int q)
    {
        var ratio = Expression.Constant(new Rational(p, q));
        Check(Expression.Pow(ratio, K));
        Check((K * K + 1) * Expression.Pow(ratio, K + 2), from: 0);
        Check(Expression.Pow(ratio, 2 * K) * K, from: -3);
    }

    [Fact]
    public void GeometricWithParameter()
    {
        var f = A * K * Expression.Pow(X, K);
        var sum = FiniteSums.ClosedForm(f, K, 1, N)!;
        var exception = Assert.Single(sum.Exceptions);
        Assert.Equal(X, Assert.Single(exception.Bases));
        foreach (var x in new Rational[] { 2, -1, new(1, 3), 0, 5 })
        {
            Check(f, parameters: [("a", 4), ("x", x)]);
        }

        // at x = 1 the sum is a n (n+1) / 2
        Assert.Equal(new Rational(4 * 55), exception.Value.Evaluate(A.Is(4), N.Is(10), X.Is(1)));
        Check(Expression.Pow(X, K) * Expression.Pow(2, K) * K * K, from: 0, parameters: ("x", 3));
        Check(Expression.Pow(X, 2 * K + 1) + K, parameters: ("x", new Rational(2, 5)));
    }

    [Fact]
    public void Gosper()
    {
        Check(1 / (K * (K + 1)));
        Check(1 / (K * (K + 2)));
        Check(1 / (K * (K + 1) * (K + 2)));
        Check((2 * K + 1) / (K * K * Expression.Pow(K + 1, 2)));
        Check(1 / (4 * K * K - 1), from: -3);
        Check(K * Fact(K), from: 0);
        Check((K + 1) * Fact(K + 1));
        Assert.Null(FiniteSums.ClosedForm(K * Fact(K + 1), K, 1, N));
        Check((K * K + 1) * Fact(K));
        Check(K / Fact(K + 1), from: 0);
        Check(Expression.Pow(2, K) * (K - 1) / (K * (K + 1)));
        Check(Fact(2 * K) / (Fact(K) * Fact(K) * Expression.Pow(4, K)), from: 0);
        Check(A * K * Fact(K), parameters: ("a", 3));
        Check(Fact(K + 1) - Fact(K), from: 0);
    }

    [Fact]
    public void AntidifferenceWithPoleNearTheLowerBound()
    {
        // t(k) = 1/(k(k-1)) - telescopes to 1 - 1/n for n >= 1
        Check(1 / (K * (K - 1)), from: 2);
        Check((K - 1) * Fact(K - 1));
    }

    [Fact]
    public void NoClosedForm()
    {
        Assert.Null(FiniteSums.ClosedForm(1 / K, K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(1 / (K * K), K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Fact(K), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(1 / Fact(K), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(2, K) / K, K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(X, K) / K, K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Fn.Sin(K), K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(1 / (K + A), K, 1, N));
    }

    [Fact]
    public void PolesAndArguments()
    {
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(1 / (K - 3), K, 1, N));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(1 / (K * (K + 1)), K, 0, N));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K, K, 1, K));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K / Expression.Constant(Rational.Zero), K, 1, N));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K / (K - K), K, 1, N));
    }

    [Fact]
    public void Limitations()
    {
        Assert.Null(FiniteSums.ClosedForm(Fact(N) / (Fact(K) * Fact(N - K)), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(X, K) / Fact(K), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(1 / K + 1 / (K + 1), K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(A / K - X / (K + 1), K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(1 / (K * (K + 300)), K, 1, N));
    }

    [Fact]
    public void WorkedSteps()
    {
        var solution = Steps.Capture(() => FiniteSums.ClosedForm(K * Fact(K), K, 1, N));
        Assert.Contains("Gosper", solution.ToString());
    }

    [Fact]
    public void SeveralParameterBasesEqualToOne()
    {
        var y = Expression.Variable("y");
        foreach (var (f, x, other) in new (Expression, int, int)[]
        {
            (Expression.Pow(X, K) + Expression.Pow(X, 2 * K), 1, 0),
            (Expression.Pow(X, K) + Expression.Pow(X, 2 * K), -1, 0),
            (Expression.Pow(X, K) + Expression.Pow(y, K), 1, 1),
            (Expression.Pow(X, K) + Expression.Pow(y, K), 3, 1),
        })
        {
            var sum = FiniteSums.ClosedForm(f, K, 1, N)!;
            Assert.Equal(3, sum.Exceptions.Count);
            Binding[] values = [X.Is(x), y.Is(other), N.Is(6)];
            var applies = Assert.Single(sum.Exceptions, c => sum.Exceptions.SelectMany(e => e.Bases).Distinct()
                .All(q => c.Bases.Contains(q) == (q.Evaluate(values) == 1)));
            var expected = Rational.Zero;
            for (int k = 1; k <= 6; k++)
            {
                expected += f.Evaluate([X.Is(x), y.Is(other), K.Is(k)]);
            }

            Assert.Equal(expected, applies.Value.Evaluate(values));
        }
    }

    [Fact]
    public void ZeroDivisorsExtremeBoundsAndBaseZero()
    {
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K / (A - A), K, 1, N));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K / (Expression.Constant(2) - 2), K, 1, N));
        Assert.Throws<ArgumentOutOfRangeException>(() => FiniteSums.ClosedForm(K, K, int.MinValue, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(0, K - 1), K, 1, N));
        // limitation: the factor x^(-1) of the formula is undefined at x = 0
        var shifted = FiniteSums.ClosedForm(Expression.Pow(X, K - 1), K, 1, N)!;
        Assert.Throws<DivideByZeroException>(() => shifted.Value.Evaluate(X.Is(0), N.Is(3)));
    }
}
