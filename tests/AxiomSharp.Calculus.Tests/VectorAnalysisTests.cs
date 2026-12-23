using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Curvilinear coordinates, line/surface/volume integrals and the integral theorems.</summary>
public class VectorAnalysisTests
{
    private static readonly VariableExpression x = new("x"), y = new("y"), z = new("z"), t = new("t");
    private static readonly VariableExpression r = new("r"), theta = new("theta"), phi = new("phi"), rho = new("rho");
    private static readonly VariableExpression u = new("u"), v = new("v");
    private static readonly Expression Pi = Expression.Pi;
    private static readonly Rational PiValue = RationalMath.Pi(30);
    private static readonly Rational Tight = new(1, BigInteger.Pow(10, 24));
    private static readonly Rational Loose = new(1, BigInteger.Pow(10, 8));

    private static Expression C(Rational c) => Expression.Constant(c);

    // Two sample points inside the standard domains (r, rho > 0, 0 < theta < pi).
    private static readonly EvaluationContext[] Points =
    [
        EvaluationContext.Empty.With("r", new Rational(3, 2)).With("theta", new Rational(2, 3)).With("phi", new Rational(5, 4))
            .With("rho", new Rational(7, 5)).With("z", new Rational(1, 3)).With("u", new Rational(2, 3)).With("v", new Rational(5, 7))
            .With("x", new Rational(3, 4)).With("y", new Rational(-2, 5)),
        EvaluationContext.Empty.With("r", new Rational(5, 7)).With("theta", new Rational(9, 4)).With("phi", new Rational(-3, 2))
            .With("rho", new Rational(1, 3)).With("z", new Rational(-6, 5)).With("u", new Rational(-4, 3)).With("v", new Rational(1, 2))
            .With("x", new Rational(-5, 3)).With("y", new Rational(7, 6)),
    ];

    private static void AssertEquivalent(Expression expected, Expression actual)
    {
        foreach (var p in Points)
        {
            var d = expected.Evaluate(p) - actual.Evaluate(p);
            Assert.True(Rational.Abs(d) < Tight, $"{actual} differs from {expected} by {d.ToDouble()}");
        }
    }

    private static void AssertExactConstant(Rational expected, Expression actual)
    {
        var c = Assert.IsType<ConstantExpression>(actual);
        Assert.Equal(expected, c.Value);
    }

    private static void AssertClose(Rational expected, Rational? actual, Rational tolerance)
    {
        Assert.NotNull(actual);
        Assert.True(Rational.Abs(expected - actual!.Value) < tolerance, $"expected {expected.ToDouble()}, got {actual.Value.ToDouble()}");
    }

    #region Coordinate systems

    [Fact]
    public void Spherical_scale_factors_metric_and_elements()
    {
        // r_r = (sinθcosφ, sinθsinφ, cosθ), r_θ = r(cosθcosφ, cosθsinφ, -sinθ), r_φ = r sinθ(-sinφ, cosφ, 0):
        // |r_r| = 1, |r_θ| = r, |r_φ| = r sinθ, mutually orthogonal; det J = r² sinθ.
        var s = CoordinateSystem.Spherical;
        Assert.True(s.IsOrthogonal);
        AssertExactConstant(1, s.ScaleFactors[0]);
        Assert.Equal(r, s.ScaleFactors[1]);
        AssertEquivalent(r * Expression.Sin(theta), s.ScaleFactors[2]);
        AssertEquivalent(r * r * Expression.Sin(theta), s.JacobianDeterminant);
        AssertEquivalent(r * r * Expression.Sin(theta), s.VolumeElement);
        AssertEquivalent(r * r * Expression.Sin(theta), s.SurfaceElement(0)); // sphere r = const
        // metric diagonal (1, r², r² sin²θ), off-diagonal entries exactly 0
        AssertExactConstant(0, s.MetricTensor[0, 1]);
        AssertExactConstant(0, s.MetricTensor[1, 2]);
        AssertEquivalent(r * r, s.MetricTensor[1, 1]);
    }

