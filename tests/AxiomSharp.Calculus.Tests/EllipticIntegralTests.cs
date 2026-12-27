using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Xunit.Abstractions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Standard elliptic forms: every antiderivative is differentiated and compared with the integrand at sample points,
/// the amplitude and modulus convention is checked against the complete integrals, and one definite integral against quadrature.
/// </summary>
public class EllipticIntegralTests(ITestOutputHelper output)
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression k = Expression.Variable("k");
    private static readonly Rational Tol = new(1, System.Numerics.BigInteger.Pow(10, 15));

    private Expression Integral(Expression f)
    {
        var F = f.Integrate("x");
        output.WriteLine($"{f} -> {F}");
        return F;
    }

    private static Expression Q(int n, int d) => Expression.Constant(new Rational(n, d));
    private static Expression Sin2(Expression u) => Expression.Pow(Expression.Sin(u), 2);

    private static Rational Eval(Expression e, Rational at, Rational? kv = null)
    {
        var ctx = EvaluationContext.Of(("x", at)).WithDigits(30);
        if (kv is { } kk)
        {
            ctx = ctx.With("k", kk);
        }

        return e.Evaluate(ctx);
    }

    // d/dx F = f at several points inside the real domain of the integrand
    private void CheckDerivative(Expression f, Expression F, Rational[] points, Rational? kv = null)
    {
        var dF = F.Differentiate("x");
        foreach (var p in points)
        {
            Assert.True(Rational.Abs(Eval(dF, p, kv) - Eval(f, p, kv)) < Tol, $"F' != f at {p} for F = {F}");
        }
    }

    private static readonly Rational[] Inside = [new(1, 5), new(1, 3), new(1, 2), new(7, 10)];

    [Fact]
    public void Legendre_first_kind_in_the_amplitude()
    {
        // d/dφ F(φ, k) = 1/√(1 - k² sin²φ) by definition, so ∫ dφ/√(1 - ¼ sin²φ) = F(φ, ½); the derivative rule is checked at 4 points
        var f = 1 / Expression.Sqrt(1 - Q(1, 4) * Sin2(x));
        var F = Integral(f);
        Assert.Equal("EllipticF", Assert.IsType<MultiArgFunctionExpression>(F).FunctionName);
        CheckDerivative(f, F, Inside);
        // a linear argument: ∫ dx/√(1 - ¼ sin²(2x)) = ½ F(2x, ½)
        var g = 1 / Expression.Sqrt(1 - Q(1, 4) * Sin2(2 * x));
        CheckDerivative(g, Integral(g), Inside);
    }

    [Fact]
    public void Legendre_second_kind_in_the_amplitude()
    {
        // d/dφ E(φ, k) = √(1 - k² sin²φ)
        var f = Expression.Sqrt(1 - Q(9, 16) * Sin2(x));
        var F = Integral(f);
        Assert.Equal("EllipticE", Assert.IsType<MultiArgFunctionExpression>(F).FunctionName);
        CheckDerivative(f, F, Inside);
    }

    [Fact]
    public void Algebraic_forms_with_arcsine_amplitude()
    {
        // x = sin θ turns dx/√((1 - x²)(1 - k²x²)) into dθ/√(1 - k² sin²θ)
        var f = 1 / Expression.Sqrt((1 - x * x) * (1 - Q(1, 4) * x * x));
        var F = Integral(f);
        CheckDerivative(f, F, Inside);
        // the same with the expanded quartic 1 - (1 + k²)x² + k²x⁴
        var expanded = 1 / Expression.Sqrt(1 - Q(5, 4) * x * x + Q(1, 4) * Expression.Pow(x, 4));
        CheckDerivative(expanded, Integral(expanded), Inside);
        // E: √(1 - k²x²)/√(1 - x²) dx = √(1 - k² sin²θ) dθ
        var e = Expression.Sqrt(1 - Q(1, 9) * x * x) / Expression.Sqrt(1 - x * x);
        var E = Integral(e);
        Assert.Equal("EllipticE", Assert.IsType<MultiArgFunctionExpression>(E).FunctionName);
        CheckDerivative(e, E, Inside);
    }

    [Fact]
    public void Scaled_roots_and_the_quartic_one_minus_x_to_the_fourth()
    {
        // x = 2t: (4 - x²)(9 - x²) = 36(1 - t²)(1 - 4t²/9), dx = 2dt, so ∫ = (1/3) F(arcsin(x/2), 2/3)
        var f = 1 / Expression.Sqrt((4 - x * x) * (9 - x * x));
        CheckDerivative(f, Integral(f), [new(1, 2), new(1, 1), new(3, 2)]);
        // 1 - x⁴ = (1 - x²)(1 + x²): K = -1, the imaginary modulus i is reduced to F(θ, 1/√2)/√2 with sin θ = √2 x/√(1 + x²)
        var g = 1 / Expression.Sqrt(1 - Expression.Pow(x, 4));
        CheckDerivative(g, Integral(g), Inside);
    }

    [Fact]
    public void Quartic_modulus_is_typeset_as_surd_with_rational_coefficient()
    {
        var g = Integral(1 / Expression.Sqrt(1 - Expression.Pow(x, 4)));
        Assert.Contains(@"\frac{1}{2} \cdot \sqrt{2}\right)", g.ToLatex());
        Assert.DoesNotContain(@"\sqrt{\frac{1}{2}}", g.ToLatex());
    }

    [Fact]
    public void Letter_modulus()
    {
        var f = 1 / Expression.Sqrt((1 - x * x) * (1 - k * k * x * x));
        var F = Integral(f);
        var kv = new Rational(1, 3);
        CheckDerivative(f, F, Inside, kv);
        var g = 1 / Expression.Sqrt(1 - k * k * Sin2(x));
        CheckDerivative(g, Integral(g), Inside, kv);
        var e = Expression.Sqrt(1 - k * k * x * x) / Expression.Sqrt(1 - x * x);
        CheckDerivative(e, Integral(e), Inside, kv);
        var h = Expression.Sqrt(1 - k * k * Sin2(x));
        CheckDerivative(h, Integral(h), Inside, kv);
    }

    [Fact]
    public void Amplitude_and_modulus_convention_match_the_complete_integrals()
    {
        // F(π/2, k) = K(k) and E(π/2, k) = E(k) with the modulus k (not k²)
        var half = Expression.Pi / 2;
        var kv = new Rational(3, 5);
        var ctx = EvaluationContext.Empty.WithDigits(25);
        Close(new MultiArgFunctionExpression("EllipticF", [half, Expression.Constant(kv)]).Evaluate(ctx), Expression.Function("elliptick", Expression.Constant(kv)).Evaluate(ctx));
        Close(new MultiArgFunctionExpression("EllipticE", [half, Expression.Constant(kv)]).Evaluate(ctx), Expression.Function("elliptice", Expression.Constant(kv)).Evaluate(ctx));
        // F(π, k) = 2K(k), F(-φ) = -F(φ)
        var a = new MultiArgFunctionExpression("EllipticF", [Expression.Pi, Expression.Constant(kv)]).Evaluate(ctx);
        Close(a, 2 * Expression.Function("elliptick", Expression.Constant(kv)).Evaluate(ctx));
        Close(new MultiArgFunctionExpression("EllipticF", [Q(-1, 1), Expression.Constant(kv)]).Evaluate(ctx),
              -new MultiArgFunctionExpression("EllipticF", [Q(1, 1), Expression.Constant(kv)]).Evaluate(ctx));
    }

    [Fact]
    public void Definite_integral_agrees_with_quadrature()
    {
        // ∫_0^{7/10} dx/√((1 - x²)(1 - x²/4)) = F(arcsin 7/10, 1/2) - F(0, 1/2), against Simpson's rule on the integrand
        var f = 1 / Expression.Sqrt((1 - x * x) * (1 - Q(1, 4) * x * x));
        var F = Integral(f);
        var exact = Eval(F, new Rational(7, 10)) - Eval(F, Rational.Zero);
        var simpson = NumericalIntegration.SimpsonsRule(f, "x", 0, new Rational(7, 10), 2000).Value;
        Close(exact, simpson, new Rational(1, 100_000_000));
    }

    private static Rational EvalWith(Expression e, Rational at, params (string Name, Rational Value)[] letters)
    {
        var ctx = EvaluationContext.Of(("x", at)).WithDigits(30);
        foreach (var (n, v) in letters)
        {
            ctx = ctx.With(n, v);
        }

        return e.Evaluate(ctx);
    }

    [Fact]
    public void Cosine_amplitude()
    {
        // cos g = sin(π/2 - g), so d/dx F(π/2 - x, k) = -1/√(1 - k² cos² x): the result is F(π/2 - x, k) up to the sign of the slope
        var f = 1 / Expression.Sqrt(1 - Q(1, 4) * Expression.Pow(Expression.Cos(x), 2));
        CheckDerivative(f, Integral(f), Inside);
        var e = Expression.Sqrt(1 - Q(4, 9) * Expression.Pow(Expression.Cos(2 * x), 2));
        CheckDerivative(e, Integral(e), Inside);
        var g = 1 / Expression.Sqrt(1 - k * k * Expression.Pow(Expression.Cos(x), 2));
        CheckDerivative(g, Integral(g), Inside, new Rational(1, 3));
    }

    [Fact]
    public void Letter_constant_term()
    {
        // 1/√(a - b sin² x) = (1/√a) / √(1 - (b/a) sin² x), k² = b/a; a, b letters with 0 < b < a
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        var f = 1 / Expression.Sqrt(a - b * Sin2(x));
        var F = Integral(f);
        var dF = F.Differentiate("x");
        foreach (var p in Inside)
        {
            Close(EvalWith(dF, p, ("a", new(3, 1)), ("b", new(2, 1))), EvalWith(f, p, ("a", new(3, 1)), ("b", new(2, 1))));
        }
    }

    [Fact]
    public void Letter_scaled_quartic()
    {
        // ∫ dx/√((a² - x²)(b² - x²)) = (1/a) F(arcsin(x/b), b/a) for 0 < b < a (the later letter is the smaller root)
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        var f = 1 / Expression.Sqrt((a * a - x * x) * (b * b - x * x));
        var F = Integral(f);
        var dF = F.Differentiate("x");
        foreach (var p in new Rational[] { new(1, 5), new(1, 2), new(1, 1), new(3, 2) })
        {
            Close(EvalWith(dF, p, ("a", new(3, 1)), ("b", new(2, 1))), EvalWith(f, p, ("a", new(3, 1)), ("b", new(2, 1))));
        }
    }

    [Fact]
    public void Non_standard_forms_stay_unevaluated()
    {
        // a cubic with irrational roots, and an irreducible quartic without even symmetry, are outside the slice
        Assert.True(Antiderivatives.TryIntegrate(1 / Expression.Sqrt(x * x * x - 3 * x + 1), "x") is null);
        Assert.True(Antiderivatives.TryIntegrate(1 / Expression.Sqrt(Expression.Pow(x, 4) + 2 * x + 5), "x") is null);
    }

    private static void Close(Rational a, Rational b, Rational? tol = null) =>
        Assert.True(Rational.Abs(a - b) < (tol ?? Tol), $"{a} != {b}");

    // Simpson's rule on the defining integral of Π(n; φ, k) with 4000 panels (error far below 1e-10 for these smooth integrands)
    private static double PiQuadrature(double n, double phi, double kk)
    {
        const int N = 4000;
        double f(double t) { var s2 = Math.Sin(t) * Math.Sin(t); return 1 / ((1 - n * s2) * Math.Sqrt(1 - kk * kk * s2)); }
        double h = phi / N, sum = f(0) + f(phi);
        for (int i = 1; i < N; i++)
        {
            sum += f(i * h) * (i % 2 == 1 ? 4 : 2);
        }

        return sum * h / 3;
    }

    private static double PiNumeric(Rational n, Rational phi, Rational kv) =>
        AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.EllipticPi(n, phi, kv, 30).ToDouble();

    [Theory]
    [InlineData(1, 2, 3, 4, 1, 2)]     // n, φ, k as numerator/denominator pairs
    [InlineData(-2, 1, 1, 1, 3, 5)]
    [InlineData(3, 4, 6, 5, 4, 5)]
    [InlineData(1, 5, 1, 1, 7, 10)]
    public void EllipticPi_matches_Simpson_quadrature(int nn, int nd, int pn, int pd, int kn, int kd)
    {
        // Π(n; φ, k) against the defining integral at (n, φ, k) = (nn/nd, pn/pd, kn/kd)
        Rational n = new(nn, nd), phi = new(pn, pd), kv = new(kn, kd);
        Assert.True(Math.Abs(PiNumeric(n, phi, kv) - PiQuadrature(n.ToDouble(), phi.ToDouble(), kv.ToDouble())) < 1e-10);
    }

    [Fact]
    public void EllipticPi_special_cases_and_periodicity()
    {
        var half = new Rational(1, 2);
        var phi = new Rational(7, 10);
        var pi = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.EllipticPi(Rational.Zero, phi, half, 30);
        var f = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.EllipticF(phi, half, 30);
        Assert.True(Rational.Abs(pi - f) < Tol);   // Π(0; φ, k) = F(φ, k)
        // k = 0: Π(n; φ, 0) = arctan(√(1 - n) tan φ)/√(1 - n), here n = 3/4 gives 2 arctan(tan(φ)/2)
        double expected = 2 * Math.Atan(Math.Tan(0.7) / 2);
        Assert.True(Math.Abs(PiNumeric(new Rational(3, 4), phi, Rational.Zero) - expected) < 1e-12);
        // a full period adds 2Π(n; π/2, k): the amplitude 2 gives φ = π/2 + 0.4292...; compare with quadrature over [0, 2]
        Assert.True(Math.Abs(PiNumeric(new Rational(1, 3), new Rational(2), new Rational(2, 5)) - PiQuadrature(1.0 / 3, 2, 0.4)) < 1e-10);
        // Π(n; π/2, k) at n = k² equals E(k)/(1 - k²) (classical identity)
        var kk = new Rational(3, 5);
        var comp = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.EllipticPi(kk * kk, RationalMath.Pi(40) / 2, kk, 30);
        var e = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions.EllipticE(kk, 30);
        Assert.True(Rational.Abs(comp - e / (1 - kk * kk)) < Tol);
        Assert.Throws<ArgumentOutOfRangeException>(() => PiNumeric(new Rational(2), new Rational(2), half));
    }

    [Fact]
    public void Third_kind_in_the_amplitude()
    {
        // ∫ dx/((1 - ⅓ sin²x)√(1 - ¼ sin²x)) = Π(⅓; x, ½)
        var f = 1 / ((1 - Q(1, 3) * Sin2(x)) * Expression.Sqrt(1 - Q(1, 4) * Sin2(x)));
        var F = Integral(f);
        Assert.Equal("EllipticPi", Assert.IsType<MultiArgFunctionExpression>(F).FunctionName);
        CheckDerivative(f, F, Inside);
        // a linear amplitude and a letter modulus
        var g = 1 / ((1 - Q(1, 3) * Sin2(2 * x)) * Expression.Sqrt(1 - k * k * Sin2(2 * x)));
        var G = Integral(g);
        Assert.Contains("EllipticPi", G.ToString());
        CheckDerivative(g, G, Inside, new Rational(2, 5));
    }

    [Fact]
    public void Third_kind_in_the_algebraic_form()
    {
        // ∫ dx/((1 - ⅓x²)√((1 - x²)(1 - k²x²))) = Π(⅓; arcsin x, k)
        var f = 1 / ((1 - Q(1, 3) * x * x) * Expression.Sqrt((1 - x * x) * (1 - k * k * x * x)));
        var F = Integral(f);
        Assert.Equal("EllipticPi(1/3, asin(x), k)", F.ToString());
        CheckDerivative(f, F, Inside, new Rational(3, 5));
        // scaled quartic (4 - x²)(9 - x²): x = 2t
        var g = 1 / ((1 - Q(1, 5) * x * x) * Expression.Sqrt((4 - x * x) * (9 - x * x)));
        var G = Integral(g);
        Assert.Contains("EllipticPi", G.ToString());
        CheckDerivative(g, G, Inside);
    }

    [Fact]
    public void EllipticPi_prints_and_converts()
    {
        var pi = new MultiArgFunctionExpression("EllipticPi", [Q(1, 3), x, Q(1, 2)]);
        Assert.Equal("EllipticPi(1/3, x, 1/2)", pi.ToString());
        Assert.False(string.IsNullOrEmpty(pi.ToLatex()));
    }

    [Fact]
    public void Public_constructors_keep_the_arguments_apart()
    {
        // F(phi, k) and E(phi, k) take two separate arguments; they used to be packed into one sum phi + k,
        // which lost the modulus. The complete third kind Pi(n, k) is Pi(n; pi/2, k) in the argument order of Integrate.
        var f = Assert.IsType<MultiArgFunctionExpression>(SpecialFunctions.Elliptic.F(x, k));
        Assert.Equal(new[] { x, k }, f.Args);
        var e = Assert.IsType<MultiArgFunctionExpression>(SpecialFunctions.Elliptic.EIncomplete(x, k));
        Assert.Equal(new[] { x, k }, e.Args);
        var n = Expression.Variable("n");
        var pi = Assert.IsType<MultiArgFunctionExpression>(SpecialFunctions.Elliptic.Pi(n, k));
        Assert.Equal(new[] { n, Expression.Pi / 2, k }, pi.Args);
    }
}
