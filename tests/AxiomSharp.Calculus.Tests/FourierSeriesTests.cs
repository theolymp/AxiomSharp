using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class FourierSeriesTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression pi = Expression.Pi;
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));
    private static Rational Pi => RationalMath.Pi(45);

    private static Rational Value(Expression e, params (string, Rational)[] bindings)
    {
        var c = EvaluationContext.Empty.WithDigits(40);
        foreach (var (n, v) in bindings)
        {
            c = c.With(n, v);
        }

        return e.Evaluate(c);
    }

    private static void Close(Rational expected, Rational actual, Rational? tol = null) =>
        Assert.True(Rational.Abs(expected - actual) < (tol ?? Tol), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Square_wave()
    {
        // f = sgn x on [-π, π]: b_n = (2/π)∫₀^π sin nx dx = 2(1 - (-1)^n)/(nπ), a_n = 0 (odd function)
        var s = FourierSeries.Compute(new FunctionExpression("sgn", x), "x", pi);
        Assert.Equal(Rational.Zero, Value(s.A0));
        Close(4 / Pi, Value(s.B(1)));
        Assert.Equal(Rational.Zero, Value(s.B(2)));
        Close(4 / (3 * Pi), Value(s.B(3)));
        Assert.Equal(Rational.Zero, Value(s.A(3)));
        // the closed form in n agrees: b_5 = 4/(5π)
        Assert.NotNull(s.Bn);
        Close(4 / (5 * Pi), Value(s.Bn!, ("n", 5)));
        Assert.Equal(Rational.Zero, Value(s.An!, ("n", 4)));
        // piecewise input gives the same coefficients
        var p = FourierSeries.Compute([new FourierPiece(-pi, Expression.Constant(0), Expression.Constant(-1)),
                                        new FourierPiece(Expression.Constant(0), pi, Expression.Constant(1))], "x", pi);
        Close(4 / (3 * Pi), Value(p.B(3)));
        // S_N(π/2) = (4/π) Σ_k (-1)^k/(2k+1) -> 1; alternating series: error ≤ 4/(π(N+2)) for odd N
        var sum = s.PartialSum(99);
        Close(Rational.One, Value(sum, ("x", Pi / 2)), new Rational(13, 1000));
    }

    [Fact]
    public void Square_wave_Parseval()
    {
        // (1/π)∫ 1 dx = 2 = Σ_{n odd} 16/(n²π²) since Σ_{n odd} 1/n² = π²/8
        var s = FourierSeries.Compute(new FunctionExpression("sgn", x), "x", pi);
        var check = s.Parseval(50, EvaluationContext.Empty.WithDigits(30));
        Close(new Rational(2), check.MeanSquare);
        // remainder (16/π²) Σ_{n odd > 50} 1/n² < (16/π²)/50 ≈ 0.0324
        Assert.True(check.Remainder > 0);
        Assert.True(check.Remainder < new Rational(33, 1000));
        Assert.True(s.Parseval(100).Remainder < check.Remainder);
    }

    [Fact]
    public void Sawtooth()
    {
        // f = x on [-π, π]: b_n = (2/π)∫₀^π x sin nx dx = 2(-1)^{n+1}/n
        var s = FourierSeries.Compute(x, "x", pi);
        Assert.Equal(new Rational(2), Value(s.B(1)));
        Assert.Equal(new Rational(-1), Value(s.B(2)));
        Assert.Equal(new Rational(2, 3), Value(s.B(3)));
        Assert.Equal(Rational.Zero, Value(s.A(2)));
        Assert.Equal(new Rational(-2, 7) * -1, Value(s.Bn!, ("n", 7)));
        // complex form c_n = (a_n - i b_n)/2: c_1 = -i, c_{-1} = i, c_0 = 0
        Assert.Equal(Rational.NegativeOne, Value(s.C(1).Imaginary));
        Assert.Equal(Rational.One, Value(s.C(-1).Imaginary));
        Assert.Equal(Rational.Zero, Value(s.C(0).Real));
        // Parseval: (1/π)∫ x² dx = 2π²/3 = Σ 4/n² (= 4 π²/6)
        var check = s.Parseval(200);
        Close(2 * Pi * Pi / 3, check.MeanSquare);
        Assert.True(check.Remainder > 0 && check.Remainder < new Rational(21, 1000));   // 4 Σ_{n>200} 1/n² < 4/200
    }

    [Fact]
    public void Absolute_value()
    {
        // f = |x| on [-π, π]: a_0 = π, a_n = (2/π)∫₀^π x cos nx dx = 2((-1)^n - 1)/(π n²), b_n = 0
        var s = FourierSeries.Compute(Expression.Abs(x), "x", pi);
        Close(Pi, Value(s.A0));
        Close(-4 / Pi, Value(s.A(1)));
        Assert.Equal(Rational.Zero, Value(s.A(2)));
        Close(-4 / (9 * Pi), Value(s.A(3)));
        Assert.Equal(Rational.Zero, Value(s.B(1)));
        Close(-4 / (25 * Pi), Value(s.An!, ("n", 5)));
        // S_N(0) = π/2 - (4/π) Σ_{odd n ≤ N} 1/n² -> 0
        Close(Rational.Zero, Value(s.PartialSum(41), ("x", 0)), new Rational(1, 30));
    }

    [Fact]
    public void Rational_half_period()
    {
        // f = x² on [-1, 1]: a_0 = ∫ x² dx = 2/3, a_n = 2∫₀¹ x² cos nπx dx = 4(-1)^n/(n²π²)
        var s = FourierSeries.Compute(x * x, "x", Expression.Constant(1));
        Assert.Equal(new Rational(2, 3), Value(s.A0));
        Close(-4 / (Pi * Pi), Value(s.A(1)));
        Close(1 / (Pi * Pi), Value(s.A(2)));
        Assert.Equal(Rational.Zero, Value(s.B(1)));
    }

    [Fact]
    public void Non_polynomial_piece_via_the_antiderivative_engine()
    {
        // f = e^x on [-π, π]: a_n = (-1)^n 2 sinh π/(π(1+n²)), b_n = (-1)^{n+1} 2n sinh π/(π(1+n²))
        var s = FourierSeries.Compute(Expression.Exp(x), "x", pi);
        var sinhPi = RationalMath.Sinh(Pi, 45);
        Close(-2 * sinhPi / (10 * Pi), Value(s.An!, ("n", 3)));   // exponential pieces have a closed form in n
        // x sin x has a closed form for n >= 2; n = 1 is resonant: a_1 = (1/π)∫ x sin x cos x dx = (1/(2π))∫ x sin 2x dx = (1/(2π))(-π) = -1/2
        var engine = FourierSeries.Compute(x * Expression.Sin(x), "x", pi);
        Assert.Equal([1], engine.ResonantIndices);
        Close(new Rational(-1, 2), Value(engine.A(1)));
        Close(2 * sinhPi / Pi, Value(s.A0));
        Close(-sinhPi / Pi, Value(s.A(1)));
        Close(sinhPi / Pi, Value(s.B(1)));
        Close(2 * sinhPi / (5 * Pi), Value(s.A(2)));
    }

    [Fact]
    public void Exponential_piece_with_a_rational_half_period_has_a_closed_form()
    {
        // e^x on [-1, 1] (L = 1, frequencies nπ): ∫ e^x cos kx dx = e^x (cos kx + k sin kx)/(1 + k²), ∫ e^x sin kx dx = e^x (sin kx - k cos kx)/(1 + k²),
        // so a_n = (-1)^n (e - 1/e)/(1 + n²π²) and b_n = -nπ(-1)^n (e - 1/e)/(1 + n²π²)
        var s = FourierSeries.Compute(Expression.Exp(x), "x", Expression.Constant(1));
        var sinh2 = RationalMath.Exp(1, 45) - RationalMath.Exp(-1, 45);
        Close(sinh2, Value(s.A0));   // a_0 = ∫ e^x dx = e - 1/e
        Assert.NotNull(s.An);
        Assert.NotNull(s.Bn);
        foreach (var n in new[] { 1, 2, 5 })
        {
            var sign = n % 2 == 0 ? 1 : -1;
            var d = 1 + n * n * Pi * Pi;
            Close(sign * sinh2 / d, Value(s.A(n)));
            Close(-n * Pi * sign * sinh2 / d, Value(s.B(n)));
            Close(sign * sinh2 / d, Value(s.An!, ("n", n)));
        }
        // x e^{2x} on [-1, 1]: the general term against a direct evaluation of (1/L)∫ x e^{2x} cos(πx) dx by Simpson's rule
        var t = FourierSeries.Compute(x * Expression.Exp(2 * x), "x", Expression.Constant(1));
        var simpson = NumericalIntegration.SimpsonsRule(x * Expression.Exp(2 * x) * Expression.Cos(pi * x), "x", -1, 1, 2000).Value;
        Close(simpson, Value(t.A(1)), new Rational(1, 1_000_000_000));
        // pieces without a closed form still need a π-multiple half period
        Assert.Throws<NotSupportedException>(() => FourierSeries.Compute(Expression.Sin(x * x), "x", Expression.Constant(1)).A(1));
    }

    [Fact]
    public void Irrational_half_period_and_end_points()
    {
        // f = x on [-√2, √2]: b_n = (1/L)∫ x sin(nπx/L) dx = 2L(-1)^{n+1}/(nπ), a_n = 0
        var root2 = Expression.Sqrt(Expression.Constant(2));
        var s = FourierSeries.Compute(x, "x", root2);
        var l = RationalMath.Sqrt(2, 45);
        foreach (var n in new[] { 1, 2, 3 })
        {
            Close((n % 2 == 1 ? 2 : -2) * l / (n * Pi), Value(s.B(n)));
            Close(0, Value(s.A(n)));
        }
        // e^x on [-√2, √2]: a_n = (-1)^n (e^L - e^{-L}) L/(L² + n²π²) (same formula with k = nπ/L)
        var e = FourierSeries.Compute(Expression.Exp(x), "x", root2);
        var sh = RationalMath.Exp(l, 45) - RationalMath.Exp(-l, 45);
        Close(-sh * l / (2 + Pi * Pi), Value(e.A(1)));
    }
}
