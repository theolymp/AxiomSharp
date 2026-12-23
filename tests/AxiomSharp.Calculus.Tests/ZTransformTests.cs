using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ZTransformTests
{
    private static readonly VariableExpression n = new("n");
    private static readonly VariableExpression z = new("z");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

    private static Rational At(Expression e, string name, Rational value) =>
        e.Evaluate(EvaluationContext.Empty.WithDigits(40).With(name, value));

    private static void Close(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tol, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static Expression Z(Expression f) => Transforms.ZTransform.Transform(f, n, z);
    private static Expression Inv(Expression F) => Transforms.ZTransform.InverseTransform(F, z, n);

    [Fact]
    public void Table_entries()
    {
        // Σ z^{-n} = z/(z-1); at z = 2: 2
        Assert.Equal(new Rational(2), At(Z(Expression.Constant(1)), "z", 2));
        Assert.Equal(Rational.One, At(Z(Transforms.KroneckerDelta(n)), "z", 2));
        // δ[n-2] -> z^{-2}
        Assert.Equal(new Rational(1, 4), At(Z(Transforms.KroneckerDelta(n - 2)), "z", 2));
        // u[n-2] -> z^{-2} z/(z-1) = 1/(z(z-1)); at z = 2: 1/2
        Assert.Equal(new Rational(1, 2), At(Z(Transforms.Heaviside(n - 2)), "z", 2));
        // (1/2)^n -> z/(z - 1/2); at z = 1: 2
        Assert.Equal(new Rational(2), At(Z(Expression.Pow(new Rational(1, 2), n)), "z", 1));
        // 2^{n+1} = 2·2^n -> 2z/(z-2); at z = 3: 6
        Assert.Equal(new Rational(6), At(Z(Expression.Pow(2, n + 1)), "z", 3));
    }

    [Fact]
    public void Multiplication_by_n_and_damping()
    {
        // n -> z/(z-1)², at z = 2: 2;  n² -> z(z+1)/(z-1)³, at z = 2: 6
        Assert.Equal(new Rational(2), At(Z(n), "z", 2));
        Assert.Equal(new Rational(6), At(Z(Expression.Pow(n, 2)), "z", 2));
        // n (1/2)^n -> (z/2)/(z - 1/2)², at z = 1: 2
        Assert.Equal(new Rational(2), At(Z(n * Expression.Pow(new Rational(1, 2), n)), "z", 1));
    }

    [Fact]
    public void Trigonometric_sequences()
    {
        var pi = Expression.Pi;
        // sin(πn/2) -> z/(z²+1), at z = 2: 2/5 ; cos(πn/2) -> z²/(z²+1), at z = 2: 4/5
        Assert.Equal(new Rational(2, 5), At(Z(Expression.Sin(pi * n / 2)), "z", 2));
        Assert.Equal(new Rational(4, 5), At(Z(Expression.Cos(pi * n / 2)), "z", 2));
        // cos(πn/3): z(z - 1/2)/(z² - z + 1), at z = 2: 3/3 = 1
        Assert.Equal(Rational.One, At(Z(Expression.Cos(pi * n / 3)), "z", 2));
        // sin(n): z sin 1/(z² - 2z cos 1 + 1)
        var expected = 2 * RationalMath.Sin(1, 45) / (5 - 4 * RationalMath.Cos(1, 45));
        Close(expected, At(Z(Expression.Sin(n)), "z", 2));
    }

    [Fact]
    public void Shift_theorems()
    {
        // u[n-1] (1/2)^{n-1} -> z^{-1} z/(z - 1/2) = 1/(z - 1/2); at z = 1: 2
        var delayed = Transforms.Heaviside(n - 1) * Expression.Pow(new Rational(1, 2), n - 1);
        Assert.Equal(new Rational(2), At(Z(delayed), "z", 1));
        // f = 1: Z{f[n+1]} = z F - z f[0] = z²/(z-1) - z = z/(z-1)
        var F = Z(Expression.Constant(1));
        Assert.Equal(new Rational(2), At(Transforms.ZTransform.ShiftForward(F, z, 1, Expression.Constant(1)), "z", 2));
        // z^{-1} z/(z-1) = 1/(z-1); at z = 2: 1
        Assert.Equal(Rational.One, At(Transforms.ZTransform.ShiftBackward(F, z, 1), "z", 2));
    }

    [Fact]
    public void Inverse_transform_by_partial_fractions()
    {
        // z/(z - 1/2) -> (1/2)^n
        Assert.Equal(new Rational(1, 8), At(Inv(z / (z - new Rational(1, 2))), "n", 3));
        // z/((z-1)(z-2)): F/z = -1/(z-1) + 1/(z-2) -> 2^n - 1
        var f = Inv(z / ((z - 1) * (z - 2)));
        Assert.Equal(new Rational(7), At(f, "n", 3));
        Assert.Equal(Rational.Zero, At(f, "n", 0));
        // z/(z-1)² -> n (double pole)
        Assert.Equal(new Rational(5), At(Inv(z / Expression.Pow(z - 1, 2)), "n", 5));
        // 1/(z - 1/2) = Σ (1/2)^k z^{-k-1}: f[0] = 0, f[n] = (1/2)^{n-1}
        var g = Inv(1 / (z - new Rational(1, 2)));
        Assert.Equal(Rational.Zero, At(g, "n", 0));
        Assert.Equal(Rational.One, At(g, "n", 1));
        Assert.Equal(new Rational(1, 4), At(g, "n", 3));
    }

    [Fact]
    public void Inverse_with_complex_poles()
    {
        // z/(z²+1) -> sin(nπ/2): 1, 0, -1 for n = 1, 2, 3
        var f = Inv(z / (z * z + 1));
        Close(Rational.One, At(f, "n", 1));
        Close(Rational.Zero, At(f, "n", 2));
        Close(Rational.NegativeOne, At(f, "n", 3));
        // Z{ρ^n sin nθ} = zρ sin θ/(z² - 2zρ cos θ + ρ²) with ρ = 2, θ = π/2: 2z/(z²+4); so z/(z²+4) -> 2^{n-1} sin(nπ/2)
        var g = Inv(z / (z * z + 4));
        Close(Rational.One, At(g, "n", 1));
        Close(new Rational(-4), At(g, "n", 3));
        // z(z - 1/2)/(z² - z + 1) -> cos(nπ/3)
        var h = Inv(z * (z - new Rational(1, 2)) / (z * z - z + 1));
        Close(new Rational(1, 2), At(h, "n", 1));
        Close(Rational.NegativeOne, At(h, "n", 3));
    }

    [Fact]
    public void Difference_equations()
    {
        // Fibonacci y[n+2] - y[n+1] - y[n] = 0, y0 = 0, y1 = 1: y[10] = 55, y[20] = 6765
        var fib = Transforms.ZTransform.SolveDifferenceEquation([-1, -1, 1], Expression.Constant(0), [0, 1], n);
        Assert.True(fib.Verified);
        Close(new Rational(55), At(fib.Solution, "n", 10));
        Close(new Rational(6765), At(fib.Solution, "n", 20));
        // y[n+1] - 2y[n] = 1, y0 = 0: y = 2^n - 1
        var lin = Transforms.ZTransform.SolveDifferenceEquation([-2, 1], Expression.Constant(1), [0], n);
        Assert.True(lin.Verified);
        Assert.Equal(new Rational(1023), At(lin.Solution, "n", 10));
        // y[n+2] + y[n] = 0, y0 = 1, y1 = 0: cos(nπ/2)
        var osc = Transforms.ZTransform.SolveDifferenceEquation([1, 0, 1], Expression.Constant(0), [1, 0], n);
        Assert.True(osc.Verified);
        Close(Rational.NegativeOne, At(osc.Solution, "n", 2));
        // y[n+2] - 2y[n+1] + y[n] = 0, y0 = 1, y1 = 3: 1 + 2n (double root 1)
        var rep = Transforms.ZTransform.SolveDifferenceEquation([1, -2, 1], Expression.Constant(0), [1, 3], n);
        Assert.True(rep.Verified);
        Assert.Equal(new Rational(21), At(rep.Solution, "n", 10));
        // forced: y[n+1] - y[n]/2 = (1/3)^n, y0 = 0: y = 6((1/2)^n - (1/3)^n)  (check n = 1: 1 = 6(1/2 - 1/3))
        var forced = Transforms.ZTransform.SolveDifferenceEquation([new Rational(-1, 2), 1], Expression.Pow(new Rational(1, 3), n), [0], n);
        Assert.True(forced.Verified);
        Assert.Equal(6 * (new Rational(1, 8) - new Rational(1, 27)), At(forced.Solution, "n", 3));
    }

    [Fact]
    public void Inverse_with_irreducible_cubic_denominators()
    {
        // z²/(z³ - 2) = z⁻¹/(1 - 2z⁻³) = z⁻¹ + 2z⁻⁴ + 4z⁻⁷ + …: f[1] = 1, f[4] = 2, f[7] = 4, all others 0
        var f = Inv(Expression.Pow(z, 2) / (Expression.Pow(z, 3) - 2));
        Assert.IsNotType<FunctionExpression>(f);
        Rational[] expected = [0, 1, 0, 0, 2, 0, 0, 4, 0];
        for (int k = 0; k < expected.Length; k++)
        {
            Close(expected[k], At(f, "n", k));
        }
        // three real roots: z/(z³ - 3z + 1); f[n] - 3f[n-2] + f[n-3] = δ[n-2] gives 0, 0, 1, 0, 3, -1, 9, -6
        var g = Inv(z / (Expression.Pow(z, 3) - 3 * z + 1));
        Rational[] expectedG = [0, 0, 1, 0, 3, -1, 9, -6];
        for (int k = 0; k < expectedG.Length; k++)
        {
            Close(expectedG[k], At(g, "n", k));
        }
        // mixed with a rational pole: z/((z - 1)(z³ - 2)) = z⁻³/(1 - z⁻¹ - 2z⁻³ + 2z⁻⁴), so
        // f[n] = f[n-1] + 2f[n-3] - 2f[n-4] + δ[n-3]: 0, 0, 0, 1, 1, 1, 3, 3, 3, 7
        var h = Inv(z / ((z - 1) * (Expression.Pow(z, 3) - 2)));
        Rational[] expectedH = [0, 0, 0, 1, 1, 1, 3, 3, 3, 7];
        for (int k = 0; k < expectedH.Length; k++)
        {
            Close(expectedH[k], At(h, "n", k));
        }
        // repeated cubic factor: z/(z³ - 2)² = z⁻⁵(1 - 2z⁻³)⁻² = Σ_k (k + 1)2^k z^{-5-3k}: f[5] = 1, f[8] = 4, f[11] = 12
        var r = Inv(z / Expression.Pow(Expression.Pow(z, 3) - 2, 2));
        Assert.IsNotType<FunctionExpression>(r);
        for (int k = 0; k <= 11; k++)
        {
            Close(k == 5 ? 1 : k == 8 ? 4 : k == 11 ? 12 : 0, At(r, "n", k));
        }
    }

    [Fact]
    public void Inverse_with_coefficients_in_a_quadratic_field()
    {
        // z/(z - √2) = Z{(√2)ⁿ}: at n = 3 the value is 2√2
        var f = Inv(z / (z - Expression.Sqrt(Expression.Constant(2))));
        Assert.IsNotType<FunctionExpression>(f);
        Close(2 * RationalMath.Sqrt(2, 40), At(f, "n", 3));
        Close(4, At(f, "n", 4));
    }
}
