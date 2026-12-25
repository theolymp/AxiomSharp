using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class ClosedFormProductTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");
    private static readonly VariableExpression X = Expression.Variable("x");

    private static Expression R(int p, int q = 1) => Expression.Constant(new Rational(p, q));

    // reference: the factors multiplied one by one
    private static void Check(Expression f, int from = 1, int count = 10, Rational? x = null)
    {
        var product = FiniteProducts.ClosedForm(f, K, from, N);
        Assert.NotNull(product);
        for (int n = product.ValidFrom; n <= product.ValidFrom + count; n++)
        {
            var expected = Rational.One;
            for (int k = from; k <= n; k++)
            {
                expected *= f.Evaluate(X.Is(x ?? 1), K.Is(k));
            }

            Assert.Equal(expected, product.Value.Evaluate(X.Is(x ?? 1), N.Is(n)));
        }
    }

    [Fact]
    public void Telescoping()
    {
        Check(1 - 1 / (K * K), from: 2);
        Check((K + 1) / K);
        Check(K / (K + 3), from: -2 + 3);
        Check((2 * K + 1) / (2 * K - 1), from: -3);
        Check((3 * K + 4) / (3 * K + 1), from: 0);
    }

    [Fact]
    public void Factorials()
    {
        Check(K);
        Check(K * K + 3 * K + 2, from: 0);
        Check((K + 5) / 2, from: -4);
        Check(K + R(1) / 2); // a number written as a quotient: the product of k + 1/2
        Check((2 * K - 1) / (2 * K));
        Check(2 * K + 7, from: -5);
        Check(1 - 1 / (4 * K * K));
        Check(Expression.Pow(K / (K + 1), 2) * (K + 4), from: 2);
    }

    [Fact]
    public void Powers()
    {
        Check(Expression.Pow(R(2), K));
        Check(Expression.Pow(R(-3), K * K - 2 * K), from: -3, count: 7);
        Check(Expression.Pow(X, K) * K, x: new Rational(2, 3));
        Check(X * Expression.Pow(R(1, 2), (K * K + K) / 2), x: new Rational(5), count: 7);
        Check(R(-1) * K);
    }

    [Fact]
    public void GammaForThirds()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var product = FiniteProducts.ClosedForm(3 * K + 1, K, 1, N)!;
        var expected = 4.0 * 7 * 10 * 13 * 16;
        Assert.Equal(expected, product.Value.Evaluate(N.Is(5)).ToDouble(), expected * 1e-12);
    }

    [Fact]
    public void ZeroFactorsPolesAndLimits()
    {
        var zero = FiniteProducts.ClosedForm((K - 3) / K, K, 1, N)!;
        Assert.Equal(3, zero.ValidFrom);
        Assert.Equal(0, zero.Value.Evaluate(N.Is(8)));
        Assert.Throws<ArgumentException>(() => FiniteProducts.ClosedForm(1 / (K - 3), K, 1, N));
        Assert.Throws<ArgumentException>(() => FiniteProducts.ClosedForm((K - 3) / (K - 3), K, 1, N));
        Assert.Null(FiniteProducts.ClosedForm(K * K + 1, K, 1, N));
        Assert.Null(FiniteProducts.ClosedForm(Expression.Pow(R(2), K) + 1, K, 1, N));
        Assert.Null(FiniteProducts.ClosedForm(Expression.Pow(R(2), K / 2), K, 1, N));
        Assert.Null(FiniteProducts.ClosedForm(Expression.Pow(K + X, K), K, 1, N));
    }

    // prod_{k=2}^{n} (k + x) = Gamma(n + 1 + x) / Gamma(2 + x); for x = 3 and n = 6: 5 * 6 * 7 * 8 * 9 = 15120
    // prod_{k=1}^{n} (k + x)/(k + y) at x = 1, y = 4, n = 5: (2*3*4*5*6) / (5*6*7*8*9) = 720 / 15120 = 1/21
    [Fact]
    public void ParameterShifts()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var y = Expression.Variable("y");
        var plain = FiniteProducts.ClosedForm(K + X, K, 2, N)!;
        Assert.Equal(15120.0, plain.Value.Evaluate(N.Is(6), X.Is(3)).ToDouble(), 15120 * 1e-12);
        Assert.Equal(1, plain.ValidFrom);

        var quotient = FiniteProducts.ClosedForm((K + X) / (K + y), K, 1, N)!;
        Assert.Equal(1.0 / 21, quotient.Value.Evaluate(N.Is(5), X.Is(1), y.Is(4)).ToDouble(), 1e-12);

        // a numeric factor and a shift with a difference: prod_{k=1}^{4} 2 (k - x) at x = 1/2: 2^4 * (1/2)(3/2)(5/2)(7/2) = 16 * 105/16
        var mixed = FiniteProducts.ClosedForm(2 * (K - X), K, 1, N)!;
        Assert.Equal(105.0, mixed.Value.Evaluate(N.Is(4), X.Is(new Rational(1, 2))).ToDouble(), 105 * 1e-12);
    }

    // reference: a long partial product, whose relative error is of order 1/terms
    private static void CheckInfinite(Expression f, int from, double expected)
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var product = InfiniteProducts.Evaluate(f, K, from)!;
        Assert.Equal(ProductBehaviour.Converges, product.Behaviour);
        double partial = 1;
        for (int k = from; k <= 20_000; k++)
        {
            partial *= f.Evaluate(K.Is(k)).ToDouble();
        }

        var value = product.Value!.Evaluate().ToDouble();
        Assert.Equal(expected, value, 1e-10);
        Assert.Equal(partial, value, Math.Abs(value) * 1e-3);
    }

    [Fact]
    public void InfiniteValues()
    {
        CheckInfinite(1 - 1 / (K * K), 2, 0.5);
        CheckInfinite(1 - 1 / (4 * K * K), 1, 2 / Math.PI);
        CheckInfinite(1 - 1 / (9 * K * K), 1, 3 * Math.Sqrt(3) / (2 * Math.PI));
        CheckInfinite(1 - 1 / (16 * K * K), 1, 2 * Math.Sqrt(2) / Math.PI);
        CheckInfinite(1 - 9 / (4 * K * K), 1, -2 / (3 * Math.PI));
        CheckInfinite(1 - 1 / (25 * K * K), 1, Math.Sin(Math.PI / 5) * 5 / Math.PI);
        // sum of the roots agrees without pairing up: Gamma values remain
        CheckInfinite(K * (5 * K + 3) / ((5 * K + 1) * (5 * K + 2) / 5), 1,
            Gamma(1.2) * Gamma(1.4) / (Gamma(1) * Gamma(1.6)));

        static double Gamma(double x) => Expression.Function("gamma", Expression.Constant(Rational.FromDouble(x)))
            .Evaluate().ToDouble();
    }

    [Theory]
    [InlineData(1, 1, 0, 1, ProductBehaviour.DivergesToInfinity)]   // 1 + 1/k
    [InlineData(1, -1, 2, 1, ProductBehaviour.DivergesToZero)]      // (k-1)/(k+2)... no zero from 3 on
    [InlineData(1, 0, 0, 2, ProductBehaviour.DivergesToZero)]       // 1/2
    [InlineData(-1, -1, 0, 1, ProductBehaviour.Oscillates)]         // -(1 + 1/k)
    [InlineData(-1, 0, 0, 1, ProductBehaviour.Oscillates)]          // -1
    [InlineData(-1, 1, 0, 1, ProductBehaviour.DivergesToZero)]      // -(1 - 1/k)
    public void Divergence(int a, int b, int c, int d, ProductBehaviour expected)
    {
        // (a k + b) / (d k + c)
        var f = (a * K + b) / (d * K + c);
        Assert.Equal(expected, InfiniteProducts.Evaluate(f, K, 3)!.Behaviour);
    }

    [Fact]
    public void InfiniteSpecialCases()
    {
        var zero = InfiniteProducts.Evaluate(1 - 4 / (K * K), K, 1)!;
        Assert.Equal(ProductBehaviour.ZeroFactor, zero.Behaviour);
        var complex = InfiniteProducts.Evaluate(1 + 1 / (K * K), K, 1)!;
        Assert.Equal(ProductBehaviour.Converges, complex.Behaviour);
        Assert.Null(complex.Value);
        Assert.Null(InfiniteProducts.Evaluate(Expression.Pow(R(2), K), K, 1));
        Assert.Null(InfiniteProducts.Evaluate(X / K, K, 1));
    }
}
