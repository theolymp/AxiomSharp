using AxiomSharp.Geometry;
using Shapes = AxiomSharp.Geometry.Shapes;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/geometry.md.</summary>
public class GeometryExamples
{
    private static readonly Dictionary<string, Rational> NoVars = new();
    private static Expression C(int n) => n;
    private static Rational Val(Expression e) => e.Evaluate(NoVars);
    private static Rational Val(Expression e, Rational pi) =>
        e.Evaluate(("π", pi));

    [Fact]
    public void RationalTriangle()
    {
        #region RationalTriangle
        var t = new Triangle(3, 4, 5);

        Rational s = t.SemiPerimeter;                 // (3 + 4 + 5) / 2 = 6
        bool right = t.IsRightAngled();               // 3^2 + 4^2 = 5^2
        Expression heron = t.AreaHeron();             // sqrt(6 * 3 * 2 * 1) = sqrt(36), kept symbolic
        var (a, b, c) = Triangle.GeneratePythagoreanTriple(k: 1, r: 2, s: 1); // (4, 3, 5)
        #endregion

        Assert.Equal(new Rational(6), s);
        Assert.True(right);
        Assert.Equal(Expression.Sqrt(C(36)), heron);
        Assert.Equal((4, 3, 5), (a, b, c));
    }

    [Fact]
    public void CirclesAndPi()
    {
        #region CirclesAndPi
        // pi is the exact symbol pi; it is evaluated to 30 digits (or the accuracy of the context)
        var circle = new Circle(2);
        Expression area = circle.Area();               // pi * 4
        Expression sector = circle.SectorArea(C(1));   // r^2 * alpha / 2 = 2   (alpha = 1 rad)

        Rational approx = area.Evaluate(NoVars);       // 12.566370614359172953850573533118...
        #endregion

        Assert.True(Rational.Abs(approx - 4 * RationalMath.Pi()) < new Rational(1, 1_000_000_000_000_000));
        Assert.Equal(new Rational(2), Val(sector));
    }

    [Fact]
    public void SymbolicShapes()
    {
        #region SymbolicShapes
        // Symbolic shapes live in AxiomSharp.Geometry.Shapes
        // Short form: points are tuples, sizes are plain numbers
        var rect = new Shapes.Rectangle((0, 0), 4, 3);
        // Explicit form: Create2D / constructor with Expression coordinates
        var rectExplicit = new Shapes.Rectangle(Shapes.Point.Create2D(0, 0), C(4), C(3));
        Expression area = rect.Area;                   // 12
        Expression perimeter = rect.Perimeter;         // 14
        var (px, py) = (Shapes.Point)(1, 2);           // deconstruct a point

        // Contains(...) returns a predicate; Holds(...) decides it for concrete numbers
        var inside = (Shapes.PredicateExpression)rect.Contains((1, 2));
        var outside = (Shapes.PredicateExpression)rect.Contains(Shapes.Point.Create2D(5, 1));
        bool in1 = inside.Holds(NoVars);               // true
        bool in2 = outside.Holds(NoVars);              // false
        #endregion

        Assert.Equal(rectExplicit, rect);
        Assert.Equal(new Rational(2), Val(py));
        Assert.Equal(Rational.One, Val(px));
        Assert.Equal(new Rational(12), Val(area));
        Assert.Equal(new Rational(14), Val(perimeter));
        Assert.True(in1);
        Assert.False(in2);
    }

    [Fact]
    public void PolygonContainment()
    {
        #region PolygonContainment
        var square = new Shapes.Polygon(new[]
        {
            Shapes.Point.Create2D(0, 0), Shapes.Point.Create2D(2, 0),
            Shapes.Point.Create2D(2, 2), Shapes.Point.Create2D(0, 2),
        });

        // ray casting with the half-open rule  y_a <= y < y_b
        bool hit = ((Shapes.PredicateExpression)square.Contains(Shapes.Point.Create2D(1, 1))).Holds(NoVars);   // true
        bool miss = ((Shapes.PredicateExpression)square.Contains(Shapes.Point.Create2D(3, 1))).Holds(NoVars); // false
        bool convex = ((Shapes.PredicateExpression)square.IsConvex).Holds(NoVars);                            // true
        #endregion

        Assert.True(hit);
        Assert.False(miss);
        Assert.True(convex);
    }

