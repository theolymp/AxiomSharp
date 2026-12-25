using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Topology;

namespace AxiomSharp.Topology.Tests;

public class FiniteTopologyTests
{
    private static FiniteTopology<char> Sierpinski() => new(['a', 'b'], [[], ['a'], ['a', 'b']]);

    [Fact]
    public void Sierpinski_Space_Properties()
    {
        // open sets: {}, {a}, {a,b}. Closed sets: {a,b}, {b}, {}.
        var s = Sierpinski();
        Assert.True(s.IsOpen(['a']));
        Assert.False(s.IsOpen(['b']));
        Assert.True(s.IsClosed(['b']));
        // closure of {a} = smallest closed set containing a = {a,b}
        Assert.Equal(new HashSet<char> { 'a', 'b' }, s.Closure(['a']));
        Assert.Empty(s.Interior(['b']));
        // boundary of {a} = closure \ interior = {a,b} \ {a} = {b}
        Assert.Equal(new HashSet<char> { 'b' }, s.Boundary(['a']));
        Assert.True(s.IsT0());
        Assert.False(s.IsT1());
        Assert.False(s.IsT2());
        Assert.True(s.IsConnected());
    }

    [Fact]
    public void Axioms_AreEnforced()
    {
        // {a} and {b} open but {a,b} missing: union not open
        Assert.Throws<ArgumentException>(() => new FiniteTopology<int>([1, 2, 3], [[], [1], [2], [1, 2, 3]]));
        // {1,2} and {2,3} open but their intersection {2} is not
        Assert.Throws<ArgumentException>(() => new FiniteTopology<int>([1, 2, 3], [[], [1, 2], [2, 3], [1, 2, 3], [1, 2, 3]]));
        // missing the empty set
        Assert.Throws<ArgumentException>(() => new FiniteTopology<int>([1, 2], [[1], [1, 2]]));
    }

    [Fact]
    public void Discrete_And_Indiscrete()
    {
        var d = FiniteTopology<int>.Discrete([1, 2, 3]);
        Assert.Equal(8, d.OpenSetCount);          // 2^3 subsets
        Assert.True(d.IsT2());
        Assert.False(d.IsConnected());
        Assert.Equal(3, d.ConnectedComponents().Count);
        var i = FiniteTopology<int>.Indiscrete([1, 2, 3]);
        Assert.Equal(2, i.OpenSetCount);
        Assert.False(i.IsT0());
        Assert.True(i.IsConnected());
    }

    [Fact]
    public void Generate_FromSubbasis_GivesCoarsestTopology()
    {
        // subbasis {1,2}, {2,3}: intersection {2}; unions give {1,2},{2,3},{2},{1,2,3},{} and {1,2}∪{2,3}=X
        var t = FiniteTopology<int>.Generate([1, 2, 3], [[1, 2], [2, 3]]);
        Assert.Equal(5, t.OpenSetCount);
        Assert.True(t.IsOpen([2]));
        Assert.False(t.IsOpen([1]));
        // 2 lies in every nonempty open set: any open set containing 1 or 3 contains 2, so {2} is dense
        Assert.Equal(new HashSet<int> { 1, 2, 3 }, t.Closure([2]));
    }

    [Fact]
    public void ConnectedComponents_OfDisjointUnion()
    {
        // two Sierpinski spaces side by side
        var t = new FiniteTopology<int>([1, 2, 3, 4], [[], [1], [1, 2], [3], [3, 4], [1, 3], [1, 2, 3], [1, 3, 4], [1, 2, 3, 4]]);
        Assert.False(t.IsConnected());
        var comps = t.ConnectedComponents();
        Assert.Equal(2, comps.Count);
        Assert.Contains(comps, c => c.SetEquals([1, 2]));
        Assert.Contains(comps, c => c.SetEquals([3, 4]));
    }

    [Fact]
    public void Continuity_And_Homeomorphism()
    {
        var s = Sierpinski();
        var t = new FiniteTopology<int>([0, 1], [[], [1], [0, 1]]);
        // a -> 1, b -> 0 is a homeomorphism (open {a} <-> open {1})
        Assert.True(s.IsHomeomorphism(t, c => c == 'a' ? 1 : 0));
        // swapped assignment maps open {1} back to the non-open {b}
        Assert.False(s.IsContinuous(t, c => c == 'a' ? 0 : 1));
        // identity from indiscrete to discrete is not continuous, the other direction is
        var disc = FiniteTopology<int>.Discrete([1, 2]);
        var indisc = FiniteTopology<int>.Indiscrete([1, 2]);
        Assert.False(indisc.IsContinuous(disc, x => x));
        Assert.True(disc.IsContinuous(indisc, x => x));
        Assert.False(disc.IsHomeomorphism(indisc, x => x));
    }

