using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;
using static AxiomSharp.Calculus.ComplexAnalysis;

namespace AxiomSharp.Calculus.Tests;

public class HalfPlaneTests
{
    private static readonly VariableExpression x = Expression.Variable("x"), a = Expression.Variable("a"), b = Expression.Variable("b"), w = Expression.Variable("w");

    // trapezoidal rule with x = sinh(s): exponentially accurate for rational integrands
    private static double Line(Func<double, double> f)
    {
        double h = 0.005, sum = 0;
        for (int k = -8000; k <= 8000; k++)
        {
            sum += f(Math.Sinh(k * h)) * Math.Cosh(k * h);
        }

        return sum * h;
    }

    private static double Value(Expression e, params Binding[] at) => e.Evaluate(at).ToDouble();

    [Fact]
    public void Real_integrals_as_sums_over_roots()
    {
        // x = 2^{1/4} u: integral of 1/(x⁴ + 2) is 2^{-3/4} π/√2
        var quartic = ResidueCalculus.RealIntegral(1 / (Expression.Pow(x, 4) + 2), x);
        Assert.Equal(Math.Pow(2, -0.75) * Math.PI / Math.Sqrt(2), Value(quartic), 1e-12);
        Assert.Equal(Value(quartic), Value(quartic.Simplify()), 1e-12);
        // x⁴ + x + 1 has no real root; with a double factor and a second factor
        var f = (x + 3) / (Expression.Pow(x, 4) + x + 1);
        Assert.Equal(Line(v => (v + 3) / (v * v * v * v + v + 1)), Value(ResidueCalculus.RealIntegral(f, x)), 1e-9);
        var g = 1 / (Expression.Pow(Expression.Pow(x, 4) + x + 1, 2) * (x * x + 1));
        Assert.Equal(Line(v => 1 / (Math.Pow(v * v * v * v + v + 1, 2) * (v * v + 1))), Value(ResidueCalculus.RealIntegral(g, x)), 1e-9);
        // x⁴ - 4x + 1 changes its sign between 0 and 1
        Assert.Throws<ArgumentException>(() => ResidueCalculus.RealIntegral(1 / (Expression.Pow(x, 4) - 4 * x + 1), x));
    }

    [Fact]
    public void Improper_integral_over_the_whole_line()
    {
        var found = ImproperIntegrals.Evaluate(1 / (Expression.Pow(x, 4) + x + 1), x, null, null);
        Assert.NotNull(found.Exact);
        Assert.Equal(Line(v => 1 / (v * v * v * v + v + 1)), Value(found.Exact), 1e-9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-2)]
    public void Fourier_integrals_as_sums_over_roots(int frequency)
    {
        var f = 1 / Expression.Pow(Expression.Pow(x, 4) + x + 1, 2);
        double q(double v) => 1 / Math.Pow(v * v * v * v + v + 1, 2);
        var found = ResidueCalculus.FourierIntegral(f, x, frequency);
        Assert.Equal(Line(v => Math.Abs(v) > 1e6 ? 0 : q(v) * Math.Cos(frequency * v)), Value(found.Real), 1e-8);
        Assert.Equal(Line(v => Math.Abs(v) > 1e6 ? 0 : q(v) * Math.Sin(frequency * v)), Value(found.Imaginary), 1e-8);
        // the transform has the opposite sign in the exponent
        var transform = Transforms.Fourier.Transform(f, x, w);
        Assert.Equal(Value(found.Real), Value(transform.Real, w.Is(-frequency)), 1e-12);
        Assert.Equal(Value(found.Imaginary), Value(transform.Imaginary, w.Is(-frequency)), 1e-12);
    }

    [Fact]
    public void Even_functions_have_a_real_transform()
    {
        var transform = Transforms.Fourier.Transform(1 / (Expression.Pow(x, 4) + 2), x, w);
        Assert.True(transform.Imaginary.IsZero);
        Assert.Equal(Math.Pow(2, -0.75) * Math.PI / Math.Sqrt(2), Value(transform.Real, w.Is(0)), 1e-12);
    }

