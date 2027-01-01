using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Topology;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/topology.md.</summary>
public class TopologyExamples
{
    [Fact]
    public void CubicalHomology()
    {
        #region CubicalHomology
        // a 3 x 3 x 3 block of voxels without its centre
        var voxels = new bool[3, 3, 3];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                for (int k = 0; k < 3; k++)
                {
                    voxels[i, j, k] = (i, j, k) != (1, 1, 1);
                }
            }
        }

        var shell = CubicalComplex.FromImage(voxels);
        var betti = shell.BettiNumbers();   // [1, 0, 1, 0]: connected, no tunnel, one cavity
        #endregion

        Assert.Equal([1, 0, 1, 0], betti);
        Assert.Equal(2, shell.EulerCharacteristic());
    }

    [Fact]
    public void SierpinskiSpace()
    {
        #region Sierpinski
        // X = {a, b}, open sets: {}, {a}, {a, b}
        var s = new FiniteTopology<char>(['a', 'b'], [[], ['a'], ['a', 'b']]);

        var closureOfA = s.Closure(['a']);     // {a, b}: the smallest closed set containing a
        bool t0 = s.IsT0();                    // true
        bool t1 = s.IsT1();                    // false: every open set containing b also contains a
        bool connected = s.IsConnected();      // true
        #endregion

        Assert.Equal(new HashSet<char> { 'a', 'b' }, closureOfA);
        Assert.True(t0);
        Assert.False(t1);
        Assert.True(connected);
    }

    [Fact]
    public void MetricAxioms()
    {
        #region MetricAxioms
        // d(x, y) = (x - y)^2 is not a metric: d(0, 2) = 4 > d(0, 1) + d(1, 2) = 2
        var squared = new FiniteMetricSpace<int>([0, 1, 2], (x, y) => (x - y) * (x - y));
        var violations = squared.Violations();

        var hamming = Metrics.Hamming(["00", "01", "10", "11"]);
        bool ok = hamming.IsMetric();                                   // true
        var ball = hamming.OpenBall("00", 2);             // {00, 01, 10}
        #endregion

        Assert.NotEmpty(violations);
        Assert.True(ok);
        Assert.Equal(3, ball.Count);
    }

    [Fact]
    public void TorusHomology()
    {
        #region TorusHomology
        var torus = SimplicialComplex.Torus();

        int[] f = torus.FVector();                       // [7, 21, 14]
        int chi = torus.EulerCharacteristic();           // 7 - 21 + 14 = 0
        int[] betti = torus.BettiNumbers();              // [1, 2, 1]

        // The projective plane has torsion: Betti numbers differ over Q and over Z/2
        var rp2 = SimplicialComplex.ProjectivePlane();
        int[] overQ = rp2.BettiNumbers();                // [1, 0, 0]
        int[] overZ2 = rp2.BettiNumbers(2);              // [1, 1, 1]
        #endregion

        Assert.Equal([7, 21, 14], f);
        Assert.Equal(0, chi);
        Assert.Equal([1, 2, 1], betti);
        Assert.Equal([1, 0, 0], overQ);
        Assert.Equal([1, 1, 1], overZ2);
    }

    [Fact]
    public void PolarCurvatureExample()
    {
        #region PolarCurvature
        var (r, theta) = (Var.New(), Var.New());
        var polar = new RiemannianMetric([r, theta], new Expression[,] { { 1, 0 }, { 0, r * r } });
        var curvature = polar.ScalarCurvature();   // 0: the plane in polar coordinates is flat
        var gamma = polar.Christoffel()[0, 1, 1];  // -r
        #endregion

        Assert.Equal((Expression)0, curvature);
        Assert.Equal((-(Expression)r).ToString(), gamma.ToString());
    }

    [Fact]
    public void SphereCurvature()
    {
        #region SphereCurvature
        var sphere = RiemannianMetric.UnitSphere();       // ds^2 = dtheta^2 + sin^2(theta) dphi^2

        // Christoffel symbols Gamma^k_ij as expressions in theta; here at theta = 1
        var at = new Dictionary<string, Rational> { ["theta"] = 1, ["phi"] = Rational.Zero };
        double gammaThetaPhiPhi = sphere.Christoffel()[0, 1, 1].Evaluate(at).ToDouble();   // -sin(1) cos(1)
        double scalar = sphere.ScalarCurvature().Evaluate(at).ToDouble();                    // 2

        // The hyperbolic plane has exact rational values at rational points
        var h = RiemannianMetric.HyperbolicPlane();
        var p = new Dictionary<string, Rational> { ["x"] = 3, ["y"] = 2 };
        Rational hyperbolic = h.ScalarCurvature().Evaluate(p);                               // -2
        #endregion

        Assert.Equal(-Math.Sin(1) * Math.Cos(1), gammaThetaPhiPhi, 9);
        Assert.Equal(2.0, scalar, 9);
        Assert.Equal(new Rational(-2), hyperbolic);
    }

    [Fact]
    public void IntegerHomologyExample()
    {
        #region IntegerHomology
        var rp2 = SimplicialComplex.ProjectivePlane();
        var groups = rp2.IntegerHomology();                         // H_0 = Z, H_1 = Z/2, H_2 = 0
        var h1 = groups[1];                                         // Rank 0, Torsion [2]

        // invariant factors of an integer matrix (Smith normal form)
        var d = SimplicialComplex.InvariantFactors(new[,] { { 2, 4, 4 }, { -6, 6, 12 }, { 10, -4, -16 } });   // 2, 6, 12
        #endregion

        Assert.Equal(["Z", "Z/2", "0"], groups.Select(g => g.ToString()));
        Assert.Equal(0, h1.Rank);
        Assert.Equal([new System.Numerics.BigInteger(2)], h1.Torsion.ToArray());
        Assert.Equal([2, 6, 12], d.Select(x => (int)x));
    }

    [Fact]
    public void SurfacesExample()
    {
        #region Surfaces
        var klein = SimplicialComplex.KleinBottle();
        bool manifold = klein.IsCombinatorialManifold();             // true: every vertex link is a circle
        bool orientable = klein.IsOrientable();                      // false
        var type = klein.ClassifySurface();                          // Klein bottle: chi = 0, 2 crosscaps
        var cohomology = klein.IntegerCohomology();                  // H^0 = Z, H^1 = Z, H^2 = Z/2

        var pi1 = SimplicialComplex.Torus().FundamentalGroup();      // 2 generators, 1 relator of length 4 (a commutator)
        var abelian = pi1.Abelianization();                          // Z^2 = H_1(T^2)
        #endregion

        Assert.True(manifold);
        Assert.False(orientable);
        Assert.Equal("Klein bottle", type.Name);
        Assert.Equal((0, 2), (type.EulerCharacteristic, type.Genus));
        Assert.Equal(["Z", "Z", "Z/2"], cohomology.Select(g => g.ToString()));
        Assert.Equal((2, 1, 4), (pi1.Generators.Length, pi1.Relators.Length, pi1.Relators[0].Length));
        Assert.Equal("Z^2", abelian.ToString());
    }

    [Fact]
    public void GeodesicsExample()
    {
        #region Geodesics
        var r = Var.New();
        var t = Var.New();
        // chart transition x1 = r cos t, x2 = r sin t: the Euclidean metric becomes dr^2 + r^2 dt^2
        var polar = RiemannianMetric.Euclidean(2).ChangeCoordinates([r, t], [r * Expression.Cos(t), r * Expression.Sin(t)]);

        // geodesic from (r, t) = (1, 0) with velocity (0, 1): the straight line x1 = 1, reaching (1, 1) at time 1
        var path = polar.IntegrateGeodesic([1, 0], [0, 1], 1, steps: 100);
        double rEnd = path.End[0].ToDouble();                       // sqrt 2
        double tEnd = path.End[1].ToDouble();                       // pi/4

        // length of the segment y = s, 1 <= s <= 2 in the hyperbolic upper half-plane: ln 2
        var s = Expression.Variable("s");
        double length = RiemannianMetric.HyperbolicPlane().CurveLength([Expression.Constant(0), s], s, 1, 2).ToDouble();
        #endregion

        Assert.Equal(1.0, polar[0, 0].Evaluate(("r", 2), ("t", 1)).ToDouble(), 12);
        Assert.Equal(4.0, polar[1, 1].Evaluate(("r", 2), ("t", 1)).ToDouble(), 12);
        Assert.Equal(Math.Sqrt(2), rEnd, 8);
        Assert.Equal(Math.PI / 4, tEnd, 8);
        Assert.Equal(Math.Log(2), length, 6);
    }

    [Fact]
    public void CupProductExample()
    {
        #region CupProduct
        // torus and S^1 v S^1 v S^2: equal Betti numbers (1, 2, 1), different cohomology rings
        var torus = SimplicialComplex.Torus();
        var wedge = SimplicialComplex.FromFacets([0, 1], [1, 2], [0, 2], [0, 3], [3, 4], [0, 4],
            [0, 5, 6], [0, 5, 7], [0, 6, 7], [5, 6, 7]);
        var onTorus = torus.CupProductTable(1, 1);           // H^1 x H^1 -> H^2 over Q
        Rational ab = onTorus.Coefficients[0, 1, 0];          // e1 ∪ e2 = ±(generator of H^2)
        Rational ba = onTorus.Coefficients[1, 0, 0];          // e2 ∪ e1 = -(e1 ∪ e2)
        bool wedgeTrivial = wedge.CupProductTable(1, 1).IsTrivial;

        // RP^2 over Z/2: the generator a of H^1 has a ∪ a != 0
        var rp2 = SimplicialComplex.ProjectivePlane().CupProductTable(1, 1, modulus: 2);
        Rational aa = rp2.Coefficients[0, 0, 0];
        #endregion

        Assert.Equal(torus.BettiNumbers(), wedge.BettiNumbers());
        Assert.False(ab.IsZero);
        Assert.Equal(-ab, ba);
        Assert.True(wedgeTrivial);
        Assert.Equal(Rational.One, aa);
    }

    [Fact]
    public void GeodesicDistanceExample()
    {
        #region GeodesicDistance
        // hyperbolic upper half-plane: cosh d = 1 + |p - q|^2 / (2 y_p y_q), here cosh d = 3/2
        var d = RiemannianMetric.HyperbolicPlane().GeodesicDistance([0, 1], [1, 2]);
        double length = d.Length.ToDouble();                   // arcosh(3/2) = 0.9624236501...
        double error = d.ErrorEstimate.ToDouble();             // Richardson estimate |L_2N - L_N| / 15

        // unit sphere, colatitude/longitude (1, 0) and (3/2, 1): the great-circle angle
        var s = RiemannianMetric.UnitSphere().GeodesicDistance([1, 0], [3.Over(2), 1]);
        #endregion

        Assert.Equal(Math.Acosh(1.5), length, 8);
        Assert.True(Math.Abs(length - Math.Acosh(1.5)) <= 10 * error + 1e-13);
        Assert.Equal(Math.Acos(Math.Cos(1) * Math.Cos(1.5) + Math.Sin(1) * Math.Sin(1.5) * Math.Cos(1)), s.Length.ToDouble(), 8);
    }

    [Fact]
    public void CechNerveExample()
    {
        #region CechNerve
        // a hexagon covered by three arcs that meet in single points
        static SimplicialComplex Arc(int a, int b, int c) => SimplicialComplex.FromFacets([a, b], [b, c]);
        var circle = SimplicialComplex.FromFacets([0, 1], [1, 2], [2, 3], [3, 4], [4, 5], [5, 0]);

        SimplicialComplex nerve = circle.CechNerve(Arc(0, 1, 2), Arc(2, 3, 4), Arc(4, 5, 0));   // a triangle's boundary
        var cohomology = nerve.IntegerCohomology();                                             // Z, Z
        #endregion

        Assert.Equal(["Z", "Z"], cohomology.Select(h => h.ToString()));
    }

    [Fact]
    public void FourManifoldExample()
    {
        #region FourManifold
        bool sphere = SimplicialComplex.Sphere(4).IsCombinatorialManifold();            // true: links reduce to a simplex boundary
        var bouquet = SimplicialComplex.FromFacets([0, 1, 2, 3, 4], [0, 5, 6, 7, 8]);   // two 4-simplices with one common vertex
        bool singular = bouquet.IsCombinatorialManifold();                              // false
        #endregion

        Assert.True(sphere);
        Assert.False(singular);
    }
}
