using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Geometry.Tests;

public class GeometryTests
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

    private static Expression C(int n) => Expression.Constant(new Rational(n));
    private static Expression Q(int n, int d) => Expression.Constant(new Rational(n, d));
    private static Rational Val(Expression e) => e.Evaluate(EvaluationContext.Empty);
    private static Rational Pi => RationalMath.Pi();
    private static void Close(Rational expected, Rational actual, string? what = null)
        => Assert.True(Rational.Abs(expected - actual) < Tol, $"{what}: expected {expected.ToDouble()}, got {actual.ToDouble()}");
    private static void Close(Rational expected, Expression actual) => Close(expected, Val(actual));
    private static Vector3D V(int x, int y, int z) => new(new Rational(x), new Rational(y), new Rational(z));

    // ---- solids ---------------------------------------------------------------------------------------------

    [Fact]
    public void Solids_PolyhedraAreExact()
    {
        var cube = Solids.Cube(C(2));
        Assert.Equal((new Rational(8), new Rational(24)), cube.Evaluate());
        Assert.Equal((new Rational(6), new Rational(22)), Solids.Cuboid(C(1), C(2), C(3)).Evaluate());
        Assert.Equal(new Rational(6), Val(Solids.CuboidDiagonal(C(2), C(4), C(4))));
        Assert.Equal((new Rational(30), new Rational(62)), Solids.RightPrism(C(6), C(10), C(5)).Evaluate());
        // square pyramid with edge 6, height 4: slant height sqrt(16 + 9) = 5
        var p = Solids.SquarePyramid(C(6), C(4)).Evaluate();
        Assert.Equal(new Rational(48), p.Volume);
        Assert.Equal(new Rational(96), p.SurfaceArea);
        // the general regular pyramid with 4 sides agrees to the working accuracy
        var r = Solids.RegularPyramid(4, C(6), C(4)).Evaluate();
        Close(new Rational(48), r.Volume, "regular pyramid volume");
        Close(new Rational(96), r.SurfaceArea, "regular pyramid surface");
        // frustum with G1 = 16, G2 = 4, h = 3: V = 3/3 (16 + 8 + 4) = 28
        Assert.Equal(new Rational(28), Val(Solids.PyramidFrustum(C(16), C(4), C(3), C(0)).Volume));
    }

    [Fact]
    public void Solids_RoundSolids()
    {
        var cyl = Solids.Cylinder(C(1), C(2)).Evaluate();
        Close(2 * Pi, cyl.Volume);
        Close(6 * Pi, cyl.SurfaceArea);
        var cone = Solids.Cone(C(3), C(4)).Evaluate();     // slant height 5
        Close(12 * Pi, cone.Volume);
        Close(24 * Pi, cone.SurfaceArea);
        var sphere = Solids.Sphere(C(3)).Evaluate();
        Close(36 * Pi, sphere.Volume);
        Close(36 * Pi, sphere.SurfaceArea);
        // a frustum with r2 = 0 is a cone
        var f = Solids.ConeFrustum(C(3), C(0), C(4)).Evaluate();
        Close(cone.Volume, f.Volume);
        Close(cone.SurfaceArea, f.SurfaceArea);
        // frustum r1 = 2, r2 = 1, h = 3: V = pi*3/3*(4+2+1) = 7 pi
        Close(7 * Pi, Solids.ConeFrustum(C(2), C(1), C(3)).Volume);
        var torus = Solids.Torus(C(3), C(1)).Evaluate();
        Close(6 * Pi * Pi, torus.Volume);
        Close(12 * Pi * Pi, torus.SurfaceArea);
    }

    [Fact]
    public void Solids_SphericalParts()
    {
        // hemisphere of radius 5 as a cap of height 5: V = 250 pi / 3, S = 3 pi r^2 = 75 pi
        var cap = Solids.SphericalCap(C(5), C(5)).Evaluate();
        Close(250 * Pi / 3, cap.Volume);
        Close(75 * Pi, cap.SurfaceArea);
        // sector with h = r is a hemisphere: V = 2/3 pi r^3
        Close(2 * Pi * 125 / 3, Solids.SphericalSector(C(5), C(5)).Volume);
        // segment through the whole sphere (r1 = r2 = 0, h = 2R): V = pi*2R/6 * 4R^2 = 4/3 pi R^3
        Close(4 * Pi / 3, Solids.SphericalSegment(C(1), C(0), C(0), C(2)).Volume);
    }

    // ---- spherical trigonometry ---------------------------------------------------------------------------------

    [Fact]
    public void SphericalTrigonometry_Octant()
    {
        var halfPi = Expression.Pi / C(2);
        Close(Pi / 2, SphericalTrigonometry.AngleFromSides(halfPi, halfPi, halfPi));
        Close(Pi / 2, SphericalTrigonometry.SideFromTwoSidesAndAngle(halfPi, halfPi, halfPi));
        Close(Pi / 2, SphericalTrigonometry.SideFromAngles(halfPi, halfPi, halfPi));
        Close(Pi / 2, SphericalTrigonometry.AngleFromTwoAnglesAndSide(halfPi, halfPi, halfPi));
        Close(Pi / 2, SphericalTrigonometry.SphericalExcess(halfPi, halfPi, halfPi));
        Close(Pi / 2 * 4, SphericalTrigonometry.Area(C(2), halfPi, halfPi, halfPi));   // 1/8 of 4 pi R^2 with R = 2
        Close(Pi / 2, SphericalTrigonometry.RightHypotenuse(halfPi, halfPi));
    }

    [Fact]
    public void SphericalTrigonometry_GreatCircle_AndLawOfSines()
    {
        Close(Pi, SphericalTrigonometry.GreatCircleDistance(C(2), C(0), C(0), C(0), Expression.Pi / C(2)));   // R * pi/2 with R = 2
        // pole to equator: a quarter meridian
        Close(Pi / 2, SphericalTrigonometry.GreatCircleDistance(C(1), Expression.Pi / C(2), C(0), C(0), C(0)));
        // a right-angled triangle with a = b = pi/2: sin B = sin A sin b / sin a = 1 -> B = pi/2
        var halfPi = Expression.Pi / C(2);
        Close(Pi / 2, SphericalTrigonometry.AngleFromLawOfSines(halfPi, halfPi, halfPi));
        // equilateral triangle with sides pi / 3: angle from the cosine law: cos A = (cos a - cos^2 a)/sin^2 a
        var a = Expression.Pi / C(3);
        var angle = SphericalTrigonometry.AngleFromSides(a, a, a);
        var cosA = (Math.Cos(Math.PI / 3) - Math.Pow(Math.Cos(Math.PI / 3), 2)) / Math.Pow(Math.Sin(Math.PI / 3), 2);
        Assert.True(Math.Abs(Math.Cos(Val(angle).ToDouble()) - cosA) < 1e-12);
    }

    // ---- quadrics ---------------------------------------------------------------------------------------------

    [Fact]
    public void Quadrics_Classification()
    {
        var r = (int n) => new Rational(n);
        Assert.Equal(QuadricType.Ellipsoid, QuadricSurface.Ellipsoid(r(1), r(2), r(3)).Type);
        Assert.Equal(QuadricType.Sphere, QuadricSurface.Central(r(1), r(1), r(1), r(-4)).Type);
        Assert.Equal(QuadricType.HyperboloidOneSheet, QuadricSurface.Central(r(1), r(1), r(-1), r(-1)).Type);
        Assert.Equal(QuadricType.HyperboloidTwoSheets, QuadricSurface.Central(r(1), r(-1), r(-1), r(-1)).Type);
        Assert.Equal(QuadricType.EllipticCone, QuadricSurface.Central(r(1), r(1), r(-1), r(0)).Type);
        Assert.Equal(QuadricType.EllipticCylinder, QuadricSurface.Central(r(1), r(4), r(0), r(-1)).Type);
        Assert.Equal(QuadricType.HyperbolicCylinder, QuadricSurface.Central(r(1), r(-4), r(0), r(-1)).Type);
        Assert.Equal(QuadricType.Empty, QuadricSurface.Central(r(1), r(1), r(1), r(1)).Type);
        Assert.Equal(QuadricType.EllipticParaboloid, QuadricSurface.Paraboloid(r(1), r(2)).Type);
        Assert.Equal(QuadricType.HyperbolicParaboloid, QuadricSurface.Paraboloid(r(1), r(-2)).Type);
        Assert.Equal(QuadricType.ParabolicCylinder, QuadricSurface.Paraboloid(r(1), r(0)).Type);
    }

    [Fact]
    public void Quadrics_PointsAndVolume()
    {
        var e = QuadricSurface.Ellipsoid(new Rational(1), new Rational(2), new Rational(3));
        Assert.True(e.Contains(new Rational(1), Rational.Zero, Rational.Zero));
        Assert.True(e.Contains(Rational.Zero, new Rational(2), Rational.Zero));
        Assert.False(e.Contains(Rational.One, Rational.One, Rational.One));
        Close(8 * Pi, e.EllipsoidVolume());
        var p = QuadricSurface.Paraboloid(new Rational(1), new Rational(1));
        Assert.True(p.Contains(new Rational(2), new Rational(1), new Rational(5)));
        Assert.Throws<InvalidOperationException>(() => p.EllipsoidVolume());
    }

    // ---- coordinate transformations ----------------------------------------------------------------------------

    [Fact]
    public void Coordinates_PolarCylindricalSpherical()
    {
        var (r, theta) = CoordinateTransform3D.ToPolar(C(1), C(1));
        Close(RationalMath.Sqrt(new Rational(2)), r);
        Close(Pi / 4, theta);
        var (x, y) = CoordinateTransform3D.FromPolar(r, theta);
        Close(Rational.One, x);
        Close(Rational.One, y);

        var v = V(1, 2, 2);
        var (rho, th, phi) = CoordinateTransform3D.ToSpherical(v);
        Assert.Equal(new Rational(3), Val(rho));
        var back = CoordinateTransform3D.FromSpherical(rho, th, phi);
        Close(Rational.One, back.X);
        Close(new Rational(2), back.Y);
        Close(new Rational(2), back.Z);

        var (cr, ct, cz) = CoordinateTransform3D.ToCylindrical(v);
        var cart = CoordinateTransform3D.FromCylindrical(cr, ct, cz);
        Close(Rational.One, cart.X);
        Close(new Rational(2), cart.Y);
    }

    [Fact]
    public void Coordinates_RotationTranslationScaling()
    {
        var rotZ = CoordinateTransform3D.RotationZ(Expression.Pi / C(2));
        var w = rotZ(V(1, 0, 0));
        Close(Rational.Zero, w.X);
        Close(Rational.One, w.Y);
        var axis = CoordinateTransform3D.RotationAboutAxis(V(0, 0, 2), Expression.Pi / C(2));
        var w2 = axis(V(0, 1, 0));
        Close(new Rational(-1), w2.X);
        Close(Rational.Zero, w2.Y);
        var move = CoordinateTransform3D.Compose(CoordinateTransform3D.Scaling(C(2), C(3), C(4)), CoordinateTransform3D.Translation(V(1, 1, 1)));
        var m = move(V(1, 1, 1));
        Assert.Equal(new Rational[] { 3, 4, 5 }, new[] { Val(m.X), Val(m.Y), Val(m.Z) });
        var refl = CoordinateTransform3D.Reflection(V(0, 0, 3))(V(1, 2, 3));
        Assert.Equal(new Rational(-3), Val(refl.Z));
    }

    // ---- vectors, lines, planes -------------------------------------------------------------------------------------

    [Fact]
    public void Vector3D_ExactPredicates()
    {
        Assert.True(V(1, 0, 0).IsParallelTo(V(2, 0, 0)));
        Assert.True(V(1, 2, 3).IsParallelTo(V(-3, -6, -9)));
        Assert.False(V(1, 2, 3).IsParallelTo(V(3, 2, 1)));
        Assert.True(V(1, 2, 3).IsPerpendicularTo(V(3, 0, -1)));
        var x = Expression.Variable("x");
        var sym = new Vector3D(x, x + x, C(0));
        Assert.True(sym.IsParallelTo(V(1, 2, 0)));          // x * 2 - 2x * 1 = 0 for every x
        Assert.True(sym.IsPerpendicularTo(V(2, -1, 5)));
    }

    [Fact]
    public void LinesAndPlanes_ExactConstructions()
    {
        var plane = new Plane3D(V(0, 0, 0), V(0, 3, 4));
        Assert.Equal(new Rational(8), Val(plane.DistanceTo(V(0, 0, 10))));
        var line = new Line3D(V(0, 0, 0), V(0, 0, 2));
        Assert.Equal(new Rational(5), Val(line.DistanceTo(V(3, 4, 7))));
        Assert.True(line.Contains(V(0, 0, 9)));
        Assert.False(line.Contains(V(1, 0, 9)));
        var foot = line.ClosestPointTo(V(3, 4, 7));
        Assert.Equal(new Rational(7), Val(foot.Z));
        Assert.Equal(new Rational(0), Val(foot.X));

        var p1 = new Plane3D(V(3, 0, 0), V(1, 1, 1));
        var p2 = new Plane3D(V(0, 0, 0), V(1, -1, 0));
        var inter = p1.IntersectPlane(p2);
        Assert.NotNull(inter);
        foreach (var t in new[] { 0, 1, -3 })
        {
            var pt = inter!.GetPoint(C(t));
            Assert.True(p1.Contains(pt));
            Assert.True(p2.Contains(pt));
        }
        Assert.Null(new Plane3D(V(0, 0, 0), V(0, 0, 1)).IntersectPlane(new Plane3D(V(0, 0, 1), V(0, 0, 5))));

        var hit = new Plane3D(V(0, 0, 1), V(0, 0, 1)).IntersectLine(new Line3D(V(0, 0, 0), V(1, 1, 1)));
        Assert.Equal(new Rational(1), Val(hit!.X));
        var mirror = new Plane3D(V(0, 0, 0), V(0, 0, 1)).ReflectPoint(V(1, 2, 3));
        Assert.Equal(new Rational(-3), Val(mirror.Z));
        var proj = new Plane3D(V(0, 0, 0), V(0, 0, 5)).ProjectPoint(V(1, 2, 3));
        Assert.Equal(new Rational(0), Val(proj.Z));

        var skewDist = new Line3D(V(0, 0, 0), V(1, 0, 0)).DistanceTo(new Line3D(V(0, 0, 3), V(0, 1, 0)));
        Assert.Equal(new Rational(3), Val(skewDist));
        var parDist = new Line3D(V(0, 0, 0), V(1, 0, 0)).DistanceTo(new Line3D(V(0, 3, 4), V(2, 0, 0)));
        Assert.Equal(new Rational(5), Val(parDist));
    }

    // ---- conics -----------------------------------------------------------------------------------------------

    [Fact]
    public void Conics_ContainsIsDecided()
    {
        var circle = new Circle2D(new Rational(1));
        Assert.True(circle.Contains(C(0), C(0)));
        Assert.True(circle.Contains(C(1), C(0)));
        Assert.False(circle.Contains(C(100), C(100)));
        Assert.True(circle.IsOnCurve(Q(3, 5), Q(4, 5)));
        Assert.False(circle.IsOnCurve(C(0), C(0)));

        var ellipse = new Ellipse2D(new Rational(3), new Rational(2));
        Assert.True(ellipse.Contains(C(3), C(0)));
        Assert.False(ellipse.Contains(C(3), C(1)));
        Assert.True(ellipse.IsOnCurve(C(0), C(2)));

        var hyper = new Hyperbola2D(new Rational(1), new Rational(1));
        Assert.True(hyper.Contains(C(2), C(0)));
        Assert.False(hyper.Contains(C(0), C(0)));
        Assert.True(hyper.IsOnCurve(C(1), C(0)));

        var x = Expression.Variable("x");
        Assert.True(circle.Contains(x, C(0), EvaluationContext.Of(x.Is(new Rational(1, 2)))));
        Assert.Throws<InvalidOperationException>(() => circle.Contains(x, C(0)));
    }

    [Fact]
    public void Parabola_FocusDirectrixAndCurveAgree()
    {
        var par = new Parabola2D(C(2), C(0), C(0));          // x^2 = 2p y = 4y, focus (0, 1), directrix y = -1
        var (fx, fy) = par.Focus();
        Assert.Equal(new Rational(1), Val(fy));
        Assert.Equal(new Rational(-1), Val(par.DirectrixEquation()));
        foreach (var t in new[] { 0, 2, -4, 6 })
        {
            var (px, py) = par.GetPoint(C(t));
            Assert.True(par.IsOnCurve(px, py));
            var dFocus = Val(px) * Val(px) + (Val(py) - Val(fy)) * (Val(py) - Val(fy));
            var dDirectrix = (Val(py) + 1) * (Val(py) + 1);
            Assert.Equal(dDirectrix, dFocus);                    // equal distances to focus and directrix
        }
        Assert.True(par.Contains(C(0), C(1)));
        Assert.False(par.Contains(C(0), C(-1)));
        var fromVertex = Parabola2D.FromVertexForm(Q(1, 2), C(0), C(0));   // y = x^2 / 2  <=>  x^2 = 2 * 1 * y
        Assert.Equal(new Rational(1), Val(fromVertex.P));
        var sideways = new Parabola2D(C(2), C(0), C(0), isVertical: false);
        var (sx, sy) = sideways.GetPoint(C(2));
        Assert.True(sideways.IsOnCurve(sx, sy));
        Assert.Equal(new Rational(1), Val(sideways.Focus().x));
    }

    [Fact]
    public void Ellipse_WithLongerVerticalAxis()
    {
        var e = new Ellipse2D(new Rational(3), new Rational(5));    // b > a: major axis vertical
        Assert.False(e.IsMajorAxisHorizontal());
        Assert.Equal(new Rational(4), Val(e.LinearEccentricity()));
        Assert.Equal(new Rational(4, 5), Val(e.Eccentricity()));
        var (f1, f2) = e.Foci();
        Assert.Equal(new Rational(-4), Val(f1.y));
        Assert.Equal(new Rational(4), Val(f2.y));
        Assert.Equal(new Rational(0), Val(f1.x));
    }

    [Fact]
    public void ConicClassification_IncludingDegenerate()
    {
        var r = (int n) => new Rational(n);
        // x^2 + y^2 - 1 = 0
        Assert.Equal(ConicType.Circle, ConicSection.Classify(r(1), r(0), r(1), r(0), r(0), r(-1)));
        Assert.Equal(ConicType.Ellipse, ConicSection.Classify(r(1), r(0), r(4), r(0), r(0), r(-1)));
        Assert.Equal(ConicType.Hyperbola, ConicSection.Classify(r(1), r(0), r(-1), r(0), r(0), r(-1)));
        // y = x^2: x^2 - y = 0 -> A = 1, 2E = -1
        Assert.Equal(ConicType.Parabola, ConicSection.Classify(r(1), r(0), r(0), r(0), new Rational(-1, 2), r(0)));
        Assert.Equal(ConicType.Point, ConicSection.Classify(r(1), r(0), r(1), r(0), r(0), r(0)));          // x^2 + y^2 = 0
        Assert.Equal(ConicType.LinePair, ConicSection.Classify(r(1), r(0), r(-1), r(0), r(0), r(0)));      // x^2 = y^2
        Assert.Equal(ConicType.ParallelLines, ConicSection.Classify(r(1), r(0), r(0), r(0), r(0), r(-1))); // x^2 = 1
        Assert.Equal(ConicType.DoubleLine, ConicSection.Classify(r(1), r(0), r(0), r(0), r(0), r(0)));     // x^2 = 0
        Assert.Equal(ConicType.Empty, ConicSection.Classify(r(1), r(0), r(1), r(0), r(0), r(1)));         // x^2 + y^2 = -1
        Assert.Equal(ConicType.Empty, ConicSection.Classify(r(1), r(0), r(0), r(0), r(0), r(1)));         // x^2 = -1
    }

    // ---- exact pi ---------------------------------------------------------------------------------------------

    [Fact]
    public void Pi_IsExactSymbol()
    {
        var circle = new Circle(new Rational(2));
        Close(4 * Pi, circle.Area());
        var shapeCircle = new Shapes.Circle(Shapes.Point.Create2D(0, 0), C(3));
        Close(9 * Pi, shapeCircle.Area);
        Close(6 * Pi, shapeCircle.Perimeter);
        Close(Pi / 2, Trigonometry.DegreesToRadians(C(90)));
        Close(Rational.FromDouble(90), Trigonometry.RadiansToDegrees(Expression.Pi / C(2)));
    }

    // ---- tensors ---------------------------------------------------------------------------------------------

    [Fact]
    public void Tensor_ContractionAndProduct()
    {
        var t = new Tensor(1, 1, 2);
        t[0, 0] = new Rational(1);
        t[1, 1] = new Rational(3);
        t[0, 1] = new Rational(7);
        Assert.Equal(new Rational(4), t.Contract(0, 0).Components[0, 0, 0, 0]);

        var v = new Tensor(1, 0, 2);
        v[0] = new Rational(2);
        v[1] = new Rational(3);
        var w = new Tensor(0, 1, 2);
        w[0] = new Rational(5);
        w[1] = new Rational(7);
        var outer = Tensor.TensorProduct(v, w);       // T^a_b = v^a w_b
        Assert.Equal(1, outer.ContravariantRank);
        Assert.Equal(new Rational(10), outer[0, 0]);
        Assert.Equal(new Rational(14), outer[0, 1]);
        Assert.Equal(new Rational(21), outer[1, 1]);
        // v^a w_a = 2*5 + 3*7
        Assert.Equal(new Rational(31), outer.Contract(0, 0).Components[0, 0, 0, 0]);

        // rank-4 outer product: mixed ordering (upper indices first)
        var big = Tensor.TensorProduct(outer, outer);
        Assert.Equal(new Rational(10 * 21), big[0, 1, 0, 1]);    // T[a,c,b,d] = outer[a,b] * outer[c,d]
    }

    [Fact]
    public void MetricTensor_InverseAndIndexGymnastics()
    {
        var g = new MetricTensor(2);
        g[0, 0] = new Rational(2); g[0, 1] = new Rational(1);
        g[1, 0] = new Rational(1); g[1, 1] = new Rational(1);
        var inv = g.Inverse();
        Assert.Equal(new Rational(1), inv[0, 0]);
        Assert.Equal(new Rational(-1), inv[0, 1]);
        Assert.Equal(new Rational(-1), inv[1, 0]);
        Assert.Equal(new Rational(2), inv[1, 1]);
        Assert.Equal(new Rational(1), g.Determinant());

        var covector = new Tensor(0, 1, 2);
        covector[0] = new Rational(1);
        covector[1] = new Rational(2);
        var raised = TensorCalculus.RaiseIndex(covector, g, 0);        // g^{-1} * (1,2) = (-1, 3)
        Assert.Equal(new Rational(-1), raised[0]);
        Assert.Equal(new Rational(3), raised[1]);
        var lowered = TensorCalculus.LowerIndex(raised, g, 0);
        Assert.Equal(new Rational(1), lowered[0]);
        Assert.Equal(new Rational(2), lowered[1]);

        // rank 2: raise the second index of a covariant 2-tensor
        var m = new Tensor(0, 2, 2);
        m[0, 0] = 1; m[0, 1] = 2; m[1, 0] = 3; m[1, 1] = 4;
        var mixed = TensorCalculus.RaiseIndex(m, g, 1);               // T_a^b = g^{bc} T_ac  -> stored as [b, a]
        Assert.Equal(1, mixed.ContravariantRank);
        // T_0^0 = g^{00} T_00 + g^{01} T_01 = 1*1 + (-1)*2 = -1
        Assert.Equal(new Rational(-1), mixed[0, 0]);
        // T_1^0 = g^{00} T_10 + g^{01} T_11 = 3 - 4 = -1 ; layout [upper b, lower a]
        Assert.Equal(new Rational(-1), mixed[0, 1]);
        Assert.Throws<InvalidOperationException>(() =>
        {
            var s = new MetricTensor(2);
            s[0, 0] = 1; s[0, 1] = 2; s[1, 0] = 2; s[1, 1] = 4;
            s.Inverse();
        });
    }

    [Fact]
    public void PolarCoordinates_ChristoffelAndFlatCurvature()
    {
        // polar coordinates (r, theta) at r = 2: g = diag(1, r^2)
        var g = new MetricTensor(2);
        g[0, 0] = 1; g[1, 1] = 4;
        Rational Dg(int a, int b, int c) => a == 0 && b == 1 && c == 1 ? new Rational(4) : Rational.Zero;   // d_r g_theta_theta = 2r
        var gamma = new ChristoffelSymbols(2);
        gamma.ComputeFromMetric(g, Dg);
        Assert.Equal(new Rational(-2), gamma[0, 1, 1]);             // Gamma^r_{theta theta} = -r
        Assert.Equal(new Rational(1, 2), gamma[1, 0, 1]);           // Gamma^theta_{r theta} = 1/r
        Assert.Equal(new Rational(1, 2), gamma[1, 1, 0]);
        Assert.Equal(Rational.Zero, gamma[0, 0, 0]);

        // d_mu Gamma^rho_{nu sigma}: only d_r of Gamma^r_{tt} = -r (-> -1) and Gamma^t_{rt} = 1/r (-> -1/4)
        Rational dGamma(int mu, int rho, int nu, int sigma)
        {
            if (mu != 0)
            {
                return Rational.Zero;
            }

            if (rho == 0 && nu == 1 && sigma == 1)
            {
                return new Rational(-1);
            }

            if (rho == 1 && ((nu == 0 && sigma == 1) || (nu == 1 && sigma == 0)))
            {
                return new Rational(-1, 4);
            }

            return Rational.Zero;
        }
        var riemann = new RiemannTensor(2);
        riemann.ComputeFromChristoffel(gamma, dGamma);
        for (int a = 0; a < 2; a++)
        {
            for (int b = 0; b < 2; b++)
            {
                for (int c = 0; c < 2; c++)
                {
                    for (int d = 0; d < 2; d++)
                    {
                        Assert.Equal(Rational.Zero, riemann[a, b, c, d]);          // the plane is flat
                    }
                }
            }
        }

        Assert.Equal(Rational.Zero, riemann.RicciScalar(g));
        // without the derivative terms the curvature would wrongly be non-zero
        var wrong = new RiemannTensor(2);
        wrong.ComputeFromChristoffel(gamma);
        Assert.NotEqual(Rational.Zero, wrong[0, 1, 0, 1]);

        var einstein = EinsteinEquations.ComputeEinsteinTensor(riemann, g);
        Assert.Equal(Rational.Zero, einstein[0, 0]);
        Assert.Equal(new Rational(3), TensorCalculus.VectorNorm(Vec(3, 0), g));
        Assert.Equal(new Rational(2), TensorCalculus.VectorNorm(Vec(0, 1), g));
    }

    private static Tensor Vec(int a, int b)
    {
        var t = new Tensor(1, 0, 2);
        t[0] = new Rational(a);
        t[1] = new Rational(b);
        return t;
    }

    // ---- functional analysis (shares the exact square root) ------------------------------------------------------------

    [Fact]
    public void FunctionalAnalysis_NormsAreEvaluable()
    {
        ImmutableArray<Rational> v(params int[] c) => [.. c.Select(i => new Rational(i))];
        Assert.Equal(new Rational(5), new EuclideanNorm().Compute(v(3, 4)));
        Assert.Equal(new Rational(5), new PNorm(new Rational(2)).Compute(v(3, 4)));
        Assert.Equal(new Rational(3), new PNorm(new Rational(3)).Compute(v(0, 3)));
        Close(new Rational(2, 1), new PNorm(new Rational(3)).Compute(v(2, 0)));
        var h = new FiniteRealHilbertSpace(2);
        Assert.Equal(new Rational(5), h.Norm.Compute(v(3, 4)));
        Assert.True(h.VerifyCauchySchwarz(v(1, 2), v(3, 1)));
        Assert.True(h.VerifyParallelogramLaw(v(1, 2), v(3, 1)));
        Assert.Equal(Rational.Zero, h.Zero[1]);
        var onb = h.GramSchmidt([v(1, 1), v(1, 0)]);
        Assert.Equal(2, onb.Length);
        Close(Rational.One, h.InnerProduct.Compute(onb[0], onb[0]));
        Close(Rational.Zero, h.InnerProduct.Compute(onb[0], onb[1]));
        var op = new MatrixOperator([v(2, 1), v(1, 2)]);
        Close(new Rational(3), op.OperatorNorm);                       // spectral norm of [[2,1],[1,2]]
        Assert.Equal(new Rational(3), op.Determinant());
        var ev = op.ComputeEigenvalues();
        Assert.Equal(2, ev.Count);
        Assert.True(Math.Abs(ev.Min(c => c.Re).ToDouble() - 1.0) < 1e-9);
        var rot = new MatrixOperator([v(0, -1), v(1, 0)]);
        Assert.True(Math.Abs(Math.Abs(rot.ComputeEigenvalues()[1].Im.ToDouble()) - 1.0) < 1e-9);
        var integral = new IntegralOperator(Expression.Variable("x") * Expression.Variable("y"), Rational.Zero, Rational.One);
        // (T 1)(x) = integral_0^1 x y dy = x/2
        Assert.Equal(new Rational(1, 2), integral.Apply(C(1)).Evaluate(EvaluationContext.Of(("x", 1))));
    }
}
