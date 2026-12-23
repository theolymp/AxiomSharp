using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Topology;

namespace AxiomSharp.Topology.Tests;

public class TriangulatedManifoldTests
{
    // 5-vertex Moebius strip: a strip of 5 triangles whose ends are glued with a half twist
    private static SimplicialComplex Moebius() => SimplicialComplex.FromFacets([0, 1, 2], [1, 2, 3], [2, 3, 4], [3, 4, 0], [4, 0, 1]);

    // annulus: triangulated cylinder between the circles 0-1-2 and 3-4-5
    private static SimplicialComplex Annulus() => SimplicialComplex.FromFacets(
        [0, 1, 3], [1, 3, 4], [1, 2, 4], [2, 4, 5], [2, 0, 5], [0, 5, 3]);

    [Fact]
    public void ClosedSurfaces_AreClassified()
    {
        // chi = 2 - 2g (orientable) or 2 - k (non-orientable): S^2 (2, g = 0), torus (0, g = 1), RP^2 (1, k = 1), Klein bottle (0, k = 2)
        Assert.Equal(new SurfaceClassification(true, 0, 0, 2), SimplicialComplex.Sphere(2).ClassifySurface());
        Assert.Equal(new SurfaceClassification(true, 1, 0, 0), SimplicialComplex.Torus().ClassifySurface());
        Assert.Equal(new SurfaceClassification(false, 1, 0, 1), SimplicialComplex.ProjectivePlane().ClassifySurface());
        Assert.Equal(new SurfaceClassification(false, 2, 0, 0), SimplicialComplex.KleinBottle().ClassifySurface());
        Assert.Equal("Klein bottle", SimplicialComplex.KleinBottle().ClassifySurface().Name);
    }

    [Fact]
    public void SurfacesWithBoundary_AreClassified()
    {
        // disk: chi = 1, b = 1; annulus: chi = 0, b = 2, orientable; Moebius strip: chi = 0, b = 1, non-orientable (k = 1)
        Assert.Equal("disk", SimplicialComplex.Simplex(2).ClassifySurface().Name);
        Assert.Equal(new SurfaceClassification(true, 0, 2, 0), Annulus().ClassifySurface());
        Assert.Equal(new SurfaceClassification(false, 1, 1, 0), Moebius().ClassifySurface());
        Assert.Equal("Moebius strip", Moebius().ClassifySurface().Name);
        // the boundary of the Moebius strip is one circle with 5 edges
        Assert.Equal([5, 5], Moebius().BoundaryComplex().FVector());
    }

    [Fact]
    public void ManifoldChecks()
    {
        Assert.True(SimplicialComplex.Torus().IsCombinatorialManifold());
        Assert.True(SimplicialComplex.Torus().IsPseudomanifold());
        // the boundary of the 4-simplex is a combinatorial 3-sphere (vertex links are boundaries of tetrahedra)
        Assert.True(SimplicialComplex.Sphere(3).IsCombinatorialManifold());
        Assert.True(SimplicialComplex.Simplex(3).IsCombinatorialManifold()); // a 3-ball
        // two triangles meeting in one vertex: the link of 0 consists of two disjoint edges
        var bowtie = SimplicialComplex.FromFacets([0, 1, 2], [0, 3, 4]);
        Assert.False(bowtie.IsCombinatorialManifold());
        Assert.False(bowtie.IsHomologyManifold());
        Assert.False(bowtie.IsPseudomanifold());
        // three triangles on one edge: no pseudomanifold, orientability undefined
        var book = SimplicialComplex.FromFacets([0, 1, 2], [0, 1, 3], [0, 1, 4]);
        Assert.False(book.IsPseudomanifold());
        Assert.Throws<InvalidOperationException>(() => book.IsOrientable());
        // dimension 4: only the homology check is available
        Assert.True(SimplicialComplex.Sphere(4).IsHomologyManifold());
        Assert.Throws<NotSupportedException>(() => SimplicialComplex.Sphere(4).IsCombinatorialManifold());
    }

    [Fact]
    public void Orientability_MatchesTopHomology()
    {
        // a closed connected n-pseudomanifold is orientable iff H_n(K; Z) = Z
        foreach (var k in new[] { SimplicialComplex.Sphere(2), SimplicialComplex.Sphere(3), SimplicialComplex.Torus(),
                     SimplicialComplex.ProjectivePlane(), SimplicialComplex.KleinBottle() })
        {
            Assert.Equal(k.IntegerHomology()[k.Dimension].Rank == 1, k.IsOrientable());
        }
    }

