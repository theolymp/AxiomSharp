using AxiomSharp.Geometry;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the general conics and quadrics in docs/modules/geometry.md.</summary>
public class ConicQuadricExamples
{
    private static Rational R(int n, int d = 1) => new(n, d);
    private static Rational Val(Expression e) => e.Evaluate();

    [Fact]
    public void GeneralConicAnalysis()
    {
        #region GeneralConicAnalysis
        // 5x^2 - 4xy + 8y^2 - 18x + 36y + 9 = 0
        var conic = new GeneralConic(R(5), R(-4), R(8), R(-18), R(36), R(9));
        ConicType type = conic.Classify();                    // Ellipse (exact, no eigenvalues needed)

        var result = Steps.Capture(() => conic.Analyze());
        ConicAnalysis an = result.Value;
        var centre = an.Center;                               // (1, -2)
        var lambdas = an.Eigenvalues;                         // 4, 9  ->  4X^2 + 9Y^2 - 36 = 0
        Expression a = an.SemiMajorAxis!, b = an.SemiMinorAxis!; // 3, 2
        Expression eps = an.Eccentricity!;                    // sqrt(5)/3
        var foci = an.Foci;                                   // (-1, -3) and (3, -1)
        var directrices = an.Directrices;                     // 2x + y = -9 and 2x + y = 9
        ImplicitLine2D tangent = conic.TangentAt(R(3), R(0)); // 12x + 24y - 36 = 0, i.e. x + 2y = 3
        #endregion

        Assert.Equal(ConicType.Ellipse, type);
        Assert.Equal((R(1), R(-2)), centre);
        Assert.Equal([R(4), R(9)], lambdas.Select(Val).ToArray());
        Assert.Equal((R(3), R(2)), (Val(a), Val(b)));
        Assert.True(Rational.Abs(Val(eps) * Val(eps) - R(5, 9)) < R(1, 1_000_000_000));
        Assert.Equal([(R(-1), R(-3)), (R(3), R(-1))], foci.Select(f => (Val(f.X), Val(f.Y))).OrderBy(f => f.Item1).ToArray());
        Assert.Contains(directrices, l => l.IsSameLineAs(new ImplicitLine2D(R(2), R(1), R(-9))));
        Assert.True(tangent.IsSameLineAs(new ImplicitLine2D(R(1), R(2), R(-3))));
        Assert.Contains(result.Steps, s => s.Rule == "Descartes' rule of signs");
    }

    [Fact]
    public void RotatedParabola()
    {
        #region RotatedParabola
        // x^2 - 2xy + y^2 - 8x - 8y = 0
        var an = new GeneralConic(R(1), R(-2), R(1), R(-8), R(-8), R(0)).Analyze();
        var vertex = an.Vertex;                               // (0, 0)
        Expression p = an.Parameter!;                         // 2 sqrt 2   (X^2 = 2pY)
        var focus = an.Foci[0];                               // (1, 1)
        ImplicitLine2D directrix = an.Directrices[0];         // x + y + 2 = 0
        #endregion

        Assert.Equal(ConicType.Parabola, an.Type);
        Assert.Equal((R(0), R(0)), vertex);
        Assert.True(Rational.Abs(Val(p) * Val(p) - 8) < R(1, 1_000_000_000));
        Assert.Equal((R(1), R(1)), (Val(focus.X), Val(focus.Y)));
        Assert.True(directrix.IsSameLineAs(new ImplicitLine2D(R(1), R(1), R(2))));
    }

    [Fact]
    public void GeneralQuadricAnalysis()
    {
        #region GeneralQuadricAnalysis
        var x = Expression.Variable("x"); var y = Expression.Variable("y"); var z = Expression.Variable("z");
        // 2x^2 + 2y^2 + 3z^2 + 2xy - 2x + 2y - 12z + 11 = 0
        var q = GeneralQuadric.FromExpression(
            2 * x * x + 2 * y * y + 3 * z * z + 2 * x * y - 2 * x + 2 * y - 12 * z + 11, x, y, z);
        QuadricAnalysis an = q.Analyze();
        QuadricType type = an.Type;                           // Ellipsoid
        var centre = an.Center;                               // (1, -1, 2)
        var lambdas = an.Eigenvalues;                         // 1, 3, 3
        Rational? k = an.ConstantTerm;                        // -3:  X^2 + 3Y^2 + 3Z^2 - 3 = 0
        var semiAxes = an.SemiAxes;                           // sqrt 3, 1, 1
        var firstAxis = an.AxisDirections[0];                 // parallel to (1, -1, 0)
        var invariants = (an.I1, an.I2, an.I3, an.I4);        // (7, 15, 9, -27)
        QuadricSurface? principal = an.ToPrincipalAxisForm(); // x^2 + 3y^2 + 3z^2 - 3 = 0
        #endregion

        Assert.Equal(QuadricType.Ellipsoid, type);
        Assert.Equal([R(1), R(-1), R(2)], centre!.Value.ToArray());
        Assert.Equal([R(1), R(3), R(3)], lambdas.Select(Val).ToArray());
        Assert.Equal(R(-3), k);
        Assert.Equal(R(3), Val(semiAxes[0]) * Val(semiAxes[0]), new RationalTolerance(R(1, 1_000_000_000)));
        Assert.Equal([R(1), R(1)], semiAxes.Skip(1).Select(Val).ToArray());
        Assert.Equal(R(0), firstAxis[0] + firstAxis[1]);
        Assert.Equal((R(7), R(15), R(9), R(-27)), invariants);
        Assert.Equal(new QuadricSurface(R(1), R(3), R(3), R(-3)), principal);
    }

