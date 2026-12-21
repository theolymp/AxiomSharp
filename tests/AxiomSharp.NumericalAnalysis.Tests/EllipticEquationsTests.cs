using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.NumericalAnalysis.Tests;

public class EllipticEquationsTests
{
    private static readonly VariableExpression x = Variable("x"), y = Variable("y");

    [Fact]
    public void Variable_coefficients_converge_with_order_two()
    {
        // manufactured u = sin πx e^y with a = 1 + xy, c = 1: ∇·(a∇u) = a_x u_x + a_y u_y + a Δu = y π cos πx e^y + x u + (1 + xy)(1 - π²) u,
        // so f = -∇·(a∇u) + u
        var u = Sin(Pi * x) * Exp(y);
        var f = -(y * Pi * Cos(Pi * x) * Exp(y) + x * u + (1 + x * y) * (1 - Pi * Pi) * u) + u;
        double Exact(double xv, double yv) => Math.Sin(Math.PI * xv) * Math.Exp(yv);
        double Error(int n)
        {
            var s = EllipticEquations.Solve(x, y, (0, 1), (0, 1), u, a: 1 + x * y, c: 1, f: f, cells: n);
            return s.X.SelectMany(xv => s.Y.Select(yv => Math.Abs(s.At(xv, yv) - Exact(xv, yv)))).Max();
        }
        var (coarse, fine) = (Error(16), Error(32));
        Assert.True(fine < 1e-3, $"error {fine}");
        Assert.InRange(coarse / fine, 3.5, 4.5);
    }

    [Fact]
    public void Heat_equation_in_the_plane_by_alternating_directions()
    {
        // manufactured u = e^{-t}(sin πx sin πy + xy) of u_t = ∇·((1 + x)∇u) + f; the term xy gives time-dependent boundary values.
        // ∇·(a∇u) = a_x u_x + a Δu = e^{-t}(π cos πx sin πy + y) - 2π²(1 + x) e^{-t} sin πx sin πy, and u_t = -u
        var t = Variable("t");
        var u = Exp(-t) * (Sin(Pi * x) * Sin(Pi * y) + x * y);
        var f = -u - Exp(-t) * (Pi * Cos(Pi * x) * Sin(Pi * y) + y) + 2 * Pi * Pi * (1 + x) * Exp(-t) * Sin(Pi * x) * Sin(Pi * y);
        double Exact(double xv, double yv, double tv) => Math.Exp(-tv) * (Math.Sin(Math.PI * xv) * Math.Sin(Math.PI * yv) + xv * yv);
        double Error(int n)
        {
            var s = ParabolicEquations.Solve(x, y, t, (0, 1), (0, 1), Rational.One / 2, Sin(Pi * x) * Sin(Pi * y) + x * y, u, a: 1 + x, f: f, cells: n, steps: n);
            return s.Final.X.SelectMany(xv => s.Final.Y.Select(yv => Math.Abs(s.Final.At(xv, yv) - Exact(xv, yv, 0.5)))).Max();
        }
        var (coarse, fine) = (Error(16), Error(32));
        Assert.True(fine < 1e-3, $"error {fine}");
        Assert.InRange(coarse / fine, 3.3, 4.7);
        Assert.Throws<ArgumentException>(() => ParabolicEquations.Solve(x, y, t, (0, 1), (0, 1), 1, x, Constant(Rational.Zero), a: 1 + t));
    }

