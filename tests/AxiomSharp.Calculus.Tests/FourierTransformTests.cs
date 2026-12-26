using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class FourierTransformTests
{
    private static readonly VariableExpression t = new("t");
    private static readonly VariableExpression w = new("w");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));
    private static Rational Pi => RationalMath.Pi(45);

    private static (Rational Re, Rational Im) At(ComplexExpression e, string name, Rational value)
    {
        var c = EvaluationContext.Empty.WithDigits(40).With(name, value);
        return (e.Real.Evaluate(c), e.Imaginary.Evaluate(c));
    }

    private static void Close(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tol, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static ComplexExpression F(Expression f) => Transforms.Fourier.Transform(f, t, w);

    [Fact]
    public void ToString_is_plain_text_and_ToLatex_is_LaTeX()
    {
        // 1/t^2 has the real transform -pi |w|; string concatenation (Console output) must not show LaTeX
        var f = F(1 / (t * t));
        Assert.Equal(f.Real.Tidy().ToString(), f.ToString());
        Assert.DoesNotContain("\\", f.ToString());
        Assert.Contains("\\pi", f.ToLatex());

        // e^{iw} style results with an imaginary part: "re + i*(im)"
        var c = new ComplexExpression(Expression.Constant(1), Expression.Constant(2));
        Assert.Equal("1 + i*(2)", c.ToString());
    }

    [Fact]
    public void Impulses_and_constants()
    {
        // ∫ δ(t) e^{-iωt} dt = 1
        Assert.Equal((Rational.One, Rational.Zero), At(F(Transforms.Delta(t)), "w", 3));
        // δ(t - 2) -> e^{-2iω}: at ω = 1, cos 2 - i sin 2
        var (re, im) = At(F(Transforms.Delta(t - 2)), "w", 1);
        Close(RationalMath.Cos(2, 45), re);
        Close(-RationalMath.Sin(2, 45), im);
        // 1 -> 2π δ(ω): zero away from ω = 0, and the δ is present
        var one = F(Expression.Constant(1));
        Assert.Contains("delta", one.Real.ToString());
        Assert.Equal(Rational.Zero, At(one, "w", 1).Re);
    }

    [Fact]
    public void Two_sided_exponential_Gaussian_and_rectangle()
    {
        // e^{-2|t|}: 2∫₀^∞ e^{-2t} cos ωt dt = 2·2/(4+ω²); at ω = 1: 4/5
        Assert.Equal((new Rational(4, 5), Rational.Zero), At(F(Expression.Exp(-2 * Expression.Abs(t))), "w", 1));
        // e^{-t²} -> √π e^{-ω²/4}: at ω = 0, √π (the Gaussian integral)
        Close(RationalMath.Sqrt(Pi, 45), At(F(Expression.Exp(-(t * t))), "w", 0).Re);
        // e^{-(t-1)²} = shifted Gaussian: √π e^{-ω²/4} e^{-iω}; at ω = 2: √π e^{-1}(cos 2 - i sin 2)
        var (gr, gi) = At(F(Expression.Exp(-Expression.Pow(t - 1, 2))), "w", 2);
        var amp = RationalMath.Sqrt(Pi, 45) * RationalMath.Exp(-1, 45);
        Close(amp * RationalMath.Cos(2, 45), gr);
        Close(-amp * RationalMath.Sin(2, 45), gi);
        // rect(t): ∫_{-1/2}^{1/2} e^{-iωt} dt = 2 sin(ω/2)/ω; at ω = 1: 2 sin(1/2)
        Close(2 * RationalMath.Sin(new Rational(1, 2), 45), At(F(Transforms.Rect(t)), "w", 1).Re);
        // rect(t/2) = 1 on (-1, 1): 2 sin ω/ω; at ω = 1: 2 sin 1
        Close(2 * RationalMath.Sin(1, 45), At(F(Transforms.Rect(t / 2)), "w", 1).Re);
    }

    [Fact]
    public void One_sided_exponential_and_Lorentzian()
    {
        // u(t) e^{-t}: ∫₀^∞ e^{-(1+iω)t} dt = 1/(1+iω) = (1 - iω)/(1+ω²); at ω = 1: 1/2 - i/2
        Assert.Equal((new Rational(1, 2), new Rational(-1, 2)), At(F(Transforms.Heaviside(t) * Expression.Exp(-t)), "w", 1));
        // 1/(1+t²) -> π e^{-|ω|}; cross-check with the residue theorem: ∫ e^{-it}/(1+t²) dt
        var lor = At(F(1 / (1 + t * t)), "w", 1);
        var residue = ComplexAnalysis.ResidueCalculus.FourierIntegral(1 / (1 + t * t), "t", -1);
        var expected = residue.Real.Evaluate(EvaluationContext.Empty.WithDigits(40));
        Close(expected, lor.Re);
        Close(Pi * RationalMath.Exp(-1, 45), lor.Re);
        // u(t-1) e^{-t} = e^{-1} u(t-1) e^{-(t-1)}: e^{-1} e^{-iω}/(1+iω); at ω = 0: e^{-1}
        Close(RationalMath.Exp(-1, 45), At(F(Transforms.Heaviside(t - 1) * Expression.Exp(-t)), "w", 0).Re);
    }

    [Fact]
    public void Modulation_and_multiplication_by_t()
    {
        // e^{-t²} cos 3t -> (√π/2)[e^{-(ω-3)²/4} + e^{-(ω+3)²/4}]; at ω = 3: (√π/2)(1 + e^{-9})
        var m = At(F(Expression.Exp(-(t * t)) * Expression.Cos(3 * t)), "w", 3);
        Close(RationalMath.Sqrt(Pi, 45) / 2 * (1 + RationalMath.Exp(-9, 45)), m.Re);
        Close(Rational.Zero, m.Im);
        // t e^{-|t|} -> i d/dω 2/(1+ω²) = -4iω/(1+ω²)²; directly: -2i ∫₀^∞ t e^{-t} sin ωt dt = -2i · 2ω/(1+ω²)²; at ω = 1: -i
        var tm = At(F(t * Expression.Exp(-Expression.Abs(t))), "w", 1);
        Close(Rational.Zero, tm.Re);
        Close(Rational.NegativeOne, tm.Im);
        // e^{-|t|} sin t: [G(ω-1) - G(ω+1)]/(2i) with G = 2/(1+ω²); at ω = 1: (2 - 2/5)/(2i) = -4i/5
        var sm = At(F(Expression.Exp(-Expression.Abs(t)) * Expression.Sin(t)), "w", 1);
        Close(Rational.Zero, sm.Re);
        Close(new Rational(-4, 5), sm.Im);
    }

    [Fact]
    public void Rules_and_inverse_by_duality()
    {
        var gauss = F(Expression.Exp(-(t * t)));
        // differentiation theorem vs. the transform of f' = -2t e^{-t²}
        var viaRule = At(Transforms.Fourier.OfDerivative(gauss, w, 1), "w", 1);
        var direct = At(F(-2 * t * Expression.Exp(-(t * t))), "w", 1);
        Close(direct.Re, viaRule.Re);
        Close(direct.Im, viaRule.Im);
        // convolution of e^{-|t|} with itself: (2/(1+ω²))², at ω = 1: 1
        var e = F(Expression.Exp(-Expression.Abs(t)));
        Assert.Equal(Rational.One, At(Transforms.Fourier.Convolution(e, e), "w", 1).Re);
        // scaling theorem reproduces rect(t/2)
        var scaled = At(Transforms.Fourier.Scaling(F(Transforms.Rect(t)), w, new Rational(1, 2)), "w", 1);
        Close(2 * RationalMath.Sin(1, 45), scaled.Re);
        // time shift
        var shifted = At(Transforms.Fourier.TimeShift(gauss, w, 1), "w", 2);
        Close(RationalMath.Sqrt(Pi, 45) * RationalMath.Exp(-1, 45) * RationalMath.Cos(2, 45), shifted.Re);
        // inverse: 2/(1+ω²) -> e^{-|t|}; √π e^{-ω²/4} -> e^{-t²}
        var back = Transforms.Fourier.InverseTransform(2 / (1 + w * w), w, t);
        Close(RationalMath.Exp(-2, 45), At(back, "t", 2).Re);
        Close(RationalMath.Exp(-1, 45), At(Transforms.Fourier.InverseTransform(gauss, w, t), "t", 1).Re);
    }

    [Fact]
    public void Unsupported_functions_stay_as_integrals()
    {
        var r = F(Expression.Exp(t));
        Assert.IsType<ImproperIntegralExpression>(r.Real);
    }

    [Fact]
    public void Rational_functions_with_simple_real_poles_as_principal_values()
    {
        // PV ∫ e^{-iωt}/t dt = -iπ sgn ω (from PV ∫ sin(ωt)/t dt = π sgn ω, the cosine part vanishes by oddness)
        var inv = F(1 / (Expression)t);
        foreach (var omega in new Rational[] { 2, new(-1, 3) })
        {
            var (re, im) = At(inv, "w", omega);
            Close(Rational.Zero, re);
            Close(-Pi * omega.Numerator.Sign, im);
        }
        // 1/(t(t² + 1)) is odd: F = -i ∫ sin(ωt)/(t(t² + 1)) dt = -iπ(1 - e^{-|ω|}) sgn ω (classical integral)
        var mixed = F(1 / (t * (t * t + 1)));
        foreach (var omega in new Rational[] { 1, -2 })
        {
            var (re, im) = At(mixed, "w", omega);
            Close(Rational.Zero, re);
            Close(-Pi * (1 - RationalMath.Exp(-Rational.Abs(omega), 45)) * omega.Numerator.Sign, im);
        }
        // 1/(t - 1) (neither even nor odd): shifting PV 1/t by 1 multiplies by e^{-iω}: -iπ sgn ω (cos ω - i sin ω)
        var shifted = F(1 / (t - 1));
        var (r1, i1) = At(shifted, "w", 1);
        Close(-Pi * RationalMath.Sin(1, 45), r1);
        Close(-Pi * RationalMath.Cos(1, 45), i1);
    }

    [Fact]
    public void Multiple_real_poles_as_finite_parts()
    {
        // finite part of 1/t² is -d/dt PV(1/t); the derivative rule F{g'} = iω F{g} gives -(iω)(-iπ sgn ω) = -π|ω|
        foreach (var omega in new Rational[] { 2, new(-3, 2) })
        {
            var (re, im) = At(F(1 / (t * t)), "w", omega);
            Close(-Pi * Rational.Abs(omega), re);
            Close(Rational.Zero, im);
            // 1/t³ = ½ d²/dt² PV(1/t): F = ½ (iω)² (-iπ sgn ω) = iπ ω² sgn ω / 2
            var (r3, i3) = At(F(1 / (t * t * t)), "w", omega);
            Close(Rational.Zero, r3);
            Close(Pi * omega * omega * omega.Numerator.Sign / 2, i3);
            // 1/(t²(t² + 1)) = 1/t² - 1/(t² + 1): -π|ω| - π e^{-|ω|}
            var (rm, im2) = At(F(1 / (t * t * (t * t + 1))), "w", omega);
            Close(-Pi * Rational.Abs(omega) - Pi * RationalMath.Exp(-Rational.Abs(omega), 45), rm);
            Close(Rational.Zero, im2);
        }
    }

    [Fact]
    public void Rational_functions_by_residues()
    {
        var sqrt2 = RationalMath.Sqrt(2, 45);
        // 1/(1 + t⁴): poles e^{±iπ/4}, e^{±3iπ/4}; F(ω) = (π/√2) e^{-|ω|/√2} (cos(ω/√2) + sin(|ω|/√2)) (real and even)
        var quartic = F(1 / (1 + Expression.Pow(t, 4)));
        Assert.False(quartic.Real is ImproperIntegralExpression);
        foreach (var omega in new Rational[] { 1, -1, new(5, 2), 0 })
        {
            var a = Rational.Abs(omega) / sqrt2;
            var expected = Pi / sqrt2 * RationalMath.Exp(-a, 45) * (RationalMath.Cos(a, 45) + RationalMath.Sin(a, 45));
            var (re, im) = At(quartic, "w", omega);
            Close(expected, re);
            Close(Rational.Zero, im);
        }
        // at ω = 0: ∫ dt/(1 + t⁴) = π/√2
        Close(Pi / sqrt2, At(quartic, "w", 0).Re);

        // double pole: 1/(1 + t²)² -> (π/2)(1 + |ω|) e^{-|ω|} (convolution of two Lorentzians, or by parts)
        var squared = F(1 / ((1 + t * t) * (1 + t * t)));
        Close(Pi / 2 * 3 * RationalMath.Exp(-2, 45), At(squared, "w", 2).Re);
        Close(Pi / 2 * 3 * RationalMath.Exp(-2, 45), At(squared, "w", -2).Re);

        // odd: t/(1 + t²)² = -½ d/dt 1/(1 + t²), so F = -½ (iω) π e^{-|ω|}: purely imaginary, -iπω e^{-|ω|}/2
        var odd = F(t / ((1 + t * t) * (1 + t * t)));
        var (oRe, oIm) = At(odd, "w", 1);
        Close(Rational.Zero, oRe);
        Close(-Pi / 2 * RationalMath.Exp(-1, 45), oIm);
        Close(Pi / 2 * RationalMath.Exp(-1, 45), At(odd, "w", -1).Im);

        // no symmetry: 1/(t² + 2t + 5) = 1/((t + 1)² + 4): shift t -> t + 1 gives e^{iω}·(π/2) e^{-2|ω|}
        var shifted = F(1 / (t * t + 2 * t + 5) + 0 * t);
        var (sRe, sIm) = At(shifted, "w", 1);
        Close(Pi / 2 * RationalMath.Exp(-2, 45) * RationalMath.Cos(1, 45), sRe);
        Close(Pi / 2 * RationalMath.Exp(-2, 45) * RationalMath.Sin(1, 45), sIm);
        // and against the fixed-frequency residue integral ∫ R(t) e^{iat} dt with a = -ω (an independent code path for one ω)
        var cubicOver = (t + 3) / ((t * t + 1) * (t * t + 4));
        var symbolic = At(F(cubicOver), "w", new Rational(3, 2));
        var fixedFrequency = ComplexAnalysis.ResidueCalculus.FourierIntegral(cubicOver, "t", new Rational(-3, 2));
        var c = EvaluationContext.Empty.WithDigits(40);
        Close(fixedFrequency.Real.Evaluate(c), symbolic.Re);
        Close(fixedFrequency.Imaginary.Evaluate(c), symbolic.Im);
        // simple real poles give the principal value: PV ∫ cos(ωt)/(t² - 1) dt = -π sin|ω| (half residues at ±1)
        var (pvRe, pvIm) = At(F(1 / (t * t - 1)), "w", 1);
        Close(-Pi * RationalMath.Sin(1, 45), pvRe);
        Close(Rational.Zero, pvIm);
    }
}