    [Fact]
    public void Contour_integrals_around_all_roots_of_a_factor()
    {
        // the residues of 1/q add up to 0 for degree ≥ 2, those of z³/(z⁴ + z + 1) to 1
        var z = Expression.Variable("z");
        var q = Expression.Pow(z, 4) + z + 1;
        var origin = ComplexOf<Rational>.Zero;
        var one = ResidueCalculus.ContourIntegral(Expression.Pow(z, 3) / q, z, origin, 2);
        Assert.Equal((0, 2 * Math.PI), (Value(one.Real), Value(one.Imaginary)));
        // only the pole at 3 is inside |z - 3| = 1: 2πi/(81 + 4)
        var other = ResidueCalculus.ContourIntegral(1 / (q * (z - 3)), z, new(3, 0), 1);
        Assert.Equal(2 * Math.PI / 85, Value(other.Imaginary), 1e-12);
        // Σ e^α α³/q'(α)·… for f = z³ e^z/q: coefficient sum of the series of e^z at infinity
        var exponential = ResidueCalculus.ContourIntegral(Expression.Pow(z, 3) * Expression.Exp(z) / q, z, origin, 2);
        double expected = 0;
        for (int k = 0; k < 4000; k++)
        {
            var at = System.Numerics.Complex.FromPolarCoordinates(2, 2 * Math.PI * k / 4000);
            expected += (at * at * at * at * System.Numerics.Complex.Exp(at) / (at * at * at * at + at + 1)).Real * 2 * Math.PI / 4000;
        }
        Assert.Equal(expected, Value(exponential.Imaginary), 1e-10);
        // the moduli of the roots are about 0.73 and 1.37: |z| = 1 separates them, the residues at the two roots RootOf inside are taken;
        // compared with the trapezoidal rule on the circle, ∮ f dz = ∫ f(e^{it}) i e^{it} dt (geometric convergence, the poles are 0.27 away)
        System.Numerics.Complex Around(Func<System.Numerics.Complex, System.Numerics.Complex> g)
        {
            System.Numerics.Complex sum = 0;
            for (int k = 0; k < 4000; k++)
            {
                var at = System.Numerics.Complex.FromPolarCoordinates(1, 2 * Math.PI * k / 4000);
                sum += g(at) * System.Numerics.Complex.ImaginaryOne * at * 2 * Math.PI / 4000;
            }
            return sum;
        }
        var separated = ResidueCalculus.ContourIntegral(1 / q, z, origin, 1);
        var direct = Around(w => 1 / (w * w * w * w + w + 1));
        Assert.Equal(direct.Real, Value(separated.Real), 1e-10);
        Assert.Equal(direct.Imaginary, Value(separated.Imaginary), 1e-10);
        // with e^{2z} and a double pole at every root: C(θ) = c₁(θ) + 2c₂(θ)
        var twice = ResidueCalculus.ContourIntegral(Expression.Exp(2 * z) / Expression.Pow(q, 2), z, origin, 1);
        direct = Around(w => System.Numerics.Complex.Exp(2 * w) / System.Numerics.Complex.Pow(w * w * w * w + w + 1, 2));
        Assert.Equal(direct.Real, Value(twice.Real), 1e-9);
        Assert.Equal(direct.Imaginary, Value(twice.Imaginary), 1e-9);
    }

    [Fact]
    public void Real_integrals_with_letters()
    {
        var simple = ResidueCalculus.RealIntegralCases(1 / (x * x + a), x);
        Assert.Single(simple);                                              // a ≤ 0: real poles
        Assert.Equal(Math.PI / Math.Sqrt(3), Value(simple.For(a.Is(3))), 1e-12);
        Assert.Throws<InvalidOperationException>(() => simple.For(a.Is(-1)));
        var two = ResidueCalculus.RealIntegralCases((x + 5) / (Expression.Pow(x * x + 2 * x + a, 3) * (x * x + 1)), x);
        Assert.Equal(Line(v => (v + 5) / (Math.Pow(v * v + 2 * v + 4, 3) * (v * v + 1))), Value(two.For(a.Is(4))), 1e-9);
        Assert.Throws<ArgumentException>(() => ResidueCalculus.RealIntegralCases(x / (x * x + a), x));
    }