    [Fact]
    public void Polar_and_cylindrical_scale_factors_and_line_element()
    {
        // polar: x = r cos φ, y = r sin φ -> ds² = dr² + r² dφ²; cylindrical: h = (1, ρ, 1)
        var p = CoordinateSystem.Polar;
        var dr = Expression.Variable("dr");
        var dphi = Expression.Variable("dphi");
        var ds2 = p.LineElementSquared;
        foreach (var pt in Points)
        {
            var at = pt.With("dr", new Rational(2, 3)).With("dphi", new Rational(-1, 5));
            Assert.Equal((dr * dr + r * r * dphi * dphi).Evaluate(at), ds2.Evaluate(at));
        }
        Assert.Equal(r, p.JacobianDeterminant);
        var c = CoordinateSystem.Cylindrical;
        AssertExactConstant(1, c.ScaleFactors[0]);
        Assert.Equal(rho, c.ScaleFactors[1]);
        AssertExactConstant(1, c.ScaleFactors[2]);
    }

    [Fact]
    public void Spherical_laplacian_of_known_functions()
    {
        var s = CoordinateSystem.Spherical;
        // Δ r² = (1/r²)(r² · 2r)' = 6 (Cartesian: Δ(x²+y²+z²) = 2+2+2)
        AssertExactConstant(6, s.Laplacian(r * r));
        // Δ (1/r) = (1/r²)(r² · (-1/r²))' = 0 for r > 0
        AssertExactConstant(0, s.Laplacian(1 / (Expression)r));
        // r cos θ = z is harmonic
        AssertExactConstant(0, s.Laplacian(r * Expression.Cos(theta)));
        // r² sin²θ cos 2φ = x² - y² is harmonic
        AssertExactConstant(0, s.Laplacian(r * r * Expression.Pow(Expression.Sin(theta), 2) * Expression.Cos(2 * (Expression)phi)));
    }

    [Fact]
    public void Spherical_laplacian_agrees_with_the_cartesian_laplacian()
    {
        // f = x²y + z³ has Δf = 2y + 6z; both sides rewritten in spherical coordinates must agree.
        var s = CoordinateSystem.Spherical;
        Expression f = x * x * y + Expression.Pow(z, 3);
        var inSpherical = s.Laplacian(s.FromCartesianField(f));
        AssertEquivalent(s.FromCartesianField(2 * (Expression)y + 6 * (Expression)z), inSpherical);
    }

    [Fact]
    public void Divergence_and_curl_in_spherical_coordinates()
    {
        var s = CoordinateSystem.Spherical;
        // r̂/r²: div = (1/r²)(r² · r⁻²)' = 0 for r > 0
        AssertExactConstant(0, s.Divergence(new Vector(1 / (r * (Expression)r), C(0), C(0))));
        // position vector r r̂ = (x, y, z): div = 3
        AssertExactConstant(3, s.Divergence(new Vector(r, C(0), C(0))));
        // curl grad f = 0 for f = r² sinθ cos φ
        var grad = s.Gradient(r * r * Expression.Sin(theta) * Expression.Cos(phi));
        foreach (var component in s.Curl(grad).Elements)
        {
            AssertExactConstant(0, component);
        }
        // rotation field ω ẑ × r = (-y, x, 0) has local components (0, 0, r sinθ) and curl 2ẑ = (2cosθ, -2sinθ, 0)
        var curl = s.Curl(new Vector(C(0), C(0), r * Expression.Sin(theta)));
        AssertEquivalent(2 * Expression.Cos(theta), curl[0]);
        AssertEquivalent(-2 * Expression.Sin(theta), curl[1]);
        AssertExactConstant(0, curl[2]);
        // grad r = r̂
        var gr = s.Gradient(r);
        AssertExactConstant(1, gr[0]);
        AssertExactConstant(0, gr[1]);
    }

    [Fact]
    public void Cylindrical_operators()
    {
        var c = CoordinateSystem.Cylindrical;
        // Δ ρ² = (1/ρ)(ρ · 2ρ)' = 4 (Cartesian: Δ(x²+y²) = 4)
        AssertExactConstant(4, c.Laplacian(rho * rho));
        // Δ ln ρ = 0 (two-dimensional fundamental solution)
        AssertExactConstant(0, c.Laplacian(Expression.Function("ln", rho)));
        // div (ρ ρ̂) = (1/ρ)(ρ²)' = 2
        AssertExactConstant(2, c.Divergence(new Vector(rho, C(0), C(0))));
    }