    [Fact]
    public void PolygonsInSpace()
    {
        #region PolygonsInSpace
        // the unit square lifted into the plane z = x + y
        var tilted = new Shapes.Polygon(new[]
        {
            Shapes.Point.Create3D(0, 0, 0), Shapes.Point.Create3D(1, 0, 1),
            Shapes.Point.Create3D(1, 1, 2), Shapes.Point.Create3D(0, 1, 1),
        });
        var centre = new Shapes.Point(Expression.Constant(1.Over(2)), Expression.Constant(1.Over(2)), C(1));
        bool inside = ((Shapes.PredicateExpression)tilted.Contains(centre)).Holds(NoVars);   // true: in the plane and inside
        bool planar = tilted.IsPlanar.Holds(NoVars);                                         // true

        // a bow tie is not simple: two non-adjacent edges cross
        var bowTie = new Shapes.Polygon(new[]
        {
            Shapes.Point.Create2D(0, 0), Shapes.Point.Create2D(2, 2), Shapes.Point.Create2D(2, 0), Shapes.Point.Create2D(0, 2),
        });
        bool simple = bowTie.IsSimple.Holds(NoVars);                                         // false
        #endregion

        Assert.True(inside);
        Assert.True(planar);
        Assert.False(simple);
    }

    [Fact]
    public void EllipsePerimeterAndAmbiguousSines()
    {
        #region EllipsePerimeterAndAmbiguousSines
        // exact perimeter of the ellipse a = 2, b = 1 by the arithmetic-geometric mean (30 digits)
        var ellipse = new Ellipse2D(C(2), C(1), C(0), C(0));
        Rational u = ellipse.PerimeterValue();                       // 9.688448220547676...

        // spherical law of sines: A = 0.4, a = 0.5, b = 0.9 admits two triangles (B and pi - B)
        var angles = SphericalTrigonometry.AnglesFromLawOfSines(
            Expression.Constant(2.Over(5)), Expression.Constant(1.Over(2)), Expression.Constant(9.Over(10)));
        #endregion

        Assert.True(Rational.Abs(u - new Rational(9688448220547676, 1_000_000_000_000_000)) < new Rational(1, 1_000_000_000_000));
        Assert.Equal(2, angles.Count);
    }

    [Fact]
    public void ConicSections()
    {
        #region ConicSections
        // A x^2 + 2B xy + C y^2 + ... : classification by the discriminant B^2 - A C
        var kind1 = ConicSection.ClassifyFromCoefficients(1, Rational.Zero, 1);  // Circle
        var kind2 = ConicSection.ClassifyFromCoefficients(1, Rational.Zero, 4);  // Ellipse
        var kind3 = ConicSection.ClassifyFromCoefficients(1, Rational.Zero, Rational.Zero);    // Parabola
        var kind4 = ConicSection.ClassifyFromCoefficients(1, Rational.Zero, -1); // Hyperbola

        // x^2/16 - y^2/9 = 1: asymptotes y = +-(b/a) x
        var hyperbola = new Hyperbola2D(4, 3);
        var (slope, _) = hyperbola.AsymptoteSlopes();                // 3/4

        // y^2 = 2 p x style parabola with p = 2: focus p/2 from the vertex, directrix p/2 on the other side
        var parabola = new Parabola2D(C(2), C(0), C(0));
        var (fx, fy) = parabola.Focus();                             // (0, 1)
        Expression directrix = parabola.DirectrixEquation();         // y = -1
        #endregion

        Assert.Equal(ConicType.Circle, kind1);
        Assert.Equal(ConicType.Ellipse, kind2);
        Assert.Equal(ConicType.Parabola, kind3);
        Assert.Equal(ConicType.Hyperbola, kind4);
        Assert.Equal(new Rational(3, 4), Val(slope));
        Assert.Equal((Rational.Zero, Rational.One), (Val(fx), Val(fy)));
        Assert.Equal(new Rational(-1), Val(directrix));
    }

    [Fact]
    public void TrigonometryRelations()
    {
        #region TrigonometryRelations
        // law of cosines solved for the angle: cos C = (a^2 + b^2 - c^2) / (2ab); a = 3, b = 4, c = 5
        Expression angleC = Trigonometry.LawOfCosines_SolveAngle(C(3), C(4), C(5));   // acos(0) - symbolic
        // the cosine argument itself is exact
        Expression cosC = (C(3) * C(3) + C(4) * C(4) - C(5) * C(5)) / (C(2) * C(3) * C(4));

        // sin^2 x + cos^2 x - 1 is the residual of the Pythagorean identity (numerically ~ 0)
        Expression residual = TrigonometricIdentities.PythagoreanIdentity(C(1));
        double r = residual.Evaluate(NoVars).ToDouble();
        #endregion

        Assert.Equal(Rational.Zero, Val(cosC));
        Assert.IsType<FunctionExpression>(angleC);
        Assert.True(Math.Abs(r) < 1e-9);
    }