    [Fact]
    public void SaddleAndTangentPlane()
    {
        #region SaddleAndTangentPlane
        // z = xy  <=>  xy - z = 0
        var saddle = new GeneralQuadric(R(0), R(0), R(0), R(1), R(0), R(0), R(0), R(0), R(-1), R(0));
        QuadricAnalysis an = saddle.Analyze();
        QuadricType type = an.Type;                           // HyperbolicParaboloid
        Expression normal = an.NormalForm;                    // X^2/2 - Y^2/2 - Z
        ImplicitPlane3D plane = saddle.TangentPlane(R(1), R(2), R(2)); // 2x + y - z - 2 = 0
        #endregion

        Assert.Equal(QuadricType.HyperbolicParaboloid, type);
        Assert.Equal(R(0), normal.Evaluate(("X", 2), ("Y", 0), ("Z", 2)));
        // gradient of xy - z at (1,2,2) is (2, 1, -1): 2(x-1) + (y-2) - (z-2) = 0
        Assert.Equal(new ImplicitPlane3D(R(1), R(1, 2), R(-1, 2), R(-1)), plane);
    }

    [Fact]
    public void IrrationalPrincipalAxes()
    {
        #region IrrationalPrincipalAxes
        // 2x^2 + 2xy + y^2 = 1: eigenvalues (3 ∓ sqrt 5)/2, computed exactly in Q(sqrt 5)
        var an = new GeneralConic(R(2), R(2), R(1), R(0), R(0), R(-1)).Analyze();
        bool exact = an.IsExact;                              // true
        Expression a = an.SemiMajorAxis!;                     // 1/2 + sqrt(5)/2   (denested sqrt((3 + sqrt 5)/2))
        Expression b = an.SemiMinorAxis!;                     // sqrt(5)/2 - 1/2
        Expression c = an.LinearEccentricity!;                // sqrt(sqrt 5)
        var axis = an.AxisVectors[0];                         // eigenvector of λ1, parallel to (1, -(1 + sqrt 5)/2)

        // irreducible characteristic cubic λ^3 - 7λ^2 + 14λ - 7: exact in Q(θ), eigenvalues in trigonometric closed form
        var q = new GeneralQuadric(R(3), R(2), R(2), R(2), R(0), R(2), R(0), R(0), R(0), R(-1)).Analyze();
        Expression lambda1 = q.Eigenvalues[0];                // 2 - 2cos(2π/7), as cos(arccos(...)/3 ...) expression
        #endregion

        var ctx = EvaluationContext.Empty.WithDigits(50);
        var tol = new Rational(1, System.Numerics.BigInteger.Pow(10, 45));
        var s5 = RationalMath.Sqrt(R(5), 50);
        Assert.True(exact);
        Assert.True(Rational.Abs(a.Evaluate(ctx) - (1 + s5) / 2) < tol);
        Assert.True(Rational.Abs(b.Evaluate(ctx) - (s5 - 1) / 2) < tol);
        Assert.True(Rational.Abs(c.Evaluate(ctx) - RationalMath.Sqrt(s5, 50)) < tol);
        Assert.True(Rational.Abs(axis.Y.Evaluate(ctx) + (1 + s5) / 2 * axis.X.Evaluate(ctx)) < tol);
        Assert.True(q.IsExact);
        var expected = 2 - 2 * RationalMath.Cos(2 * RationalMath.Pi(55) / 7, 55);
        Assert.True(Rational.Abs(lambda1.Evaluate(ctx) - expected) < tol);
    }

    private sealed class RationalTolerance(Rational tol) : IEqualityComparer<Rational>
    {
        public bool Equals(Rational a, Rational b) => Rational.Abs(a - b) < tol;
        public int GetHashCode(Rational obj) => 0;
    }
}