    [Fact]
    public void Subspace_Topology()
    {
        // subspace {b} of Sierpinski: opens {} and ({a} ∩ {b}) = {} and ({a,b} ∩ {b}) = {b}
        var sub = Sierpinski().Subspace(['b']);
        Assert.Equal(2, sub.OpenSetCount);
    }
}

public class MetricSpaceTests
{
    [Fact]
    public void Manhattan_And_Chebyshev_AreMetrics()
    {
        var pts = new[] { (R(0), R(0)), (R(1), R(2)), (R(3), R(1)), (R(-2), R(1)) };
        Assert.True(Metrics.Manhattan(pts).IsMetric());
        Assert.True(Metrics.Chebyshev(pts).IsMetric());
        // |1-0| + |2-0| = 3 (Manhattan); max(1, 2) = 2 (Chebyshev)
        Assert.Equal(new Rational(3), Metrics.Manhattan(pts).Distance(pts[0], pts[1]));
        Assert.Equal(new Rational(2), Metrics.Chebyshev(pts).Distance(pts[0], pts[1]));
    }

    private static Rational R(long n) => new(n);

    [Fact]
    public void SquaredDistance_ViolatesTriangleInequality()
    {
        // d(x,y) = (x-y)^2: d(0,2) = 4 > d(0,1) + d(1,2) = 2
        var space = new FiniteMetricSpace<int>([0, 1, 2], (x, y) => new Rational((x - y) * (x - y)));
        Assert.False(space.IsMetric());
        Assert.Contains(space.Violations(), v => v.Contains("triangle"));
    }

    [Fact]
    public void DegenerateAndAsymmetricDistances_AreReported()
    {
        var zero = new FiniteMetricSpace<int>([0, 1], (_, _) => Rational.Zero);
        Assert.Contains(zero.Violations(), v => v.Contains("distinct points"));
        var asym = new FiniteMetricSpace<int>([0, 1], (x, y) => x == y ? Rational.Zero : (x < y ? Rational.One : new Rational(2)));
        Assert.Contains(asym.Violations(), v => v.Contains("!="));
    }

    [Fact]
    public void Hamming_Balls_And_Topology()
    {
        var words = new[] { "000", "001", "010", "100", "011", "101", "110", "111" };
        var h = Metrics.Hamming(words);
        Assert.True(h.IsMetric());
        // open ball of radius 2 around 000 = words with weight < 2 = {000, 001, 010, 100}
        Assert.Equal(4, h.OpenBall("000", new Rational(2)).Count);
        Assert.Equal(7, h.ClosedBall("000", new Rational(2)).Count);
        Assert.Equal(new Rational(3), h.Diameter());
        // a finite metric space is discrete: the ball of radius 1/2 is a single point, so every subset is open
        Assert.Equal(1 << 8, h.Topology().OpenSetCount);
    }

    [Fact]
    public void DiscreteMetric_TopologyIsDiscrete()
    {
        var d = FiniteMetricSpace<int>.Discrete([1, 2, 3]);
        Assert.True(d.IsMetric());
        Assert.Equal(8, d.Topology().OpenSetCount);
        Assert.True(d.Topology().IsT2());
    }
}

public class SimplicialHomologyTests
{
    [Fact]
    public void Spheres_HaveExpectedHomology()
    {
        // boundary of the (n+1)-simplex: f_k = C(n+2, k+1); chi = 1 + (-1)^n; betti = (1,0,..,0,1) (n >= 1)
        var s2 = SimplicialComplex.Sphere(2);
        Assert.Equal([4, 6, 4], s2.FVector());
        Assert.Equal(2, s2.EulerCharacteristic());
        Assert.Equal([1, 0, 1], s2.BettiNumbers());
        var s1 = SimplicialComplex.Sphere(1);
        Assert.Equal(0, s1.EulerCharacteristic());
        Assert.Equal([1, 1], s1.BettiNumbers());
        Assert.Equal([1, 0, 0, 1], SimplicialComplex.Sphere(3).BettiNumbers());
        Assert.Equal([2], SimplicialComplex.Sphere(0).BettiNumbers());
    }

