using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class IteratedIntegralTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression y = Expression.Variable("y");
    private static readonly Expression z = Expression.Variable("z");
    private static readonly Expression r = Expression.Variable("r");
    private static readonly Expression phi = Expression.Variable("phi");
    private static readonly Expression theta = Expression.Variable("theta");
    private static readonly Expression rho = Expression.Variable("rho");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));
    private static Rational Pi => RationalMath.Pi(45);

    private static void Close(Rational expected, Rational actual, Rational? tol = null) =>
        Assert.True(Rational.Abs(expected - actual) < (tol ?? Tol), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Variable_bounds_from_the_inside_out()
    {
        // ∫_0^1 ∫_0^x xy dy dx = ∫_0^1 x·x²/2 dx = 1/8
        var a = IteratedIntegrals.Integrate(x * y, new IntegrationLimits(y, 0, x), new IntegrationLimits(x, 0, 1));
        Assert.True(a.IsExact);
        Assert.Equal(new Rational(1, 8), a.Value);
        // region between y = x² and y = x: ∫_0^1 (x - x²) dx = 1/6
        Assert.Equal(new Rational(1, 6), IteratedIntegrals.Integrate(1, new IntegrationLimits(y, x * x, x), new IntegrationLimits(x, 0, 1)).Value);
        // ∫_0^1 ∫_0^1 e^{xy} dy dx: inner = (e^x - 1)/x has no elementary antiderivative → quadrature,
        // value Σ_{k≥1} 1/(k·k!) = 1.31790215145440...
        var e = IteratedIntegrals.Integrate(Expression.Exp(x * y), new IntegrationLimits(y, 0, 1), new IntegrationLimits(x, 0, 1));
        Assert.False(e.IsExact);
        Close(new Rational(131790215145440, 100_000_000_000_000), e.Value, new Rational(1, 10_000_000_000));
    }

    [Fact]
    public void Change_of_variables_with_the_Jacobian()
    {
        // disk of radius 2: ∫_0^{2π} ∫_0^2 r dr dφ = 4π; ∬_{x²+y²≤1} (x² + y²) dA = ∫∫ r³ dr dφ = π/2
        var disk = IteratedIntegrals.Integrate(1, CoordinateSystem.Polar, new IntegrationLimits(r, 0, 2), new IntegrationLimits(phi, 0, 2 * Expression.Pi));
        Close(4 * Pi, disk.Value);
        var moment = IteratedIntegrals.Integrate(x * x + y * y, CoordinateSystem.Polar, new IntegrationLimits(r, 0, 1), new IntegrationLimits(phi, 0, 2 * Expression.Pi));
        Assert.True(moment.IsExact);
        Close(Pi / 2, moment.Value);
        // unit ball: ∫∫∫ r² sin θ = (1/3)(2)(2π) = 4π/3
        var ball = IteratedIntegrals.Integrate(1, CoordinateSystem.Spherical,
            new IntegrationLimits(r, 0, 1), new IntegrationLimits(theta, 0, Expression.Pi), new IntegrationLimits(phi, 0, 2 * Expression.Pi));
        Close(4 * Pi / 3, ball.Value);
        // cylinder ρ ≤ 1, 0 ≤ z ≤ 2 with density z: ∫ z dz · ∫ dφ · ∫ ρ dρ = 2 · 2π · 1/2 = 2π
        var cyl = IteratedIntegrals.Integrate(z, CoordinateSystem.Cylindrical,
            new IntegrationLimits(rho, 0, 1), new IntegrationLimits(phi, 0, 2 * Expression.Pi), new IntegrationLimits(z, 0, 2));
        Close(2 * Pi, cyl.Value);
    }

    [Fact]
    public void Area_centroid_and_moments_of_a_triangle()
    {
        // triangle 0 ≤ y ≤ 1 - x: area 1/2, centroid (1/3, 1/3), I_x = ∬ y² = ∫ (1-x)³/3 dx = 1/12 = I_y, I_0 = 1/6
        var p = IteratedIntegrals.Properties(1, new IntegrationLimits(y, 0, 1 - x), new IntegrationLimits(x, 0, 1));
        Assert.Equal(new Rational(1, 2), p.Mass.Value);
        Assert.Equal(new Rational(1, 3), p.Centroid[0].Value);
        Assert.Equal(new Rational(1, 3), p.Centroid[1].Value);
        Assert.Equal(new Rational(1, 12), p.MomentsOfInertia[0].Value);
        Assert.Equal(new Rational(1, 6), p.MomentsOfInertia[2].Value);
    }

    [Fact]
    public void Centroid_of_a_half_ball_in_spherical_coordinates()
    {
        // upper half of the unit ball: V = 2π/3, ∫ z dV = ∫ r³ dr ∫ sinθ cosθ dθ ∫ dφ = 1/4 · 1/2 · 2π = π/4, z̄ = 3/8
        // I_z = ∫ (x² + y²) dV = ∫ r⁴ dr ∫ sin³θ dθ ∫ dφ = 1/5 · 2/3 · 2π = 4π/15
        var p = IteratedIntegrals.Properties(1, CoordinateSystem.Spherical,
            new IntegrationLimits(r, 0, 1), new IntegrationLimits(theta, 0, Expression.Pi / 2), new IntegrationLimits(phi, 0, 2 * Expression.Pi));
        Close(2 * Pi / 3, p.Mass.Value);
        Close(new Rational(3, 8), p.Centroid[2].Value);
        Close(Rational.Zero, p.Centroid[0].Value);
        Close(4 * Pi / 15, p.MomentsOfInertia[2].Value);
    }
}
