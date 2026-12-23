using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Geometry.Tests;

public class ConicQuadricAnalysisTests
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));
    private static Rational R(int n, int d = 1) => new(n, d);
    private static Rational Val(Expression e) => e.Evaluate(EvaluationContext.Empty);
    private static void Close(Rational expected, Expression actual)
        => Assert.True(Rational.Abs(expected - Val(actual)) < Tol, $"expected {expected.ToDouble()}, got {Val(actual).ToDouble()}");
    private static Rational Sqrt(int n) => RationalMath.Sqrt(new Rational(n));
    private static Rational Distance(Rational x1, Rational y1, Rational x2, Rational y2)
        => RationalMath.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));

    // ---- general conics ------------------------------------------------------------------------------------

    // 5x^2 - 4xy + 8y^2 = 36 shifted to the centre (1,-2): substituting x -> x-1, y -> y+2 and expanding gives
    // 5x^2 - 4xy + 8y^2 - 18x + 36y + 9 = 0. The matrix [[5,-2],[-2,8]] has the eigenvalues 4 (eigenvector (2,1)) and 9
    // (eigenvector (-1,2)), so the normal form is 4X^2 + 9Y^2 = 36, i.e. X^2/9 + Y^2/4 = 1: a = 3, b = 2, c = sqrt(5).
    private static readonly GeneralConic RotatedEllipse = new(R(5), R(-4), R(8), R(-18), R(36), R(9));

    [Fact]
    public void RotatedEllipse_PrincipalAxesFociDirectrices()
    {
        var an = RotatedEllipse.Analyze();
        Assert.Equal(ConicType.Ellipse, an.Type);
        Assert.Equal((R(1), R(-2)), an.Center);
        Assert.True(an.IsExact);
        Assert.Equal([R(4), R(9)], an.Eigenvalues.Select(Val).ToArray());
        Assert.All(an.Eigenvalues, e => Assert.IsType<ConstantExpression>(e));
        Assert.Equal(R(3), Val(an.SemiMajorAxis!));
        Assert.Equal(R(2), Val(an.SemiMinorAxis!));
        Close(Sqrt(5), an.LinearEccentricity!);
        Close(Sqrt(5) / 3, an.Eccentricity!);
        // major axis along (2,1): u1 = ±(2,1)/sqrt 5
        var (dx, dy) = an.AxisDirections[0];
        Assert.Equal(R(0), dx - 2 * dy);
        // foci = centre ± sqrt5 · (2,1)/sqrt5 = (3,-1) and (-1,-3): exact rationals after simplification
        var foci = an.Foci.Select(f => (Val(f.X), Val(f.Y))).OrderBy(f => f.Item1).ToList();
        Assert.Equal([(R(-1), R(-3)), (R(3), R(-1))], foci);
        // the shifted points (3,0) and (3,-3) lie on the ellipse ((2,2) and (2,-1) satisfy 5x^2-4xy+8y^2 = 36);
        // the sum of the focal distances is 2a = 6
        foreach (var (px, py) in new[] { (R(3), R(0)), (R(3), R(-3)) })
        {
            Assert.True(RotatedEllipse.Contains(px, py));
            var sum = Distance(px, py, R(-1), R(-3)) + Distance(px, py, R(3), R(-1));
            Assert.True(Rational.Abs(sum - 6) < Tol);
        }
        // directrices u1·(x - x0) = ± a^2/c: (2(x-1) + (y+2))/sqrt5 = ±9/sqrt5, i.e. 2x + y = ±9
        Assert.Equal(2, an.Directrices.Length);
        Assert.Contains(an.Directrices, l => l.IsSameLineAs(new ImplicitLine2D(R(2), R(1), R(-9))));
        Assert.Contains(an.Directrices, l => l.IsSameLineAs(new ImplicitLine2D(R(2), R(1), R(9))));
        // normal form 4X^2 + 9Y^2 - 36
        var X = Expression.Variable("X"); var Y = Expression.Variable("Y");
        Assert.Equal(R(0), an.NormalForm.Evaluate(X.Is(3), Y.Is(0)));
        Assert.Equal(R(0), an.NormalForm.Evaluate(X.Is(0), Y.Is(2)));
        // standard form in the principal frame
        var std = Assert.IsType<Ellipse2D>(an.ToStandardForm());
        Assert.Equal(R(3), Val(std.SemiMajorAxis));
        // the back-transformation maps the vertex (X, Y) = (0, 2) onto the ellipse
        var (ox, oy) = an.ToOriginal(Expression.Constant(R(0)), Expression.Constant(R(2)));
        Assert.True(Rational.Abs(RotatedEllipse.Evaluate(Val(ox), Val(oy))) < Tol);
    }

    [Fact]
    public void RotatedEllipse_TangentIsPolarLine()
    {
        // gradient of 5x^2-4xy+8y^2 at (2,2) is (10x-4y, -4x+16y) = (12, 24): tangent x + 2y = 6, shifted by (1,-2): x + 2y = 3
        var t = RotatedEllipse.TangentAt(R(3), R(0));
        Assert.True(t.IsSameLineAs(new ImplicitLine2D(R(1), R(2), R(-3))));
        Assert.Throws<ArgumentException>(() => RotatedEllipse.TangentAt(R(0), R(0)));
    }

    [Fact]
    public void RectangularHyperbola_xyEqualsOne()
    {
        // xy = 1: eigenvalues ±1/2 with axes (1,1) and (-1,1); normal form X^2/2 - Y^2/2 = 1, a = b = sqrt2, c = 2, e = sqrt2,
        // foci ±(sqrt2, sqrt2), asymptotes x = 0 and y = 0, directrices x + y = ±sqrt2.
        var an = new GeneralConic(R(0), R(1), R(0), R(0), R(0), R(-1)).Analyze();
        Assert.Equal(ConicType.Hyperbola, an.Type);
        Close(Sqrt(2), an.SemiMajorAxis!);
        Close(Sqrt(2), an.SemiMinorAxis!);
        Assert.Equal(R(2), Val(an.LinearEccentricity!));
        Close(Sqrt(2), an.Eccentricity!);
        Assert.Contains(an.Foci, f => Rational.Abs(Val(f.X) - Sqrt(2)) < Tol && Rational.Abs(Val(f.Y) - Sqrt(2)) < Tol);
        Assert.Contains(an.Asymptotes, l => l.IsSameLineAs(new ImplicitLine2D(R(1), R(0), R(0))));
        Assert.Contains(an.Asymptotes, l => l.IsSameLineAs(new ImplicitLine2D(R(0), R(1), R(0))));
        var sqrt2 = Expression.Sqrt(Expression.Constant(R(2)));
        Assert.Contains(an.Directrices, l => l.IsSameLineAs(new ImplicitLine2D(Expression.Constant(R(1)), Expression.Constant(R(1)), -sqrt2)));
        Assert.IsType<Hyperbola2D>(an.ToStandardForm());
    }

    [Fact]
    public void RotatedParabola_VertexFocusDirectrix()
    {
        // x^2 - 2xy + y^2 - 8x - 8y = 0: with u = (x-y)/sqrt2, v = (x+y)/sqrt2 this is 2u^2 = 8 sqrt2 v, i.e. u^2 = 2p v with
        // p = 2 sqrt2; vertex (0,0), focus p/2 along (1,1)/sqrt2 = (1,1), directrix v = -sqrt2, i.e. x + y = -2.
        var conic = new GeneralConic(R(1), R(-2), R(1), R(-8), R(-8), R(0));
        Assert.Equal(ConicType.Parabola, conic.Classify());
        var an = conic.Analyze();
        Assert.Equal((R(0), R(0)), an.Vertex);
        Assert.Null(an.Center);
        Close(2 * Sqrt(2), an.Parameter!);
        Assert.Equal(R(1), Val(an.Eccentricity!));
        var f = Assert.Single(an.Foci);
        Assert.Equal((R(1), R(1)), (Val(f.X), Val(f.Y)));
        var d = Assert.Single(an.Directrices);
        Assert.True(d.IsSameLineAs(new ImplicitLine2D(R(1), R(1), R(2))));
        // (0, 8) lies on the parabola: distance to the focus sqrt(1 + 49) equals the distance |0 + 8 + 2|/sqrt2 to the directrix
        Assert.True(conic.Contains(R(0), R(8)));
        Assert.True(Rational.Abs(Distance(R(0), R(8), R(1), R(1)) - R(10) / Sqrt(2)) < Tol);
        Assert.IsType<Parabola2D>(an.ToStandardForm());
    }

    [Fact]
    public void ConicFromExpression_ReadsCoefficients()
    {
        var x = Expression.Variable("x"); var y = Expression.Variable("y");
        var c = GeneralConic.FromExpression((x - 1) * (x - 1) + 4 * (y + 2) * (y + 2) - 4, x, y);
        // (x-1)^2 + 4(y+2)^2 - 4 = x^2 + 4y^2 - 2x + 16y + 13
        Assert.Equal(new GeneralConic(R(1), R(0), R(4), R(-2), R(16), R(13)), c);
        Assert.Throws<ArgumentException>(() => GeneralConic.FromExpression(x * x * x + y, x, y));
    }

    [Fact]
    public void ConicClassification_AgreesWithDeterminantTest()
    {
        // ConicSection.Classify uses the determinant criteria (delta, Delta, A+C) of the matrix with halved coefficients;
        // GeneralConic.Classify uses ranks, Descartes' rule and the constant at the centre: both must agree on a grid.
        int[] v = [-2, 0, 1, 3];
        int count = 0;
        foreach (var a in v)
        {
            foreach (var b in v)
            {
                foreach (var c in v)
                {
                    foreach (var d in v)
                    {
                        foreach (var e in v)
                        {
                            foreach (var f in v)
                            {
                                if (a == 0 && b == 0 && c == 0)
                                {
                                    continue;
                                }

                                var expected = ConicSection.Classify(R(a), R(b, 2), R(c), R(d, 2), R(e, 2), R(f));
                                Assert.Equal(expected, new GeneralConic(R(a), R(b), R(c), R(d), R(e), R(f)).Classify());
                                count++;
                            }
                        }
                    }
                }
            }
        }

        Assert.True(count > 3000);
    }

    [Fact]
    public void ConicWithoutQuadraticTerms_Throws()
        => Assert.Throws<ArgumentException>(() => new GeneralConic(R(0), R(0), R(0), R(1), R(1), R(0)).Classify());

    // ---- standard conics: tangents, directrices, asymptotes ------------------------------------------------

    [Fact]
    public void StandardEllipse_TangentAndDirectrices()
    {
        // x^2/25 + y^2/9 = 1: c = 4, directrices x = ±25/4; tangent at (3, 12/5): 3x/25 + (12/5) y / 9 = 1
        var e = new Ellipse2D(R(5), R(3));
        var t = e.TangentAt(Expression.Constant(R(3)), Expression.Constant(R(12, 5)));
        Assert.True(t.IsSameLineAs(new ImplicitLine2D(R(3, 25), R(4, 15), R(-1))));
        var ds = e.Directrices();
        Assert.Contains(ds, l => l.IsSameLineAs(new ImplicitLine2D(R(1), R(0), R(-25, 4))));
        Assert.Contains(ds, l => l.IsSameLineAs(new ImplicitLine2D(R(1), R(0), R(25, 4))));
        Assert.Empty(new Ellipse2D(R(2), R(2)).Directrices());
        Assert.Throws<ArgumentException>(() => e.TangentAt(Expression.Constant(R(0)), Expression.Constant(R(0))));
    }

    [Fact]
    public void StandardHyperbola_AsymptotesDirectricesTangent()
    {
        // x^2/9 - y^2/16 = 1: c = 5, asymptotes 4x ∓ 3y = 0, directrices x = ±9/5; (5, 16/3) is on it (25/9 - 16/9 = 1),
        // tangent 5x/9 - (16/3) y/16 = 1
        var h = new Hyperbola2D(R(3), R(4));
        Assert.Contains(h.Asymptotes(), l => l.IsSameLineAs(new ImplicitLine2D(R(4), R(-3), R(0))));
        Assert.Contains(h.Asymptotes(), l => l.IsSameLineAs(new ImplicitLine2D(R(4), R(3), R(0))));
        Assert.Contains(h.Directrices(), l => l.IsSameLineAs(new ImplicitLine2D(R(5), R(0), R(-9))));
        var t = h.TangentAt(Expression.Constant(R(5)), Expression.Constant(R(16, 3)));
        Assert.True(t.IsSameLineAs(new ImplicitLine2D(R(5, 9), R(-1, 3), R(-1))));
    }

    [Fact]
    public void StandardParabola_TangentDirectrixEccentricity()
    {
        // x^2 = 4y (p = 2): directrix y = -1; tangent at (2, 1): 2(x - 2) = 2(y - 1)
        var p = new Parabola2D(Expression.Constant(R(2)), Expression.Constant(R(0)), Expression.Constant(R(0)));
        Assert.True(p.Directrix().IsSameLineAs(new ImplicitLine2D(R(0), R(1), R(1))));
        Assert.Equal(R(1), Val(p.Eccentricity()));
        var t = p.TangentAt(Expression.Constant(R(2)), Expression.Constant(R(1)));
        Assert.True(t.IsSameLineAs(new ImplicitLine2D(R(1), R(-1), R(-1))));
    }

    // ---- general quadrics ----------------------------------------------------------------------------------

    // (x-m)^T A (x-m) - 3 = 0 with A = [[2,1,0],[1,2,0],[0,0,3]] and m = (1,-1,2): A m = (1,-1,6), m^T A m = 14, so the
    // coefficients are 2x^2 + 2y^2 + 3z^2 + 2xy - 2x + 2y - 12z + 11. Eigenvalues 1 (axis (1,-1,0)) and 3 (twice);
    // normal form X^2 + 3Y^2 + 3Z^2 = 3: semi-axes sqrt3, 1, 1.
    private static readonly GeneralQuadric Spheroid = new(R(2), R(2), R(3), R(2), R(0), R(0), R(-2), R(2), R(-12), R(11));

    [Fact]
    public void ShiftedRotatedSpheroid_CentreAxesInvariants()
    {
        var an = Spheroid.Analyze();
        Assert.Equal(QuadricType.Ellipsoid, an.Type);
        Assert.Equal([R(1), R(-1), R(2)], an.Center!.Value.ToArray());
        Assert.Equal(R(-3), an.ConstantTerm);
        // invariants: I1 = 7, I2 = 3 + 6 + 6 = 15, I3 = 1·3·3 = 9, I4 = I3·k = -27
        Assert.Equal((R(7), R(15), R(9), R(-27)), (an.I1, an.I2, an.I3, an.I4));
        Assert.Equal([R(1), R(3), R(3)], an.Eigenvalues.Select(Val).ToArray());
        Close(Sqrt(3), an.SemiAxes[0]);
        Assert.Equal(R(1), Val(an.SemiAxes[1]));
        Assert.Equal(R(1), Val(an.SemiAxes[2]));
        // first axis parallel to (1,-1,0); axes pairwise orthogonal
        var d = an.AxisDirections;
        Assert.Equal(R(0), d[0][0] + d[0][1]);
        Assert.Equal(R(0), d[0][2]);
        for (int i = 0; i < 3; i++)
        {
            for (int j = i + 1; j < 3; j++)
            {
                Assert.Equal(R(0), d[i][0] * d[j][0] + d[i][1] * d[j][1] + d[i][2] * d[j][2]);
            }
        }
        // the rotation is proper (determinant +1)
        var rot = an.Rotation();
        var det = Val(rot[0, 0] * (rot[1, 1] * rot[2, 2] - rot[1, 2] * rot[2, 1]) - rot[0, 1] * (rot[1, 0] * rot[2, 2] - rot[1, 2] * rot[2, 0])
                      + rot[0, 2] * (rot[1, 0] * rot[2, 1] - rot[1, 1] * rot[2, 0]));
        Assert.True(Rational.Abs(det - 1) < Tol);
        // the end of the second semi-axis (X, Y, Z) = (0, 1, 0) maps onto the surface
        var (x, y, z) = an.ToOriginal(Expression.Constant(R(0)), Expression.Constant(R(1)), Expression.Constant(R(0)));
        Assert.True(Rational.Abs(Spheroid.Evaluate(Val(x), Val(y), Val(z))) < Tol);
        Assert.Equal(new QuadricSurface(R(1), R(3), R(3), R(-3)), an.ToPrincipalAxisForm());
    }

    [Fact]
    public void SaddleZEqualsXY_IsHyperbolicParaboloid()
    {
        // z = xy = ((x+y)^2 - (x-y)^2)/4: normal form X^2/2 - Y^2/2 = Z, vertex at the origin, p = 1/2
        var an = new GeneralQuadric(R(0), R(0), R(0), R(1), R(0), R(0), R(0), R(0), R(-1), R(0)).Analyze();
        Assert.Equal(QuadricType.HyperbolicParaboloid, an.Type);
        Assert.Equal([R(0), R(0), R(0)], an.Vertex!.Value.ToArray());
        Assert.Equal(R(1, 2), Val(an.Parameter!));
        Assert.Equal([R(0), R(0), R(1)], an.Axes[2].Select(Val).ToArray()); // opens towards +z
        Assert.Equal(QuadricSurface.Paraboloid(R(1, 2), R(-1, 2)), an.ToPrincipalAxisForm());
    }

    [Fact]
    public void TranslatedParaboloid_VertexIsExact()
    {
        // z = x^2 + y^2 - 2x + 4y = (x-1)^2 + (y+2)^2 - 5: vertex (1, -2, -5), normal form X^2 + Y^2 = Z
        var q = new GeneralQuadric(R(1), R(1), R(0), R(0), R(0), R(0), R(-2), R(4), R(-1), R(0));
        var an = q.Analyze();
        Assert.Equal(QuadricType.EllipticParaboloid, an.Type);
        Assert.Equal([R(1), R(-2), R(-5)], an.Vertex!.Value.ToArray());
        Assert.Equal(QuadricSurface.Paraboloid(R(1), R(1)), an.ToPrincipalAxisForm());
        // tangent plane at the vertex is horizontal: z = -5
        var tp = q.TangentPlane(R(1), R(-2), R(-5));
        Assert.Equal((R(0), R(0)), (tp.A, tp.B));
        Assert.True(tp.Contains(R(7), R(3), R(-5)));
    }

    [Theory]
    [InlineData(1, 1, 1, 0, 0, 0, 0, 0, 0, -1, QuadricType.Sphere)]
    [InlineData(1, 1, -1, 0, 0, 0, 0, 0, 0, -1, QuadricType.HyperboloidOneSheet)]
    [InlineData(1, -1, -1, 0, 0, 0, 0, 0, 0, -1, QuadricType.HyperboloidTwoSheets)]
    [InlineData(-1, -1, 1, 0, 0, 0, 0, 0, 0, 0, QuadricType.EllipticCone)]
    [InlineData(1, 1, 1, 0, 0, 0, 0, 0, 0, 0, QuadricType.Point)]
    [InlineData(1, 1, 1, 0, 0, 0, 0, 0, 0, 1, QuadricType.Empty)]
    [InlineData(1, 4, 0, 0, 0, 0, 0, 0, 0, -1, QuadricType.EllipticCylinder)]
    [InlineData(1, -4, 0, 0, 0, 0, 0, 0, 0, -1, QuadricType.HyperbolicCylinder)]
    [InlineData(1, 1, 0, 0, 0, 0, 0, 0, 0, 0, QuadricType.Line)]
    [InlineData(1, -1, 0, 0, 0, 0, 0, 0, 0, 0, QuadricType.IntersectingPlanes)]
    [InlineData(1, 0, 0, 0, 0, 0, 0, 0, 0, -1, QuadricType.ParallelPlanes)]
    [InlineData(1, 1, 1, 2, 2, 2, 0, 0, 0, 0, QuadricType.CoincidentPlanes)] // (x + y + z)^2 = 0
    [InlineData(1, 1, 0, 2, 0, 0, 0, 0, -1, 0, QuadricType.ParabolicCylinder)] // (x + y)^2 = z
    public void Classification_OfStandardCases(int xx, int yy, int zz, int xy, int xz, int yz, int x, int y, int z, int c, QuadricType expected)
    {
        var q = new GeneralQuadric(R(xx), R(yy), R(zz), R(xy), R(xz), R(yz), R(x), R(y), R(z), R(c));
        Assert.Equal(expected, q.Classify());
        Assert.Equal(expected, q.Analyze().Type);
    }

    // A rational rotation: R = (1/3)[[2,-1,2],[2,2,-1],[-1,2,2]] satisfies R R^T = I and det R = 1.
    private static readonly Rational[,] Rot =
    {
        { R(2, 3), R(-1, 3), R(2, 3) },
        { R(2, 3), R(2, 3), R(-1, 3) },
        { R(-1, 3), R(2, 3), R(2, 3) },
    };

    /// <summary>The quadric Q(R^T (x - t)) for Q given by (A, b, c): A' = R A R^T, b' = R b - A' t, c' = t^T A' t - 2 (R b)·t + c.</summary>
    private static GeneralQuadric Move(Rational[,] a, Rational[] b, Rational c, Rational[] t)
    {
        var ap = new Rational[3, 3];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                var s = Rational.Zero;
                for (int k = 0; k < 3; k++)
                {
                    for (int l = 0; l < 3; l++)
                    {
                        s += Rot[i, k] * a[k, l] * Rot[j, l];
                    }
                }

                ap[i, j] = s;
            }
        }

        var rb = new Rational[3];
        var apt = new Rational[3];
        for (int i = 0; i < 3; i++)
        {
            rb[i] = Rational.Zero; apt[i] = Rational.Zero;
            for (int k = 0; k < 3; k++) { rb[i] += Rot[i, k] * b[k]; apt[i] += ap[i, k] * t[k]; }
        }
        var bp = rb.Select((v, i) => v - apt[i]).ToArray();
        var cp = c;
        for (int i = 0; i < 3; i++)
        {
            cp += t[i] * apt[i] - 2 * rb[i] * t[i];
        }

        return new GeneralQuadric(ap[0, 0], ap[1, 1], ap[2, 2], 2 * ap[0, 1], 2 * ap[0, 2], 2 * ap[1, 2], 2 * bp[0], 2 * bp[1], 2 * bp[2], cp);
    }

    [Fact]
    public void Classification_IsInvariantUnderRotationAndTranslation()
    {
        // principal forms diag(l1, l2, l3) with linear part (0, 0, beta) and constant c, all sign patterns
        int[] lambdas = [-2, 0, 1, 3];
        Rational[] t = [R(1, 2), R(-3), R(5)];
        foreach (var l1 in lambdas)
        {
            foreach (var l2 in lambdas)
            {
                foreach (var l3 in lambdas)
                {
                    foreach (var beta in new[] { 0, 1 })
                    {
                        foreach (var c in new[] { -1, 0, 2 })
                        {
                            if (l1 == 0 && l2 == 0 && l3 == 0)
                            {
                                continue;
                            }

                            var a = new Rational[,] { { R(l1), R(0), R(0) }, { R(0), R(l2), R(0) }, { R(0), R(0), R(l3) } };
                            Rational[] b = [R(0), R(0), R(beta)];
                            var original = new GeneralQuadric(R(l1), R(l2), R(l3), R(0), R(0), R(0), R(0), R(0), R(2 * beta), R(c));
                            var moved = Move(a, b, R(c), t);
                            Assert.Equal(original.Classify(), moved.Classify());
                            Assert.Equal(original.Invariants(), moved.Invariants());
                            if (beta == 0)
                            {
                                // central forms agree with the sign rules of QuadricSurface
                                Assert.Equal(QuadricSurface.Central(R(l1), R(l2), R(l3), R(c)).Type, original.Classify());
                            }
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void MovedHyperboloid_RecoversCentreAndNormalForm()
    {
        // x^2 + 4y^2 - 9z^2 = 36 rotated by R and moved by t: centre t, eigenvalues 1, 4, -9, k = -36 (semi-axes 6, 3, 2)
        Rational[] t = [R(1, 2), R(-3), R(5)];
        var q = Move(new Rational[,] { { R(1), R(0), R(0) }, { R(0), R(4), R(0) }, { R(0), R(0), R(-9) } }, [R(0), R(0), R(0)], R(-36), t);
        var an = q.Analyze();
        Assert.Equal(QuadricType.HyperboloidOneSheet, an.Type);
        Assert.Equal(t, an.Center!.Value.ToArray());
        Assert.Equal(R(-36), an.ConstantTerm);
        Assert.Equal([R(6), R(3), R(2)], an.SemiAxes.Select(Val).ToArray());
        // the first axis is the rotated x-axis: R e1 = (2, 2, -1)/3
        var d0 = an.AxisDirections[0];
        Assert.Equal(R(0), d0[0] - d0[1]);
        Assert.Equal(R(0), d0[0] + 2 * d0[2]);
    }

    [Fact]
    public void QuadricFromExpression_AndTangentPlane()
    {
        var x = Expression.Variable("x"); var y = Expression.Variable("y"); var z = Expression.Variable("z");
        var q = GeneralQuadric.FromExpression(x * x + y * y + z * z - 9, x, y, z);
        Assert.Equal(QuadricType.Sphere, q.Classify());
        // tangent plane of the sphere at (1, 2, 2): x + 2y + 2z = 9
        var tp = q.TangentPlane(R(1), R(2), R(2));
        Assert.Equal(R(0), tp.D / tp.A + 9);
        Assert.Equal((R(2), R(2)), (tp.B / tp.A, tp.C / tp.A));
        // the apex of a cone has no tangent plane
        var cone = new GeneralQuadric(R(1), R(1), R(-1), R(0), R(0), R(0), R(0), R(0), R(0), R(0));
        Assert.Throws<ArgumentException>(() => cone.TangentPlane(R(0), R(0), R(0)));
    }

    // ---- irrational eigenvalues: exact in Q(sqrt d) and Q(theta) ---------------------------------------------
    // Values are checked at 60 digits against independently derived closed forms; an approximation to the default 30 digits
    // would fail the 1e-50 tolerance, so these assertions also prove exactness.

    private static readonly EvaluationContext Hi = EvaluationContext.Empty.WithDigits(60);
    private static readonly Rational HiTol = new(1, BigInteger.Pow(10, 50));
    private static Rational Hv(Expression e) => e.Evaluate(Hi);
    private static Rational HSqrt(Rational n) => RationalMath.Sqrt(n, 60);
    private static void HiClose(Rational expected, Expression actual)
        => Assert.True(Rational.Abs(expected - Hv(actual)) < HiTol, $"expected {expected.ToDouble()}, got {Hv(actual).ToDouble()}");
    private static Rational HDist(Rational x1, Rational y1, Rational x2, Rational y2)
        => RationalMath.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2), 60);

    [Fact]
    public void IrrationalEigenvalues_ConicIsExactInQSqrt5()
    {
        // 2x^2 + 2xy + y^2 = 1: A = [[2,1],[1,1]], det(λI - A) = λ^2 - 3λ + 1, λ = (3 ∓ sqrt5)/2. With k = -1 the semi-axes are
        // a^2 = 1/λ1 = 2/(3 - sqrt5) = (3 + sqrt5)/2 = φ^2 and b^2 = 1/λ2 = (3 - sqrt5)/2 = 1/φ^2, φ = (1 + sqrt5)/2,
        // so a = φ, b = 1/φ = (sqrt5 - 1)/2, c^2 = a^2 - b^2 = sqrt5, c = 5^(1/4), ε = c/a.
        var conic = new GeneralConic(R(2), R(2), R(1), R(0), R(0), R(-1));
        var an = conic.Analyze();
        Assert.Equal(ConicType.Ellipse, an.Type);
        Assert.True(an.IsExact);
        Assert.False(an.HasRationalEigenvalues);
        var s5 = HSqrt(5);
        var phi = (1 + s5) / 2;
        HiClose((3 - s5) / 2, an.Eigenvalues[0]);
        HiClose((3 + s5) / 2, an.Eigenvalues[1]);
        HiClose(phi, an.SemiMajorAxis!);
        HiClose((s5 - 1) / 2, an.SemiMinorAxis!);
        // the semi-axes come out denested: sqrt((3 + sqrt5)/2) = 1/2 + sqrt5/2 has no nested root
        Assert.DoesNotContain("sqrt(sqrt", an.SemiMajorAxis!.ToString().Replace(" ", ""));
        var c = RationalMath.Sqrt(s5, 60);
        HiClose(c, an.LinearEccentricity!);
        HiClose(c / phi, an.Eccentricity!);
        // major axis: (A - λ1 I)v = 0 gives (2 - λ1)x + y = 0, v ∥ (1, -φ)
        var (vx, vy) = an.AxisVectors[0];
        Assert.True(Rational.Abs(Hv(vy) + phi * Hv(vx)) < HiTol);
        // unit axes orthonormal
        var (u1x, u1y) = an.Axes[0];
        var (u2x, u2y) = an.Axes[1];
        Assert.True(Rational.Abs(Hv(u1x) * Hv(u1x) + Hv(u1y) * Hv(u1y) - 1) < HiTol);
        Assert.True(Rational.Abs(Hv(u1x) * Hv(u2x) + Hv(u1y) * Hv(u2y)) < HiTol);
        // the points (0, ±1), (1, -1) and (-1, 1) lie on the ellipse: focal distance sum 2a = 1 + sqrt5,
        // and |PF_i| / dist(P, directrix_i) = ε for the focus/directrix pair on the same side
        var foci = an.Foci.Select(f => (Hv(f.X), Hv(f.Y))).ToList();
        foreach (var (px, py) in new[] { (R(0), R(1)), (R(0), R(-1)), (R(1), R(-1)), (R(-1), R(1)) })
        {
            Assert.True(conic.Contains(px, py));
            var sum = HDist(px, py, foci[0].Item1, foci[0].Item2) + HDist(px, py, foci[1].Item1, foci[1].Item2);
            Assert.True(Rational.Abs(sum - (1 + s5)) < HiTol);
            for (int i = 0; i < 2; i++)
            {
                var l = an.Directrices[i];
                var (la, lb, lc) = (Hv(l.A), Hv(l.B), Hv(l.C));
                var dist = Rational.Abs(la * px + lb * py + lc) / RationalMath.Sqrt(la * la + lb * lb, 60);
                var ratio = HDist(px, py, foci[i].Item1, foci[i].Item2) / dist;
                Assert.True(Rational.Abs(ratio - c / phi) < HiTol);
            }
        }
        var standard = Assert.IsType<Ellipse2D>(an.ToStandardForm());
        HiClose(phi, standard.SemiMajorAxis);
    }

    [Fact]
    public void IrrationalEigenvalues_TranslatedHyperbolaIsExact()
    {
        // x^2 + xy - y^2 = 1 moved to the centre (1, 2): (x-1)^2 + (x-1)(y-2) - (y-2)^2 - 1 = x^2 + xy - y^2 - 4x + 3y - 2.
        // A = [[1,1/2],[1/2,-1]] has λ = ±sqrt5/2 (λ^2 = 1 + 1/4); with k = -1: a^2 = b^2 = 2/sqrt5, so the hyperbola is
        // rectangular: c^2 = 4/sqrt5, ε = sqrt2 exactly.
        var conic = new GeneralConic(R(1), R(1), R(-1), R(-4), R(3), R(-2));
        var an = conic.Analyze();
        Assert.Equal(ConicType.Hyperbola, an.Type);
        Assert.Equal((R(1), R(2)), an.Center);
        Assert.True(an.IsExact);
        var s5 = HSqrt(5);
        HiClose(s5 / 2, an.Eigenvalues[0]);
        HiClose(-s5 / 2, an.Eigenvalues[1]);
        var a = RationalMath.Sqrt(2 / s5, 60);
        HiClose(a, an.SemiMajorAxis!);
        HiClose(a, an.SemiMinorAxis!);
        HiClose(HSqrt(2), an.Eccentricity!);
        // (2, 2), (0, 2) and (2, 3) lie on the curve: ||PF1| - |PF2|| = 2a
        var foci = an.Foci.Select(f => (Hv(f.X), Hv(f.Y))).ToList();
        foreach (var (px, py) in new[] { (R(2), R(2)), (R(0), R(2)), (R(2), R(3)) })
        {
            Assert.True(conic.Contains(px, py));
            var diff = Rational.Abs(HDist(px, py, foci[0].Item1, foci[0].Item2) - HDist(px, py, foci[1].Item1, foci[1].Item2));
            Assert.True(Rational.Abs(diff - 2 * a) < HiTol);
        }
        // the foci are symmetric about the centre
        Assert.True(Rational.Abs(foci[0].Item1 + foci[1].Item1 - 2) < HiTol);
        Assert.True(Rational.Abs(foci[0].Item2 + foci[1].Item2 - 4) < HiTol);
        Assert.Equal(2, an.Asymptotes.Length);
    }

    [Fact]
    public void IrrationalEigenvalues_QuadricWithQuadraticFactorIsExact()
    {
        // 2x^2 + 2xy + y^2 + z^2 = 1: det(λI - A) = (λ - 1)(λ^2 - 3λ + 1), eigenvalues (3 - sqrt5)/2, 1, (3 + sqrt5)/2;
        // semi-axes 1/sqrt(λ): φ = (1 + sqrt5)/2, 1, 1/φ = (sqrt5 - 1)/2 (largest first)
        var q = new GeneralQuadric(R(2), R(1), R(1), R(2), R(0), R(0), R(0), R(0), R(0), R(-1));
        var an = q.Analyze();
        Assert.Equal(QuadricType.Ellipsoid, an.Type);
        Assert.True(an.IsExact);
        Assert.False(an.HasRationalEigenvalues);
        Assert.Null(an.ToPrincipalAxisForm()); // QuadricSurface has rational coefficients
        var s5 = HSqrt(5);
        HiClose((3 - s5) / 2, an.Eigenvalues[0]);
        HiClose(R(1), an.Eigenvalues[1]);
        HiClose((3 + s5) / 2, an.Eigenvalues[2]);
        HiClose((1 + s5) / 2, an.SemiAxes[0]);
        HiClose(R(1), an.SemiAxes[1]);
        HiClose((s5 - 1) / 2, an.SemiAxes[2]);
        AssertOrthonormalEigenframe(q, an);
    }

    [Fact]
    public void IrrationalEigenvalues_ParaboloidWithQuadraticFactorIsExact()
    {
        // z = 2x^2 + 2xy + y^2: eigenvalues (3 ∓ sqrt5)/2 and 0, b_ker = (0, 0, -1/2), p = 1/2, normal form λ1X^2 + λ2Y^2 = Z;
        // semi-axes sqrt(2p/λ) = 1/sqrt(λ) = φ and 1/φ
        var q = new GeneralQuadric(R(2), R(1), R(0), R(2), R(0), R(0), R(0), R(0), R(-1), R(0));
        var an = q.Analyze();
        Assert.Equal(QuadricType.EllipticParaboloid, an.Type);
        Assert.True(an.IsExact);
        Assert.Equal(R(1, 2), Val(an.Parameter!));
        var s5 = HSqrt(5);
        HiClose((1 + s5) / 2, an.SemiAxes[0]);
        HiClose((s5 - 1) / 2, an.SemiAxes[1]);
        Assert.Equal([R(0), R(0), R(1)], an.Axes[2].Select(Val).ToArray());
        AssertOrthonormalEigenframe(q, an);
    }

    [Fact]
    public void IrrationalEigenvalues_IrreducibleCubicIsExactInClosedForm()
    {
        // 3x^2 + 2y^2 + 2z^2 + 2xy + 2yz = 1: A = [[3,1,0],[1,2,1],[0,1,2]], det(λI - A) = λ^3 - 7λ^2 + 14λ - 7 (trace 7,
        // principal minors 5 + 6 + 3 = 14, det 7) has no rational root (±1, ±7 fail), so it is irreducible. Its roots are
        // 4 sin^2(kπ/7) = 2 - 2cos(2kπ/7), k = 1, 2, 3 (sum 6 + 1 = 7, product 64·(sqrt7/8)^2 = 7), all positive: an ellipsoid
        // with semi-axes 1/sqrt(λ).
        var q = new GeneralQuadric(R(3), R(2), R(2), R(2), R(0), R(2), R(0), R(0), R(0), R(-1));
        var an = q.Analyze();
        Assert.Equal(QuadricType.Ellipsoid, an.Type);
        Assert.True(an.IsExact);
        Assert.False(an.HasRationalEigenvalues);
        var pi = RationalMath.Pi(70);
        var expected = new[] { 1, 2, 3 }.Select(k => 2 - 2 * RationalMath.Cos(2 * k * pi / 7, 65)).OrderBy(x => x).ToArray();
        for (int i = 0; i < 3; i++)
        {
            HiClose(expected[i], an.Eigenvalues[i]);
            HiClose(1 / RationalMath.Sqrt(expected[i], 60), an.SemiAxes[i]);
        }
        AssertOrthonormalEigenframe(q, an);
    }

    /// <summary>R^T R = I, A u_i = λ_i u_i (at 60 digits) and the end points of the semi-axes lie on a central surface.</summary>
    private static void AssertOrthonormalEigenframe(GeneralQuadric q, QuadricAnalysis an)
    {
        var a = q.QuadraticMatrix();
        var u = an.Axes.Select(axis => axis.Select(Hv).ToArray()).ToArray();
        var lambda = an.Eigenvalues.Select(Hv).ToArray();
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                var dot = u[i][0] * u[j][0] + u[i][1] * u[j][1] + u[i][2] * u[j][2];
                Assert.True(Rational.Abs(dot - (i == j ? 1 : 0)) < HiTol);
            }
            for (int r = 0; r < 3; r++)
            {
                var au = a[r, 0] * u[i][0] + a[r, 1] * u[i][1] + a[r, 2] * u[i][2];
                Assert.True(Rational.Abs(au - lambda[i] * u[i][r]) < HiTol);
            }
        }
        if (an.Center is null)
        {
            return;
        }

        for (int i = 0; i < an.SemiAxes.Length; i++)
        {
            var s = Hv(an.SemiAxes[i]);
            var x = Enumerable.Range(0, 3).Select(r => an.Origin[r] + s * u[i][r]).ToArray();
            Assert.True(Rational.Abs(q.Evaluate(x[0], x[1], x[2])) < HiTol);
        }
    }

    [Fact]
    public void Analyze_ReportsSteps()
    {
        var solution = Steps.Capture(() => RotatedEllipse.Analyze());
        Assert.Contains(solution.Steps, s => s.Rule == "Descartes' rule of signs");
        Assert.Contains(solution.Steps, s => s.Rule == "principal-axis transformation");
    }
}