    [Fact]
    public void Link_And_Facets()
    {
        // in the boundary of the tetrahedron the link of a vertex is the opposite triangle's boundary (a circle)
        var s = SimplicialComplex.Sphere(2);
        Assert.Equal([3, 3], s.Link(0).FVector());
        Assert.Equal([2], s.Link(0, 1).FVector()); // two opposite vertices
        Assert.Equal(-1, s.Link(0, 1, 2).Dimension);
        Assert.Equal(4, s.Facets().Count);
        var mixed = SimplicialComplex.FromFacets([0, 1, 2], [2, 3]);
        Assert.False(mixed.IsPure());
        Assert.Equal(2, mixed.Facets().Count);
    }

    [Fact]
    public void Cohomology_ByUniversalCoefficients()
    {
        // H^k = Z^beta_k + torsion of H_{k-1}: RP^2 -> (Z, 0, Z/2), Klein bottle -> (Z, Z, Z/2), torus -> (Z, Z^2, Z)
        static string[] G(SimplicialComplex k) => k.IntegerCohomology().Select(g => g.ToString()).ToArray();
        Assert.Equal(["Z", "0", "Z/2"], G(SimplicialComplex.ProjectivePlane()));
        Assert.Equal(["Z", "Z", "Z/2"], G(SimplicialComplex.KleinBottle()));
        Assert.Equal(["Z", "Z^2", "Z"], G(SimplicialComplex.Torus()));
    }

    [Fact]
    public void FundamentalGroup_AbelianisesToH1()
    {
        Assert.True(SimplicialComplex.Sphere(2).FundamentalGroup().IsTrivial);
        Assert.True(SimplicialComplex.Simplex(3).FundamentalGroup().IsTrivial);
        // pi_1(S^1) = Z: free on one generator
        var circle = SimplicialComplex.Sphere(1).FundamentalGroup();
        Assert.Single(circle.Generators);
        Assert.Empty(circle.Relators);
        // pi_1(RP^2) = Z/2, pi_1(T^2) = Z^2 (abelian), pi_1(Klein bottle) abelianises to Z + Z/2
        Assert.Equal("Z/2", SimplicialComplex.ProjectivePlane().FundamentalGroup().Abelianization().ToString());
        Assert.Equal("Z^2", SimplicialComplex.Torus().FundamentalGroup().Abelianization().ToString());
        Assert.Equal("Z + Z/2", SimplicialComplex.KleinBottle().FundamentalGroup().Abelianization().ToString());
        // a wedge of two circles (figure eight): free group of rank 2, no relators
        var eight = SimplicialComplex.FromFacets([0, 1], [1, 2], [0, 2], [0, 3], [3, 4], [0, 4]).FundamentalGroup();
        Assert.Equal(2, eight.Generators.Length);
        Assert.Empty(eight.Relators);
    }

    [Fact]
    public void FundamentalGroup_OfSurfaces_HasOneRelator()
    {
        // a closed surface has a one-relator presentation: RP^2 = <a | a^2>, T^2 = <a, b | commutator>
        var rp2 = SimplicialComplex.ProjectivePlane().FundamentalGroup();
        Assert.Single(rp2.Generators);
        Assert.Single(rp2.Relators);
        Assert.Equal(2, Math.Abs(rp2.Relators[0].Sum(Math.Sign)));
        var torus = SimplicialComplex.Torus().FundamentalGroup();
        Assert.Equal(2, torus.Generators.Length);
        Assert.Single(torus.Relators);
        Assert.Equal(4, torus.Relators[0].Length);
    }
}

public class RiemannianGeodesicTests
{
    private static readonly Rational Eps = new(1, 1_000_000);