    [Fact]
    public void User_defined_parabolic_cylinder_coordinates()
    {
        // x = (u² - v²)/2, y = u v: h_u = h_v = √(u² + v²), h_z = 1; Δf = (f_uu + f_vv)/(u² + v²) + f_zz
        var pc = new CoordinateSystem("Parabolic cylinder", [u, v, z],
            [(u * u - v * v) / 2, u * v, z]);
        Assert.True(pc.IsOrthogonal);
        AssertEquivalent(Expression.Sqrt(u * u + v * v), pc.ScaleFactors[0]);
        // u² - v² = 2x is harmonic; u² v² + z² gives (2v² + 2u²)/(u² + v²) + 2 = 4
        AssertExactConstant(0, pc.Laplacian(u * u - v * v));
        AssertExactConstant(4, pc.Laplacian(u * u * v * v + z * z));
    }

    [Fact]
    public void Non_orthogonal_system_is_detected()
    {
        // x = u + v, y = v: r_u·r_v = 1 ≠ 0
        var oblique = new CoordinateSystem("Oblique", [u, v], [u + v, (Expression)v]);
        Assert.False(oblique.IsOrthogonal);
        AssertExactConstant(1, oblique.MetricTensor[0, 1]);
        Assert.Throws<InvalidOperationException>(() => oblique.Gradient(u));
    }

    [Fact]
    public void Oblique_system_operators_use_the_full_metric()
    {
        // x = u + v, y = v: J = [[1, 1], [0, 1]], det J = 1, g = [[1, 1], [1, 2]], g⁻¹ = [[2, -1], [-1, 1]].
        var oblique = new CoordinateSystem("Oblique", [u, v], [u + v, (Expression)v]);
        AssertExactConstant(1, oblique.MetricDeterminant);
        AssertExactConstant(2, oblique.InverseMetricTensor[0, 0]);
        AssertExactConstant(-1, oblique.InverseMetricTensor[0, 1]);
        // f = x² + 3y² = (u + v)² + 3v² has Δf = 2 + 6 = 8 in Cartesian coordinates
        var f = (u + v) * (u + v) + 3 * v * v;
        AssertExactConstant(8, oblique.Laplacian(f));
        // ∇f = (2x, 6y) = (2(u + v), 6v) Cartesian; contravariant components J⁻¹∇f = (2u - 4v, 6v)
        var grad = oblique.ContravariantGradient(f);
        AssertEquivalent(2 * u - 4 * v, grad[0]);
        AssertEquivalent(6 * v, grad[1]);
        var back = oblique.FromContravariantComponents(grad);
        AssertEquivalent(2 * (u + v), back[0]);
        AssertEquivalent(6 * v, back[1]);
        // the position field A = (x, y) has div A = 2 in every system
        var a = oblique.ToContravariantComponents(new Vector([x, y]));
        AssertExactConstant(2, oblique.ContravariantDivergence(a));
        // raising and lowering are inverse to each other
        var low = oblique.LowerIndex(a);
        AssertEquivalent(a[0], oblique.RaiseIndex(low)[0]);
    }

    [Fact]
    public void Christoffel_symbols_of_a_curved_non_orthogonal_system()
    {
        // x = u, y = u² + v: r_uu = (0, 2), all other second derivatives vanish, J⁻¹ = [[1, 0], [-2u, 1]].
        // Γ^k_ij = (J⁻¹ ∂_i∂_j r)^k (independent of the metric formula): Γ^v_uu = 2, all others 0.
        var sheared = new CoordinateSystem("Sheared parabola", [u, v], [(Expression)u, u * u + v]);
        Assert.False(sheared.IsOrthogonal);
        AssertExactConstant(2, sheared.Christoffel(1, 0, 0));
        AssertExactConstant(0, sheared.Christoffel(0, 0, 0));
        AssertExactConstant(0, sheared.Christoffel(1, 0, 1));
        AssertExactConstant(0, sheared.Christoffel(0, 1, 1));
        // Δy = 0 and Δ(x² + y²) = 4 rewritten in u, v
        AssertExactConstant(0, sheared.Laplacian(u * u + v));
        AssertExactConstant(4, sheared.Laplacian(u * u + (u * u + v) * (u * u + v)));
        AssertExactConstant(1, sheared.VolumeElement);
    }

