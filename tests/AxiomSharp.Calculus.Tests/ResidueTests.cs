using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ResidueTests
{
    private static readonly Expression z = Expression.Variable("z");
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));
    private static Rational Pi => RationalMath.Pi(45);

    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(40));

    private static void Close(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tol, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void RealIntegralStepsReportTheFactorisationOnceAndTypesetThePoles()
    {
        var x = Expression.Variable("x");
        var solved = Steps.Capture(() => ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (1 + Expression.Pow(x, 4)), x));
        var texts = solved.Steps.Select(s => s.Description).ToList();

        Assert.Single(texts, d => d.StartsWith("Square-free decomposition", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, d => d.Contains("gcd(1", StringComparison.Ordinal));
        // LaTeX in a description stands between dollar signs
        Assert.All(texts, d => Assert.DoesNotContain("\\", string.Concat(d.Split('$').Where((_, i) => i % 2 == 0))));
    }

    [Fact]
    public void Residues_at_simple_and_higher_order_poles()
    {
        var i = new ComplexOf<Rational>(0, 1);
        // 1/(z²+1) = 1/((z-i)(z+i)): Res_i = 1/(2i) = -i/2
        Assert.Equal(new ComplexOf<Rational>(0, new Rational(-1, 2)), ComplexAnalysis.ResidueCalculus.Residue(1 / (z * z + 1), "z", i));
        // z/(z-1)² = 1/(z-1) + 1/(z-1)²: residue 1
        Assert.Equal(ComplexOf<Rational>.One, ComplexAnalysis.ResidueCalculus.Residue(z / Expression.Pow(z - 1, 2), "z", 1));
        // 1/(z-1)²: no 1/(z-1) term
        Assert.Equal(ComplexOf<Rational>.Zero, ComplexAnalysis.ResidueCalculus.Residue(1 / Expression.Pow(z - 1, 2), "z", 1));
        // 1/(z³(z-1)) at 0: 1/(z-1) = -(1 + z + z² + …), coefficient of z² is -1; at 1: 1/1³ = 1
        var f = 1 / (Expression.Pow(z, 3) * (z - 1));
        Assert.Equal(new ComplexOf<Rational>(-1), ComplexAnalysis.ResidueCalculus.Residue(f, "z", 0));
        Assert.Equal(ComplexOf<Rational>.One, ComplexAnalysis.ResidueCalculus.Residue(f, "z", 1));
        // regular point
        Assert.Equal(ComplexOf<Rational>.Zero, ComplexAnalysis.ResidueCalculus.Residue(f, "z", 2));
        // 1/(z²+1)² at i: order 2, d/dz (z+i)^{-2} = -2(z+i)^{-3} at i: -2/(2i)³ = -2/(-8i) = 1/(4i) = -i/4
        Assert.Equal(new ComplexOf<Rational>(0, new Rational(-1, 4)), ComplexAnalysis.ResidueCalculus.Residue(1 / Expression.Pow(z * z + 1, 2), "z", i));
    }

    [Fact]
    public void Residues_with_exponential_factor_and_listing()
    {
        // e^z/z²: e^z = 1 + z + …, so the coefficient of 1/z is 1
        var list = ComplexAnalysis.ResidueCalculus.Residues(Expression.Exp(z) / (z * z), "z");
        var pole = Assert.Single(list);
        Assert.Equal(2, pole.Order);
        Assert.Equal(Rational.One, Value(pole.Residue.Real));
        // e^{2z}/(z-1): residue e²
        var r = Assert.Single(ComplexAnalysis.ResidueCalculus.Residues(Expression.Exp(2 * z) / (z - 1), "z"));
        Close(RationalMath.Exp(2, 45), Value(r.Residue.Real));
        // 1/(z⁴+1) has four simple poles e^{iπ/4 + ikπ/2}, residues -z_k/4
        var four = ComplexAnalysis.ResidueCalculus.Residues(1 / (Expression.Pow(z, 4) + 1), "z");
        Assert.Equal(4, four.Count);
        foreach (var p in four)
        {
            Close(-Value(p.Location.Real) / 4, Value(p.Residue.Real));
            Close(-Value(p.Location.Imaginary) / 4, Value(p.Residue.Imaginary));
        }
    }

    [Fact]
    public void Contour_integrals_over_circles()
    {
        // |z| = 2 encloses ±i, residues -i/2 and i/2 cancel
        var all = ComplexAnalysis.ResidueCalculus.ContourIntegral(1 / (z * z + 1), "z", ComplexOf<Rational>.Zero, 2);
        Assert.Equal(Rational.Zero, Value(all.Real));
        Assert.Equal(Rational.Zero, Value(all.Imaginary));
        // |z - i| = 1 encloses only i: 2πi(-i/2) = π
        var one = ComplexAnalysis.ResidueCalculus.ContourIntegral(1 / (z * z + 1), "z", new ComplexOf<Rational>(0, 1), 1);
        Assert.Equal(Expression.Pi, one.Real);
        Assert.Equal(Rational.Zero, Value(one.Imaginary));
        // ∮_{|z|=1} e^z/z³ dz = 2πi · (1/2!) = πi
        var e = ComplexAnalysis.ResidueCalculus.ContourIntegral(Expression.Exp(z) / Expression.Pow(z, 3), "z", ComplexOf<Rational>.Zero, 1);
        Assert.Equal(Rational.Zero, Value(e.Real));
        Close(Pi, Value(e.Imaginary));
        // no pole inside: Cauchy's theorem
        var none = ComplexAnalysis.ResidueCalculus.ContourIntegral(1 / (z - 3), "z", ComplexOf<Rational>.Zero, 1);
        Assert.Equal(Rational.Zero, Value(none.Imaginary));
        // a pole on the circle
        Assert.Throws<ArgumentException>(() => ComplexAnalysis.ResidueCalculus.ContourIntegral(1 / (z - 1), "z", ComplexOf<Rational>.Zero, 1));
    }

    [Fact]
    public void Real_integrals_of_rational_functions()
    {
        // ∫ dx/(1+x²) = [arctan x] = π
        Assert.Equal(Expression.Pi, ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (1 + x * x), "x"));
        // ∫ dx/(1+x⁴) = π/√2 (= π/(n sin(π/2n)) for n = 2)
        Close(Pi / RationalMath.Sqrt(2, 45), Value(ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (1 + Expression.Pow(x, 4)), "x")));
        // ∫ dx/(1+x⁶) = π/(3 sin(π/6)) = 2π/3 (quartic factor x⁴ - x² + 1 with roots in Q(√3, i))
        Close(2 * Pi / 3, Value(ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (1 + Expression.Pow(x, 6)), "x")));
        // ∫ x²/(1+x⁴) dx = π/√2 as well (substitute x -> 1/x)
        Close(Pi / RationalMath.Sqrt(2, 45), Value(ComplexAnalysis.ResidueCalculus.RealIntegral(x * x / (1 + Expression.Pow(x, 4)), "x")));
        // ∫ dx/(1+x²)²: x = tan θ gives ∫_{-π/2}^{π/2} cos²θ dθ = π/2
        Close(Pi / 2, Value(ComplexAnalysis.ResidueCalculus.RealIntegral(1 / Expression.Pow(1 + x * x, 2), "x")));
        // ∫ dx/(x²+2x+2) = ∫ du/(u²+1) = π
        Close(Pi, Value(ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (x * x + 2 * x + 2), "x")));
        // 1/((x²+1)(x²+4)) = (1/3)(1/(x²+1) - 1/(x²+4)): (π - π/2)/3 = π/6
        Close(Pi / 6, Value(ComplexAnalysis.ResidueCalculus.RealIntegral(1 / ((x * x + 1) * (x * x + 4)), "x")));
        // divergent cases
        Assert.Throws<ArgumentException>(() => ComplexAnalysis.ResidueCalculus.RealIntegral(x / (x * x + 1), "x"));
        Assert.Throws<ArgumentException>(() => ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (x * x - 1), "x"));
    }

    [Fact]
    public void Fourier_type_integrals_by_Jordans_lemma()
    {
        // ∫ cos x/(1+x²) dx = π/e  (Res_i e^{iz}/(z²+1) = e^{-1}/(2i))
        var c = ComplexAnalysis.ResidueCalculus.FourierIntegral(1 / (1 + x * x), "x", 1);
        Close(Pi * RationalMath.Exp(-1, 45), Value(c.Real));
        Close(Rational.Zero, Value(c.Imaginary));
        // ∫ x sin x/(1+x²) dx = π/e: Res_i z e^{iz}/(z²+1) = i e^{-1}/(2i) = e^{-1}/2, times 2πi gives iπ/e
        var s = ComplexAnalysis.ResidueCalculus.FourierIntegral(x / (1 + x * x), "x", 1);
        Close(Rational.Zero, Value(s.Real));
        Close(Pi * RationalMath.Exp(-1, 45), Value(s.Imaginary));
        // negative frequency: ∫ cos(-2x)/(1+x²) = π e^{-2}, closing in the lower half-plane
        var n = ComplexAnalysis.ResidueCalculus.FourierIntegral(1 / (1 + x * x), "x", -2);
        Close(Pi * RationalMath.Exp(-2, 45), Value(n.Real));
    }

    /// <summary>The numerical value of a complex expression pair.</summary>
    private static ComplexOf<Rational> Value(ComplexExpression e) => new(Value(e.Real), Value(e.Imaginary));

    private static void Close(ComplexOf<Rational> expected, ComplexOf<Rational> actual)
    {
        Close(expected.Re, actual.Re);
        Close(expected.Im, actual.Im);
    }

    [Fact]
    public void Residues_at_the_roots_of_an_irreducible_cubic()
    {
        // 1/(z³ - 2): Res_ρ = 1/(3ρ²) = ρ/6 because ρ³ = 2
        var poles = ComplexAnalysis.ResidueCalculus.Residues(1 / (Expression.Pow(z, 3) - 2), "z");
        Assert.Equal(3, poles.Count);
        var sum = ComplexOf<Rational>.Zero;
        foreach (var p in poles)
        {
            Assert.Equal(1, p.Order);
            var rho = Value(p.Location);
            Close(ComplexOf<Rational>.Zero, rho * rho * rho - 2);   // a root of z³ - 2
            Close(rho / 6, Value(p.Residue));
            sum += Value(p.Residue);
        }
        // the residues of a rational function with deg Q >= deg P + 2 sum to 0 (no residue at infinity)
        Close(ComplexOf<Rational>.Zero, sum);
        var real = Assert.Single(poles, p => p.Location.Imaginary.IsZero);
        Close(RationalMath.Root(2, 3, 45) / 6, Value(real.Residue.Real));
        Assert.Contains("cbrt", real.Residue.Real.ToString());
    }

    [Fact]
    public void Residues_at_the_roots_of_a_repeated_irreducible_cubic()
    {
        // 1/(z³ - 2)² = 1/((z - ρ)² Q(z)²) with Q(z) = z² + ρz + ρ², so Res_ρ = d/dz Q⁻² at ρ = -2Q'(ρ)/Q(ρ)³
        // = -2·3ρ/(27ρ⁶) = -ρ/18 (ρ³ = 2); with e^{z}: Res_ρ = e^ρ (1/Q(ρ)² - ρ/18) = e^ρ (1/(9ρ⁴) - ρ/18)
        var poles = ComplexAnalysis.ResidueCalculus.Residues(1 / Expression.Pow(Expression.Pow(z, 3) - 2, 2), "z");
        Assert.Equal(3, poles.Count);
        var sum = ComplexOf<Rational>.Zero;
        foreach (var p in poles)
        {
            Assert.Equal(2, p.Order);
            var rho = Value(p.Location);
            Close(-rho / 18, Value(p.Residue));
            sum += Value(p.Residue);
        }
        Close(ComplexOf<Rational>.Zero, sum);
        var withExp = ComplexAnalysis.ResidueCalculus.Residues(Expression.Exp(z) / Expression.Pow(Expression.Pow(z, 3) - 2, 2), "z");
        var real = Assert.Single(withExp, p => p.Location.Imaginary.IsZero);
        var r = RationalMath.Root(2, 3, 45);
        Close(RationalMath.Exp(r, 45) * (-r / 18 + 1 / (9 * r * r * r * r)), Value(real.Residue.Real));
    }

    [Fact]
    public void Residues_at_cubic_roots_in_trigonometric_form_and_with_other_poles()
    {
        // z/(z³ - 3z + 1): three real roots 2cos(2πk/9), k = 1, 2, 4; Res_ρ = ρ/(3ρ² - 3)
        var poles = ComplexAnalysis.ResidueCalculus.Residues(z / (Expression.Pow(z, 3) - 3 * z + 1), "z");
        var expected = new[] { 2, 4, 8 }.Select(k => 2 * RationalMath.Cos(new Rational(k, 9) * Pi, 45)).ToList();
        Assert.Equal(3, poles.Count);
        foreach (var p in poles)
        {
            var rho = Value(p.Location.Real);
            Assert.Contains(expected, e => Rational.Abs(e - rho) < Tol);
            Close(rho / (3 * rho * rho - 3), Value(p.Residue.Real));
            Assert.Equal(Rational.Zero, Value(p.Residue.Imaginary));
        }

        // 1/((z - 1)(z³ - 2)): Res_1 = 1/(1 - 2) = -1, Res_ρ = 1/((ρ - 1)·3ρ²)
        var mixed = ComplexAnalysis.ResidueCalculus.Residues(1 / ((z - 1) * (Expression.Pow(z, 3) - 2)), "z");
        Assert.Equal(4, mixed.Count);
        var one = Assert.Single(mixed, p => Value(p.Location) == ComplexOf<Rational>.One);
        Close(new ComplexOf<Rational>(-1), Value(one.Residue));
        foreach (var p in mixed.Where(p => p != one))
        {
            var rho = Value(p.Location);
            Close(ComplexOf<Rational>.One / ((rho - ComplexOf<Rational>.One) * 3 * rho * rho), Value(p.Residue));
        }
        Close(ComplexOf<Rational>.Zero, mixed.Aggregate(ComplexOf<Rational>.Zero, (s, p) => s + Value(p.Residue)));
    }

    [Fact]
    public void Residues_at_cubic_roots_with_an_exponential_factor()
    {
        // e^{2z}/(z³ - 2): Res_ρ = e^{2ρ} ρ/6
        var poles = ComplexAnalysis.ResidueCalculus.Residues(Expression.Exp(2 * z) / (Expression.Pow(z, 3) - 2), "z");
        Assert.Equal(3, poles.Count);
        foreach (var p in poles)
        {
            var rho = Value(p.Location);
            var exp = RationalMath.Exp(2 * rho.Re, 45);
            var e2rho = new ComplexOf<Rational>(exp * RationalMath.Cos(2 * rho.Im, 45), exp * RationalMath.Sin(2 * rho.Im, 45));
            Close(e2rho * rho / 6, Value(p.Residue));
        }
    }

    [Fact]
    public void Contour_integrals_around_cubic_poles()
    {
        var f = 1 / (Expression.Pow(z, 3) - 2);
        // |z - 1| = 1/2 contains only the real root 2^{1/3} ≈ 1.26 (the others have modulus 2^{1/3} and real part -0.63):
        // 2πi · 2^{1/3}/6 = i π 2^{1/3}/3
        var c = ComplexAnalysis.ResidueCalculus.ContourIntegral(f, "z", ComplexOf<Rational>.One, new Rational(1, 2));
        Close(new ComplexOf<Rational>(0, Pi * RationalMath.Root(2, 3, 45) / 3), Value(c));
        // |z| = 2 contains all three poles: the residues sum to 0
        Close(ComplexOf<Rational>.Zero, Value(ComplexAnalysis.ResidueCalculus.ContourIntegral(f, "z", ComplexOf<Rational>.Zero, 2)));
        // |z| = 1 contains none
        Close(ComplexOf<Rational>.Zero, Value(ComplexAnalysis.ResidueCalculus.ContourIntegral(f, "z", ComplexOf<Rational>.Zero, 1)));
        // an irreducible cubic always has a real root: the real integral diverges
        Assert.Throws<ArgumentException>(() => ComplexAnalysis.ResidueCalculus.RealIntegral(1 / (Expression.Pow(x, 3) - 2) / (x * x + 1), "x"));
    }

    [Fact]
    public void Unsupported_denominators_are_reported()
    {
        // the roots 2^{1/4} e^{i(π/4 + kπ/2)} of x⁴ + 2 do not lie in a field Q(√d, i): they come as RootOf with Res = 1/(4θ³) = -θ/8
        var roots = ComplexAnalysis.ResidueCalculus.Residues(1 / (Expression.Pow(z, 4) + 2), "z");
        Assert.Equal(4, roots.Count);
        foreach (var p in roots)
        {
            Close(new ComplexOf<Rational>(-Value(p.Location).Re / 8, -Value(p.Location).Im / 8), Value(p.Residue));
        }
        // functions that are not R(z) e^{λz} are reported
        Assert.Throws<NotSupportedException>(() => ComplexAnalysis.ResidueCalculus.Residues(Expression.Sin(z) / z, "z"));
    }

    [Fact]
    public void Steps_name_the_residue_formula()
    {
        var run = Steps.Capture(() => ComplexAnalysis.ResidueCalculus.RealIntegral(1 / Expression.Pow(1 + x * x, 2), "x"));
        var text = run.Steps.ToString();
        Assert.Contains("Pole of order 2", text);
        Assert.Contains("Residue theorem", text);
        Assert.Contains("upper half-plane", text);
    }
}
