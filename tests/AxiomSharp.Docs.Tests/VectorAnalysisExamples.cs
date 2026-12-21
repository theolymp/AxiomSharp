using AxiomSharp.Calculus;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the vector-analysis section of docs/modules/calculus.md.</summary>
public class VectorAnalysisExamples
{
    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 25));

    [Fact]
    public void CurvilinearCoordinates()
    {
        #region CurvilinearCoordinates
        var spherical = CoordinateSystem.Spherical;          // (r, theta, phi)
        var r = spherical.Coordinates[0];
        var theta = spherical.Coordinates[1];

        // scale factors derived from x = r sin(theta) cos(phi), ...: (1, r, r sin(theta))
        IReadOnlyList<Expression> h = spherical.ScaleFactors;
        Expression dV = spherical.VolumeElement;              // r^2 sin(theta)

        // operators via the general h_i formulas, simplified
        Expression lap = spherical.Laplacian(r * r);          // 6
        Expression harmonic = spherical.Laplacian(1 / (Expression)r);          // 0
        Expression divCoulomb = spherical.Divergence(
            new Vector(1 / (r * (Expression)r), 0, 0));        // div(r_hat / r^2) = 0 for r > 0

        // points: Cartesian (0, 0, 3) has r = 3, theta = 0
        Rational[] p = spherical.FromCartesianPoint(0, 0, 3); // [3, 0, 0]
        #endregion

        Assert.Equal(new Rational(1), ((ConstantExpression)h[0]).Value);
        Assert.Equal(r, h[1]);
        var at = EvaluationContext.Empty.With("r", 2).With("theta", new Rational(1, 3));
        Assert.True(Rational.Abs(dV.Evaluate(at) - 4 * RationalMath.Sin(new Rational(1, 3), 30)) < Tolerance);
        Assert.Equal(new Rational(6), ((ConstantExpression)lap).Value);
        Assert.Equal(Rational.Zero, ((ConstantExpression)harmonic).Value);
        Assert.Equal(Rational.Zero, ((ConstantExpression)divCoulomb).Value);
        Assert.Equal(new Rational[] { 3, 0, 0 }, p);
        Assert.NotNull(theta);
    }

    [Fact]
    public void LineAndSurfaceIntegrals()
    {
        #region LineAndSurfaceIntegrals
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        var t = Expression.Variable("t");
        var theta = Expression.Variable("theta");
        var phi = Expression.Variable("phi");

        // work of F = (-y, x) along the unit circle: 2 pi
        var circle = new ParametricCurve([Expression.Cos(t), Expression.Sin(t)], t, 0, 2 * Expression.Pi);
        FieldIntegralResult work = FieldIntegrals.LineIntegral(new Vector(-(Expression)y, x), circle, x, y);

        // flux of F = (x, y, z) through the unit sphere: 4 pi
        var sphere = new ParametricSurface(
            [Expression.Sin(theta) * Expression.Cos(phi), Expression.Sin(theta) * Expression.Sin(phi), Expression.Cos(theta)],
            theta, 0, Expression.Pi, phi, 0, 2 * Expression.Pi);
        FieldIntegralResult flux = FieldIntegrals.Flux(new Vector(x, y, z), sphere, x, y, z);

        bool exact = flux.IsExact;          // true: flux.Exact is the expression 4 pi
        Rational value = flux.Value!.Value; // 12.566370614359172953850573533118...
        #endregion

        Assert.True(work.IsExact);
        Assert.True(Rational.Abs(work.Value!.Value - 2 * RationalMath.Pi(30)) < Tolerance);
        Assert.True(exact);
        Assert.True(Rational.Abs(value - 4 * RationalMath.Pi(30)) < Tolerance);
    }

    [Fact]
    public void IntegralTheoremsExample()
    {
        #region IntegralTheorems
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");

        // Gauss on the unit ball (spherical coordinates): both sides 4 pi
        var ball = CoordinateSystem.Spherical.Solid((0, 1), (0, Expression.Pi), (0, 2 * Expression.Pi));
        var gauss = Steps.Capture(() => IntegralTheorems.Gauss(new Vector(x, y, z), [x, y, z], ball));
        bool holds = gauss.Value.Holds;                       // true
        string worked = gauss.Steps.ToMarkdown();             // six faces, divergence, both sides

        // Green on 0 <= x <= 1, x^2 <= y <= x with P = xy, Q = x^2: both sides 1/12
        TheoremCheck green = IntegralTheorems.Green(x * y, x * x, x, y, 0, 1, x * x, x);
        Rational area = green.InteriorSide.Value!.Value;      // 1/12
        #endregion

        Assert.True(holds);
        Assert.Contains("verified", worked);
        Assert.True(green.Holds);
        Assert.Equal(new Rational(1, 12), area);
    }

    [Fact]
    public void NonOrthogonalCoordinates()
    {
        #region NonOrthogonalCoordinates
        var u = Expression.Variable("u");
        var v = Expression.Variable("v");

        // x = u, y = u² + v: g = [[1 + 4u², 2u], [2u, 1]] is not diagonal
        var sheared = new CoordinateSystem("Sheared parabola", [u, v], [(Expression)u, u * u + v]);
        Expression gamma = sheared.Christoffel(1, 0, 0);                         // Γ^v_uu = 2
        Expression lap = sheared.Laplacian(u * u + (u * u + v) * (u * u + v));   // Δ(x² + y²) = 4
        Vector grad = sheared.ContravariantGradient(u * u + v);                   // ∇y in contravariant components
        Vector cartesian = sheared.FromContravariantComponents(grad);             // (0, 1)
        #endregion

        Assert.Equal(new Rational(2), ((ConstantExpression)gamma).Value);
        Assert.Equal(new Rational(4), ((ConstantExpression)lap).Value);
        Assert.Equal(Rational.Zero, ((ConstantExpression)cartesian[0]).Value);
        Assert.Equal(Rational.One, ((ConstantExpression)cartesian[1]).Value);
    }
}