    [Fact]
    public void Curl_and_divergence_in_a_non_orthogonal_space_system()
    {
        // x = u, y = v, z = w + uv: det J = 1, and Γ^w_uv = 1 (r_uv = (0, 0, 1), J⁻¹ maps it to the w direction).
        var w = new VariableExpression("w");
        var system = new CoordinateSystem("Twisted", [u, v, w], [(Expression)u, (Expression)v, w + u * v]);
        Assert.False(system.IsOrthogonal);
        AssertExactConstant(1, system.Christoffel(2, 0, 1));
        AssertExactConstant(0, system.Christoffel(2, 0, 0));
        // A = (-y, x, 0): curl A = (0, 0, 2), div A = 0 (Cartesian)
        var a = system.ToContravariantComponents(new Vector([-(Expression)y, x, Expression.Constant(Rational.Zero)]));
        var curl = system.FromContravariantComponents(system.ContravariantCurl(a));
        AssertExactConstant(0, curl[0]);
        AssertExactConstant(0, curl[1]);
        AssertExactConstant(2, curl[2]);
        AssertExactConstant(0, system.ContravariantDivergence(a));
        // Δ(x² + y² + z²) = 6
        AssertExactConstant(6, system.Laplacian(u * u + v * v + (w + u * v) * (w + u * v)));
        // the coordinate surface w = const has dS = √(g_uu g_vv - g_uv²) = √(1 + u² + v²) (the graph z = uv)
        var points = new[] { (new Rational(1, 2), new Rational(2, 3)), (new Rational(-3, 2), new Rational(1, 5)) };
        foreach (var (pu, pv) in points)
        {
            var ctx = EvaluationContext.Empty.With("u", pu).With("v", pv).With("w", 1).WithDigits(30);
            AssertClose(RationalMath.Sqrt(1 + pu * pu + pv * pv, 30), system.SurfaceElement(2).Evaluate(ctx), Tight);
        }
    }

    [Fact]
    public void Point_transformations()
    {
        // (0, 0, 3) has r = 3, θ = 0; (3, 4) has polar radius 5; cylindrical (1, 1, 2) -> (√2, π/4, 2)
        Assert.Equal(new Rational[] { 3, 0, 0 }, CoordinateSystem.Spherical.FromCartesianPoint(0, 0, 3));
        Assert.Equal(new Rational(5), CoordinateSystem.Polar.FromCartesianPoint(3, 4)[0]);
        var cyl = CoordinateSystem.Cylindrical.FromCartesianPoint(1, 1, 2);
        AssertClose(RationalMath.Sqrt(2, 30), cyl[0], Tight);
        AssertClose(PiValue / 4, cyl[1], Tight);
        Assert.Equal(new Rational(2), cyl[2]);
        // spherical (2, π/2, π) -> (-2, 0, 0); round trip spherical -> cylindrical: ρ = r sin θ, z = r cos θ
        var p = CoordinateSystem.Spherical.ToCartesianPoint(2, PiValue / 2, PiValue);
        AssertClose(-2, p[0], Tight);
        AssertClose(0, p[1], Tight);
        AssertClose(0, p[2], Tight);
        var q = CoordinateSystem.Spherical.TransformPoint(CoordinateSystem.Cylindrical, null, 2, PiValue / 6, 1);
        AssertClose(1, q[0], Tight);                                    // 2 sin 30° = 1
        AssertClose(1, q[1], Tight);                                    // φ unchanged
        AssertClose(RationalMath.Sqrt(3, 30), q[2], Tight);             // 2 cos 30° = √3
    }

    [Fact]
    public void Vector_component_transformations()
    {
        var s = CoordinateSystem.Spherical;
        // (x, y, z) = r r̂: local components (r, 0, 0)
        var local = s.FromCartesianComponents(new Vector(x, y, z));
        AssertEquivalent(r, local[0]);
        AssertExactConstant(0, local[1]);
        AssertExactConstant(0, local[2]);
        // φ̂ = (-sin φ, cos φ, 0)
        var ephi = s.ToCartesianComponents(new Vector(C(0), C(0), C(1)));
        AssertEquivalent(-Expression.Sin(phi), ephi[0]);
        AssertEquivalent(Expression.Cos(phi), ephi[1]);
        AssertExactConstant(0, ephi[2]);
    }