    private static void Near(Rational expected, Rational actual, Rational tolerance) =>
        Assert.True(Rational.Abs(expected - actual) < tolerance, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void ChangeCoordinates_CartesianToPolar()
    {
        // x1 = r cos t, x2 = r sin t pulls dx1^2 + dx2^2 back to dr^2 + r^2 dt^2
        var r = Expression.Variable("r");
        var t = Expression.Variable("t");
        var polar = RiemannianMetric.Euclidean(2).ChangeCoordinates(["r", "t"], [r * Expression.Cos(t), r * Expression.Sin(t)]);
        var at = new Dictionary<string, Rational> { ["r"] = 2, ["t"] = new Rational(7, 10) };
        Near(1, polar[0, 0].Evaluate(at), Eps);
        Near(0, polar[0, 1].Evaluate(at), Eps);
        Near(4, polar[1, 1].Evaluate(at), Eps);
    }

    [Fact]
    public void ChangeCoordinates_KeepsScalarCurvature()
    {
        // upper half-plane with y = e^s: g = e^{-2s} dx^2 + ds^2, still R = -2
        var s = Expression.Variable("s");
        var h = RiemannianMetric.HyperbolicPlane().ChangeCoordinates(["x", "s"], [Expression.Variable("x"), Expression.Exp(s)]);
        var at = new Dictionary<string, Rational> { ["x"] = 1, ["s"] = new Rational(1, 3) };
        Near(1, h[1, 1].Evaluate(at), Eps);
        Near(-2, h.ScalarCurvature().Evaluate(at), Eps);
    }

    [Fact]
    public void Geodesic_InPolarCoordinates_IsAStraightLine()
    {
        // start at (x, y) = (1, 0) with velocity (0, 1): the line x = 1, at t = 1 the point (1, 1), i.e. r = sqrt 2, angle pi/4
        var path = RiemannianMetric.Polar().IntegrateGeodesic([1, 0], [0, 1], 1, steps: 100);
        Near(RationalMath.Sqrt(2), path.End[0], new Rational(1, 10_000_000));
        Near(RationalMath.Pi() / 4, path.End[1], new Rational(1, 10_000_000));
        // the speed g(v, v) = 1 is conserved
        Assert.All(path.Speeds, v => Near(1, v, new Rational(1, 10_000_000)));
    }

    [Fact]
    public void Geodesic_OnTheSphere_FollowsTheEquator()
    {
        // the equator theta = pi/2 is a great circle: Gamma^theta_phiphi = -sin cos vanishes there
        var halfPi = RationalMath.Pi() / 2;
        var path = RiemannianMetric.UnitSphere().IntegrateGeodesic([halfPi, 0], [0, 1], 1, steps: 20);
        Near(halfPi, path.End[0], new Rational(1, 1_000_000_000));
        Near(1, path.End[1], new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void CurveLength_HyperbolicAndSphere()
    {
        // vertical segment x = 0, y = t in the upper half-plane: L = int_1^2 dt/t = ln 2
        var t = Expression.Variable("t");
        var h = RiemannianMetric.HyperbolicPlane().CurveLength([Expression.Constant(0), t], t, 1, 2);
        Near(RationalMath.Ln(2), h, Eps);
        // circle of colatitude 1 on the unit sphere, phi from 0 to 1: constant speed sin 1, so Simpson is exact
        var c = RiemannianMetric.UnitSphere().CurveLength([Expression.Constant(1), t], t, 0, 1);
        Near(RationalMath.Sin(1), c, new Rational(1, BigIntegerPow10(20)));
    }

    [Fact]
    public void GeodesicDistance_Euclidean_IsTheStraightSegment()
    {
        // Christoffel symbols vanish, RK4 is exact on x'' = 0: |(3, 4) - (0, 0)| = 5
        var d = RiemannianMetric.Euclidean(2).GeodesicDistance([0, 0], [3, 4]);
        Near(5, d.Length, new Rational(1, BigIntegerPow10(15)));
        Assert.True(d.ErrorEstimate < new Rational(1, BigIntegerPow10(10)));
    }

    [Fact]
    public void GeodesicDistance_Polar_MatchesTheChord()
    {
        // (r, t) = (1, 0) and (2, 1): the Euclidean chord, d^2 = 1 + 4 - 4 cos 1 (law of cosines)
        var d = RiemannianMetric.Polar().GeodesicDistance([1, 0], [2, 1]);
        var expected = Math.Sqrt(5 - 4 * Math.Cos(1));
        Assert.Equal(expected, d.Length.ToDouble(), 6);
        Assert.True(Math.Abs(d.Length.ToDouble() - expected) <= 10 * d.ErrorEstimate.ToDouble() + 1e-13);
    }

    [Fact]
    public void GeodesicDistance_Sphere_IsTheGreatCircleAngle()
    {
        // colatitudes 1 and 3/2, longitudes 0 and 1: cos d = cos 1 cos 3/2 + sin 1 sin 3/2 cos 1 (spherical law of cosines)
        var d = RiemannianMetric.UnitSphere().GeodesicDistance([1, 0], [new Rational(3, 2), 1]);
        var expected = Math.Acos(Math.Cos(1) * Math.Cos(1.5) + Math.Sin(1) * Math.Sin(1.5) * Math.Cos(1));
        Assert.Equal(expected, d.Length.ToDouble(), 8);
        Assert.True(Math.Abs(d.Length.ToDouble() - expected) <= 10 * d.ErrorEstimate.ToDouble() + 1e-13);
        // constant speed along the geodesic, equal to the length on [0, 1]
        Assert.All(d.Path.Speeds, s => Assert.Equal(expected, RationalMath.Sqrt(s).ToDouble(), 6));
    }

    [Fact]
    public void GeodesicDistance_Hyperbolic_MatchesTheClosedForm()
    {
        // upper half-plane: cosh d = 1 + |p - q|^2 / (2 y_p y_q); p = (0, 1), q = (1, 2): cosh d = 3/2
        var d = RiemannianMetric.HyperbolicPlane().GeodesicDistance([0, 1], [1, 2]);
        var expected = Math.Acosh(1.5);
        Assert.Equal(expected, d.Length.ToDouble(), 8);
        Assert.True(Math.Abs(d.Length.ToDouble() - expected) <= 10 * d.ErrorEstimate.ToDouble() + 1e-13);
    }

    [Fact]
    public void GeodesicDistance_ThroughALens_UsesSuppliedStartVelocities()
    {
        // conformal metric (1 + 9 e^{-x^2-y^2}) (dx^2 + dy^2): the bump focuses geodesics like a lens. The x axis is a geodesic
        // (symmetry), of length int_{-2}^{2} sqrt(1 + 9 e^{-x^2}) dx between (-2, 0) and (2, 0).
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var f = Expression.Constant(1) + Expression.Constant(9) * Expression.Exp(-(x * x) - y * y);
        var g = new RiemannianMetric(["x", "y"], new[,] { { f, Expression.Constant(0) }, { Expression.Constant(0), f } });
        double straight = Simpson(t => Math.Sqrt(1 + 9 * Math.Exp(-t * t)), -2, 2, 2000);
        var axis = g.GeodesicDistance([-2, 0], [2, 0], steps: 64);
        Assert.Equal(straight, axis.Length.ToDouble(), 5);
        Assert.True(Math.Abs(axis.Length.ToDouble() - straight) <= 10 * axis.ErrorEstimate.ToDouble() + 1e-9);

        // a start velocity supplied by the caller: q is where the geodesic with v = (4, 3) arrives at t = 1; that geodesic has
        // length sqrt(f(p)) |v| = 5 sqrt(1 + 9 e^{-4}), so the distance is at most this (the shortest geodesic found is returned)
        var q = g.IntegrateGeodesic([-2, 0], [4, 3], 1, steps: 64).End;
        double bound = 5 * Math.Sqrt(1 + 9 * Math.Exp(-4));
        var both = g.GeodesicDistance([-2, 0], q, initialVelocities: [[4, 3]]);
        Assert.True(both.Length.ToDouble() <= bound + 1e-6, $"{both.Length.ToDouble()} vs {bound}");
        Assert.Equal(q[0].ToDouble(), both.Path.End[0].ToDouble(), 8);
        Assert.Equal(q[1].ToDouble(), both.Path.End[1].ToDouble(), 8);
        // the reported length is the length of the integrated curve: constant speed g(v, v) = L^2
        Assert.All(both.Path.Speeds, s => Assert.Equal(both.Length.ToDouble(), Math.Sqrt(s.ToDouble()), 5));
    }

    private static double Simpson(Func<double, double> h, double a, double b, int n)
    {
        double w = (b - a) / n, sum = h(a) + h(b);
        for (int k = 1; k < n; k++)
        {
            sum += (k % 2 == 1 ? 4 : 2) * h(a + k * w);
        }

        return sum * w / 3;
    }

    private static System.Numerics.BigInteger BigIntegerPow10(int k) => System.Numerics.BigInteger.Pow(10, k);
}
