using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.NumericalAnalysis.Tests;

public class ParabolicEquationsTests
{
    private static readonly VariableExpression x = Variable("x"), t = Variable("t");

    private static double MaxError(GridSolution s, Func<double, double, double> exact) =>
        s.X.Max(xi => Math.Abs(s.At(xi, s.T[^1]) - exact(xi, s.T[^1])));

    [Fact]
    public void Variable_coefficients_and_time_dependent_ends()
    {
        // manufactured solution u = e^{-t}(sin πx + x) of u_t = (1 + x) u_xx + x u_x - u + f:
        // u_t = -u, u_xx = -π² e^{-t} sin πx, u_x = e^{-t}(π cos πx + 1), so f = e^{-t}((1 + x)π² sin πx - πx cos πx - x)
        var f = Exp(-t) * ((1 + x) * Pi * Pi * Sin(Pi * x) - Pi * x * Cos(Pi * x) - x);
        double Exact(double xv, double tv) => Math.Exp(-tv) * (Math.Sin(Math.PI * xv) + xv);
        GridSolution Run(int n) => ParabolicEquations.Solve(x, t, 0, 1, 1, Sin(Pi * x) + x,
            EndCondition.Dirichlet(0), EndCondition.Dirichlet(Exp(-t)), a: 1 + x, b: x, c: -1, f: f, cells: n, steps: n);
        var (coarse, fine) = (MaxError(Run(20), Exact), MaxError(Run(40), Exact));
        Assert.True(fine < 1e-3, $"error {fine}");
        // order 2 in x and t: halving h and τ divides the error by about 4
        Assert.InRange(coarse / fine, 3.5, 4.5);
    }

    [Fact]
    public void Nonlinear_source_by_newton_steps_follows_a_travelling_front()
    {
        // u = (1 + e^{x/√6 - 5t/6})^{-2} solves u_t = u_xx + u(1 - u) (a front moving right with speed 5/√6); ends from the formula
        var u = Variable("u");
        var r6 = Sqrt(6);
        var front = Pow(1 + Exp(x / r6 - 5 * t / 6), -2);
        double Exact(double xv, double tv) => Math.Pow(1 + Math.Exp(xv / Math.Sqrt(6) - 5 * tv / 6), -2);
        double Error(int n)
        {
            var s = ParabolicEquations.Solve(x, t, 0, 10, 1, front.Substitute(t, 0), EndCondition.Dirichlet(front.Substitute(x, 0)),
                EndCondition.Dirichlet(front.Substitute(x, 10)), f: u * (1 - u), cells: n, steps: n, unknown: u);
            return s.X.Select((xv, i) => Math.Abs(s.Values[^1][i] - Exact(xv, 1))).Max();
        }
        var (coarse, fine) = (Error(40), Error(80));
        Assert.True(fine < 1e-3, $"error {fine}");
        Assert.InRange(coarse / fine, 3.3, 4.7);
    }