    #endregion

    #region Line, surface and volume integrals

    private static readonly ParametricCurve UnitCircle = new([Expression.Cos(t), Expression.Sin(t)], t, C(0), 2 * Pi);

    [Fact]
    public void Work_around_the_unit_circle_is_two_pi()
    {
        // F = (-y, x): F·r' = sin²t + cos²t = 1 -> 2π
        var w = FieldIntegrals.LineIntegral(new Vector(-(Expression)y, x), UnitCircle, x, y);
        Assert.True(w.IsExact);
        AssertEquivalent(2 * Pi, w.Exact!);
        AssertClose(2 * PiValue, w.Value, Tight);
    }

    [Fact]
    public void Gradient_field_line_integral_depends_only_on_the_end_points()
    {
        // F = ∇(xyz) along (t, 2t², 3t³), t ∈ [0, 1]: f(1, 2, 3) - f(0, 0, 0) = 6
        Expression f = x * y * z;
        var field = new Vector(f.Differentiate("x"), f.Differentiate("y"), f.Differentiate("z"));
        var curve = new ParametricCurve([t, 2 * t * t, 3 * Expression.Pow(t, 3)], t, C(0), C(1));
        var w = FieldIntegrals.LineIntegral(field, curve, x, y, z);
        AssertExactConstant(6, w.Exact!);
        Assert.Equal(new Rational(6), w.Value);
    }

    [Fact]
    public void Scalar_line_integrals()
    {
        // helix (cos t, sin t, t): |r'| = √2, length over one turn 2π√2
        var helix = new ParametricCurve([Expression.Cos(t), Expression.Sin(t), t], t, C(0), 2 * Pi);
        var length = FieldIntegrals.LineIntegral(C(1), helix, x, y, z);
        Assert.True(length.IsExact);
        AssertClose(2 * PiValue * RationalMath.Sqrt(2, 30), length.Value, Tight);
        // ∫ x ds along (t, t), t ∈ [0, 1]: ∫ t √2 dt = √2/2
        var diag = new ParametricCurve([t, t], t, C(0), C(1));
        AssertClose(RationalMath.Sqrt(2, 30) / 2, FieldIntegrals.LineIntegral(x, diag, x, y).Value, Tight);
        // mass of the upper unit semicircle with density y: ∫ sin t dt over [0, π] = 2 (exact)
        var semi = new ParametricCurve([Expression.Cos(t), Expression.Sin(t)], t, C(0), Pi);
        AssertExactConstant(2, FieldIntegrals.LineIntegral(y, semi, x, y).Exact!);
    }

    [Fact]
    public void Line_integral_without_elementary_antiderivative_falls_back_to_numerics()
    {
        // ∫ sin(x²) ds along (t, 0), t ∈ [0, 1] = Fresnel-type integral 0.3102683017233811...
        var segment = new ParametricCurve([t, C(0)], t, C(0), C(1));
        var res = FieldIntegrals.LineIntegral(Expression.Sin(x * x), segment, x, y);
        Assert.False(res.IsExact);
        Assert.Null(res.Exact);
        AssertClose(new Rational(3102683017233811, BigInteger.Pow(10, 16)), res.Value, Loose);
    }

    [Fact]
    public void Flux_through_the_unit_sphere()
    {
        // r(θ, φ) on the unit sphere: r_θ × r_φ = sin θ r̂; (x, y, z)·r̂ = 1 -> ∬ sin θ dθ dφ = 4π
        var sphere = new ParametricSurface(CoordinateSystem.Spherical.ToCartesianMap.Select(e => e.Substitute("r", C(1))).ToArray(),
            theta, C(0), Pi, phi, C(0), 2 * Pi);
        var flux = FieldIntegrals.Flux(new Vector(x, y, z), sphere, x, y, z);
        Assert.True(flux.IsExact);
        AssertEquivalent(4 * Pi, flux.Exact!);
        // inverse-square field (x, y, z)/|r|³ through the sphere of radius 2: 4π as well (Gauss' law)
        var sphere2 = sphere with { Point = CoordinateSystem.Spherical.ToCartesianMap.Select(e => e.Substitute("r", C(2))).ToArray() };
        var norm3 = Expression.Pow(x * x + y * y + z * z, C(new Rational(3, 2)));
        var coulomb = FieldIntegrals.Flux(new Vector(x / norm3, y / norm3, z / norm3), sphere2, x, y, z);
        Assert.True(coulomb.IsExact);
        AssertEquivalent(4 * Pi, coulomb.Exact!);
    }