    [Fact]
    public void Cubic_factors_with_letters()
    {
        // 1/(x³ + a): a = 8 gives poles -2, 1 ± i√3, a = -8 gives 2, -1 ± i√3; the values come from the method without letters
        var cases = ResidueCalculus.ResidueCases((x + b) / (Expression.Pow(x, 3) + a), x);
        foreach (int value in new[] { 8, -8, 5 })
        {
            var expected = ResidueCalculus.Residues((x + 3) / (Expression.Pow(x, 3) + value), x);
            var found = cases.For(a.Is(value), b.Is(3));
            Assert.Equal(expected.Count, found.Length);
            foreach (var e in expected)
            {
                var same = Assert.Single(found, g => Math.Abs(Value(g.Location.Real) - Value(e.Location.Real)) + Math.Abs(Value(g.Location.Imaginary) - Value(e.Location.Imaginary)) < 1e-9);
                Assert.Equal(Value(e.Residue.Real), Value(same.Residue.Real), 1e-9);
                Assert.Equal(Value(e.Residue.Imaginary), Value(same.Residue.Imaginary), 1e-9);
            }
        }
        // the inverse Laplace transform of 1/(s³ + a) for a = 1: e^{-t}/3 - e^{t/2}(cos(√3t/2) - √3 sin(√3t/2))/3
        var t = Expression.Variable("t");
        var inverse = Transforms.Laplace.InverseCases(1 / (Expression.Pow(x, 3) + a), x, t).For(a.Is(1));
        double T = 0.7, expectedValue = Math.Exp(-T) / 3 - Math.Exp(T / 2) * (Math.Cos(Math.Sqrt(3) * T / 2) - Math.Sqrt(3) * Math.Sin(Math.Sqrt(3) * T / 2)) / 3;
        Assert.Equal(expectedValue, inverse.Substitute(t, new Rational(7, 10)).Evaluate().ToDouble(), 1e-12);
    }

    [Fact]
    public void General_cubic_factors_with_letters()
    {
        // 1/(x³ + ax + 1): a = -3 gives three real poles (Δ = 81), a = 1 and a = -1 one real pole and a complex pair (P > 0, P < 0)
        var cases = ResidueCalculus.ResidueCases((x + b) / (Expression.Pow(x, 3) + a * x + 1), x);
        foreach (int value in new[] { -3, 1, -1 })
        {
            var expected = ResidueCalculus.Residues((x + 3) / (Expression.Pow(x, 3) + value * x + 1), x);
            var found = cases.For(a.Is(value), b.Is(3));
            Assert.Equal(expected.Count, found.Length);
            foreach (var e in expected)
            {
                var same = Assert.Single(found, g => Math.Abs(Value(g.Location.Real) - Value(e.Location.Real)) + Math.Abs(Value(g.Location.Imaginary) - Value(e.Location.Imaginary)) < 1e-9);
                Assert.Equal(Value(e.Residue.Real), Value(same.Residue.Real), 1e-9);
                Assert.Equal(Value(e.Residue.Imaginary), Value(same.Residue.Imaginary), 1e-9);
            }
        }
    }

    [Fact]
    public void Residues_at_roots_without_a_formula()
    {
        // x⁵ - x - 1 has no roots in radicals: five simple poles, Res = 1/Q'(θ) = 1/(5θ⁴ - 1), and the residues add up to 0
        var simple = ResidueCalculus.Residues(1 / (Expression.Pow(x, 5) - x - 1), x);
        Assert.Equal(5, simple.Count);
        foreach (var p in simple)
        {
            var theta = new System.Numerics.Complex(Value(p.Location.Real), Value(p.Location.Imaginary));
            var expected = 1 / (5 * System.Numerics.Complex.Pow(theta, 4) - 1);
            Assert.Equal(expected.Real, Value(p.Residue.Real), 1e-12);
            Assert.Equal(expected.Imaginary, Value(p.Residue.Imaginary), 1e-12);
            Assert.Equal(0, (theta * theta * theta * theta * theta - theta - 1).Magnitude, 1e-12);
        }
        // double poles at the roots of x⁴ + x + 1 together with a simple rational pole at 1: all residues add up to 0
        var mixed = ResidueCalculus.Residues(1 / (Expression.Pow(Expression.Pow(x, 4) + x + 1, 2) * (x - 1)), x);
        Assert.Equal(5, mixed.Count);
        Assert.Contains(mixed, p => p.Order == 1 && Value(p.Location.Real) == 1 && Math.Abs(Value(p.Residue.Real) - 1.0 / 9) < 1e-15);
        Assert.Equal(0, mixed.Sum(p => Value(p.Residue.Real)), 1e-12);
        Assert.Equal(0, mixed.Sum(p => Value(p.Residue.Imaginary)), 1e-12);
    }