    [Fact]
    public void Vectors3D()
    {
        #region Vectors3D
        var a = new Vector3D(1, 2, 3);
        var b = new Vector3D(4, 5, 6);
        var c = new Vector3D(Rational.Zero, Rational.Zero, Rational.One);

        Expression dot = a.Dot(b);                         // 32
        Vector3D cross = a.Cross(b);                       // (-3, 6, -3)
        Expression triple = Vector3D.ScalarTriple(a, b, c); // a . (b x c) = -3, the signed volume

        // BAC-CAB: a x (b x c) = b (a . c) - c (a . b)
        Vector3D lhs = a.Cross(b.Cross(c));
        Vector3D rhs = Vector3D.VectorTriple(a, b, c);
        #endregion

        Assert.Equal(new Rational(32), Val(dot));
        Assert.Equal((new Rational(-3), new Rational(6), new Rational(-3)), (Val(cross.X), Val(cross.Y), Val(cross.Z)));
        Assert.Equal(new Rational(-3), Val(triple));
        Assert.Equal((Val(lhs.X), Val(lhs.Y), Val(lhs.Z)), (Val(rhs.X), Val(rhs.Y), Val(rhs.Z)));
    }

    [Fact]
    public void MetricAndCurvature()
    {
        #region MetricAndCurvature
        // Minkowski metric diag(-1, 1, 1, 1): exact determinant
        var g = new MetricTensor(4);
        g.SetMinkowski();
        Rational det = g.Determinant();                  // -1

        // Christoffel symbols and curvature built directly from their components;
        // for the flat (zero) connection every curvature component vanishes
        var gamma = new ChristoffelSymbols(4);
        var riemann = new RiemannTensor(4);
        riemann.ComputeFromChristoffel(gamma);
        Tensor ricci = riemann.RicciTensor();            // R_{mu nu} = R^rho_{mu rho nu} = 0

        // lowering an index of a vector:  V_mu = g_{mu nu} V^nu
        var contravariant = new Tensor(1, 0, 4);
        contravariant[0] = 2;
        Tensor lowered = TensorCalculus.LowerIndex(contravariant, g, 0);   // (-2, 0, 0, 0)
        Rational norm2 = 2 * lowered[0];   // V_mu V^mu = -4
        #endregion

        Assert.Equal(new Rational(-1), det);
        Assert.Equal(Rational.Zero, ricci[2, 3]);
        Assert.Equal(new Rational(-2), lowered[0]);
        Assert.Equal(Rational.Zero, lowered[1]);
        Assert.Equal(new Rational(-4), norm2);
    }

    [Fact]
    public void ExactGeometry()
    {
        #region GeometryExactness
        var u = new Vector3D(1, Rational.Zero, Rational.Zero);
        var w = new Vector3D(2, Rational.Zero, Rational.Zero);
        var tri = new Shapes.Triangle(Shapes.Point.Create2D(0, 0), Shapes.Point.Create2D(3, 0), Shapes.Point.Create2D(0, 4));

        bool parallel = u.IsParallelTo(w);                           // true: u x w = 0 is decided exactly
        Rational triArea = tri.Area.Evaluate(NoVars);                // 6 (Heron: the square root of 36 is exact)
        var half = new Shapes.Polygon(new[] { Shapes.Point.Create2D(0, 0), Shapes.Point.Create2D(1, 0), Shapes.Point.Create2D(0, 1) });
        Rational polyArea = half.Area.Evaluate(NoVars);              // 1/2
        bool far = new Circle2D(1).Contains(C(100), C(100));   // false
        bool boundary = new Circle2D(1).Contains(C(1), C(0));  // true, on the circle

        // tensors: contraction, outer product and the inverse of the metric
        var t = new Tensor(1, 1, 2);
        t[0, 0] = Rational.One;
        t[1, 1] = Rational.One;
        Rational trace = t.Contract(0, 0).Components[0, 0, 0, 0];   // 2
        var eu = new MetricTensor(2);
        eu.SetEuclidean();
        MetricTensor inverse = eu.Inverse();                         // identity
        #endregion

        Assert.True(parallel);
        Assert.Equal(new Rational(6), triArea);
        Assert.Equal(new Rational(1, 2), polyArea);
        Assert.False(far);
        Assert.True(boundary);
        Assert.Equal(new Rational(2), trace);
        Assert.Equal(Rational.One, inverse[0, 0]);
        Assert.Equal(Rational.Zero, inverse[0, 1]);
    }