    [Fact]
    public void Nonlinear_source_that_is_linear_agrees_with_the_coefficient_c()
    {
        // f = -2u through Newton gives the same values as c = -2 (Newton ends after one exact step)
        var u = Variable("u");
        var viaNewton = ParabolicEquations.Solve(x, t, 0, 1, 1, Sin(Pi * x), EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), f: -2 * u, cells: 20, steps: 20, unknown: u);
        var viaC = ParabolicEquations.Solve(x, t, 0, 1, 1, Sin(Pi * x), EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), c: -2, cells: 20, steps: 20);
        Assert.Equal(viaC.Values[^1][10], viaNewton.Values[^1][10], 1e-12);
    }

    [Fact]
    public void Sine_gordon_kink_by_newton_steps()
    {
        // u = 4 atan(e^ξ), ξ = (x - t/2)/√(3/4), is a kink of u_tt = u_xx - sin u moving with speed 1/2; ends and u_t(x, 0) from the formula
        var u = Variable("u");
        var kink = 4 * Atan(Exp((x - t / 2) / Sqrt(new Rational(3, 4))));
        var velocity = DifferentialCalculus.Differentiate(kink, t).Substitute(t, 0);
        double Exact(double xv, double tv) => 4 * Math.Atan(Math.Exp((xv - tv / 2) / Math.Sqrt(0.75)));
        double Error(int n)
        {
            var s = WaveEquations.Solve(x, t, -10, 10, 2, kink.Substitute(t, 0), velocity, EndCondition.Dirichlet(kink.Substitute(x, -10)),
                EndCondition.Dirichlet(kink.Substitute(x, 10)), f: -Sin(u), cells: n, steps: n / 5, unknown: u);
            return s.X.Select((xv, i) => Math.Abs(s.Values[^1][i] - Exact(xv, 2))).Max();
        }
        var (coarse, fine) = (Error(100), Error(200));
        Assert.True(fine < 2e-2, $"error {fine}");
        Assert.InRange(coarse / fine, 3.3, 4.7);
    }

    [Fact]
    public void Diffusion_that_depends_on_u()
    {
        // manufactured: U = e^{-t} sin πx solves u_t = ((1 + u²) u_x)_x + g with g = U_t - ((1 + U²) U_x)_x, formed by symbolic derivatives
        var u = Variable("u");
        var exact = Exp(-t) * Sin(Pi * x);
        var g = DifferentialCalculus.Differentiate(exact, t) - DifferentialCalculus.Differentiate((1 + exact * exact) * DifferentialCalculus.Differentiate(exact, x), x);
        double Error(int n)
        {
            var s = ParabolicEquations.Solve(x, t, 0, 1, 1, Sin(Pi * x), EndCondition.Dirichlet(0), EndCondition.Dirichlet(0),
                a: 1 + u * u, f: g, cells: n, steps: n, unknown: u);
            return s.X.Select((xv, i) => Math.Abs(s.Values[^1][i] - Math.Exp(-1) * Math.Sin(Math.PI * xv))).Max();
        }
        var (coarse, fine) = (Error(20), Error(40));
        Assert.True(fine < 1e-3, $"error {fine}");
        Assert.InRange(coarse / fine, 3.3, 4.7);
    }

    [Fact]
    public void Neumann_ends()
    {
        // u = e^{-π² t} cos πx + x solves u_t = u_xx with u_x = 1 at both ends
        var s = ParabolicEquations.Solve(x, t, 0, 1, Rational.One / 10, Cos(Pi * x) + x, EndCondition.Neumann(1), EndCondition.Neumann(1), cells: 50, steps: 50);
        Assert.True(MaxError(s, (xv, tv) => Math.Exp(-Math.PI * Math.PI * tv) * Math.Cos(Math.PI * xv) + xv) < 2e-4);
    }

    [Fact]
    public void Wave_equation_with_variable_speed()
    {
        // manufactured u = sin πx cos t of u_tt = (1 + x) u_xx + f: u_tt = -u, u_xx = -π² u, so f = ((1 + x)π² - 1) sin πx cos t
        var f = ((1 + x) * Pi * Pi - 1) * Sin(Pi * x) * Cos(t);
        double Exact(double xv, double tv) => Math.Sin(Math.PI * xv) * Math.Cos(tv);
        GridSolution Run(int n) => WaveEquations.Solve(x, t, 0, 1, 2, Sin(Pi * x), Constant(Rational.Zero),
            EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), a: 1 + x, f: f, cells: n, steps: n);
        var (coarse, fine) = (MaxError(Run(40), Exact), MaxError(Run(80), Exact));
        Assert.True(fine < 1e-3, $"error {fine}");
        Assert.InRange(coarse / fine, 3.5, 4.5);
    }

    [Fact]
    public void Wave_steps_beyond_the_explicit_limit_keep_the_amplitude()
    {
        // standing wave sin πx cos πt: τ = 1/10 is ten times the explicit limit h = 1/100; the rule keeps the energy,
        // so after 20 periods the amplitude is neither damped nor grown (the phase drifts, the size stays)
        var s = WaveEquations.Solve(x, t, 0, 1, 40, Sin(Pi * x), Constant(Rational.Zero), EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), cells: 100, steps: 400);
        Assert.All(s.Values.SelectMany(r => r), v => Assert.InRange(v, -1.001, 1.001));
        Assert.True(s.Values.Skip(300).Max(r => r.Max()) > 0.95);
    }

    [Fact]
    public void Large_steps_stay_stable()
    {
        // u = 1 at t = 0 against u = 0 at the ends (jumps at the corners) and τ = 1/10 with h = 1/100 (the explicit rule would need τ ≤ h²/2 = 1/20000):
        // the maximum principle keeps 0 ≤ u ≤ 1; at t = 1 only the first sine term (4/π) e^{-π² t} sin πx of the series is left, which
        // 100 steps meet to 1e-6 (with 10 steps the error of the time step is about 14 % of this small value)
        var s = ParabolicEquations.Solve(x, t, 0, 1, 1, Constant(Rational.One),
            EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), cells: 100, steps: 10);
        Assert.All(s.Values.SelectMany(r => r), v => Assert.InRange(v, -0.01, 1.01));
        var accurate = ParabolicEquations.Solve(x, t, 0, 1, 1, Constant(Rational.One), EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), cells: 100, steps: 100);
        Assert.Equal(4 / Math.PI * Math.Exp(-Math.PI * Math.PI), accurate.At(0.5, 1), 1e-6);
        Assert.Throws<ArgumentException>(() => ParabolicEquations.Solve(x, t, 0, 1, 1, x, EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), a: x - 1));
    }
}