    [Fact]
    public void Residues_with_an_exponential_factor_and_letters()
    {
        var k = Expression.Variable("k");
        // double poles at ±√(-a) and a simple one at b; the numbers come from the method without letters
        var f = (x + b) / (Expression.Pow(x * x + a, 2) * (x - 5));
        var cases = ResidueCalculus.ResidueCases(f * Expression.Exp(k * x + 1), x);
        foreach (int value in new[] { 4, -4 })
        {
            var expected = ResidueCalculus.Residues((x + 2) / (Expression.Pow(x * x + value, 2) * (x - 5)) * Expression.Exp(3 * x), x);
            var found = cases.For(a.Is(value), b.Is(2), k.Is(3));
            Assert.Equal(expected.Count, found.Length);
            foreach (var e in expected)
            {
                var same = Assert.Single(found, g => Math.Abs(Value(g.Location.Real) - Value(e.Location.Real)) + Math.Abs(Value(g.Location.Imaginary) - Value(e.Location.Imaginary)) < 1e-12);
                Assert.Equal(1, Value(same.Residue.Real) / (Math.E * Value(e.Residue.Real)), 1e-10);
                Assert.Equal(Math.E * Value(e.Residue.Imaginary), Value(same.Residue.Imaginary), 1e-6);
            }
        }
        Assert.Throws<NotSupportedException>(() => ResidueCalculus.ResidueCases(Expression.Exp(x * x) / (x - a), x));
    }

    [Fact]
    public void Fourier_transforms_with_letters()
    {
        var cases = Transforms.Fourier.TransformCases((x + b) / (x * x + a), x, w);
        Assert.Equal(2, cases.Count);
        foreach (var (av, bv) in new[] { (3, 2), (-4, 1) })
        {
            var expected = Transforms.Fourier.Transform((x + bv) / (x * x + av), x, w);
            var found = cases.For(a.Is(av), b.Is(bv));
            foreach (var at in new Rational[] { new(1, 2), new(-5, 4) })
            {
                Assert.Equal(Value(expected.Real, w.Is(at)), Value(found.Real, w.Is(at)), 1e-12);
                Assert.Equal(Value(expected.Imaginary, w.Is(at)), Value(found.Imaginary, w.Is(at)), 1e-12);
            }
        }
        var power = Transforms.Fourier.TransformCases((x + 2) / Expression.Pow(x * x + 2 * x + a, 3), x, w).For(a.Is(5));
        var direct = Transforms.Fourier.Transform((x + 2) / Expression.Pow(x * x + 2 * x + 5, 3), x, w);
        Assert.Equal(Value(direct.Real, w.Is(1)), Value(power.Real, w.Is(1)), 1e-12);
        Assert.Equal(Value(direct.Imaginary, w.Is(-1)), Value(power.Imaginary, w.Is(-1)), 1e-12);
    }

    [Fact]
    public void Fourier_cases_with_a_multiple_real_pole_give_the_finite_part()
    {
        // F{1/t^m} = (-iw)^(m-1)/(m-1)! * F{1/t} with F{1/t} = -i*pi*sgn(w) (principal value); the shift t -> t - a multiplies by e^{-iwa}.
        // m = 2, a = 3, w = 2: -pi|w| e^{-6i} = -2pi cos 6 + 2pi i sin 6
        var two = Transforms.Fourier.TransformCases(1 / Expression.Pow(x - a, 2), x, w).For(a.Is(3));
        Assert.Equal(-2 * Math.PI * Math.Cos(6), Value(two.Real, w.Is(2)), 1e-12);
        Assert.Equal(2 * Math.PI * Math.Sin(6), Value(two.Imaginary, w.Is(2)), 1e-12);
        // m = 3, a = 1, w = -2: (-iw)^2/2 = -w^2/2 = -2, times -i*pi*sgn(w) = +i*pi gives -2*pi*i; times e^{2i} = 2pi sin 2 - 2pi i cos 2
        var three = Transforms.Fourier.TransformCases(1 / Expression.Pow(x - a, 3), x, w).For(a.Is(1));
        Assert.Equal(2 * Math.PI * Math.Sin(2), Value(three.Real, w.Is(-2)), 1e-12);
        Assert.Equal(-2 * Math.PI * Math.Cos(2), Value(three.Imaginary, w.Is(-2)), 1e-12);
    }

    [Fact]
    public void Assumptions_select_the_case()
    {
        new SymbolScope().Positive(out var c);
        var found = Transforms.Fourier.Transform(1 / (x * x + c * c), x, w);
        Assert.Equal(Math.PI / 2 * Math.Exp(-2), Value(found.Real, c.Is(2), w.Is(-1)), 1e-12);
    }
}