    [Fact]
    public void Heat_equation_in_the_plane_with_a_nonlinear_source()
    {
        // manufactured: U = e^{-t} sin πx sin πy solves u_t = Δu + u² + g with g = (2π² - 1) U - U² (since U_t = -U and ΔU = -2π² U)
        var (t, u) = (Variable("t"), Variable("u"));
        var exact = Exp(-t) * Sin(Pi * x) * Sin(Pi * y);
        var f = u * u + (2 * Pi * Pi - 1) * exact - exact * exact;
        double Error(int n)
        {
            var s = ParabolicEquations.Solve(x, y, t, (0, 1), (0, 1), new Rational(1, 2), Sin(Pi * x) * Sin(Pi * y), 0, f: f, cells: n, steps: n, unknown: u);
            return s.Final.X.SelectMany(xv => s.Final.Y.Select(yv =>
                Math.Abs(s.Final.At(xv, yv) - Math.Exp(-0.5) * Math.Sin(Math.PI * xv) * Math.Sin(Math.PI * yv)))).Max();
        }
        var (coarse, fine) = (Error(16), Error(32));
        Assert.True(fine < 2e-3, $"error {fine}");
        Assert.InRange(coarse / fine, 3.3, 4.7);
    }

    [Fact]
    public void Wave_equation_in_the_plane_by_factored_implicit_steps()
    {
        // manufactured u = cos t (sin πx sin πy + xy) of u_tt = ∇·((1 + x)∇u) + f with u_t(0) = 0; u_tt = -u and
        // ∇·(a∇u) = cos t (π cos πx sin πy + y) - 2π²(1 + x) cos t sin πx sin πy, as in the heat test with e^{-t} replaced by cos t
        var t = Variable("t");
        var u = Cos(t) * (Sin(Pi * x) * Sin(Pi * y) + x * y);
        var f = -u - Cos(t) * (Pi * Cos(Pi * x) * Sin(Pi * y) + y) + 2 * Pi * Pi * (1 + x) * Cos(t) * Sin(Pi * x) * Sin(Pi * y);
        double Exact(double xv, double yv, double tv) => Math.Cos(tv) * (Math.Sin(Math.PI * xv) * Math.Sin(Math.PI * yv) + xv * yv);
        double Error(int n)
        {
            var s = WaveEquations.Solve(x, y, t, (0, 1), (0, 1), 1, Sin(Pi * x) * Sin(Pi * y) + x * y, 0, u, a: 1 + x, f: f, cells: n, steps: n);
            return s.Final.X.SelectMany(xv => s.Final.Y.Select(yv => Math.Abs(s.Final.At(xv, yv) - Exact(xv, yv, 1)))).Max();
        }
        // phase errors make single halvings oscillate (ratios 5.0, 3.0, 3.6 from n = 8 to 64); two halvings give about 16 for order 2
        var (coarse, fine) = (Error(16), Error(64));
        Assert.True(fine < 1e-4, $"error {fine}");
        Assert.InRange(coarse / fine, 9, 22);
    }

    [Fact]
    public void Plane_wave_steps_beyond_the_explicit_limit_stay_bounded()
    {
        // u = sin πx sin πy cos(√2 π t) has amplitude 1; with τ = 5h the explicit limit τ ≤ h/√2 is broken sevenfold
        var t = Variable("t");
        var s = WaveEquations.Solve(x, y, t, (0, 1), (0, 1), 4, Sin(Pi * x) * Sin(Pi * y), 0, Constant(Rational.Zero), cells: 40, steps: 32);
        var peak = s.Frames.Max(fr => fr.Values.Max(row => row.Max(Math.Abs)));
        Assert.InRange(peak, 0.9, 1.05);
    }

    [Fact]
    public void Laplace_equation_with_harmonic_boundary_values()
    {
        // x² - y² is harmonic and its second differences are exact, so the five-point stencil reproduces it up to rounding
        var s = EllipticEquations.Solve(x, y, (-1, 1), (0, 2), x * x - y * y, cells: 20);
        Assert.Equal(0.25 - 0.25, s.At(0.5, 0.5), 1e-9);
        Assert.Equal(0 - 1, s.At(0, 1), 1e-9);
        Assert.Throws<ArgumentException>(() => EllipticEquations.Solve(x, y, (0, 1), (0, 1), Constant(Rational.Zero), c: -1));
    }

