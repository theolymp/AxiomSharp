using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class SeriesAnalysisTests
{
    private static readonly Expression n = Expression.Variable("n");
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));

    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(40));

    private static void Close(Rational expected, Expression? actual) =>
        Assert.True(actual is not null && Rational.Abs(expected - Value(actual)) < Tol, $"expected {expected.ToDouble()}, got {actual}");

    // ζ(3) to 28 decimals (Apéry's constant, tabulated)
    private static readonly Rational Apery = new(BigInteger.Parse("12020569031595942853997381615"), BigInteger.Pow(10, 28));

    private static Expression Fact(Expression e) => Expression.Function("factorial", e);

    [Fact]
    public void Convergence_tests()
    {
        // p-series: Σ 1/n² converges (p = 2), Σ 1/n diverges (p = 1), Σ 1/√n diverges
        Assert.Equal(Convergence.Convergent, SeriesAnalysis.Test(1 / (n * n), n).Convergence);
        Assert.Equal(Convergence.Divergent, SeriesAnalysis.Test(1 / n, n).Convergence);
        Assert.Equal(Convergence.Divergent, SeriesAnalysis.Test(1 / Expression.Sqrt(n), n).Convergence);
        // term test: n/(n+1) → 1
        Assert.Equal(ConvergenceTest.TermTest, SeriesAnalysis.Test(n / (n + 1), n).Test);
        // alternating harmonic: Leibniz, only conditionally convergent
        var alt = SeriesAnalysis.Test(Expression.Pow(-1, n + 1) / n, n);
        Assert.Equal(Convergence.Convergent, alt.Convergence);
        Assert.False(alt.Absolute);
        // ratio test: n/2^n → 1/2; 2^n/n! → 0; n!/2^n → ∞
        Assert.Equal(ConvergenceTest.RatioTest, SeriesAnalysis.Test(n / Expression.Pow(2, n), n).Test);
        Assert.Equal(Convergence.Convergent, SeriesAnalysis.Test(Expression.Pow(2, n) / Fact(n), n).Convergence);
        Assert.Equal(Convergence.Divergent, SeriesAnalysis.Test(Fact(n) / Expression.Pow(2, n), n).Convergence);
        // integral test: Σ_{n≥2} 1/(n ln n) diverges (∫ dx/(x ln x) = ln ln x → ∞)
        Assert.Equal(Convergence.Divergent, SeriesAnalysis.Test(1 / (n * Expression.Function("ln", n)), n, 2).Convergence);
    }

    [Fact]
    public void Closed_form_sums()
    {
        // geometric: Σ_{n≥0} (1/2)^n = 2, Σ_{n≥1} 3 (2/3)^n = 3·(2/3)/(1 - 2/3) = 6
        Close(2, SeriesAnalysis.Sum(Expression.Pow(new Rational(1, 2), n), n, 0));
        Close(6, SeriesAnalysis.Sum(3 * Expression.Pow(new Rational(2, 3), n), n, 1));
        // telescoping: 1/(n(n+1)) = 1/n - 1/(n+1) → 1;  1/(n²-1) = ½(1/(n-1) - 1/(n+1)) from n = 2 → ½(1 + ½) = 3/4
        Close(1, SeriesAnalysis.Sum(1 / (n * (n + 1)), n, 1));
        Close(new Rational(3, 4), SeriesAnalysis.Sum(1 / (n * n - 1), n, 2));
        // known values: ζ(2) = π²/6, Σ 2^n/n! = e², alternating harmonic ln 2, Leibniz π/4
        var pi = RationalMath.Pi(45);
        Close(pi * pi / 6, SeriesAnalysis.Sum(1 / (n * n), n, 1));
        Close(RationalMath.Exp(2, 45), SeriesAnalysis.Sum(Expression.Pow(2, n) / Fact(n), n, 0));
        Close(RationalMath.Ln(2, 45), SeriesAnalysis.Sum(Expression.Pow(-1, n + 1) / n, n, 1));
        Close(pi / 4, SeriesAnalysis.Sum(Expression.Pow(-1, n) / (2 * n + 1), n, 0));
        // Σ 1/n³ = ζ(3) (Apéry's constant, 1.2020569031595942853997381615...); stays as zeta(3)
        var apery = SeriesAnalysis.Sum(1 / (n * n * n), n, 1);
        Assert.Contains("zeta", apery!.ToString());
        Assert.True(Rational.Abs(Value(apery) - Apery) < new Rational(1, BigInteger.Pow(10, 27)));
    }

    [Fact]
    public void Rational_sums_through_digamma_and_zeta()
    {
        var pi = RationalMath.Pi(45);
        // 1/(n(2n+1)) = 1/n - 1/(n + 1/2): Σ_{n≥1} = ψ(3/2) - ψ(1) = (2 - γ - 2 ln 2) + γ = 2 - 2 ln 2
        Close(2 - 2 * RationalMath.Ln(2, 45), SeriesAnalysis.Sum(1 / (n * (2 * n + 1)), n, 1));
        // 1/(n²(n+1)) = 1/n² - 1/n + 1/(n+1): ζ(2) - 1
        Close(pi * pi / 6 - 1, SeriesAnalysis.Sum(1 / (n * n * (n + 1)), n, 1));
        // Σ_{n≥0} 1/((3n+1)(3n+2)) = (1/3)(ψ(2/3) - ψ(1/3)) = (1/3) π cot(π/3) = π/(3√3) (reflection formula)
        Close(pi / (3 * RationalMath.Sqrt(3, 45)), SeriesAnalysis.Sum(1 / ((3 * n + 1) * (3 * n + 2)), n, 0));
        // Σ_{n≥0} 1/(2n+1)² = (1 - 1/4) ζ(2) = π²/8 (odd squares: ζ(2) minus the even terms ζ(2)/4)
        Close(pi * pi / 8, SeriesAnalysis.Sum(1 / ((2 * n + 1) * (2 * n + 1)), n, 0));
        // ζ(10) = π^10/93555 through the Bernoulli number B_10 = 5/66
        Close(Rational.Pow(pi, 10) / 93555, SeriesAnalysis.Sum(1 / Expression.Pow(n, 10), n, 1));
        // starting index 3: ζ(3) - 1 - 1/8
        var tail = SeriesAnalysis.Sum(1 / (n * n * n), n, 3);
        Assert.True(Rational.Abs(Value(tail!) - (Apery - new Rational(9, 8))) < new Rational(1, BigInteger.Pow(10, 27)));
        // a pole inside the summation range has no sum
        Assert.Null(SeriesAnalysis.Sum(1 / ((n - 5) * (n - 5) * n), n, 1));
    }

    [Fact]
    public void Hurwitz_values_without_a_zeta_form_become_polygamma_sums()
    {
        var n = Expression.Variable("n");
        var pi = RationalMath.Pi(45);
        var tolerance = new Rational(1, BigInteger.Pow(10, 25));
        var one = SeriesAnalysis.Sum(1 / ((3 * n + 1) * (3 * n + 1)), n, 0);
        var two = SeriesAnalysis.Sum(1 / ((3 * n + 2) * (3 * n + 2)), n, 0);
        // all squares not divisible by 3: (1 - 1/9) ζ(2) = 4π²/27
        Assert.True(Rational.Abs(Value(one!) + Value(two!) - 4 * pi * pi / 27) < tolerance);
        // the first one alone: partial sum plus a tail between ∫_N^∞ and ∫_{N-1}^∞ of (3x + 1)^-2
        Rational partial = 0;
        for (int k = 0; k < 200; k++)
        {
            partial += new Rational(1, (3 * k + 1) * (3 * k + 1));
        }

        var rest = Value(one!) - partial;
        Assert.True(rest > new Rational(1, 3 * 601) && rest < new Rational(1, 3 * 598));
    }

    [Fact]
    public void Repeated_and_non_monic_integer_quadratic_factors_are_summed_over_the_poles()
    {
        var n = Expression.Variable("n");
        var pi = RationalMath.Pi(45);
        var tolerance = new Rational(1, BigInteger.Pow(10, 25));
        // Σ_Z 1/(n² + a²) = π coth(πa)/a; -d/da at a = 1 gives Σ_Z 2/(n² + 1)² = π coth π + π²/sinh² π
        var e = RationalMath.Exp(pi, 45);
        Rational sinh = (e - 1 / e) / 2, cosh = (e + 1 / e) / 2;
        var all = (pi * cosh / sinh + pi * pi / (sinh * sinh)) / 2;
        var sum = SeriesAnalysis.Sum(1 / ((n * n + 1) * (n * n + 1)), n, 1);
        Assert.True(Rational.Abs(Value(sum!) - (all - 1) / 2) < tolerance);
        // n² + n/2 + 1 (non-integer linear coefficient): partial sum plus a tail between 1/(N + 1) and 1/(N - 1)
        var half = SeriesAnalysis.Sum(1 / (n * n + n / 2 + 1), n, 0);
        Rational partial = 0;
        for (int k = 0; k < 200; k++)
        {
            partial += 1 / (new Rational(k * k + 1) + new Rational(k, 2));
        }

        var rest = Value(half!) - partial;
        Assert.True(rest > new Rational(1, 201) && rest < new Rational(1, 199));
    }

    [Fact]
    public void Rational_sums_with_irreducible_quadratic_factors()
    {
        var pi = RationalMath.Pi(45);
        Rational Coth(Rational v) { var e = RationalMath.Exp(2 * v, 45); return (e + 1) / (e - 1); }
        // Mittag-Leffler expansion π a coth(πa) = 1 + 2a² Σ_{n≥1} 1/(n² + a²): a = 1 and a = √2
        Close((pi * Coth(pi) - 1) / 2, SeriesAnalysis.Sum(1 / (n * n + 1), n, 1));
        var a = RationalMath.Sqrt(2, 45);
        Close((pi * a * Coth(pi * a) - 1) / 4, SeriesAnalysis.Sum(1 / (n * n + 2), n, 1));
        // Σ_{n≥0} 1/(n² + n + 1) (half-integer real part, tanh): against the partial sum to 10⁵ plus the tail ≈ 1/(N + 1/2)
        var s = SeriesAnalysis.Sum(1 / (n * n + n + 1), n, 0);
        Assert.NotNull(s);
        double partial = 0;
        const int N = 100_000;
        for (int k = 0; k <= N; k++)
        {
            partial += 1.0 / ((double)k * k + k + 1);
        }

        partial += 1.0 / (N + 1.5);
        Assert.True(Math.Abs(Value(s!).ToDouble() - partial) < 1e-9, $"{Value(s!).ToDouble()} vs {partial}");
        // mixed with a rational pole: 1/(n(n² + 1)) = 1/n - n/(n² + 1) leaves Re ψ(1 + i): a sum over the poles, with the value Re ψ(1 + i) + γ
        Assert.Equal(0.0946503206224770 + 0.5772156649015329, Value(SeriesAnalysis.Sum(1 / (n * (n * n + 1)), n, 1)!).ToDouble(), 1e-12);
        // a double pole without simple form uses the derivative of ψ (values in Poles_without_a_simple_form)
        Assert.Contains("polygamma1", SeriesAnalysis.Sum(1 / Expression.Pow(n * n * n + n + 1, 2), n, 1)!.ToString());
    }

    [Fact]
    public void Poles_without_a_simple_form()
    {
        // partial sum plus the integral of the tail from N + 1/2
        foreach (var (f, g, tail) in new (Expression, Func<double, double>, Func<double, double>)[]
        {
            (1 / (Expression.Pow(n, 3) + n + 1), k => 1 / (k * k * k + k + 1), u => 1 / (2 * u * u)),
            (n / (Expression.Pow(n, 4) + n + 1), k => k / (k * k * k * k + k + 1), u => 1 / (2 * u * u)),
            // double and mixed poles: the tail of 1/(n³+n+1)² ~ n^-6 is 1/(5u⁵), of 1/((n³+n+1)²(n+2)) ~ n^-7 is 1/(6u⁶)
            (1 / Expression.Pow(Expression.Pow(n, 3) + n + 1, 2), k => 1 / Math.Pow(k * k * k + k + 1, 2), u => 1 / (5 * Math.Pow(u, 5))),
            (1 / (Expression.Pow(Expression.Pow(n, 3) + n + 1, 2) * (n + 2)), k => 1 / (Math.Pow(k * k * k + k + 1, 2) * (k + 2)), u => 1 / (6 * Math.Pow(u, 6))),
        })
        {
            double partial = 0;
            for (int k = 20_000; k >= 1; k--)
            {
                partial += g(k);
            }

            Assert.Equal(partial + tail(20_000.5), Value(SeriesAnalysis.Sum(f, n, 1)!).ToDouble(), 1e-12);
        }
        // Σ_{n≥1} 1/(n² + n - 1), a quadratic factor with real roots: π tan(π√5/2)/√5 + 1
        Assert.Equal(Math.PI * Math.Tan(Math.PI * Math.Sqrt(5) / 2) / Math.Sqrt(5) + 1, Value(SeriesAnalysis.Sum(1 / (n * n + n - 1), n, 1)!).ToDouble(), 1e-10);
    }

    [Fact]
    public void Radius_and_interval_of_convergence()
    {
        // Σ x^n/n: R = 1; at x = -1 the alternating harmonic series converges, at x = 1 the harmonic series diverges
        var log = SeriesAnalysis.PowerSeries(1 / n, n, 0, 1);
        Assert.Equal(Rational.One, log.Radius!.RationalValue);
        Assert.Equal(Convergence.Convergent, log.AtLeft!.Convergence);
        Assert.Equal(Convergence.Divergent, log.AtRight!.Convergence);
        Assert.True(log.Interval.Contains(-1) && !log.Interval.Contains(1));
        // Σ x^n/n²: both end points converge, [-1, 1]
        var closed = SeriesAnalysis.PowerSeries(1 / (n * n), n, 0, 1);
        Assert.True(closed.Interval.Contains(-1) && closed.Interval.Contains(1));
        // Σ x^n/n!: R = ∞;  Σ n! x^n: R = 0
        Assert.True(SeriesAnalysis.PowerSeries(1 / Fact(n), n, 0).Interval.IsAll);
        Assert.Equal(Rational.Zero, SeriesAnalysis.PowerSeries(Fact(n), n, 0).Radius!.RationalValue);
        // Σ (x-2)^n/(3^n n): a_n/a_{n+1} = 3(n+1)/n → 3, interval [-1, 5)
        var shifted = SeriesAnalysis.PowerSeries(1 / (Expression.Pow(3, n) * n), n, 2, 1);
        Assert.Equal(new Rational(3), shifted.Radius!.RationalValue);
        Assert.True(shifted.Interval.Contains(-1) && !shifted.Interval.Contains(5) && shifted.Interval.Contains(4));
    }

    [Fact]
    public void Lacunary_power_series()
    {
        // Σ x^{2n}/4^n = Σ (x²/4)^n: geometric, |x| < 2, both end points give Σ 1 (divergent)
        var even = SeriesAnalysis.PowerSeries(1 / Expression.Pow(4, n), n, 0, 0, 2);
        Close(2, even.Radius!.Value);
        Assert.False(even.Interval.Contains(2) || even.Interval.Contains(-2));
        Assert.True(even.Interval.Contains(new Rational(19, 10)));
        // Σ (x - 1)^{3n}/(8^n n): w = (x-1)³ with R_w = 8, R = 2; x = -1 gives Σ (-1)^n/n (convergent), x = 3 the harmonic series
        var odd = SeriesAnalysis.PowerSeries(1 / (Expression.Pow(8, n) * n), n, 1, 1, 3);
        Close(2, odd.Radius!.Value);
        Assert.True(odd.Interval.Contains(-1) && !odd.Interval.Contains(3));
    }
}