    [Fact]
    public void Surface_areas_and_volumes()
    {
        // sphere of radius 2: |r_θ × r_φ| = 4 sin θ -> area 16π
        var sphere2 = new ParametricSurface(CoordinateSystem.Spherical.ToCartesianMap.Select(e => e.Substitute("r", C(2))).ToArray(),
            theta, C(0), Pi, phi, C(0), 2 * Pi);
        AssertEquivalent(16 * Pi, FieldIntegrals.SurfaceIntegral(C(1), sphere2, x, y, z).Exact!);
        // unit disk in polar coordinates: dA = r dr dφ -> π
        var disk = CoordinateSystem.Polar.Region((C(0), C(1)), (C(0), 2 * Pi));
        AssertEquivalent(Pi, FieldIntegrals.SurfaceIntegral(C(1), disk, x, y).Exact!);
        // ∬ over the triangle 0 ≤ y ≤ x ≤ 1 of x y dA = ∫ x · x²/2 dx = 1/8
        var triangle = ParametricSurface.PlaneRegion(x, C(0), C(1), y, C(0), x);
        AssertExactConstant(new Rational(1, 8), FieldIntegrals.SurfaceIntegral(x * y, triangle, x, y).Exact!);
        // unit ball: 4π/3; ∭ z² dV over the unit ball = 4π/15
        var ball = CoordinateSystem.Spherical.Solid((C(0), C(1)), (C(0), Pi), (C(0), 2 * Pi));
        AssertEquivalent(4 * Pi / 3, FieldIntegrals.VolumeIntegral(C(1), ball, x, y, z).Exact!);
        AssertEquivalent(4 * Pi / 15, FieldIntegrals.VolumeIntegral(z * z, ball, x, y, z).Exact!);
    }

    #endregion

    #region Integral theorems

    [Fact]
    public void Green_on_the_unit_square()
    {
        // P = -y, Q = x: Q_x - P_y = 2 -> both sides 2 · area = 2
        var check = IntegralTheorems.Green(-(Expression)y, x, x, y, C(0), C(1), C(0), C(1));
        Assert.True(check.Holds);
        AssertExactConstant(2, check.BoundarySide.Exact!);
        AssertExactConstant(2, check.InteriorSide.Exact!);
        Assert.Equal(4, check.BoundaryPieces.Count);
    }

    [Fact]
    public void Green_between_parabola_and_line()
    {
        // D: 0 ≤ x ≤ 1, x² ≤ y ≤ x; P = xy, Q = x²: Q_x - P_y = x, ∬ x dA = ∫ x (x - x²) dx = 1/3 - 1/4 = 1/12
        var check = IntegralTheorems.Green(x * y, x * x, x, y, C(0), C(1), x * x, x);
        Assert.True(check.Holds);
        AssertExactConstant(new Rational(1, 12), check.InteriorSide.Exact!);
        AssertExactConstant(new Rational(1, 12), check.BoundarySide.Exact!);
    }

    [Fact]
    public void Green_on_the_unit_disk()
    {
        // P = -y³, Q = x³: Q_x - P_y = 3(x² + y²) = 3r², ∬ 3r² · r dr dφ = 3/4 · 2π = 3π/2
        var disk = CoordinateSystem.Polar.Region((C(0), C(1)), (C(0), 2 * Pi));
        var check = IntegralTheorems.Green(-Expression.Pow(y, 3), Expression.Pow(x, 3), x, y, disk);
        Assert.True(check.Holds);
        AssertEquivalent(3 * Pi / 2, check.InteriorSide.Exact!);
        AssertClose(3 * PiValue / 2, check.BoundarySide.Value, Loose);
    }