    [Fact]
    public void SolidsAndSphericalTrigonometry()
    {
        #region SolidsExample
        // measures are expressions: pi and slant-height roots stay symbolic and evaluate exactly when rational
        SolidMeasures cone = Solids.Cone(C(3), C(4));                 // slant height sqrt(9 + 16) = 5
        Rational v = cone.Volume.Evaluate(NoVars);                    // 12 pi
        Rational s = cone.SurfaceArea.Evaluate(NoVars);               // 24 pi
        Rational pyramidVolume = Solids.SquarePyramid(C(6), C(4)).Volume.Evaluate(NoVars);   // 48
        #endregion

        #region SphericalTrigonometryExample
        // octant triangle: three right angles, three sides of pi/2
        Expression halfPi = Expression.Pi / C(2);
        Expression angle = SphericalTrigonometry.AngleFromSides(halfPi, halfPi, halfPi);        // pi/2
        Expression excess = SphericalTrigonometry.SphericalExcess(halfPi, halfPi, halfPi);      // pi/2
        Expression area = SphericalTrigonometry.Area(C(1), halfPi, halfPi, halfPi);             // 1/8 of 4 pi
        #endregion

        #region QuadricsExample
        var ellipsoid = QuadricSurface.Ellipsoid(1, 2, 3);
        QuadricType type = ellipsoid.Type;                                                       // Ellipsoid
        bool onSurface = ellipsoid.Contains(Rational.Zero, 2, Rational.Zero);      // true
        Rational volume = ellipsoid.EllipsoidVolume().Evaluate(NoVars);                          // 4/3 pi * 1 * 2 * 3 = 8 pi
        #endregion

        #region CoordinateTransformsExample
        var (r, theta) = CoordinateTransform3D.ToPolar(C(1), C(1));                              // sqrt 2, pi/4
        var (rho, azimuth, polar) = CoordinateTransform3D.ToSpherical(new Vector3D(1, 2, 2));  // 3, ...
        Vector3D turned = CoordinateTransform3D.RotationZ(halfPi)(new Vector3D(Rational.One, Rational.Zero, Rational.Zero));   // (0, 1, 0)
        #endregion

        var pi = RationalMath.Pi();
        var tol = new Rational(1, 1_000_000_000_000_000);
        Assert.True(Rational.Abs(v - 12 * pi) < tol);
        Assert.True(Rational.Abs(s - 24 * pi) < tol);
        Assert.Equal(new Rational(48), pyramidVolume);
        Assert.True(Rational.Abs(Val(angle) - pi / 2) < tol);
        Assert.True(Rational.Abs(Val(excess) - pi / 2) < tol);
        Assert.True(Rational.Abs(Val(area) - pi / 2) < tol);
        Assert.Equal(QuadricType.Ellipsoid, type);
        Assert.True(onSurface);
        Assert.True(Rational.Abs(volume - 8 * pi) < tol);
        Assert.True(Rational.Abs(Val(theta) - pi / 4) < tol);
        Assert.True(Rational.Abs(Val(r) * Val(r) - 2) < tol);
        Assert.Equal(new Rational(3), Val(rho));
        Assert.True(Rational.Abs(Val(turned.Y) - 1) < tol);
        Assert.NotNull(azimuth);
        Assert.NotNull(polar);
    }

    [Fact]
    public void HigherRankTensorExample()
    {
        #region HigherRankTensor
        // delta^a_b in 3D; delta (x) delta (x) delta has rank 6, contracting all three pairs gives tr(I)^3 = 27
        var delta = new Tensor(1, 1, 3);
        for (int i = 0; i < 3; i++)
        {
            delta[i, i] = 1;
        }

        var t = Tensor.TensorProduct(Tensor.TensorProduct(delta, delta), delta);
        Rational full = t.Contract(0, 0).Contract(0, 0).Contract(0, 0).Scalar;     // 27

        // the ellipse perimeter as an exact expression 4a E(e): a = 2, b = 1 gives 9.68844822...
        var ellipse = new Ellipse2D(C(2), C(1), C(0), C(0));
        double perimeter = ellipse.Perimeter().Evaluate(NoVars).ToDouble();
        #endregion

        Assert.Equal(6, t.Rank);
        Assert.Equal(new Rational(27), full);
        Assert.Equal(ellipse.PerimeterValue().ToDouble(), perimeter, 12);
        Assert.Equal(9.688448220547675, perimeter, 12);
    }
}