    [Fact]
    public void Simplex_IsContractible()
    {
        var d = SimplicialComplex.Simplex(3);
        Assert.Equal([4, 6, 4, 1], d.FVector());
        Assert.Equal(1, d.EulerCharacteristic());
        Assert.Equal([1, 0, 0, 0], d.BettiNumbers());
    }

    [Fact]
    public void Torus_Homology()
    {
        // 7 vertices, 21 edges, 14 triangles: chi = 7 - 21 + 14 = 0; betti = (1, 2, 1)
        var t = SimplicialComplex.Torus();
        Assert.Equal([7, 21, 14], t.FVector());
        Assert.Equal(0, t.EulerCharacteristic());
        Assert.Equal([1, 2, 1], t.BettiNumbers());
        Assert.True(t.BoundaryOfBoundaryIsZero());
        // chi = alternating sum of Betti numbers for every field
        Assert.Equal([1, 2, 1], t.BettiNumbers(2));
        Assert.Equal([1, 2, 1], t.BettiNumbers(3));
    }

    [Fact]
    public void ProjectivePlane_HasTorsionVisibleModTwo()
    {
        // H_1(RP^2; Z) = Z/2: invisible over Q (beta = 1,0,0), visible over Z/2 (beta = 1,1,1). chi = 6 - 15 + 10 = 1 both ways.
        var p = SimplicialComplex.ProjectivePlane();
        Assert.Equal([6, 15, 10], p.FVector());
        Assert.Equal(1, p.EulerCharacteristic());
        Assert.Equal([1, 0, 0], p.BettiNumbers());
        Assert.Equal([1, 1, 1], p.BettiNumbers(2));
        Assert.Equal([1, 0, 0], p.BettiNumbers(3));
    }

    [Fact]
    public void DisjointUnion_AndWedge()
    {
        var two = SimplicialComplex.FromFacets([0, 1], [2, 3]);
        Assert.Equal([2, 0], two.BettiNumbers());
        Assert.False(two.IsConnected());
        // two triangles (circles) sharing vertex 0: wedge of two circles, beta_1 = 2, chi = -1
        var wedge = SimplicialComplex.FromFacets([0, 1], [1, 2], [0, 2], [0, 3], [3, 4], [0, 4]);
        Assert.Equal([1, 2], wedge.BettiNumbers());
        Assert.Equal(-1, wedge.EulerCharacteristic());
        Assert.True(wedge.IsConnected());
    }

    [Fact]
    public void BoundaryMatrix_SignsOfTriangle()
    {
        // d[0,1,2] = [1,2] - [0,2] + [0,1]; rows are edges in lexicographic order [0,1],[0,2],[1,2]
        var m = SimplicialComplex.Simplex(2).BoundaryMatrix(2);
        Assert.Equal(1, m[0, 0]);
        Assert.Equal(-1, m[1, 0]);
        Assert.Equal(1, m[2, 0]);
        Assert.True(SimplicialComplex.Simplex(3).BoundaryOfBoundaryIsZero());
    }

    [Fact]
    public void InvalidInput_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new SimplicialComplex().Add(1, 1));
        Assert.Throws<ArgumentException>(() => SimplicialComplex.Sphere(1).BettiNumbers(4));
    }
}

public class RiemannianMetricTests
{
    private static Dictionary<string, Rational> At(params (string, double)[] v)
        => v.ToDictionary(p => p.Item1, p => Rational.FromDouble(p.Item2));

    private static void Near(double expected, AxiomSharp.Core.Expressions.Expression e, Dictionary<string, Rational> at)
        => Assert.True(Math.Abs(e.Evaluate(at).ToDouble() - expected) < 1e-9, $"{e} evaluated to {e.Evaluate(at).ToDouble()}, expected {expected}");

    [Fact]
    public void CurveLength_of_a_tiny_arc_is_not_zero()
    {
        // meridian theta = 1 + 10^-40 t, t in [0, 1], on the unit sphere: speed 10^-40 (speed^2 = 10^-80), length 10^-40
        var t = Expression.Variable("t");
        var e = Rational.Pow(10, -40);
        var length = RiemannianMetric.UnitSphere().CurveLength([1 + Expression.Constant(e) * t, Expression.Constant(0)], t, 0, 1, 4);
        Assert.True(Rational.Abs(length / e - 1) < Rational.Pow(10, -20));
    }