    [Fact]
    public void Stokes_on_the_upper_hemisphere()
    {
        // F = (-y, x, 0), curl F = (0, 0, 2); flux through the upper unit hemisphere = 2 · π (its shadow is the unit disk);
        // the boundary is the equator traversed counterclockwise: circulation 2π.
        var hemisphere = new ParametricSurface(CoordinateSystem.Spherical.ToCartesianMap.Select(e => e.Substitute("r", C(1))).ToArray(),
            theta, C(0), Pi / 2, phi, C(0), 2 * Pi);
        var check = IntegralTheorems.Stokes(new Vector(-(Expression)y, x, C(0)), [x, y, z], hemisphere);
        Assert.True(check.Holds);
        AssertEquivalent(2 * Pi, check.InteriorSide.Exact!);
        AssertEquivalent(2 * Pi, check.BoundarySide.Exact!);
    }

    [Fact]
    public void Stokes_on_a_flat_square_with_a_non_trivial_field()
    {
        // F = (z, x, y), curl F = (1, 1, 1); square [0,1]² in the plane z = 0 with normal ẑ: flux 1, circulation ∮ x dy = 1
        var square = new ParametricSurface([u, v, C(0)], u, C(0), C(1), v, C(0), C(1));
        var check = IntegralTheorems.Stokes(new Vector(z, x, y), [x, y, z], square);
        Assert.True(check.Holds);
        AssertExactConstant(1, check.InteriorSide.Exact!);
        AssertExactConstant(1, check.BoundarySide.Exact!);
    }

    [Fact]
    public void Gauss_on_the_unit_cube()
    {
        // F = (x², y², z²): div F = 2(x + y + z), ∭ = 2 · 3/2 = 3; outward flux: faces x = 1, y = 1, z = 1 contribute 1 each
        var cube = ParametricSolid.Box(x, C(0), C(1), y, C(0), C(1), z, C(0), C(1));
        var check = IntegralTheorems.Gauss(new Vector(x * x, y * y, z * z), [x, y, z], cube);
        Assert.True(check.Holds);
        AssertExactConstant(3, check.InteriorSide.Exact!);
        AssertExactConstant(3, check.BoundarySide.Exact!);
        Assert.Equal(6, check.BoundaryPieces.Count);
    }

    [Fact]
    public void Gauss_on_the_unit_ball_and_a_cylinder()
    {
        // F = (x, y, z): div F = 3, 3 · 4π/3 = 4π = flux through the unit sphere
        var ball = CoordinateSystem.Spherical.Solid((C(0), C(1)), (C(0), Pi), (C(0), 2 * Pi));
        var check = IntegralTheorems.Gauss(new Vector(x, y, z), [x, y, z], ball);
        Assert.True(check.Holds);
        AssertEquivalent(4 * Pi, check.InteriorSide.Exact!);
        AssertEquivalent(4 * Pi, check.BoundarySide.Exact!);
        // F = (x, y, z²) on the cylinder ρ ≤ 1, 0 ≤ z ≤ 2: div F = 2 + 2z, ∭ = π ∫₀² (2 + 2z) dz = 8π
        var cylinder = CoordinateSystem.Cylindrical.Solid((C(0), C(1)), (C(0), 2 * Pi), (C(0), C(2)));
        var cyl = IntegralTheorems.Gauss(new Vector(x, y, z * z), [x, y, z], cylinder);
        Assert.True(cyl.Holds);
        AssertEquivalent(8 * Pi, cyl.InteriorSide.Exact!);
    }

    [Fact]
    public void Theorem_check_reports_steps()
    {
        var cube = ParametricSolid.Box(x, C(0), C(1), y, C(0), C(1), z, C(0), C(1));
        var solution = Steps.Capture(() => IntegralTheorems.Gauss(new Vector(x, y, z), [x, y, z], cube));
        Assert.True(solution.Value.Holds);
        Assert.Contains(solution.Steps, s => s.Description.Contains("verified"));
        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Boundary face"));
        Assert.Contains(solution.Steps, s => s.Description == "Divergence");
    }

    #endregion
}
