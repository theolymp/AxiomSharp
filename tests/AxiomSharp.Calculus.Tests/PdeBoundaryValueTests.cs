using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class PdeBoundaryValueTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression y = Expression.Variable("y");
    private static readonly Expression t = Expression.Variable("t");
    private static readonly Expression r = Expression.Variable("r");
    private static readonly Expression theta = Expression.Variable("θ");
    private static readonly Rational Pi = RationalMath.Pi(40);

    private static Rational At(Expression e, params (string, Rational)[] values)
    {
        var ctx = EvaluationContext.Empty.WithDigits(40);
        foreach (var (k, v) in values)
        {
            ctx = ctx.With(k, v);
        }

        return e.Evaluate(ctx);
    }

    private static void Close(Rational expected, Rational actual, int digits = 12) =>
        Assert.True(Rational.Abs(expected - actual) < Rational.Pow(10, -digits), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Heat_with_non_zero_dirichlet_values_splits_into_steady_state_and_transient()
    {
        // u(0,t) = 1, u(π,t) = 3, u(x,0) = 1 + 2x/π + sin x: the steady state w = 1 + 2x/π carries the boundary values and
        // v = u - w has v(x,0) = sin x, a single mode, so u = 1 + 2x/π + e^{-t} sin x (check: u_t = -e^{-t} sin x = u_xx).
        var f = 1 + 2 * x / Expression.Pi + Expression.Sin(x);
        var u = BoundaryValueProblems.HeatEquation(f, x, t, 1, Expression.Pi, EndCondition.Dirichlet(1), EndCondition.Dirichlet(3), 3);
        Assert.NotNull(u.Particular);
        Close(2, At(u.Particular!, ("x", Pi / 2), ("t", 0)));   // w(π/2) = 1 + 1
        foreach (var (xv, tv) in new[] { (new Rational(1, 3), new Rational(1, 2)), (new Rational(2), new Rational(1)) })
        {
            Close(1 + 2 * xv / Pi + RationalMath.Exp(-tv, 40) * RationalMath.Sin(xv, 40), At(u.PartialSum, ("x", xv), ("t", tv)));
        }
        // boundary values hold for every t
        Close(1, At(u.PartialSum, ("x", 0), ("t", 2)));
        Close(3, At(u.PartialSum, ("x", Pi), ("t", 2)), 10);
    }

    [Fact]
    public void Heat_with_polynomial_data_and_mixed_conditions_has_quarter_wave_coefficients()
    {
        // u(0,t) = 0, u_x(π,t) = 0, f = x(2π - x): eigenfunctions sin(m x), m = (2n-1)/2. Two integrations by parts with
        // f(0) = 0, f'(π) = 0, f'' = -2 and cos mπ = 0 give ∫_0^π f sin mx dx = 2/m³, so c_n = (2/π)(2/m³) = 32/(π(2n-1)³).
        var f = x * (2 * Expression.Pi - x);
        var u = BoundaryValueProblems.HeatEquation(f, x, t, 1, Expression.Pi, EndCondition.Dirichlet(0), EndCondition.Neumann(0), 3);
        Assert.NotNull(u.GeneralTerm);
        // at t = 0 and x = π/3 the first three modes: Σ 32/(π m³) sin(m π/3), m = 1/2, 3/2, 5/2
        Rational expected = Rational.Zero;
        foreach (var m in new[] { new Rational(1, 2), new Rational(3, 2), new Rational(5, 2) })
        {
            expected += 32 / (Pi * 8 * m * m * m) * RationalMath.Sin(m * Pi / 3, 40);
        }

        Close(expected, At(u.PartialSum, ("x", Pi / 3), ("t", 0)));
        // Neumann left, Dirichlet right with f = π² - x²: ∫_0^π f cos mx dx = 2 sin(mπ)/m³, so c_n = 32(-1)^{n+1}/(π(2n-1)³)
        var nd = BoundaryValueProblems.HeatEquation(Expression.Pi * Expression.Pi - x * x, x, t, 1, Expression.Pi,
            EndCondition.Neumann(0), EndCondition.Dirichlet(0), 2);
        // u(0, 1) = 32/π (e^{-1/4} - e^{-9/4}/27)
        Close(32 / Pi * (RationalMath.Exp(new Rational(-1, 4), 40) - RationalMath.Exp(new Rational(-9, 4), 40) / 27), At(nd.PartialSum, ("x", 0), ("t", 1)));
    }

    [Fact]
    public void Heat_and_wave_with_a_time_independent_source()
    {
        var (zero, flat) = (EndCondition.Dirichlet(0), EndCondition.Neumann(0));
        // u_t = u_xx + 2, u = 0 at 0 and π: the steady state is x(π - x); with u(x,0) equal to it nothing changes
        var steady = BoundaryValueProblems.HeatEquation(x * (Expression.Pi - x), x, t, 1, Expression.Pi, zero, zero, source: 2, terms: 3);
        Close(2 * (Pi - 2), At(steady.PartialSum, ("x", 2), ("t", 1)));
        // u_t = u_xx + sin x, u(x,0) = 0: the steady state sin x minus the decaying mode, u = (1 - e^{-t}) sin x
        var heated = BoundaryValueProblems.HeatEquation(0, x, t, 1, Expression.Pi, zero, zero, source: Expression.Sin(x), terms: 3);
        Close((1 - RationalMath.Exp(-2, 40)) * RationalMath.Sin(1, 40), At(heated.PartialSum, ("x", 1), ("t", 2)));
        // insulated ends and source 1 from u = 0: the heat stays inside, u = t
        var insulated = BoundaryValueProblems.HeatEquation(0, x, t, 1, Expression.Pi, flat, flat, source: 1, terms: 3);
        Close(2, At(insulated.PartialSum, ("x", 1), ("t", 2)));
        // α = 2, u(0) = 0, u_x(1) = 0, source 8: 4p'' = -8, p = 2x - x²
        var mixed = BoundaryValueProblems.HeatEquation(2 * x - x * x, x, t, 2, 1, zero, flat, source: 8, terms: 3);
        Close(new Rational(3, 4), At(mixed.PartialSum, ("x", new Rational(1, 2)), ("t", 1)));
        // u_tt = u_xx + sin x from rest: u = (1 - cos t) sin x
        var loaded = BoundaryValueProblems.WaveEquation(0, 0, x, t, 1, Expression.Pi, zero, zero, source: Expression.Sin(x), terms: 3);
        Close((1 - RationalMath.Cos(2, 40)) * RationalMath.Sin(1, 40), At(loaded.PartialSum, ("x", 1), ("t", 2)));
        // a source that depends on t: u_t = u_xx + t from rest. 1 = sum 4 sin(mx)/(m pi) over odd m, and
        // T' + m² T = 4t/(m pi), T(0) = 0 gives T = 4/(m pi) (t/m² - (1 - e^{-m² t})/m⁴)
        var growing = BoundaryValueProblems.HeatEquation(0, x, t, 1, Expression.Pi, zero, zero, source: t, terms: 3);
        Close(4 / Pi * (2 - (1 - RationalMath.Exp(-2, 40))) * RationalMath.Sin(1, 40)
              + 4 / (3 * Pi) * (new Rational(2, 9) - (1 - RationalMath.Exp(-18, 40)) / 81) * RationalMath.Sin(3, 40),
            At(growing.PartialSum, ("x", 1), ("t", 2)));
    }

    [Fact]
    public void Heat_with_neumann_ends()
    {
        // insulated ends u_x(0) = u_x(π) = 0, f = 2 + cos x: u = 2 + e^{-t} cos x (the mean 2 is the steady state)
        var insulated = BoundaryValueProblems.HeatEquation(2 + Expression.Cos(x), x, t, 1, Expression.Pi, EndCondition.Neumann(0), EndCondition.Neumann(0), 3);
        Close(2, At(insulated.Particular!));
        Close(2 + RationalMath.Exp(-1, 40) * RationalMath.Cos(1, 40), At(insulated.PartialSum, ("x", 1), ("t", 1)));
        // flux u_x(0) = 0, u_x(π) = 1: no steady state; w = x²/(2π) + t/π satisfies w_t = 1/π = w_xx and the fluxes.
        // f = x²/(2π) + cos x gives u = x²/(2π) + t/π + e^{-t} cos x.
        var flux = BoundaryValueProblems.HeatEquation(x * x / (2 * Expression.Pi) + Expression.Cos(x), x, t, 1, Expression.Pi,
            EndCondition.Neumann(0), EndCondition.Neumann(1), 3);
        Close(new Rational(1, 2) / Pi + 2 / Pi + RationalMath.Exp(-2, 40) * RationalMath.Cos(1, 40), At(flux.PartialSum, ("x", 1), ("t", 2)));
    }

    [Fact]
    public void Wave_with_boundary_values_and_neumann_ends()
    {
        // u = 1 at both ends, f = 1 + sin x, g = 0, c = 1: u = 1 + cos t sin x
        var fixedEnds = BoundaryValueProblems.WaveEquation(1 + Expression.Sin(x), 0, x, t, 1, Expression.Pi,
            EndCondition.Dirichlet(1), EndCondition.Dirichlet(1), 2);
        Close(1 + RationalMath.Cos(2, 40) * RationalMath.Sin(1, 40), At(fixedEnds.PartialSum, ("x", 1), ("t", 2)));
        // free ends, f = cos x, g = 1: the mode n = 0 gives T'' = 0, T = t; u = t + cos t cos x (u_tt = -cos t cos x = u_xx)
        var free = BoundaryValueProblems.WaveEquation(Expression.Cos(x), 1, x, t, 1, Expression.Pi, EndCondition.Neumann(0), EndCondition.Neumann(0), 2);
        Close(2 + RationalMath.Cos(2, 40) * RationalMath.Cos(1, 40), At(free.PartialSum, ("x", 1), ("t", 2)));
    }

    [Fact]
    public void DAlembert_solves_the_wave_equation_on_the_line()
    {
        // f = sin x, g = cos x, c = 2: u = (sin(x-2t) + sin(x+2t))/2 + (sin(x+2t) - sin(x-2t))/4 = sin x cos 2t + ½ cos x sin 2t
        var u = BoundaryValueProblems.DAlembert(Expression.Sin(x), Expression.Cos(x), x, t, 2);
        Rational xv = new(1, 3), tv = new(1, 5);
        Close(RationalMath.Sin(xv, 40) * RationalMath.Cos(2 * tv, 40) + RationalMath.Cos(xv, 40) * RationalMath.Sin(2 * tv, 40) / 2,
            At(u, ("x", xv), ("t", tv)));
        // u_tt - c² u_xx = 0 by symbolic differentiation
        var residual = u.Differentiate("t").Differentiate("t") - 4 * u.Differentiate("x").Differentiate("x");
        Close(0, At(residual, ("x", xv), ("t", tv)));
        // polynomial data: f = x², g = 0 gives u = x² + c²t² exactly
        var poly = BoundaryValueProblems.DAlembert(x * x, 0, x, t, 3);
        Assert.Equal(new Rational(4 + 9 * 4), At(poly, ("x", 2), ("t", 2)));
    }

    [Fact]
    public void Laplace_rectangle_with_data_on_all_sides()
    {
        // [0,π]×[0,π]: u(x,0) = sin x, u(0,y) = sin y, the other sides 0. The exact solution is the sum of the two single modes
        // sinh(π - y)/sinh π · sin x + sinh(π - x)/sinh π · sin y (each is harmonic: (sinh)'' = sinh, (sin)'' = -sin).
        var u = BoundaryValueProblems.LaplaceRectangle(Expression.Sin(x), 0, Expression.Sin(y), 0, x, y, Expression.Pi, Expression.Pi, 2);
        Rational xv = 1, yv = new(1, 2);
        var sinhPi = RationalMath.Sinh(Pi, 40);
        Close(RationalMath.Sinh(Pi - yv, 40) / sinhPi * RationalMath.Sin(xv, 40) + RationalMath.Sinh(Pi - xv, 40) / sinhPi * RationalMath.Sin(yv, 40),
            At(u.PartialSum, ("x", xv), ("y", yv)));
        // polynomial data on the top and right sides: closed general term; each mode is harmonic
        var g = BoundaryValueProblems.LaplaceRectangle(0, x * (1 - x), 0, y, x, y, 1, 1, 3);
        Assert.NotNull(g.GeneralTerm);
        var lap = g.PartialSum.Differentiate("x").Differentiate("x") + g.PartialSum.Differentiate("y").Differentiate("y");
        Close(0, At(lap, ("x", new Rational(1, 3)), ("y", new Rational(1, 4))), 10);
        // the top data x(1-x) has sine coefficients 8/(n³π³) for odd n, so u(1/2, 1) ≈ 8/π³ (1 - 1/27) = f(1/2) - remainder
        Close(8 / (Pi * Pi * Pi) * (1 - new Rational(1, 27)), At(g.PartialSum, ("x", new Rational(1, 2)), ("y", 1)), 10);
    }

    [Fact]
    public void Laplace_disk_from_the_fourier_series_of_the_boundary_data()
    {
        // u(R, θ) = 1 + cos θ + sin 2θ on R = 2: u = 1 + (r/2) cos θ + (r/2)² sin 2θ
        var u = BoundaryValueProblems.LaplaceDisk(1 + Expression.Cos(theta) + Expression.Sin(2 * theta), theta, r, 2, 3);
        Close(1, At(u.Particular!));
        Rational rv = 1, tv = new(1, 3);
        Close(1 + RationalMath.Cos(tv, 40) / 2 + RationalMath.Sin(2 * tv, 40) / 4, At(u.PartialSum, ("r", rv), ("θ", tv)));
        // f(θ) = θ on (-π, π): b_n = 2(-1)^{n+1}/n, a_n = 0 (odd function); the centre value is the mean 0
        var saw = BoundaryValueProblems.LaplaceDisk(theta, theta, r, 1, 2);
        Assert.NotNull(saw.GeneralTerm);
        Assert.Null(saw.Particular);
        Close(2 * new Rational(1, 2) * RationalMath.Sin(1, 40) - new Rational(1, 4) * RationalMath.Sin(2, 40), At(saw.PartialSum, ("r", new Rational(1, 2)), ("θ", 1)));
    }

    [Fact]
    public void Sturm_Liouville_with_a_robin_condition()
    {
        // -y'' = λy, y(0) = 0, y'(1) + y(1) = 0: y = sin kx, k cos k + sin k = 0, i.e. tan k = -k. Its positive roots lie in
        // (π/2, π), (3π/2, 2π), …; reference values: k₁ = 2.028757838110434, k₂ = 4.913180439434884.
        var spectrum = BoundaryValueProblems.SturmLiouville(x, 1, RobinCondition.Dirichlet, new RobinCondition(1, 1), 3);
        Assert.Equal(3, spectrum.Eigenpairs.Count);
        var e1 = spectrum.Eigenpairs[0];
        Close(new Rational(2028757838110434, 1_000_000_000_000_000), e1.Frequency, 14);
        Close(new Rational(4913180439434884, 1_000_000_000_000_000), spectrum.Eigenpairs[1].Frequency, 14);
        Assert.True(e1.ErrorBound < Rational.Pow(10, -13));
        // λ = k² within the bound, the characteristic function vanishes at k, and the eigenfunction satisfies both conditions
        Assert.True(Rational.Abs(e1.Eigenvalue - e1.Frequency * e1.Frequency) <= e1.ErrorBound);
        Close(0, At(spectrum.CharacteristicFunction, ("k", e1.Frequency)), 12);
        var yv = e1.Eigenfunction;
        Close(0, At(yv, ("x", 0)));
        Close(0, At(yv.Differentiate("x") + yv, ("x", 1)), 12);
        // eigenvalues increase
        Assert.True(spectrum.Eigenpairs[1].Eigenvalue > e1.Eigenvalue && spectrum.Eigenpairs[2].Eigenvalue > spectrum.Eigenpairs[1].Eigenvalue);
    }

    [Fact]
    public void Robin_conditions_with_a_negative_eigenvalue_and_with_pure_ends()
    {
        // y'(0) = 2y(0) and y'(1) = 2y(1), i.e. α = -2, β = 1 at both ends ("wrong sign" at the left end). y = e^{2x} satisfies
        // both, and -y'' = -4y, so λ = -4 (k² = -4, s = 2) is an eigenvalue. The equation for k² = -s² reads
        // (α₁β₀ - α₀β₁) s cosh s = (α₀α₁ - β₀β₁ s²) sinh s, here 0 = (4 - s²) sinh s with the single root s = 2, and k = 0 is not
        // an eigenvalue (α₀(α₁L + β₁) = 2 ≠ α₁β₀ = -2), so λ = -4 is the smallest eigenvalue.
        var spectrum = BoundaryValueProblems.SturmLiouville(x, 1, new RobinCondition(-2, 1), new RobinCondition(-2, 1), 3);
        // α₀ = -2, β₀ = 1: y'(0) = 2y(0); α₁ = -2, β₁ = 1: y'(1) = 2y(1). With y = e^{2x}: y' = 2y at both ends, so λ = -4
        // (k² = -4, s = 2) is an eigenvalue and it is the smallest one.
        var first = spectrum.Eigenpairs[0];
        Assert.True(first.IsBelowPotential);
        Close(-4, first.Eigenvalue, 12);
        Assert.True(first.ErrorBound < Rational.Pow(10, -12));
        // Dirichlet/Neumann ends are exact: y(0) = 0, y'(2) = 0 gives λ_n = ((2n-1)π/4)²
        var exact = BoundaryValueProblems.SturmLiouville(x, 2, RobinCondition.Dirichlet, RobinCondition.Neumann, 2);
        Close(Pi * Pi / 16, exact.Eigenpairs[0].Eigenvalue, 25);
    }

    [Fact]
    public void Robin_eigenvalues_that_lie_exponentially_close_are_both_found()
    {
        // h y + y' = 0 at x = 0 and -h y + y' = 0 at x = L: both ends bind a state that decays into the interval (y' = -hy at 0,
        // y' = hy at L).
        // Below -q/r = 0 the condition reads tanh(sL) = 2hs/(h² + s²), i.e. (h - s)² = (h² + s²)(1 - tanh sL). For hL = 20 the right
        // side is about 4h²e^{-2hL}, so the two roots are s = h ± 2h e^{-hL} up to a relative O(e^{-hL}) correction:
        // s ≈ 10 ± 4.122307e-8. Both lie in one cell of any fixed grid; the Prüfer count separates them.
        Rational h = 10, length = 2;
        var spectrum = BoundaryValueProblems.SturmLiouville(x, length, new RobinCondition(h, 1), new RobinCondition(-h, 1), 3);
        var (first, second) = (spectrum.Eigenpairs[0], spectrum.Eigenpairs[1]);
        Assert.True(first.IsBelowPotential && second.IsBelowPotential);
        var split = 2 * h * RationalMath.Exp(-h * length, 40);
        Close(h + split, first.Frequency, 13);    // larger s = smaller λ
        Close(h - split, second.Frequency, 13);
        Assert.True(first.Eigenvalue < second.Eigenvalue && second.Eigenvalue < spectrum.Eigenpairs[2].Eigenvalue);
        Assert.False(spectrum.Eigenpairs[2].IsBelowPotential);
        foreach (var e in new[] { first, second })
        {
            Close(0, RationalMath.Tanh(e.Frequency * length, 40) - 2 * h * e.Frequency / (h * h + e.Frequency * e.Frequency), 14);
        }
    }

    [Fact]
    public void Heat_equation_with_robin_ends_and_an_exact_single_mode()
    {
        // u_x = 2u at x = 0 and x = 1 (α = -2, β = 1): X = e^{2x} satisfies both with -X'' = -4X, so u(x, 0) = e^{2x} evolves into
        // u = e^{2x} e^{4t} (check: u_t = 4u = u_xx). The other modes are orthogonal to e^{2x}, their coefficients vanish.
        var robin = new RobinCondition(-2, 1);
        var u = BoundaryValueProblems.HeatEquation(Expression.Exp(2 * x), x, t, 1, 1, robin, robin, 3);
        Assert.Null(u.GeneralTerm);
        var e = RationalMath.Exp(1, 40);
        Close(e * e, At(u.PartialSum, ("x", new Rational(1, 2)), ("t", new Rational(1, 4))), 12);   // e^{1} e^{1}
        Close(1, At(u.PartialSum, ("x", 0), ("t", 0)), 12);
    }

    [Fact]
    public void Heat_equation_with_newton_cooling_carries_the_boundary_value_in_the_steady_state()
    {
        // u(0, t) = 0 and u_x(1, t) + u(1, t) = 2: the steady state w = A + Bx has A = 0, 2B = 2, so w = x. With u(x, 0) = x the
        // solution is u = x for all t (every projection of f - w = 0 vanishes).
        var u = BoundaryValueProblems.HeatEquation(x, x, t, 1, 1, RobinCondition.Dirichlet, new RobinCondition(1, 1), 4, 0, 2);
        Assert.NotNull(u.Particular);
        Close(new Rational(1, 3), At(u.PartialSum, ("x", new Rational(1, 3)), ("t", 1)), 14);
        // u(x, 0) = 0 instead: the boundary conditions hold for t > 0 up to the eigenvalue accuracy
        var cooling = BoundaryValueProblems.HeatEquation(Expression.Constant(Rational.Zero), x, t, 1, 1, RobinCondition.Dirichlet,
            new RobinCondition(1, 1), 6, 0, 2);
        Close(0, At(cooling.PartialSum, ("x", 0), ("t", new Rational(1, 2))), 14);
        var flux = cooling.PartialSum.Differentiate("x") + cooling.PartialSum;
        Close(2, At(flux, ("x", 1), ("t", new Rational(1, 2))), 10);
        // the first mode decays like e^{-k₁²t} with tan k₁ = -k₁ (k₁ = 2.0288): after t = 3 only 1e-5 of it is left, u ≈ w
        Assert.True(Rational.Abs(At(cooling.PartialSum, ("x", 1), ("t", 3)) - 1) < Rational.Pow(10, -4));
    }

    [Fact]
    public void Heat_equation_with_robin_ends_and_a_source()
    {
        // u_t = u_xx + 2, u(0) = 0, u_x(1) + u(1) = 0: w'' = -2 gives w = -x² + Bx, and (B - 2) + (B - 1) = 0, B = 3/2.
        var robin = new RobinCondition(1, 1);
        var w = 3 * x / 2 - x * x;
        var u = BoundaryValueProblems.HeatEquation(w, x, t, 1, 1, RobinCondition.Dirichlet, robin, (Expression)2, 4);
        Close(new Rational(5, 16), At(u.Particular!, ("x", new Rational(1, 4))), 30);   // 3/8 - 1/16
        Close(new Rational(1, 2), At(u.PartialSum, ("x", new Rational(1, 2)), ("t", 1)), 12);   // w(1/2) = 3/4 - 1/4
        // from u(x, 0) = 0 the transient satisfies the homogeneous end conditions and dies out
        var v = BoundaryValueProblems.HeatEquation(Expression.Constant(Rational.Zero), x, t, 1, 1, RobinCondition.Dirichlet, robin,
            (Expression)2, 6);
        var flux = v.PartialSum.Differentiate("x") + v.PartialSum;
        Close(0, At(flux, ("x", 1), ("t", new Rational(1, 2))), 10);
        Close(new Rational(1, 2), At(v.PartialSum, ("x", 1), ("t", 10)), 8);   // w(1) = 1/2
    }

    [Fact]
    public void Robin_ends_with_a_non_polynomial_source_and_end_values()
    {
        // u_tt = 4 u_xx + 4 sin x, u(0) = 1, u_x(1) = 0: w'' = -sin x, w = sin x + A + Bx with A = 1, cos 1 + B = 0,
        // so w = 1 + sin x - x cos 1.
        var sin = Expression.Sin(x);
        var w = 1 + sin - x * Expression.Cos(Expression.Constant(Rational.One));
        var u = BoundaryValueProblems.WaveEquation(w, Expression.Constant(Rational.Zero), x, t, 2, 1, RobinCondition.Dirichlet,
            RobinCondition.Neumann, 4 * sin, 3, leftValue: 1);
        var half = new Rational(1, 2);
        var expected = 1 + RationalMath.Sin(half, 40) - half * RationalMath.Cos(1, 40);
        Close(expected, At(u.PartialSum, ("x", half), ("t", 3)), 10);
    }

    [Fact]
    public void Robin_source_rejects_singular_ends_time_and_letters()
    {
        var zero = Expression.Constant(Rational.Zero);
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.HeatEquation(zero, x, t, 1, 1, RobinCondition.Neumann,
            RobinCondition.Neumann, (Expression)1));
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.HeatEquation(zero, x, t, 1, 1, RobinCondition.Dirichlet,
            RobinCondition.Dirichlet, t));
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.HeatEquation(zero, x, t, 1, 1, RobinCondition.Dirichlet,
            RobinCondition.Dirichlet, y));
    }

    [Fact]
    public void Wave_equation_with_robin_ends()
    {
        // Same conditions as above (u_x = 2u at both ends): u(x, 0) = e^{2x}, u_t(x, 0) = 0 gives T'' = 4T, T = cosh 2t,
        // u = e^{2x} cosh 2t.
        var robin = new RobinCondition(-2, 1);
        var u = BoundaryValueProblems.WaveEquation(Expression.Exp(2 * x), Expression.Constant(Rational.Zero), x, t, 1, 1, robin, robin, 3);
        var expected = RationalMath.Exp(1, 40) * RationalMath.Cosh(new Rational(1, 2), 40);
        Close(expected, At(u.PartialSum, ("x", new Rational(1, 2)), ("t", new Rational(1, 4))), 12);
        // u_t(x, 0) = e^{2x} instead of 0: T = sinh(2t)/2
        var v = BoundaryValueProblems.WaveEquation(Expression.Constant(Rational.Zero), Expression.Exp(2 * x), x, t, 1, 1, robin, robin, 3);
        Close(RationalMath.Exp(1, 40) * RationalMath.Sinh(new Rational(1, 2), 40) / 2, At(v.PartialSum, ("x", new Rational(1, 2)), ("t", new Rational(1, 4))), 12);
    }

    [Fact]
    public void Sturm_Liouville_on_an_interval_of_length_pi()
    {
        // -(y')' = λy on [0, π], y(0) = y(π) = 0: λ_n = n², y_n = sin nx
        var pairs = BoundaryValueProblems.SturmLiouville((VariableExpression)x, Expression.Pi, BoundaryCondition.Dirichlet, BoundaryCondition.Dirichlet, 3, 1, 0, 1);
        Assert.Equal([new Rational(1), new Rational(4), new Rational(9)], pairs.Select(e => At(e.Eigenvalue)));
        Assert.Equal(Expression.Sin(3 * x).Tidy(), pairs[2].Eigenfunction);
    }

    [Fact]
    public void Frobenius_logarithmic_second_solutions()
    {
        // Bessel order 0, x²y'' + xy' + x²y = 0 (p = 1, q = x²): double root r = 0. The second solution is
        // y₂ = J₀ ln x + x²/4 - 3x⁴/128 + 11x⁶/13824 - …, the coefficients (-1)^{k+1} H_k/(k!)² (x/2)^{2k} with the harmonic
        // numbers H₁ = 1, H₂ = 3/2, H₃ = 11/6: 1/4, -(3/2)/(4·16) = -3/128, (11/6)/(36·64) = 11/13824.
        var y0 = BoundaryValueProblems.FrobeniusSecondSolution(1, x * x, x, 8);
        Assert.Equal(Rational.One, y0.LogCoefficient);
        Assert.Equal(new Rational(1, 4), y0.Coefficients[2]);
        Assert.Equal(new Rational(-3, 128), y0.Coefficients[4]);
        Assert.Equal(new Rational(11, 13824), y0.Coefficients[6]);
        // Bessel order 1, x²y'' + xy' + (x² - 1)y = 0: roots ±1, N = 2. With y₁ = x - x³/8 + x⁵/192 - … and F(s) = s² - 1:
        // b₁ = 0; at k = 2 the recurrence gives S = b₀·1 = 1 and d₀ = F'(1) = 2, so c = -1/2; b₃ = 0;
        // k = 4: 8b₄ + c·d₂ = 0 with d₂ = a₂F'(3) = -6/8, so b₄ = -3/64.
        var y1 = BoundaryValueProblems.FrobeniusSecondSolution(1, x * x - 1, x, 6);
        Assert.Equal(new Rational(-1), y1.Exponent);
        Assert.Equal(new Rational(-1, 2), y1.LogCoefficient);
        Assert.Equal(new Rational(-1, 8), y1.First.Coefficients[2]);
        Assert.Equal(new Rational(-3, 64), y1.Coefficients[4]);
        // the truncated series satisfies the equation up to the truncation order: at x = 1/10 the residual is O(x^{r₂+6})
        var e = y1.Partial;
        var residual = x * x * e.Differentiate("x").Differentiate("x") + x * e.Differentiate("x") + (x * x - 1) * e;
        Assert.True(Rational.Abs(At(residual, ("x", new Rational(1, 10)))) < new Rational(1, 1_000_000));
    }

    [Fact]
    public void Frobenius_accepts_rational_coefficients()
    {
        // Legendre ℓ = 2, (1 - x²)y'' - 2xy' + 6y = 0, times x²/(1 - x²): p = -2x²/(1 - x²), q = 6x²/(1 - x²), roots 1 and 0.
        // r = 0 is the terminating even solution 1 - 3x²; r = 1 follows a_{m+2} = (m(m+1) - 6)/((m+1)(m+2)) a_m:
        // a₃ = -4/6 = -2/3, a₅ = (6/20)(-2/3) = -1/5 (coefficients of y = x·Σ are shifted by one).
        var d = 1 - x * x;
        var list = BoundaryValueProblems.Frobenius(-2 * x * x / d, 6 * x * x / d, x, 5);
        Assert.Equal(2, list.Count);
        Assert.Equal([1, 0, new Rational(-2, 3), 0, new Rational(-1, 5)], list[0].Coefficients);
        Assert.Equal([1, 0, -3, 0, 0], list[1].Coefficients);

        // x(1 - x)y'' + (1 - 3x)y' - y = 0 (p = (1 - 3x)/(1 - x), q = -x/(1 - x)) has y₁ = 1/(1 - x) and y₂ = ln x/(1 - x):
        // all a_k = 1, c = 1 and every b_k = 0.
        var log = BoundaryValueProblems.FrobeniusSecondSolution((1 - 3 * x) / (1 - x), -x / (1 - x), x, 5);
        Assert.Equal(Rational.One, log.LogCoefficient);
        Assert.Equal([1, 1, 1, 1, 1], log.First.Coefficients);
        Assert.All(log.Coefficients, b => Assert.True(b.IsZero));
    }

    [Fact]
    public void FrobeniusRadical_accepts_rational_coefficients()
    {
        // x²y'' + y/(1 - x) = 0: r(r - 1) = -1, so ω² = -3/4. Times 1 - x: F₁(r) = -r(r - 1) = 1 and F₀(r + 1) = 1 + 2ω, so
        // c₁ = -1/(1 + 2ω) = -(1 - 2ω)/(1 - 4ω²) = -1/4 + ω/2.
        var q = 1 / (1 - x);
        var s = BoundaryValueProblems.FrobeniusRadical(0, q, x, 8);
        Assert.Equal(new Rational(-3, 4), s.Radicand);
        Assert.Equal(new Rational(-1, 4), s.RationalParts[1]);
        Assert.Equal(new Rational(1, 2), s.RadicalParts[1]);
        foreach (var y in new[] { s.First, s.Second })
        {
            var residual = x * x * y.Differentiate("x").Differentiate("x") + q * y;
            Assert.True(Rational.Abs(At(residual, ("x", new Rational(1, 100)))) < Rational.Pow(10, -13));
        }
    }

    [Fact]
    public void Frobenius_rejects_coefficients_not_finite_at_zero_and_expands_analytic_ones()
    {
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.Frobenius(1 / x, 0, x));
        // q = sin x = x - x³/6 + ...: roots 1 and 0, and the root 0 needs a logarithm (q1 ≠ 0), so one solution
        Assert.Equal(1, Assert.Single(BoundaryValueProblems.Frobenius(0, Expression.Sin(x), x)).Exponent);
    }

    [Fact]
    public void Frobenius_returns_the_smaller_root_when_no_logarithm_is_needed()
    {
        // x²y'' + x y' ... Euler-type with an integer difference and no logarithm: x²y'' - 2y = 0 has p = 0, q = -2,
        // F(r) = r² - r - 2 = (r - 2)(r + 1), N = 3, and the solutions x² and x^{-1} (no series terms, no logarithm).
        var list = BoundaryValueProblems.Frobenius(0, -2, x, 5);
        Assert.Equal(2, list.Count);
        Assert.Equal(new Rational(-1), list[1].Exponent);
        Assert.All(list[1].Coefficients.Skip(1), c => Assert.True(c.IsZero));
    }
}
