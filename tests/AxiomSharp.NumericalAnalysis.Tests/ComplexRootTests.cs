using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.NumericalAnalysis.Tests;

/// <summary>Müller's method in complex arithmetic.</summary>
public class ComplexRootTests
{
    private static readonly Rational Tol = new(1, 1_000_000_000_000);
    private static readonly Expression X = Expression.Variable("x");

    private static Rational Distance2(ComplexOf<Rational> a, ComplexOf<Rational> b) =>
        (a.Re - b.Re) * (a.Re - b.Re) + (a.Im - b.Im) * (a.Im - b.Im);

    [Fact]
    public void Real_start_points_reach_a_complex_root()
    {
        // z² + 1 = 0 has the roots ±i; the real Müller method stops at the negative discriminant, the complex one finds one of them
        var r = RootFinding.MullerComplex(z => z * z + 1, 0, 1, 2, Tol);
        Assert.True(r.Converged);
        var i = ComplexOf<Rational>.I;
        Assert.True(Distance2(r.Root, i) < Tol * Tol || Distance2(r.Root, -i) < Tol * Tol, $"{r.Root}");
        Assert.False(RootFinding.MullerMethod(x => x * x + 1, 0, 1, 2, new Rational(1, 1_000_000), 20).Converged);
    }

    [Fact]
    public void Cube_roots_of_unity_and_the_eighth_root()
    {
        // z³ = 1: from start points near e^{2πi/3} = -1/2 + (√3/2) i the iteration converges to it (√3/2 ≈ 0.8660254037844386)
        var r = RootFinding.MullerComplex(z => z * z * z - 1, new ComplexOf<Rational>(new Rational(-1, 2), new Rational(8, 10)),
            new ComplexOf<Rational>(new Rational(-6, 10), new Rational(9, 10)), new ComplexOf<Rational>(new Rational(-4, 10), new Rational(85, 100)), Tol);
        Assert.True(r.Converged);
        var expected = new ComplexOf<Rational>(new Rational(-1, 2), RationalMath.Sqrt(3, 40) / 2);
        Assert.True(Distance2(r.Root, expected) < Tol * Tol, $"{r.Root}");

        // x⁴ + 1 (expression overload): roots e^{±iπ/4}, e^{±3iπ/4} with |Re| = |Im| = 1/√2; the residual is tiny
        var q = RootFinding.MullerComplex(Expression.Pow(X, 4) + 1, X, new ComplexOf<Rational>(1, 1), new ComplexOf<Rational>(new Rational(1, 2), 1), new ComplexOf<Rational>(1, new Rational(1, 2)));
        Assert.True(q.Converged);
        var half = new Rational(1, 2);
        Assert.True(Rational.Abs(q.Root.Re * q.Root.Re - half) < new Rational(1, 1_000_000_000));
        Assert.True(Rational.Abs(q.Root.Im * q.Root.Im - half) < new Rational(1, 1_000_000_000));
        Assert.True((q.FunctionValue.Re * q.FunctionValue.Re + q.FunctionValue.Im * q.FunctionValue.Im) < new Rational(1, 1_000_000_000_000));
    }

    [Fact]
    public void Real_roots_stay_real()
    {
        // x² - 2 from 0, 1, 2: √2 (the parabola is f itself, the discriminant is a positive real)
        var r = RootFinding.MullerComplex(X * X - 2, X, 0, 1, 2);
        Assert.True(r.Converged);
        Assert.Equal(Rational.Zero, r.Root.Im);
        Assert.True(Rational.Abs(r.Root.Re - RationalMath.Sqrt(2, 40)) < Tol);
    }

    [Fact]
    public void Transcendental_expressions_are_evaluated_in_complex_arithmetic()
    {
        var pi = RationalMath.Pi(45);
        // sin x = 0 near 3: x = π
        AssertRoot(RootFinding.MullerComplex(Expression.Sin(X), X, 2, new Rational(5, 2), 3), pi, 0);
        // eˣ = -1 near 3i: x = iπ
        AssertRoot(RootFinding.MullerComplex(Fn.Exp(X) + 1, X, new(0, 2), new(0, new Rational(5, 2)), new(0, 3)), 0, pi);
        // cosh x = cos(ix) = 0 near 3i/2: x = iπ/2
        AssertRoot(RootFinding.MullerComplex(Expression.Function("cosh", X), X, new(0, 1), new(0, new Rational(3, 2)), new(0, 2)), 0, pi / 2);
        // ln²x + π²/4 = 0: ln x = ±iπ/2, x = ±i
        var ln = Fn.Ln(X);
        AssertRoot(RootFinding.MullerComplex(ln * ln + Expression.Pi * Expression.Pi / 4, X, new(0, new Rational(1, 2)), new(0, 2), new(0, new Rational(3, 2))), 0, 1);
        // principal branches: x - ln(-1) = 0 has the root iπ, x - sqrt(-4) = 0 the root 2i
        AssertRoot(RootFinding.MullerComplex(X - Fn.Ln(Expression.Constant(-1)), X, 0, 1, 2), 0, pi);
        AssertRoot(RootFinding.MullerComplex(X - Expression.Sqrt(Expression.Constant(-4)), X, 0, 1, 2), 0, 2);
    }

    [Fact]
    public void A_function_without_complex_evaluation_is_rejected_at_a_non_real_point()
    {
        Assert.Throws<NotSupportedException>(() => RootFinding.MullerComplex(Expression.Function("erf", X) + 1, X, new(0, 1), new(0, 2), new(1, 1)));
    }

    private static void AssertRoot(RootFinding.ComplexRootResult r, Rational re, Rational im)
    {
        Assert.True(r.Converged);
        Assert.True(Rational.Abs(r.Root.Re - re) < new Rational(1, 1_000_000_000));
        Assert.True(Rational.Abs(r.Root.Im - im) < new Rational(1, 1_000_000_000));
    }
}
