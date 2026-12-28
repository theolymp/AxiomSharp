using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.AdvancedFunctions;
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
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(2, K) / K, K, 1, N));          // no elementary closed form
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
        Assert.Null(FiniteSums.ClosedForm(1 / (K * K + 1), K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Fact(K), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(1 / Fact(K), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(2, K) / K, K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(X, K) / K, K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Fn.Sin(K * K), K, 1, N));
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

    // sum_{k=0}^{n} 1/(3k+1) = (psi(n+4/3) - psi(1/3))/3; for n = 4: 1 + 1/4 + 1/7 + 1/10 + 1/13
    [Fact]
    public void DigammaForOtherRationalPoles()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var ctx = EvaluationContext.Empty.WithDigits(30);
        var sum = FiniteSums.ClosedForm(1 / (3 * K + 1), K, 0, N)!;
        Assert.Contains("digamma", sum.Value.ToString());
        // 1 + 1/4 + 1/7 + 1/10 + 1/13 = 3563/... exact fraction of the five terms
        var expected = Rational.One + new Rational(1, 4) + new Rational(1, 7) + new Rational(1, 10) + new Rational(1, 13);
        Assert.Equal(expected.ToDouble(), sum.Value.Evaluate(ctx.With(N.Is(4))).ToDouble(), 1e-14);

        // a mixed summand: 1/(3k+1) - 1/(k+1) from k = 1, n = 3: (1/4 + 1/7 + 1/10) - (1/2 + 1/3 + 1/4)
        var mixed = FiniteSums.ClosedForm(1 / (3 * K + 1) - 1 / (K + 1), K, 1, N)!;
        double direct = 1.0 / 4 + 1.0 / 7 + 1.0 / 10 - (1.0 / 2 + 1.0 / 3 + 1.0 / 4);
        Assert.Equal(direct, mixed.Value.Evaluate(ctx.With(N.Is(3))).ToDouble(), 1e-14);

    }

    // digamma and polygamma are replaced by g(x) = c_m sum_{j<floor(x)} (frac(x)+j)^-(m+1), c_m = (-1)^m m!, a rational function with
    // the same recurrence psi^(m)(x+1) - psi^(m)(x) = (-1)^m m!/x^(m+1). A telescoped closed form uses nothing else, so it
    // has to equal the direct sum exactly. Valid for arguments x > 0.
    private static readonly EvaluationContext Recurrence = Enumerable.Range(0, 4).Aggregate(EvaluationContext.Empty, (context, m) =>
        context.WithFunction(m == 0 ? "digamma" : $"polygamma{m}", x =>
        {
            var value = Rational.Zero;
            var start = x - Rational.Floor(x);
            // psi^(m)(x) - psi^(m)(start) is the sum of the steps between them, negated for x < start
            var (low, high, sign) = x < start ? (x, start, -1) : (start, x, 1);
            for (var y = low; y < high; y += 1)
            {
                value += y.IsZero ? Rational.Zero : sign * (m % 2 == 0 ? 1 : -1) * new[] { 1, 1, 2, 6 }[m] * Rational.Pow(y, -(m + 1));
            }

            return value;
        }));

    private static void CheckTelescoping(Expression f, int from = 1, params (string Name, Rational Value)[] parameters)
    {
        var sum = FiniteSums.ClosedForm(f, K, from, N);
        Assert.NotNull(sum);
        var context = parameters.Aggregate(Recurrence, (c, p) => c.With(p.Name, p.Value));
        var expected = Rational.Zero;
        for (int n = from; n < from + 8; n++)
        {
            expected += f.Evaluate(context.With(K.Is(n)));
            Assert.Equal(expected, sum.Value.Evaluate(context.With(N.Is(n))));
        }
    }

    [Fact]
    public void PolygammaForMultiplePoles()
    {
        CheckTelescoping(1 / Expression.Pow(3 * K + 1, 2), from: 0);
        CheckTelescoping(1 / Expression.Pow(3 * K + 2, 3));
        // mixed orders at one pole and a harmonic part
        CheckTelescoping((K * K + 1) / (K * Expression.Pow(4 * K + 1, 2)));
        Assert.Contains("polygamma1", FiniteSums.ClosedForm(1 / Expression.Pow(3 * K + 1, 2), K, 0, N)!.Value.ToString());

        // sum_{k=0}^{2} 1/(3k+1)^2 = 1 + 1/16 + 1/49 with the true trigamma function
        SpecialFunctionRegistration.EnsureRegistered();
        var value = FiniteSums.ClosedForm(1 / Expression.Pow(3 * K + 1, 2), K, 0, N)!.Value
            .Evaluate(EvaluationContext.Empty.WithDigits(30).With(N.Is(2)));
        var direct = Rational.One + new Rational(1, 16) + new Rational(1, 49);
        Assert.True(Rational.Abs(value - direct) < Rational.Pow(10, -25));
    }

    [Fact]
    public void ParameterPolesWithSlopeAndOrder()
    {
        // arguments of psi are n+1+a/2 and from+a/2 with a = 3/5 > 0
        var a = ("a", new Rational(3, 5));
        CheckTelescoping(1 / (2 * K + A), from: 0, a);
        CheckTelescoping(X / (A + 3 * K) - 1 / (K - A), from: 1, ("a", new Rational(-3, 5)), ("x", 7));
        CheckTelescoping(1 / Expression.Pow(2 * K + A, 2) + K, from: 0, a);
        CheckTelescoping(5 / Expression.Pow(K + A, 3), from: 0, a);
    }

    // sum_{k=1}^{n} 1/(k+a) = psi(n+a+1) - psi(1+a); at a = 1/2, n = 3: 2/3 + 2/5 + 2/7
    [Fact]
    public void DigammaForParameterPoles()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var ctx = EvaluationContext.Empty.WithDigits(30);
        var sum = FiniteSums.ClosedForm(1 / (K + A), K, 1, N)!;
        double direct = 2.0 / 3 + 2.0 / 5 + 2.0 / 7;
        Assert.Equal(direct, sum.Value.Evaluate(ctx.With(N.Is(3), A.Is(new Rational(1, 2)))).ToDouble(), 1e-14);

        // mixed with a polynomial part: sum_{k=0}^{n} (x/(a+k) + 2k) at x = 3, a = 2, n = 2: 3/2 + 3/3 + 3/4 + 0 + 2 + 4
        var mixed = FiniteSums.ClosedForm(X / (A + K) + 2 * K, K, 0, N)!;
        Assert.Equal(3.0 / 2 + 1 + 3.0 / 4 + 6, mixed.Value.Evaluate(ctx.With(N.Is(2), A.Is(2), X.Is(3))).ToDouble(), 1e-14);
        Assert.Contains("digamma", sum.Value.ToString());
    }

    [Fact]
    public void HarmonicNumbers()
    {
        Check(1 / K);
        Check(1 / (K * K));
        Check(1 / K + 1 / (K + 1));
        Check(A / K - X / (K + 1), parameters: [("a", 3), ("x", new Rational(1, 7))]);
        Check((K * K * K + 2) / (K * (K + 3) * (K + 3)), from: 2);
        Check(1 / (K - 4), from: 5);
        // poles up to 5000 apart: 1/(k(k+1001)) = (1/k - 1/(k+1001))/1001
        Check(1 / (K * (K + 1001)), count: 3);
        Check(1 / Expression.Pow(K + 2, 3), from: -1);
        // half-integer poles
        Check(1 / (2 * K + 1), from: 0);
        Check(1 / (2 * K - 7), from: -2);
        Check(1 / Expression.Pow(2 * K + 5, 2), from: 0);
        Check(K / ((2 * K - 1) * (K + 1)));

        Assert.Contains("harmonic", FiniteSums.ClosedForm(1 / K, K, 1, N)!.Value.ToString());
        Assert.Contains("H", FiniteSums.ClosedForm(1 / (K * K), K, 1, N)!.Value.ToLatex());
    }

    [Fact]
    public void ShiftsBeyondTheGosperSearch()
    {
        Check(1 / (K * (K + 300)), count: 4);
    }

    private static Expression Binomial => Fact(N) / (Fact(K) * Fact(N - K));

    [Fact]
    public void BinomialSums()
    {
        var x = ("x", new Rational(2, 3));
        var y = ("y", new Rational(-5, 4));
        var b = Binomial;
        var vy = Expression.Variable("y");
        Check(b, from: 0);
        Check(K * b, from: 0);
        Check((K * K * K - 2 * K + N) * b, from: 0);
        Check(Expression.Pow(-1, K) * b, from: 0);
        Check(Expression.Pow(-1, K) * K * K * b, from: 0);
        Check(Expression.Pow(2, K) * b, from: 1);
        Check(Expression.Pow(X, K) * K * b, from: 0, parameters: x);
        Check(b * Expression.Pow(X, K) * Expression.Pow(vy, N - K), from: 0, parameters: [x, y]);
        Check(b * Expression.Pow(3, N - K) * K * K, from: 2);
        Check(b / (K + 1), from: 0);
        Check(b * (K * K + 1) / (K + 1) * Expression.Pow(X, K), from: 1, parameters: x);
        Check(b * Expression.Pow(-1, K) / (K + 1), from: 0);
        Check(b * b, from: 0);
        Check(Expression.Pow(b, 2) * K, from: 0);
        Check(Expression.Pow(b, 2) * (K * K * K - K * K + 5), from: 2);
        Check(b * b * Expression.Pow(X, N), from: 0, parameters: x);
        Check(1 / (Fact(K) * Fact(N - K)), from: 0);
        Check(Fact(N + 1) / (Fact(K + 1) * Fact(N - K)), from: 0);

        Assert.Equal(new Rational(100 * System.Numerics.BigInteger.Pow(2, 99)),
            FiniteSums.ClosedForm(K * b, K, 0, N)!.Value.Evaluate(N.Is(100)));
    }

    [Fact]
    public void RisingBinomialSums()
    {
        // C(n+k,k) = (n+k)!/(n! k!); every form is compared with direct summation
        var c = Fact(N + K) / (Fact(N) * Fact(K));
        Check(c, from: 0, count: 25);
        Check(K * c, from: 0, count: 25);
        Check((K * K * K - 4 * K + N) * c, from: 2, count: 25);
        Check(c / (K + 1), from: 0, count: 25);
        Check(c * (K * K + 1) / (K + 1), from: 3, count: 25);
        Check(c / Expression.Pow(2, K), from: 0, count: 25);
        Check(c * Expression.Pow(new Rational(1, 2), K), from: 2, count: 25);
        Check(Fact(N + K) / Fact(K), from: 1, count: 20);
    }

    [Fact]
    public void AlternatingSquares()
    {
        var b = Binomial;
        // the coefficient of x^n in (1-x^2)^n: 0 for odd n, (-1)^m C(2m,m) for n = 2m
        Check(Expression.Pow(-1, K) * b * b, from: 0, count: 31);
        Check(3 * Expression.Pow(-1, K) * Expression.Pow(b, 2), from: 2, count: 25);
        Check(Expression.Pow(-1, N - K) * b * b, from: 0, count: 25);
        Check(Expression.Pow(-1, N + K) * b * b, from: 1, count: 25);
    }

    [Fact]
    public void BinomialRationalWeights()
    {
        var b = Binomial;
        var x = ("x", new Rational(2, 3));
        var y = ("y", new Rational(-5, 4));
        Check(b / (K + 2), from: 0, count: 25);
        Check(b * K * K * K / (K + 3), from: 1, count: 25);
        Check(b / ((K + 1) * (K + 2)), from: 0, count: 25);
        Check(b * (K * K + 5) / ((K + 2) * (K + 4)), from: 0, count: 25);
        Check(b * (K + 1) / (K + 2) / (K + 1), from: 0, count: 20);
        Check(b * Expression.Pow(-1, K) / (K + 3), from: 0, count: 25);
        Check(b * Expression.Pow(X, K) * Expression.Pow(Expression.Variable("y"), N - K) / (2 * K + 4), from: 0,
            parameters: [x, y]);
        Check(b * b / (K + 1), from: 0, count: 25);
        Check(b * b * (K * K - 3) / (K + 1), from: 2, count: 25);
        Check(b * b * Expression.Pow(X, N) / (K + 1), from: 0, parameters: x);
    }

    // 1/(a k + b)^m = a^-m / (k + b/a)^m, and sum_k 1/(k+s) = psi(n+s+1) - psi(from+s); exact through the recurrence of psi
    [Fact]
    public void ParameterAsTheCoefficientOfTheIndex()
    {
        var b = Expression.Variable("b");
        (string, Rational)[] values = [("a", new Rational(3, 7)), ("b", new Rational(5, 2))];
        CheckTelescoping(1 / (A * K + 1), from: 0, parameters: values);
        CheckTelescoping(b / (A * K + b), from: 0, parameters: values);
        CheckTelescoping(1 / Expression.Pow(A * K + b, 2) - 1 / (K + 1), from: 0, parameters: values);
        CheckTelescoping(3 / (K / A + b), from: 1, parameters: values);

        // a k + 2a has the constant shift 2
        CheckTelescoping(1 / (A * K + 2 * A), from: 1, parameters: values);
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(1 / (A * K - 3 * A), K, 1, N));

        var sum = FiniteSums.ClosedForm(1 / (A * K + 1), K, 0, N)!;
        Assert.Contains("a", Assert.Single(sum.Requirements).Condition.ToString());
        Assert.Empty(FiniteSums.ClosedForm(1 / (K + A), K, 1, N)!.Requirements);
    }

    // division and partial fractions in k, for example k/(2k+a) = 1/2 - (a/4)/(k + a/2) and
    // k^2/(ak+b)^2 = (1 - 2s/(k+s) + s^2/(k+s)^2)/a^2 with s = b/a. The sums are compared with exact partial sums, psi through its
    // recurrence, for several values of the parameters.
    [Fact]
    public void RationalFunctionOfTheIndexWithParameters()
    {
        var b = Expression.Variable("b");
        foreach (var (p, q) in new (Rational, Rational)[] { (new(3, 7), new(5, 2)), (new(-2, 9), new(1, 3)), (5, new(-7, 11)) })
        {
            (string, Rational)[] values = [("a", p), ("b", q)];
            CheckTelescoping(K / (2 * K + A), from: 0, parameters: values);
            CheckTelescoping(K * K / Expression.Pow(A * K + b, 2), from: 0, parameters: values);
            CheckTelescoping((K * K * K - b) / (A * K + 1), from: 1, parameters: values);
            CheckTelescoping(Expression.Pow(K / (A * K + b), 3), from: 1, parameters: values);
            CheckTelescoping(K / ((K + A) * (K + 1)), from: 1, parameters: values);
            CheckTelescoping((b * K + 1) / (Expression.Pow(A * K + 1, 2) * (K + b)) - K, from: 0, parameters: values);
        }

        var sum = FiniteSums.ClosedForm(K / (A * K + 1), K, 0, N)!;
        Assert.Equal("a", Assert.Single(sum.Requirements).Condition.ToString().Split(' ')[0]);
        // two poles -a and -1 that coincide for a = 1
        Assert.Single(FiniteSums.ClosedForm(K / ((K + A) * (K + 1)), K, 1, N)!.Requirements);
        // equal poles are merged: (ak + a)(k + 1) = a (k+1)^2
        CheckTelescoping(K / ((A * K + A) * (K + 1)), from: 0, parameters: ("a", new Rational(3, 7)));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K / ((K + A) * (K - 2)), K, 1, N));
    }

    // reference: the terms from <= k <= a n + b added one by one, with factorials of negative integers in a denominator
    // giving a zero term (the summands of the callers are products n!/(k!(n-k)!) times something defined everywhere)
    private static void CheckUpper(Func<int, int, Rational> term, Expression f, int a, int b, int from = 0, int count = 6,
        params (string Name, Rational Value)[] parameters)
    {
        var sum = FiniteSums.ClosedForm(f, K, from, a * N + b);
        Assert.NotNull(sum);
        Assert.Equal("n", sum.UpperBound.Name);
        for (int n = sum.ValidFrom; n <= sum.ValidFrom + count; n++)
        {
            var expected = Rational.Zero;
            for (int k = from; k <= a * n + b; k++)
            {
                expected += term(n, k);
            }

            Binding[] values = [.. parameters.Select(p => Expression.Variable(p.Name).Is(p.Value)), N.Is(n)];
            Assert.Equal(expected, sum.Value.Evaluate(values));
        }
    }

    private static Rational Factorial(int m) => new(Combinatorics.Factorial(m));

    private static Rational Choose(int n, int k)
        => k < 0 || k > n ? Rational.Zero : Factorial(n) / (Factorial(k) * Factorial(n - k));

    [Fact]
    public void UpperBoundMultipleOfNWithoutBinomials()
    {
        CheckUpper((_, k) => k * k, K * K, 2, 0, from: 1);
        CheckUpper((n, k) => n * k, N * K, 3, 1);
        CheckUpper((_, k) => Rational.Pow(3, k), Expression.Pow(X, K), 2, -1, parameters: ("x", 3));
        // at x = 1 the sum 0 <= k <= 2n has 2n + 1 terms
        var geometric = FiniteSums.ClosedForm(Expression.Pow(X, K), K, 0, 2 * N)!;
        Assert.Equal(11, Assert.Single(geometric.Exceptions).Value.Evaluate(N.Is(5), X.Is(1)));
    }

    [Fact]
    public void UpperBoundBeyondTheSupport()
    {
        // the terms with k > n vanish: 2^n, n 2^(n-1), (x+y)^n
        CheckUpper(Choose, Binomial, 2, 0);
        CheckUpper(Choose, Binomial, 1, 3);
        CheckUpper((n, k) => k * Choose(n, k), K * Binomial, 2, 3);
        CheckUpper((n, k) => Choose(n, k) * Rational.Pow(2, k) * Rational.Pow(5, n - k),
            Binomial * Expression.Pow(X, K) * Expression.Pow(A, N - K), 3, 0, parameters: [("x", 2), ("a", 5)]);
    }

    [Fact]
    public void UpperBoundOfASupportLongerThanN()
    {
        // the support 0 <= k <= 2n reaches beyond n: 4^n, and Dixon's (-1)^n (3n)!/n!^3
        var choose = Fact(2 * N) / (Fact(K) * Fact(2 * N - K));
        CheckUpper((n, k) => Choose(2 * n, k), choose, 2, 0);
        CheckUpper((n, k) => Choose(2 * n, k), choose, 3, 2);
        CheckUpper((n, k) => (k % 2 == 0 ? 1 : -1) * Rational.Pow(Choose(2 * n, k), 3),
            Expression.Pow(-1, K) * Expression.Pow(choose, 3), 2, 0, count: 4);
    }

    [Fact]
    public void UpperBoundWithoutProvedSupport()
    {
        // k <= n - 1 and k <= n cut the supports 0..n and 0..2n
        Assert.Null(FiniteSums.ClosedForm(Binomial, K, 0, N - 1));
        Assert.Null(FiniteSums.ClosedForm(Fact(2 * N) / (Fact(K) * Fact(2 * N - K)), K, 0, N));
        // C(n+k, k) does not vanish for large k
        Assert.Null(FiniteSums.ClosedForm(Fact(N + K) / (Fact(N) * Fact(K)), K, 0, 2 * N));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K, K, 0, N * N));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K, K, 0, 5 - N));
        Assert.Throws<ArgumentException>(() => FiniteSums.ClosedForm(K, K, 0, A + N));
        Assert.Equal(2 * N, FiniteSums.ClosedForm(K, K, 0, 2 * N)!.Upper);
    }

    [Fact]
    public void Limitations()
    {
        // sums over three or more binomial coefficients and other bases need other methods
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(Binomial, 3), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(-1, K) * K * Binomial * Binomial, K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Binomial / Expression.Pow(K + 1, 2), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Binomial / (K + 11), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Binomial * Binomial / (K + 2), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Fact(N + K) / (Fact(N) * Fact(K)) * Expression.Pow(3, K), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Fact(N + K) / (Fact(N) * Fact(K)) / (K + 2), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Binomial / K, K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(Fact(N + K) / (Fact(K) * Fact(N - K)), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(Expression.Pow(X, K) / Fact(K), K, 0, N));
        Assert.Null(FiniteSums.ClosedForm(1 / (K * (K + 5001)), K, 1, N));
        // a parameter in an irreducible denominator factor that is not linear
        Assert.Null(FiniteSums.ClosedForm(K / (K * K + A), K, 1, N));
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
