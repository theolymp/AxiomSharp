using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class LaplaceTransformTests
{
    private static readonly VariableExpression t = new("t");
    private static readonly VariableExpression s = new("s");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

    private static Rational At(Expression e, string name, Rational value, params (string, Rational)[] more)
    {
        var ctx = EvaluationContext.Empty.WithDigits(40).With(name, value);
        foreach (var (n, v) in more)
        {
            ctx = ctx.With(n, v);
        }

        return e.Evaluate(ctx);
    }


    private static void Close(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tol, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static Expression L(Expression f) => Transforms.Laplace.Transform(f, t, s);
    private static Expression Inv(Expression F) => Transforms.Laplace.InverseTransform(F, s, t);

    [Fact]
    public void Table_entries_are_exact()
    {
        // ∫₀^∞ e^{-st} t^n dt = n!/s^{n+1}: t³ at s = 2 gives 6/16
        Assert.Equal(new Rational(3, 8), At(L(Expression.Pow(t, 3)), "s", 2));
        Assert.Equal(new Rational(1, 5), At(L(Expression.Constant(1)), "s", 5));
        // 1/(s - a): e^{2t} at s = 3 gives 1
        Assert.Equal(Rational.One, At(L(Expression.Exp(2 * t)), "s", 3));
        // exp(t) without an explicit coefficient
        Assert.Equal(Rational.One, At(L(Expression.Exp(t)), "s", 2));
        // a/(s²+a²), s/(s²+a²) at s = 4, a = 3: 3/25, 4/25
        Assert.Equal(new Rational(3, 25), At(L(Expression.Sin(3 * t)), "s", 4));
        Assert.Equal(new Rational(4, 25), At(L(Expression.Cos(3 * t)), "s", 4));
        // a/(s²-a²), s/(s²-a²) at s = 3, a = 2: 2/5, 3/5
        Assert.Equal(new Rational(2, 5), At(L(Expression.Sinh(2 * t)), "s", 3));
        Assert.Equal(new Rational(3, 5), At(L(Expression.Cosh(2 * t)), "s", 3));
    }

    [Fact]
    public void Fractional_power_uses_the_gamma_function()
    {
        // L{√t} = Γ(3/2)/s^{3/2} = √π/(2 s^{3/2}); at s = 1: √π/2
        var F = L(Expression.Sqrt(t));
        Close(RationalMath.Sqrt(RationalMath.Pi(45), 45) / 2, At(F, "s", 1));
    }

    [Fact]
    public void Linearity_and_symbolic_coefficients()
    {
        // 3 + 2t - 5e^{-t}: 3/s + 2/s² - 5/(s+1) at s = 2 = 3/2 + 1/2 - 5/3 = 1/3
        Assert.Equal(new Rational(1, 3), At(L(3 + 2 * t - 5 * Expression.Exp(-t)), "s", 2));
        // sin(ωt) with a symbolic ω: ω/(s²+ω²) = 2/5 at ω = 2, s = 1
        var w = Expression.Variable("w");
        Assert.Equal(new Rational(2, 5), At(L(Expression.Sin(w * t)), "s", 1, ("w", 2)));
    }

    [Fact]
    public void Shifting_and_multiplication_theorems()
    {
        // t e^{-t} -> 1/(s+1)², at s = 1: 1/4
        Assert.Equal(new Rational(1, 4), At(L(t * Expression.Exp(-t)), "s", 1));
        // t² e^{2t} -> 2/(s-2)³, at s = 3: 2
        Assert.Equal(new Rational(2), At(L(Expression.Pow(t, 2) * Expression.Exp(2 * t)), "s", 3));
        // e^{-t} sin 2t -> 2/((s+1)²+4), at s = 1: 2/8
        Assert.Equal(new Rational(1, 4), At(L(Expression.Exp(-t) * Expression.Sin(2 * t)), "s", 1));
        // e^{t} cos t -> (s-1)/((s-1)²+1), at s = 2: 1/2
        Assert.Equal(new Rational(1, 2), At(L(Expression.Exp(t) * Expression.Cos(t)), "s", 2));
        // t sin t = -d/ds 1/(s²+1) = 2s/(s²+1)², at s = 1: 1/2
        Assert.Equal(new Rational(1, 2), At(L(t * Expression.Sin(t)), "s", 1));
        // sin² t = (1 - cos 2t)/2 -> 1/(2s) - s/(2(s²+4)) = 2/(s(s²+4)), at s = 1: 2/5
        Assert.Equal(new Rational(2, 5), At(L(Expression.Pow(Expression.Sin(t), 2)), "s", 1));
        // sin t cos t = sin(2t)/2 -> 1/(s²+4), at s = 1: 1/5
        Assert.Equal(new Rational(1, 5), At(L(Expression.Sin(t) * Expression.Cos(t)), "s", 1));
        // t cosh t: cosh t = (e^t + e^{-t})/2, so (1/(s-1)² + 1/(s+1)²)/2, at s = 2: (1 + 1/9)/2 = 5/9
        Assert.Equal(new Rational(5, 9), At(L(t * Expression.Cosh(t)), "s", 2));
    }

    [Fact]
    public void Addition_theorem_for_a_phase()
    {
        // sin(2t + 1) = sin 2t cos 1 + cos 2t sin 1 -> (2 cos 1 + s sin 1)/(s² + 4), at s = 1: (2 cos 1 + sin 1)/5
        var F = L(Expression.Sin(2 * t + 1));
        var expected = (2 * RationalMath.Cos(1, 45) + RationalMath.Sin(1, 45)) / 5;
        Close(expected, At(F, "s", 1));
    }

    [Fact]
    public void Heaviside_shift_and_impulse()
    {
        // u(t-2) -> e^{-2s}/s, at s = 1: e^{-2}
        Close(RationalMath.Exp(-2, 45), At(L(Transforms.Heaviside(t - 2)), "s", 1));
        // u(t-1)(t-1) -> e^{-s}/s²
        Close(RationalMath.Exp(-1, 45), At(L(Transforms.Heaviside(t - 1) * (t - 1)), "s", 1));
        // u(t-1) t = u(t-1)((t-1) + 1) -> e^{-s}(1/s² + 1/s), at s = 1: 2/e
        Close(2 * RationalMath.Exp(-1, 45), At(L(Transforms.Heaviside(t - 1) * t), "s", 1));
        // δ(t-3) -> e^{-3s}; at s = 1: e^{-3}
        Close(RationalMath.Exp(-3, 45), At(L(Transforms.Delta(t - 3)), "s", 1));
        // u(t+1) = 1 for t ≥ 0
        Assert.Equal(new Rational(1, 2), At(L(Transforms.Heaviside(t + 1)), "s", 2));
    }

    [Fact]
    public void Rules_as_functions_of_the_transform()
    {
        // f = cos t, F = s/(s²+1); L{f''} = s²F - s f(0) - f'(0) = s³/(s²+1) - s = -s/(s²+1) = L{-cos t}
        var F = L(Expression.Cos(t));
        var d2 = Transforms.Laplace.OfDerivative(F, s, 2, Expression.Constant(1), Expression.Constant(0));
        Assert.Equal(new Rational(-2, 5), At(d2, "s", 2));
        // similarity: L{sin 2t} from L{sin t}: F(s/2)/2 = 2/(s²+4), at s = 1: 2/5
        Assert.Equal(new Rational(2, 5), At(Transforms.Laplace.TimeScaling(L(Expression.Sin(t)), s, 2), "s", 1));
        // F(s-1) for f = t: 1/(s-1)², at s = 3: 1/4
        Assert.Equal(new Rational(1, 4), At(Transforms.Laplace.FrequencyShift(L(t), s, 1), "s", 3));
        // integration theorem: ∫₀ᵗ 1 dτ = t -> 1/s²
        Assert.Equal(new Rational(1, 4), At(Transforms.Laplace.OfIntegral(L(Expression.Constant(1)), s), "s", 2));
    }

    [Fact]
    public void Convolution_theorem()
    {
        // (1 * sin)(t) = ∫₀ᵗ sin(t-τ) dτ = 1 - cos t
        var c = Transforms.Laplace.Convolution(Expression.Constant(1), Expression.Sin(t), t);
        Close(1 - RationalMath.Cos(2, 45), At(c, "t", 2));
        // (t * e^t)(t) = ∫₀ᵗ τ e^{t-τ} dτ = e^t - t - 1
        var d = Transforms.Laplace.Convolution(t, Expression.Exp(t), t);
        Close(RationalMath.Exp(1, 45) - 2, At(d, "t", 1));
    }

    [Fact]
    public void Division_by_t_integrates_the_transform()
    {
        var pi = RationalMath.Pi(40);
        // sin t / t: integral of 1/(σ²+1) from s to ∞ = π/2 - arctan s = arctan(1/s); at s = 1: π/4, at s = 2: arctan(1/2)
        var si = L(Expression.Sin(t) / t);
        Assert.False(si is ImproperIntegralExpression);
        Close(pi / 4, At(si, "s", 1));
        Close(RationalMath.Atan(new Rational(1, 2), 40), At(si, "s", 2));
        // (e^{-t} - e^{-2t})/t: integral of 1/(σ+1) - 1/(σ+2) = ln((s+2)/(s+1)); at s = 0: ln 2 (Frullani), at s = 1: ln(3/2)
        var frullani = L((Expression.Exp(-t) - Expression.Exp(-2 * t)) / t);
        Close(RationalMath.Ln(2, 40), At(frullani, "s", 0));
        Close(RationalMath.Ln(new Rational(3, 2), 40), At(frullani, "s", 1));
        // (1 - cos t)/t: integral of 1/σ - σ/(σ²+1) = ln(√(s²+1)/s); at s = 1: ln √2 = ln(2)/2
        Close(RationalMath.Ln(2, 40) / 2, At(L((1 - Expression.Cos(t)) / t), "s", 1));
        // cos t / t is not integrable at 0: no transform
        Assert.IsType<ImproperIntegralExpression>(L(Expression.Cos(t) / t));
    }

    [Fact]
    public void Logarithm_and_error_function()
    {
        // ∫_0^∞ e^{-t} ln t dt = Γ'(1) = -γ (differentiate Γ(x) = ∫ t^{x-1} e^{-t} dt at x = 1); L{ln t}(1) = -(γ + ln 1)
        var gamma = new Rational(5772156649015329, 10_000_000_000_000_000);
        var ln = L(Expression.Function("ln", t));
        Assert.True(Rational.Abs(At(ln, "s", 1) + gamma) < new Rational(1, 1_000_000_000_000_000));
        // ln(2t) = ln 2 + ln t: at s = 1 the transform is ln 2 - γ
        Assert.True(Rational.Abs(At(L(Expression.Function("ln", 2 * t)), "s", 1) - (RationalMath.Ln(2, 40) - gamma)) < new Rational(1, 1_000_000_000_000_000));

        // erf t: by parts L{erf} = (1/s) L{erf'} = (2/(s√π)) ∫ e^{-st-t²} dt = e^{s²/4} erfc(s/2)/s (completing the square).
        // Check against adaptive Simpson quadrature of ∫_0^30 e^{-2t} erf t dt (the tail beyond 30 is below e^{-60}).
        var erf = L(Expression.Function("erf", t));
        var numeric = NumericalIntegration.AdaptiveSimpsonsRule(Expression.Exp(-2 * t) * Expression.Function("erf", t), "t", 0, 30,
            new Rational(1, 1_000_000_000_000));
        Assert.True(Rational.Abs(At(erf, "s", 2) - numeric.Value) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void Logarithm_times_trigonometric_and_erf_of_a_root()
    {
        // ∫_0^∞ e^{-st} sin(t) ln t dt at s = 1 and ∫ e^{-2t} cos(3t) ln(2t) dt: against Simpson quadrature, on [0, 1] after
        // t = u² (removes the logarithmic singularity: 2u g(u²) → 0) and directly on [1, 50]
        static double Simpson(Func<double, double> g, double a, double b, int n)
        {
            double h = (b - a) / n, sum = g(a) + g(b);
            for (int i = 1; i < n; i++)
            {
                sum += (i % 2 == 1 ? 4 : 2) * g(a + i * h);
            }

            return sum * h / 3;
        }
        static double Quad(Func<double, double> g)
            => Simpson(u => u == 0 ? 0 : 2 * u * g(u * u), 0, 1, 200_000) + Simpson(g, 1, 50, 400_000);
        var sinLn = L(Expression.Sin(t) * Expression.Function("ln", t));
        double q1 = Quad(v => Math.Exp(-v) * Math.Sin(v) * Math.Log(v));
        Assert.True(Math.Abs(At(sinLn, "s", 1).ToDouble() - q1) < 1e-8, $"Expected {q1}, got {At(sinLn, "s", 1).ToDouble()} for {sinLn}");
        var cosLn = L(Expression.Cos(3 * t) * Expression.Function("ln", 2 * t));
        double q2 = Quad(v => Math.Exp(-2 * v) * Math.Cos(3 * v) * Math.Log(2 * v));
        Assert.True(Math.Abs(At(cosLn, "s", 2).ToDouble() - q2) < 1e-8, $"Expected {q2}, got {At(cosLn, "s", 2).ToDouble()} for {cosLn}");
        // erf √t = (2/√π) Σ (-1)^k t^{k+1/2}/(k!(2k+1)); termwise Γ(k + 3/2)/s^{k+3/2} gives Σ (-1)^k binom(2k, k)/(4^k s^{k+3/2})
        var erfRoot = L(Expression.Function("erf", Expression.Sqrt(t)));
        double series = 0, c = 1;
        for (int k = 0; k < 80; k++)
        {
            series += (k % 2 == 0 ? 1 : -1) * c / Math.Pow(3, k + 1.5);
            c *= (2.0 * k + 1) * (2 * k + 2) / ((k + 1.0) * (k + 1) * 4);
        }
        Assert.True(Math.Abs(At(erfRoot, "s", 3).ToDouble() - series) < 1e-12, $"Expected {series} got {erfRoot}");
    }

    [Fact]
    public void Periodic_functions()
    {
        // square wave of period 2 (1 on [0,1), 0 on [1,2)): ∫_0^1 e^{-st} dt / (1 - e^{-2s}) = (1 - e^{-s})/(s(1 - e^{-2s})) = 1/(s(1 + e^{-s}))
        var square = Transforms.Laplace.Periodic(1 - Transforms.Heaviside(t - 1), t, s, Expression.Constant(2));
        Close(1 / (1 + RationalMath.Exp(-1, 40)), At(square, "s", 1));
        Close(1 / (2 * (1 + RationalMath.Exp(-2, 40))), At(square, "s", 2));
        // sawtooth t on [0,1), period 1: ∫_0^1 t e^{-st} dt = (1 - e^{-s}(1 + s))/s², divided by 1 - e^{-s};
        // at s = 1: (1 - 2/e)/(1 - 1/e) = (e - 2)/(e - 1)
        var saw = Transforms.Laplace.Periodic(t, t, s, Expression.Constant(1));
        var e = RationalMath.E(40);
        Close((e - 2) / (e - 1), At(saw, "s", 1));
        // |sin t| (rectified sine), one period [0, π) of sin t: (1 + e^{-πs})/((s² + 1)(1 - e^{-πs})) = coth(πs/2)/(s² + 1)
        var rectified = Transforms.Laplace.Periodic(Expression.Sin(t), t, s, Expression.Pi);
        var ep = RationalMath.Exp(-RationalMath.Pi(40), 40);
        Close((1 + ep) / (2 * (1 - ep)), At(rectified, "s", 1));
        Assert.Throws<ArgumentException>(() => Transforms.Laplace.Periodic(t, t, s, Expression.Constant(-1)));
    }

    [Fact]
    public void Inverse_of_simple_and_repeated_real_poles()
    {
        Assert.Equal(Rational.One, At(Inv(1 / s), "t", 5));
        Assert.Equal(new Rational(5), At(Inv(1 / (s * s)), "t", 5));
        // 1/((s-1)(s-2)) = 1/(s-2) - 1/(s-1) -> e^{2t} - e^{t}
        var f = Inv(1 / ((s - 1) * (s - 2)));
        Close(RationalMath.Exp(2, 45) - RationalMath.Exp(1, 45), At(f, "t", 1));
        // 1/(s+1)³ -> t² e^{-t}/2, at t = 2: 2 e^{-2}
        Close(2 * RationalMath.Exp(-2, 45), At(Inv(1 / Expression.Pow(s + 1, 3)), "t", 2));
        // (2s+3)/(s²(s+1)) = 1/s + 3/s² - 1/(s+1) -> 1 + 3t - e^{-t}
        // check: (s(s+1) + 3(s+1) - s²)/(s²(s+1)) = (4s + 3)/(s²(s+1)) -- so use 4s+3
        Close(1 + 3 - RationalMath.Exp(-1, 45), At(Inv((4 * s + 3) / (s * s * (s + 1))), "t", 1));
    }

    [Fact]
    public void Inverse_of_complex_and_irrational_poles()
    {
        // (s+3)/(s²+2s+5) = ((s+1) + 2)/((s+1)²+4) -> e^{-t}(cos 2t + sin 2t)
        var f = Inv((s + 3) / (s * s + 2 * s + 5));
        Close(RationalMath.Exp(-1, 45) * (RationalMath.Cos(2, 45) + RationalMath.Sin(2, 45)), At(f, "t", 1));
        // s/(s²+1)² = -½ d/ds 1/(s²+1) -> t sin t / 2 (double complex pole)
        Close(RationalMath.Sin(2, 45), At(Inv(s / Expression.Pow(s * s + 1, 2)), "t", 2));
        // 1/(s²-2) -> sinh(√2 t)/√2
        var r2 = RationalMath.Sqrt(2, 45);
        Close(RationalMath.Sinh(r2, 45) / r2, At(Inv(1 / (s * s - 2)), "t", 1));
        // 1/(s⁴+1): with a = 1/√2, 4a⁴ = 1 and 4a³ = √2, the pair L{sin at cosh at - cos at sinh at} = 4a³/(s⁴+4a⁴) gives
        // (sin at cosh at - cos at sinh at)/√2
        var a = 1 / r2;
        var expected = (RationalMath.Sin(a, 45) * RationalMath.Cosh(a, 45) - RationalMath.Cos(a, 45) * RationalMath.Sinh(a, 45)) / r2;
        Close(expected, At(Inv(1 / (Expression.Pow(s, 4) + 1)), "t", 1));
    }

    [Fact]
    public void Inverse_with_delay_and_round_trip()
    {
        // e^{-2s}/(s(s+1)) -> u(t-2)(1 - e^{-(t-2)})
        var f = Inv(Expression.Exp(-2 * s) / (s * (s + 1)));
        Close(1 - RationalMath.Exp(-1, 45), At(f, "t", 3));
        Assert.Equal(Rational.Zero, At(f, "t", 1));
        // L⁻¹{L{t e^{-t} sin 2t}} = t e^{-t} sin 2t
        var g = t * Expression.Exp(-t) * Expression.Sin(2 * t);
        var back = Inv(L(g));
        Close(At(g, "t", new Rational(3, 2)), At(back, "t", new Rational(3, 2)));
        // an irreducible cubic denominator is inverted exactly (see Inverse_with_irreducible_cubic_denominators)
        Assert.IsNotType<FunctionExpression>(Inv(1 / (Expression.Pow(s, 3) - 2)));
    }

    /// <summary>
    /// Checks f against the linear ODE Σ a_k f^{(k)} = 0 at t = 1/2 and 3/2 and the initial values f^{(k)}(0): for F = P/Q with
    /// deg P &lt; deg Q, f solves Q(D) f = 0, and f^{(k)}(0) are the coefficients of s^{-k-1} in the expansion of F at ∞.
    /// </summary>
    private static void SolvesOde(Expression f, Rational[] a, Rational[] initial)
    {
        var derivatives = new List<Expression> { f };
        for (int k = 1; k < a.Length; k++)
        {
            derivatives.Add(derivatives[^1].Differentiate("t"));
        }

        for (int k = 0; k < initial.Length; k++)
        {
            Close(initial[k], At(derivatives[k], "t", 0));
        }

        foreach (var t0 in new[] { new Rational(1, 2), new Rational(3, 2) })
        {
            var sum = Rational.Zero;
            for (int k = 0; k < a.Length; k++)
            {
                sum += a[k] * At(derivatives[k], "t", t0);
            }

            Close(Rational.Zero, sum);
        }
    }

    [Fact]
    public void Derivatives_of_the_impulse()
    {
        // L{δ^{(k)}(t - a) f(t)} = (-1)^k (d/dt)^k [f(t)e^{-st}] at t = a: L{δ'(t)} = s, L{δ''(t)} = s²
        Assert.Equal(new Rational(3), At(L(Transforms.DeltaDerivative(t, 1)), "s", 3));
        Assert.Equal(new Rational(9), At(L(Transforms.DeltaDerivative(t, 2)), "s", 3));
        // δ'(t - 1)·t²: -(d/dt)[t² e^{-st}] at 1 = -(2 - s)e^{-s} = (s - 2)e^{-s}; at s = 3: e^{-3}
        Close(RationalMath.Exp(-3, 45), At(L(Transforms.DeltaDerivative(t - 1, 1) * t * t), "s", 3));
        // δ'(2t) = δ'(t)/(2·2): s/4
        Assert.Equal(new Rational(3, 4), At(L(Transforms.DeltaDerivative(2 * t, 1)), "s", 3));
        // the symbolic derivative of δ is the name used for δ'
        Assert.Equal(Transforms.DeltaDerivative(t, 1), Transforms.Delta(t).Differentiate("t"));

        // (s² + 3s + 3)/(s + 1) = s + 2 + 1/(s + 1) ↦ δ'(t) + 2δ(t) + e^{-t}
        var f = Inv((s * s + 3 * s + 3) / (s + 1));
        var expected = Transforms.DeltaDerivative(t, 1) + 2 * Transforms.Delta(t) + Expression.Exp(-t);
        Close(At(expected, "t", 1), At(f, "t", 1));
        Assert.Contains("delta'", f.ToString());
        // round trip: L{f} at s = 2 is (4 + 6 + 3)/3
        Close(new Rational(13, 3), At(L(f), "s", 2));
        // with a delay: s e^{-s} ↦ δ'(t - 1)
        Close(3 * RationalMath.Exp(-3, 45), At(L(Inv(s * Expression.Exp(-s))), "s", 3));
    }

    [Fact]
    public void Inverse_with_irreducible_cubic_denominators()
    {
        // 1/(s³ - 2): one real root 2^{1/3} and a complex pair; f''' - 2f = 0, f(0) = f'(0) = 0, f''(0) = 1 (F = s⁻³ + 2s⁻⁶ + …)
        var f = Inv(1 / (Expression.Pow(s, 3) - 2));
        Assert.IsNotType<FunctionExpression>(f);
        SolvesOde(f, [-2, 0, 0, 1], [0, 0, 1]);
        // explicitly: f = Σ_ρ e^{ρt}/(3ρ²) over the roots ρ of s³ = 2, with α = 2^{1/3}
        var alpha = RationalMath.Root(2, 3, 45);
        var sqrt3 = RationalMath.Sqrt(3, 45);
        // residues 1/(3ρ²) = ρ/6 (ρ³ = 2); for ρ = α e^{2πi/3}: 2 Re(ρ e^{ρt})/6 = (α/3) e^{-αt/2} Re(e^{2πi/3} e^{i√3αt/2})
        var expected = alpha / 6 * RationalMath.Exp(alpha, 45)
            + alpha / 3 * RationalMath.Exp(-alpha / 2, 45) * RationalMath.Cos(sqrt3 * alpha / 2 + 2 * RationalMath.Pi(45) / 3, 45);
        Close(expected, At(f, "t", 1));
        // three real roots: s³ - 3s + 1 (Δ < 0); f''' - 3f' + f = 0, f(0) = f'(0) = 0, f''(0) = 1
        var g = Inv(1 / (Expression.Pow(s, 3) - 3 * s + 1));
        SolvesOde(g, [1, -3, 0, 1], [0, 0, 1]);
        // mixed with a rational pole: (s + 1)/(s(s³ - 2)) = s⁻³ + s⁻⁴ + …; f'''' - 2f' = 0, f = f' = 0, f'' = f''' = 1
        var h = Inv((s + 1) / (s * (Expression.Pow(s, 3) - 2)));
        SolvesOde(h, [0, -2, 0, 0, 1], [0, 0, 1, 1]);
        // with a delay: e^{-s}/(s³ - 2) gives u(t - 1) f(t - 1)
        var d = Inv(Expression.Exp(-s) / (Expression.Pow(s, 3) - 2));
        Close(At(f, "t", 1), At(d, "t", 2));
        Assert.Equal(Rational.Zero, At(d, "t", new Rational(1, 2)));
        // a repeated irreducible cubic factor: (s³ - 2)² = s⁶ - 4s³ + 4, so f⁽⁶⁾ - 4f''' + 4f = 0 with
        // f = … = f⁽⁴⁾ = 0 and f⁽⁵⁾(0) = 1 (leading term s⁻⁶ of F at ∞)
        var r = Inv(1 / Expression.Pow(Expression.Pow(s, 3) - 2, 2));
        Assert.IsNotType<FunctionExpression>(r);
        SolvesOde(r, [4, 0, 0, -4, 0, 0, 1], [0, 0, 0, 0, 0, 1]);
        // with a numerator and a three-real-root cubic: s/(s³ - 3s + 1)², (s³-3s+1)² = s⁶ - 6s⁴ + 2s³ + 9s² - 6s + 1;
        // F = s⁻⁵ + …, so f⁽⁴⁾(0) = 1 and the lower derivatives vanish
        var r2 = Inv(s / Expression.Pow(Expression.Pow(s, 3) - 3 * s + 1, 2));
        SolvesOde(r2, [1, -6, 9, 2, -6, 0, 1], [0, 0, 0, 0, 1]);
    }

    [Fact]
    public void Initial_value_problems()
    {
        // y'' + y = 0, y(0) = 0, y'(0) = 1 -> sin t
        var r1 = Transforms.Laplace.SolveInitialValueProblem([1, 0, 1], Expression.Constant(0), [0, 1], t);
        Assert.True(r1.Verified);
        Close(RationalMath.Sin(1, 45), At(r1.Solution, "t", 1));
        // y'' - 3y' + 2y = 4, y(0) = y'(0) = 0 -> 2 - 4e^t + 2e^{2t} (particular solution 2, constants from the initial values)
        var r2 = Transforms.Laplace.SolveInitialValueProblem([2, -3, 1], Expression.Constant(4), [0, 0], t);
        Assert.True(r2.Verified);
        Close(2 - 4 * RationalMath.Exp(1, 45) + 2 * RationalMath.Exp(2, 45), At(r2.Solution, "t", 1));
        // resonance y'' + y = sin t, y(0) = y'(0) = 0 -> (sin t - t cos t)/2
        var r3 = Transforms.Laplace.SolveInitialValueProblem([1, 0, 1], Expression.Sin(t), [0, 0], t);
        Assert.True(r3.Verified);
        Close((RationalMath.Sin(2, 45) - 2 * RationalMath.Cos(2, 45)) / 2, At(r3.Solution, "t", 2));
        // damped: y'' + 2y' + 5y = 0, y(0) = 1, y'(0) = -1 -> e^{-t} cos 2t
        var r4 = Transforms.Laplace.SolveInitialValueProblem([5, 2, 1], Expression.Constant(0), [1, -1], t);
        Assert.True(r4.Verified);
        Close(RationalMath.Exp(-1, 45) * RationalMath.Cos(2, 45), At(r4.Solution, "t", 1));
        // switched input: y' + y = u(t-1), y(0) = 0 -> u(t-1)(1 - e^{-(t-1)})
        var r5 = Transforms.Laplace.SolveInitialValueProblem([1, 1], Transforms.Heaviside(t - 1), [0], t);
        Assert.True(r5.Verified);
        Close(1 - RationalMath.Exp(-1, 45), At(r5.Solution, "t", 2));
        Assert.Equal(Rational.Zero, At(r5.Solution, "t", new Rational(1, 2)));
    }

    [Fact]
    public void Initial_value_problem_reports_the_steps()
    {
        var run = Steps.Capture(() => Transforms.Laplace.SolveInitialValueProblem([2, 3, 1], Expression.Constant(0), [1, 0], t));
        var text = run.Steps.ToString();
        Assert.Contains("Transformed equation", text);
        Assert.Contains("Partial fraction decomposition", text);
        Assert.Contains("check", text);
        // y'' + 3y' + 2y = 0, y(0)=1, y'(0)=0: y = 2e^{-t} - e^{-2t}
        Close(2 * RationalMath.Exp(-1, 45) - RationalMath.Exp(-2, 45), At(run.Value.Solution, "t", 1));
    }

    [Fact]
    public void Inverse_with_coefficients_in_a_quadratic_field()
    {
        // 1/(s - √2) = e^{√2 t}: rationalised, s/(s² - 2) + √2/(s² - 2) = cosh √2t + sinh √2t
        var r2 = RationalMath.Sqrt(2, 40);
        var f = Inv(1 / (s - Expression.Sqrt(Expression.Constant(2))));
        Assert.IsNotType<FunctionExpression>(f);
        Close(RationalMath.Exp(r2 / 2, 40), At(f, "t", new Rational(1, 2)));
        // √2/(s² + 2) = L{sin √2 t}; (s + √3)/(s² + 1) = L{cos t + √3 sin t}; √8 = 2√2 is recognised in the same field
        Close(RationalMath.Sin(r2, 40), At(Inv(Expression.Sqrt(Expression.Constant(2)) / (s * s + 2)), "t", 1));
        var r3 = RationalMath.Sqrt(3, 40);
        Close(RationalMath.Cos(2, 40) + r3 * RationalMath.Sin(2, 40), At(Inv((s + Expression.Sqrt(Expression.Constant(3))) / (s * s + 1)), "t", 2));
        var mixed = Inv(Expression.Sqrt(Expression.Constant(8)) / ((s - Expression.Sqrt(Expression.Constant(2))) * s));
        // 2√2/(s(s - √2)) = 2/(s - √2) - 2/s: 2e^{√2 t} - 2
        Close(2 * RationalMath.Exp(r2, 40) - 2, At(mixed, "t", 1));
    }
}