    // Manufactured solution of u_tt = Δu - u^3 + r: with s = sin πx sin πy and u = s cos t, u_tt = -u and Δu = -2π² u,
    // so r = (2π² - 1) s cos t + (s cos t)^3. At the centre and t = 1 the solution is cos 1.
    [Fact]
    public void Plane_wave_with_a_cubic_source_follows_the_manufactured_solution()
    {
        var (x, y, t, u) = (Variable("x"), Variable("y"), Variable("t"), Variable("u"));
        var s = Sin(Pi * x) * Sin(Pi * y);
        var exact = s * Cos(t);
        var r = (2 * Pi * Pi - 1) * exact + Pow(exact, 3);
        var result = WaveEquations.Solve(x, y, t, (0, 1), (0, 1), until: 1, s, velocity: 0, boundary: 0,
            f: r - Pow(u, 3), cells: 40, steps: 40, unknown: u);
        Assert.Equal(Math.Cos(1), result.At(0.5, 0.5, 1), 5e-3);
    }

    // u = x y t solves u_tt = Δu + (x y t)^3 - u^3 (u_tt = 0, Δu = 0, the source vanishes on the solution); the scheme is exact for
    // functions linear in t and bilinear in space, so only rounding remains.
    [Fact]
    public void Plane_wave_with_a_nonlinear_source_keeps_an_exact_bilinear_solution()
    {
        var (x, y, t, u) = (Variable("x"), Variable("y"), Variable("t"), Variable("u"));
        var result = WaveEquations.Solve(x, y, t, (0, 1), (0, 1), until: 1, Constant(Rational.Zero), velocity: x * y, boundary: x * y * t,
            f: Pow(x * y * t, 3) - Pow(u, 3), cells: 10, steps: 10, unknown: u);
        Assert.Equal(0.3 * 0.7 * 1, result.At(0.3, 0.7, 1), 1e-9);
    }

    // u = 1 + x + y + 2t solves u_t = ∇·(u ∇u): ∇u = (1, 1), Δu = 0, so ∇·(u ∇u) = |∇u|² = 2 = u_t. The scheme is exact for it
    // (face values of a linear u are exact, the extrapolation in t is exact), so only rounding remains.
    [Fact]
    public void Plane_heat_with_a_coefficient_depending_on_u_keeps_an_exact_linear_solution()
    {
        var (x, y, t, u) = (Variable("x"), Variable("y"), Variable("t"), Variable("u"));
        var result = ParabolicEquations.Solve(x, y, t, (0, 1), (0, 1), until: Rational.One / 2, 1 + x + y, boundary: 1 + x + y + 2 * t,
            a: u, cells: 10, steps: 10, unknown: u);
        Assert.Equal(1 + 0.3 + 0.6 + 1, result.At(0.3, 0.6, 0.5), 1e-9);
    }

    // Manufactured solution of u_t = ∇·((1 + u²) ∇u) + r with u = e^{-t} sin πx sin πy; r is the residual of that u, computed symbolically.
    // Halving h and τ must cut the error at the centre by about 4 (order 2).
    [Fact]
    public void Plane_heat_with_a_coefficient_depending_on_u_converges_with_order_two()
    {
        var (x, y, t, u) = (Variable("x"), Variable("y"), Variable("t"), Variable("u"));
        var exact = Exp(-t) * Sin(Pi * x) * Sin(Pi * y);
        var ae = 1 + exact * exact;
        var r = exact.Differentiate("t") - (ae * exact.Differentiate("x")).Differentiate("x") - (ae * exact.Differentiate("y")).Differentiate("y");
        double Error(int n) => Math.Abs(ParabolicEquations.Solve(x, y, t, (0, 1), (0, 1), until: Rational.One / 4, Sin(Pi * x) * Sin(Pi * y), boundary: 0,
            a: 1 + u * u, f: r, cells: n, steps: n, unknown: u).At(0.5, 0.5, 0.25) - Math.Exp(-0.25));
        var (coarse, fine) = (Error(10), Error(20));
        Assert.True(fine < 1e-2 && coarse / fine > 3, $"errors {coarse} and {fine}");
    }
}
