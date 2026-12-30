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
        CheckLogGamma(K * K + 1);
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

    // reference: the factors multiplied one by one in exact arithmetic; gamma values are approximations
    private static void CheckGamma(Expression f, int from, int count, params (VariableExpression Symbol, Rational Value)[] at)
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var product = FiniteProducts.ClosedForm(f, K, from, N);
        Assert.NotNull(product);
        for (int n = product.ValidFrom; n <= product.ValidFrom + count; n++)
        {
            var bindings = at.Select(a => a.Symbol.Is(a.Value)).Append(N.Is(n)).ToArray();
            var expected = Rational.One;
            for (int k = from; k <= n; k++)
            {
                expected *= f.Evaluate([.. bindings, K.Is(k)]);
            }

            double value = expected.ToDouble();
            Assert.Equal(value, product.Value.Evaluate(bindings).ToDouble(), Math.Abs(value) * 1e-12);
        }
    }

    // prod_{k=m}^{n} (a k + b) = a^(n-m+1) Gamma(n+1+b/a) / Gamma(m+b/a), for a != 0 and m + b/a not in {0, -1, -2, ...}
    [Fact]
    public void ParameterCoefficients()
    {
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        (VariableExpression, Rational) x = (X, new Rational(2, 7)), p = (a, new Rational(-3, 2)), q = (b, new Rational(1, 5));

        CheckGamma(2 * K + X, 1, 6, x);
        CheckGamma(a * K + b, 1, 6, p, q);
        CheckGamma(a * K + b, -4, 7, p, q);
        CheckGamma(X * K + 1, 2, 6, x);
        CheckGamma(K * a - b, 0, 6, p, q);
        CheckGamma(X - K, 1, 6, x);
        CheckGamma(-(K + X), 1, 5, x);
        CheckGamma((K + 3 * X) / 2, 1, 5, x);
        CheckGamma(2 * (K + X) + 3 * K, 1, 5, x);
        CheckGamma((a * K + 1) / (b * K + 1), 1, 5, p, q);
        CheckGamma(1 / (2 * K + X), 1, 5, x);
        CheckGamma(Expression.Pow(2 * K + X, 3), 1, 4, x);
        CheckGamma(K / Expression.Pow(3 * (K + X), 2), 1, 5, x);
        // a numeric zero -b/a = -2 inside the range: x (k + 2) vanishes at k = -2
        var zero = FiniteProducts.ClosedForm(X * K + 2 * X, K, -3, N)!;
        Assert.Equal(-2, zero.ValidFrom);
        Assert.Equal(0, zero.Value.Evaluate(N.Is(4), X.Is(5)));
        Assert.Throws<ArgumentException>(() => FiniteProducts.ClosedForm(1 / (X * K + 2 * X), K, -3, N));
    }

    // a factor without parameter in a divisor or numerator next to a parameter factor keeps its place
    [Fact]
    public void ParameterFactorsInQuotients()
    {
        (VariableExpression, Rational) x = (X, new Rational(2, 7));
        CheckGamma((K + X) / K, 1, 6, x);
        CheckGamma((K + X) / (K + 1), 1, 6, x);
        CheckGamma((K + 2) / (K + X), 1, 6, x);
        CheckGamma(1 / ((K + X) * K * K), 1, 5, x);
    }

    // k^2 - 2 = (k - sqrt2)(k + sqrt2): Gamma(n+1-sqrt2) Gamma(n+1+sqrt2) / (Gamma(m-sqrt2) Gamma(m+sqrt2))
    [Fact]
    public void RealIrrationalZeros()
    {
        CheckGamma(K * K - 2, 1, 6);
        CheckGamma(1 - 2 / (K * K), 2, 6);
        CheckGamma((K * K - 3 * K + 1) / (K * K + K - 1), -3, 7);
        CheckGamma(3 * Expression.Pow(K * K - 5, 2) * K, 1, 5);
        // complex zeros: log-gamma sums over the roots
        CheckLogGamma(K * K + K + 1);
        CheckLogGamma(K * K * K - 2);
        CheckLogGamma((K * K - 2) * (K * K + 1));
    }

    // k^3 - 3k + 1 has the zeros 2 cos(2 pi j/9), j = 1, 2, 4, and k^4 - 5k^2 + 5 the zeros +-sqrt((5 +- sqrt 5)/2)
    [Fact]
    public void RealIrrationalZerosOfHigherDegree()
    {
        CheckGamma(K * K * K - 3 * K + 1, 1, 5);
        CheckGamma(1 / (K * K * K + K * K - 2 * K - 1), 1, 5);
        CheckGamma(K * K * K * K - 5 * K * K + 5, 1, 5);
        CheckGamma(Expression.Pow(K + 1, 4) - 5 * Expression.Pow(K + 1, 2) + 5, 2, 4);
        // a cubic with one real zero, and a quartic with two
        CheckLogGamma(K * K * K + K + 1);
        CheckLogGamma(K * K * K * K - K * K - 1);
    }

    // reference: a long partial product, whose relative error is of order 1/terms
    // exp of log-gamma sums is irrational in the roots, compared with the product multiplied out to 20 digits
    private static void CheckLogGamma(Expression f)
    {
        var product = FiniteProducts.ClosedForm(f, K, 1, N);
        Assert.NotNull(product);
        var expected = Rational.One;
        for (int n = 1; n <= 6; n++)
        {
            expected *= f.Evaluate(K.Is(n));
            if (n >= product.ValidFrom)
            {
                var value = product.Value.Evaluate(EvaluationContext.Empty.With("n", n).WithDigits(30));
                Assert.Equal(1.0, (value / expected).ToDouble(), 1e-20);
            }
        }
    }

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

    // Gamma(x) Gamma(1 - x) = pi / sin(pi x) applied to the pair of zeros a, a' with integer a + a'
    [Fact]
    public void InfiniteReflectionValues()
    {
        var root = Math.Sqrt(2);
        // prod (1 + 1/k^2) = sinh(pi)/pi, and without the factor 2 at k = 1
        CheckInfinite(1 + 1 / (K * K), 1, Math.Sinh(Math.PI) / Math.PI);
        CheckInfinite(1 + 1 / (K * K), 2, Math.Sinh(Math.PI) / (2 * Math.PI));
        // sin(pi z) = pi z prod (1 - z^2/k^2) at z = sqrt 2, divided by the factor -1 at k = 1
        CheckInfinite(1 - 2 / (K * K), 1, Math.Sin(Math.PI * root) / (Math.PI * root));
        CheckInfinite(1 - 2 / (K * K), 2, -Math.Sin(Math.PI * root) / (Math.PI * root));
        // from = 4 divides by the factors -1, 1/2, 7/9
        CheckInfinite(1 - 2 / (K * K), 4, Math.Sin(Math.PI * root) / (Math.PI * root) / (-1 * 0.5 * 7 / 9));
        // k + 5 runs through 2, 3, ... from k = -3 on
        CheckInfinite(1 + 1 / ((K + 5) * (K + 5)), -3, Math.Sinh(Math.PI) / Math.PI / 2);
        // 1 + 1/k^3 = (k + 1)(k^2 - k + 1)/k^3 and 1 - 1/k^3 = (k - 1)(k^2 + k + 1)/k^3
        var half = Math.Sqrt(3) / 2;
        CheckInfinite(1 + 1 / (K * K * K), 1, Math.Cosh(Math.PI * half) / Math.PI);
        CheckInfinite(1 - 1 / (K * K * K), 2, Math.Cosh(Math.PI * half) / (3 * Math.PI));
        // cos(pi z) = prod (1 - 4 z^2/(2k - 1)^2) at z = i: (2k-1)^2 + 4 = 4 (k^2 - k + 5/4)
        CheckInfinite(1 + 4 / ((2 * K - 1) * (2 * K - 1)), 1, Math.Cosh(Math.PI));
        // and at z = sqrt 2
        CheckInfinite(1 - 8 / ((2 * K - 1) * (2 * K - 1)), 1, Math.Cos(Math.PI * root));
        // sinh(pi)/pi divided by sinh(2 pi)/(2 pi)
        CheckInfinite((K * K + 1) / (K * K + 4), 1, 2 * Math.Sinh(Math.PI) / Math.Sinh(2 * Math.PI));
        // 1 + 1/k^4: the zeros are the four values (+-1 +- i)/sqrt 2
        var w = Math.PI * root;
        CheckInfinite(1 + 1 / (K * K * K * K), 1, (Math.Cosh(w) - Math.Cos(w)) / (2 * Math.PI * Math.PI));
        CheckInfinite(1 + 1 / (K * K * K * K), 2, (Math.Cosh(w) - Math.Cos(w)) / (4 * Math.PI * Math.PI));
        // 1 - 2/k^4 = (1 - sqrt2/k^2)(1 + sqrt2/k^2): sin and sinh of pi 2^(1/4)
        var q = Math.PI * Math.Pow(2, 0.25);
        CheckInfinite(1 - 2 / (K * K * K * K), 1, Math.Sin(q) * Math.Sinh(q) / (q * q));
        // 1 + 3/k^2 + 1/k^4: k^2 = -(3 +- sqrt 5)/2, that is, i times the golden ratio and its inverse
        var phi = (1 + Math.Sqrt(5)) / 2;
        CheckInfinite(1 + 3 / (K * K) + 1 / (K * K * K * K), 1,
            Math.Sinh(Math.PI * phi) * Math.Sinh(Math.PI / phi) / (Math.PI * Math.PI));
        // half-integer centre: ((2k-1)^4 + 4)/(2k-1)^4 = |1 + 2i/(2k-1)^2|^2, and prod (1 - 4 z^2/(2k-1)^2) = cos(pi z)
        // with z^2 = +-i/2, z = (1 +- i)/2: |cos(pi (1 + i)/2)|^2 = sinh^2(pi/2)
        CheckInfinite(1 + 4 / Expression.Pow(2 * K - 1, 4), 1, Math.Pow(Math.Sinh(Math.PI / 2), 2));

        // lower bounds left of the centre of the zeros: the factors at negative k repeat those at |k|
        CheckInfinite((K * K + 3) / (K * K + 1), -3,
            3 * 2 * (7.0 / 5) * (12.0 / 10) * (Math.Sinh(Math.PI * Math.Sqrt(3)) / Math.Sqrt(3)) / Math.Sinh(Math.PI));
        // 2k + 1 = -5, -3, -1 repeat 5, 3, 1
        CheckInfinite(1 + 4 / ((2 * K + 1) * (2 * K + 1)), -3, Math.Cosh(Math.PI) * 5 * (13.0 / 9) * (29.0 / 25));
        // prod_{k>=1} (1 + x^4/k^4) = (cosh(sqrt2 pi x) - cos(sqrt2 pi x))/(2 pi^2 x^2) at x = 1 and x^4 = 2
        var x = Math.Pow(2, 0.25);
        double Quartic(double y) => (Math.Cosh(w * y) - Math.Cos(w * y)) / (2 * Math.PI * Math.PI * y * y);
        CheckInfinite((Expression.Pow(K, 4) + 2) / (Expression.Pow(K, 4) + 1), -3,
            2 * 1.5 * (18.0 / 17) * (83.0 / 82) * Quartic(x) / Quartic(1));
    }

    // prod_{j<n} Gamma(z + j/n) = (2 pi)^((n-1)/2) n^(1/2 - nz) Gamma(nz); with from = 1 the factor (k - a)/(k - b)
    // contributes Gamma(1 - b)/Gamma(1 - a)
    [Fact]
    public void InfiniteGaussMultiplication()
    {
        Expression Factor(int a, int q, int b, int p) => (K - R(a, q)) / (K - R(b, p));
        void Closed(Expression f, double expected)
        {
            CheckInfinite(f, 1, expected);
            Assert.DoesNotContain("gamma", InfiniteProducts.Evaluate(f, K, 1)!.Value!.ToString(), StringComparison.Ordinal);
        }

        // Gamma(1/4) Gamma(1/2) / (Gamma(1/8) Gamma(5/8)) with Gamma(1/8) Gamma(5/8) = 2^(3/4) sqrt(pi) Gamma(1/4)
        Closed(Factor(7, 8, 3, 4) * Factor(3, 8, 1, 2), Math.Pow(2, -0.75));
        // Gamma(1/3) Gamma(1/2)^2 / (Gamma(1/9) Gamma(4/9) Gamma(7/9)), the denominator being 2 pi 3^(1/6) Gamma(1/3)
        Closed(Factor(8, 9, 2, 3) * Factor(5, 9, 1, 2) * Factor(2, 9, 1, 2), Math.Pow(3, -1.0 / 6) / 2);
        // Gamma(1/8) Gamma(5/8) gives Gamma(1/4), which completes Gamma(1/4) Gamma(3/4) = sqrt(2) pi
        Closed(Factor(7, 8, 1, 2) * Factor(3, 8, 1, 2) * Factor(1, 4, 1, 2), Math.Pow(2, -1.25));
        // Gamma(1/5) Gamma(2/5) Gamma(3/5) Gamma(4/5) = 4 pi^2/sqrt(5), squared by squaring the factor
        var fifths = Factor(4, 5, 1, 2) * Factor(3, 5, 1, 2) * Factor(2, 5, 1, 2) * Factor(1, 5, 1, 2);
        Closed(fifths, Math.Sqrt(5) / 4);
        Closed(Expression.Pow(fifths, 2), 5.0 / 16);
        Closed(1 / fifths, 4 / Math.Sqrt(5));
        // Gamma(1/3) Gamma(2/3) = 2 pi/sqrt(3)
        Closed(1 - 1 / (9 * K * K), 3 * Math.Sqrt(3) / (2 * Math.PI));

        // a quotient of the two is not a complete set: Gamma(5/8) Gamma(5/8) / (Gamma(1/8) Gamma(9/8)) stays
        var open = InfiniteProducts.Evaluate(Factor(7, 8, 3, 8) * Factor(-1, 8, 3, 8), K, 1)!.Value!.ToString();
        Assert.Contains("gamma", open, StringComparison.Ordinal);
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
        // zeros -1/3 +- i have the non-integer sum -2/3, so the reflection formula does not pair them
        var unpaired = InfiniteProducts.Evaluate(((K + R(1, 3)) * (K + R(1, 3)) + 1) / (K * (K + R(2, 3))), K, 1)!;
        Assert.Equal(ProductBehaviour.Converges, unpaired.Behaviour);
        Assert.Contains("lngamma", unpaired.Value!.ToString());
        // an irreducible cubic factor
        Assert.Contains("lngamma", InfiniteProducts.Evaluate(1 + 2 / (K * K * K), K, 1)!.Value!.ToString());
        Assert.Null(InfiniteProducts.Evaluate(Expression.Pow(R(2), K), K, 1));
        Assert.Null(InfiniteProducts.Evaluate(X / K, K, 1));
    }
}