    [Fact]
    public void Sphere_ChristoffelSymbols()
    {
        // g = diag(1, sin^2 θ): Γ^θ_φφ = -sinθ cosθ, Γ^φ_θφ = cosθ/sinθ, all others 0
        var g = RiemannianMetric.UnitSphere();
        var gamma = g.Christoffel();
        var at = At(("theta", 1.0), ("phi", 0.3));
        Near(-Math.Sin(1) * Math.Cos(1), gamma[0, 1, 1], at);
        Near(Math.Cos(1) / Math.Sin(1), gamma[1, 0, 1], at);
        Near(Math.Cos(1) / Math.Sin(1), gamma[1, 1, 0], at);   // symmetric in the lower indices
        Near(0, gamma[0, 0, 0], at);
        Near(0, gamma[0, 0, 1], at);
        Near(0, gamma[1, 0, 0], at);
        Near(0, gamma[1, 1, 1], at);
    }

    [Fact]
    public void Sphere_ScalarCurvatureIsTwo()
    {
        // unit 2-sphere: Gaussian curvature K = 1, scalar curvature R = 2K = 2 (independent of the point)
        var g = RiemannianMetric.UnitSphere();
        Near(2, g.ScalarCurvature(), At(("theta", 0.7), ("phi", 0.0)));
        Near(2, g.ScalarCurvature(), At(("theta", 2.0), ("phi", 1.0)));
        // Ricci = K g: R_θθ = 1, R_φφ = sin^2 θ
        Near(1, g.Ricci()[0, 0], At(("theta", 1.1), ("phi", 0)));
        Near(Math.Sin(1.1) * Math.Sin(1.1), g.Ricci()[1, 1], At(("theta", 1.1), ("phi", 0)));
    }

    [Fact]
    public void HyperbolicPlane_ExactChristoffelAndCurvature()
    {
        // g = (dx² + dy²)/y²: Γ^x_xy = -1/y, Γ^y_xx = 1/y, Γ^y_yy = -1/y, Γ^y_xy = 0; K = -1 so R = -2
        var h = RiemannianMetric.HyperbolicPlane();
        var gm = h.Christoffel();
        var at = new Dictionary<string, Rational> { ["x"] = new Rational(3), ["y"] = new Rational(2) };
        Assert.Equal(new Rational(-1, 2), gm[0, 0, 1].Evaluate(at));
        Assert.Equal(new Rational(1, 2), gm[1, 0, 0].Evaluate(at));
        Assert.Equal(new Rational(-1, 2), gm[1, 1, 1].Evaluate(at));
        Assert.Equal(Rational.Zero, gm[1, 0, 1].Evaluate(at));
        Assert.Equal(new Rational(-2), h.ScalarCurvature().Evaluate(at));
    }

    [Fact]
    public void Polar_PlaneIsFlat()
    {
        // ds² = dr² + r² dt²: Γ^r_tt = -r, Γ^t_rt = 1/r; the plane is flat: R = 0
        var p = RiemannianMetric.Polar();
        var at = new Dictionary<string, Rational> { ["r"] = new Rational(5), ["t"] = new Rational(1, 3) };
        Assert.Equal(new Rational(-5), p.Christoffel()[0, 1, 1].Evaluate(at));
        Assert.Equal(new Rational(1, 5), p.Christoffel()[1, 0, 1].Evaluate(at));
        Assert.Equal(Rational.Zero, p.ScalarCurvature().Evaluate(at));
    }

    [Fact]
    public void Euclidean_HasVanishingConnection()
    {
        var e = RiemannianMetric.Euclidean(3);
        var at = new Dictionary<string, Rational> { ["x1"] = new Rational(1), ["x2"] = new Rational(2), ["x3"] = new Rational(3) };
        var gm = e.Christoffel();
        for (var k = 0; k < 3; k++)
        {
            for (var i = 0; i < 3; i++)
            {
                for (var j = 0; j < 3; j++)
                {
                    Assert.Equal(Rational.Zero, gm[k, i, j].Evaluate(at));
                }
            }
        }

        Assert.Equal(Rational.Zero, e.ScalarCurvature().Evaluate(at));
    }

    [Fact]
    public void NonSymmetricMetric_IsRejected()
    {
        var one = AxiomSharp.Core.Expressions.Expression.Constant(Rational.One);
        var zero = AxiomSharp.Core.Expressions.Expression.Constant(Rational.Zero);
        Assert.Throws<ArgumentException>(() => new RiemannianMetric(["u", "v"], new[,] { { one, one }, { zero, one } }));
    }
}
