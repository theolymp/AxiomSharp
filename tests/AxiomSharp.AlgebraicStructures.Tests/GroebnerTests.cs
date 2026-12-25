using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>
/// Multivariate polynomials, monomial orders, division and Gröbner bases. Expected bases are derived by hand in the comments
/// (explicit combinations of the generators and the S-polynomial check), not taken from the implementation.
/// </summary>
public class GroebnerTests
{
    [Fact]
    public void MonomialOrders_DifferOnATie()
    {
        // a = x y^5 z^2, b = x^4 y z^3 (both degree 8): grlex compares lexicographically (4 > 1: b > a);
        // grevlex looks at the last variable, the smaller z exponent wins (2 < 3: a > b); lex: b > a
        var a = new Monomial(1, 5, 2);
        var b = new Monomial(4, 1, 3);
        Assert.True(MonomialOrder.GradedLex.Compare(a, b) < 0);
        Assert.True(MonomialOrder.GradedReverseLex.Compare(a, b) > 0);
        Assert.True(MonomialOrder.Lex.Compare(a, b) < 0);
        // degree decides first in the graded orders: x^2 < x y^5, but lex puts x^2 first
        Assert.True(MonomialOrder.GradedLex.Compare(new Monomial(2, 0, 0), new Monomial(1, 5, 0)) < 0);
        Assert.True(MonomialOrder.Lex.Compare(new Monomial(2, 0, 0), new Monomial(1, 5, 0)) > 0);
    }

    [Fact]
    public void Division_QuotientsAndRemainder()
    {
        // f = x^2 y + x y^2 + y^2 by (xy - 1, y^2 - 1), lex x > y: q1 = x + y, q2 = 1, r = x + y + 1;
        // check: (x + y)(xy - 1) + (y^2 - 1) + x + y + 1 = x^2 y + x y^2 + y^2
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, "x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var f = x * x * y + x * y * y + y * y;
        var (q, r) = Groebner.Divide(f, [x * y - 1, y * y - 1]);
        Assert.Equal(x + y, q[0]);
        Assert.Equal(ring.One, q[1]);
        Assert.Equal(x + y + 1, r);
    }

    [Fact]
    public void ReducedBasis_Grlex()
    {
        // f1 = x^3 - 2xy, f2 = x^2 y - 2y^2 + x (grlex, x > y). By hand: x^2 = x f2 - y f1, xy = (x x^2 - f1)/2,
        // y^2 - x/2 = (y x^2 - f2)/2, and conversely f1 = x x^2 - 2 xy, f2 = y x^2 - 2(y^2 - x/2): same ideal.
        // S-polynomials: S(x^2, xy) = 0, LM(x^2), LM(y^2 - x/2) coprime, S(xy, y^2 - x/2) = x^2/2 -> 0: a reduced basis.
        var ring = new MultivariatePolynomialRing(MonomialOrder.GradedLex, "x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var g = Groebner.Basis([x.Power(3) - 2 * x * y, x * x * y - 2 * y * y + x]);
        Assert.Equal(new[] { y * y - new Rational(1, 2) * x, x * y, x * x }, g);
        Assert.True(Groebner.IsGroebnerBasis(g));
        Assert.False(Groebner.IsGroebnerBasis([x.Power(3) - 2 * x * y, x * x * y - 2 * y * y + x]));
    }

    [Fact]
    public void Membership_AndNormalForm()
    {
        // I = <x^2 - y, xy - 1>: x^3 - 1 = x (x^2 - y) + (xy - 1) lies in I; x - y does not, since it is non-zero at the
        // solution (w, w^2), w a primitive cube root of unity (x^3 = 1 follows from both equations)
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var ideal = new PolynomialIdeal(x * x - y, x * y - 1);
        Assert.True(ideal.Contains(x.Power(3) - 1));
        Assert.False(ideal.Contains(x - y));
        Assert.True(ideal.NormalForm(x.Power(3) * y + x * y).Equals(ideal.NormalForm(y + x * y)));
        Assert.True(ideal.IsZeroDimensional);
    }

    [Fact]
    public void Solve_RationalSolutions()
    {
        // x^2 + y^2 = 5, xy = 2: the lex eliminant is y^4 - 5y^2 + 4 = (y^2 - 1)(y^2 - 4), and x = 2/y:
        // (1, 2), (2, 1), (-1, -2), (-2, -1)
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var solution = new PolynomialIdeal(x * x + y * y - 5, x * y - 2).Solve();
        Assert.True(solution.IsComplete);
        var points = solution.Solutions.Select(s => (s["x"], s["y"])).ToHashSet();
        Assert.Equal(new HashSet<(Rational, Rational)> { (1, 2), (2, 1), (-1, -2), (-2, -1) }, points);
        var lex = new MultivariatePolynomialRing(MonomialOrder.Lex, "x", "y");
        Assert.Contains(lex.FromExpression(Expression.Variable("y").Power(4) - 5 * Expression.Variable("y").Power(2) + 4), solution.LexicographicBasis);
    }

    [Fact]
    public void Solve_ThreeVariables()
    {
        // x + y + z = 6, xy + yz + zx = 11, xyz = 6: x, y, z are the roots of t^3 - 6t^2 + 11t - 6 = (t-1)(t-2)(t-3)
        // (Vieta), so the solutions are the 6 permutations of (1, 2, 3)
        var ring = new MultivariatePolynomialRing("x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var solution = new PolynomialIdeal(x + y + z - 6, x * y + y * z + z * x - 11, x * y * z - 6).Solve();
        Assert.True(solution.IsComplete);
        Assert.Equal(6, solution.Solutions.Count);
        Assert.All(solution.Solutions, s => Assert.Equal(new HashSet<Rational> { 1, 2, 3 }, new HashSet<Rational> { s["x"], s["y"], s["z"] }));
    }

    [Fact]
    public void Solve_IrrationalRoots_AreExactNumberFieldElements()
    {
        // x^2 = 2, y = x: no rational point; the two solutions (±√2, ±√2) form one family over Q(θ), θ^2 = 2, with x = y = θ
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var system = new[] { x * x - 2, y - x };
        var solution = new PolynomialIdeal(system).Solve();
        Assert.Empty(solution.Solutions);
        Assert.True(solution.IsComplete);
        Assert.Equal(2, solution.Count);
        var family = Assert.Single(solution.AlgebraicSolutions);
        Assert.Equal(Polynomial.Of(-2, 0, 1), family.MinimalPolynomial);
        Assert.Equal(family.Field.Generator, family.Coordinates["x"]);
        Assert.Equal(family.Field.Generator, family.Coordinates["y"]);
        Assert.All(system, f => Assert.True(family.Evaluate(f).IsZero));
        // the conjugate points are exact radicals: x = y = -√2 and x = y = √2
        var points = family.Points();
        Assert.Equal(2, points.Count);
        Assert.All(points, p => Assert.True(p["x"].IsExact && p["x"].Exact == p["y"].Exact));
        Assert.All(points, p => Assert.Equal(AlgebraicNumber.Of(2), p["x"].Exact!.Value * p["x"].Exact!.Value));
    }

    [Fact]
    public void Solve_NoVariableSeparates_UsesALinearForm()
    {
        // x^2 = 2, y^2 = 3: four points (±√2, ±√3). Neither x nor y separates them; u = x + y does, with minimal polynomial
        // prod (u ∓ √2 ∓ √3) = u^4 - 10u^2 + 1 (irreducible). From θ = √2 + √3: θ^3 = 11√2 + 9√3, so
        // x = √2 = (θ^3 - 9θ)/2 and y = √3 = (11θ - θ^3)/2.
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var ideal = new PolynomialIdeal(x * x - 2, y * y - 3);
        Assert.Equal(4, ideal.QuotientDimension);
        Assert.Equal(Polynomial.Of(1, 0, -10, 0, 1), ideal.MinimalPolynomial(x + y));
        Assert.Equal(Polynomial.Of(-2, 0, 1), ideal.MinimalPolynomial(x));
        var solution = ideal.Solve();
        Assert.True(solution.IsComplete);
        Assert.Empty(solution.Solutions);
        var family = Assert.Single(solution.AlgebraicSolutions);
        Assert.Equal(4, family.Count);
        Assert.Equal(Polynomial.Of(1, 0, -10, 0, 1), family.MinimalPolynomial);
        Assert.Equal(new Rational[] { 0, new(-9, 2), 0, new(1, 2) }, family.Coordinates["x"].Coefficients);
        Assert.Equal(new Rational[] { 0, new(11, 2), 0, new(-1, 2) }, family.Coordinates["y"].Coefficients);
        // the roots of u^4 - 10u^2 + 1 are approximated; the coordinates carry a guaranteed radius
        var points = family.Points(EvaluationContext.Empty.WithDigits(20));
        Assert.Equal(4, points.Count);
        var bound = new Rational(1, System.Numerics.BigInteger.Pow(10, 20));
        foreach (var p in points)
        {
            Assert.True(p["x"].ErrorBound <= bound && p["y"].ErrorBound <= bound);
            Assert.True(p["x"].IsReal && p["y"].IsReal);
            // |x^2 - 2| <= (2|x| + r) r for an approximation within r
            Assert.True(Rational.Abs(p["x"].Real * p["x"].Real - 2) < 4 * p["x"].ErrorBound + bound);
            Assert.True(Rational.Abs(p["y"].Real * p["y"].Real - 3) < 4 * p["y"].ErrorBound + bound);
        }
        // all four sign combinations occur
        Assert.Equal(4, points.Select(p => (p["x"].Real > 0, p["y"].Real > 0)).Distinct().Count());
    }

    [Fact]
    public void Solve_MixedRationalAndAlgebraic_WithMultipleRoots()
    {
        // (x^2 - 2)^2 (x - 1) = 0, y = x^2: the double roots ±√2 count once, so there are three points (1, 1), (±√2, 2).
        // The radical is <(x^2 - 2)(x - 1), y - x^2>.
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var solution = new PolynomialIdeal((x * x - 2).Power(2) * (x - 1), y - x * x).Solve();
        Assert.True(solution.IsComplete);
        Assert.Equal(3, solution.Count);
        var point = Assert.Single(solution.Solutions);
        Assert.Equal((Rational)1, point["x"]);
        Assert.Equal((Rational)1, point["y"]);
        var family = Assert.Single(solution.AlgebraicSolutions);
        Assert.Equal(2, family.Count);
        Assert.Equal(family.Field.FromRational(2), family.Coordinates["y"]);
        Assert.Equal(family.Field.FromRational(2), family.Coordinates["x"] * family.Coordinates["x"]);
    }

    [Fact]
    public void Solve_CircleAndHyperbola_IrrationalCoordinates()
    {
        // x^2 + y^2 = 4, x y = 1: x^2 + 1/x^2 = 4 gives x^4 - 4x^2 + 1 = 0 (irreducible: x^2 = 2 ± √3), y = 1/x = 4x - x^3
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var system = new[] { x * x + y * y - 4, x * y - 1 };
        var solution = new PolynomialIdeal(system).Solve();
        Assert.Equal(4, solution.Count);
        var family = Assert.Single(solution.AlgebraicSolutions);
        Assert.All(system, f => Assert.True(family.Evaluate(f).IsZero));
        var k = new AlgebraicNumberField(family.Field);
        Assert.Equal(Polynomial.Of(1, 0, -4, 0, 1), k.MinimalPolynomial(family.Coordinates["x"]));
        Assert.Equal(k.One, family.Coordinates["x"] * family.Coordinates["y"]);
        // x^2 = 2 ± √3 > 0 for both signs: four real points
        Assert.All(family.Points(), p => Assert.True(p["x"].IsReal));
    }

    [Fact]
    public void InconsistentSystem_IsTheWholeRing()
    {
        // x = 0 and x = 1 together: 1 = x - (x - 1) lies in the ideal
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var ideal = new PolynomialIdeal(x * ring.Variable("y"), x, x - 1);
        Assert.True(ideal.IsWholeRing);
        Assert.Equal(new[] { ring.One }, ideal.GroebnerBasis);
        var solution = ideal.Solve();
        Assert.Empty(solution.Solutions);
        Assert.True(solution.IsComplete);
    }

    [Fact]
    public void Eliminate_TwistedCubic()
    {
        // x = t, y = t^2, z = t^3: eliminating t gives the ideal of the twisted cubic, <y - x^2, z - x^3>
        // (substitute t = x in the generators)
        var ring = new MultivariatePolynomialRing("t", "x", "y", "z");
        var (t, x, y, z) = (ring.Variable("t"), ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var eliminated = new PolynomialIdeal(x - t, y - t * t, z - t.Power(3)).Eliminate("t");
        Assert.Equal(new[] { "x", "y", "z" }, eliminated.Ring.Variables);
        var target = eliminated.Ring;
        var (X, Y, Z) = (target.Variable("x"), target.Variable("y"), target.Variable("z"));
        Assert.Equal(new PolynomialIdeal(Y - X * X, Z - X.Power(3)), eliminated);
        Assert.True(eliminated.Contains(X * Z - Y * Y));     // x t^3 = (t^2)^2
    }

    [Fact]
    public void SumProductIntersectionRadical()
    {
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var ix = new PolynomialIdeal(x);
        var iy = new PolynomialIdeal(y);
        // <x> ∩ <y> = <x> <y> = <xy> (x and y are coprime); <x> + <y> = <x, y>
        Assert.Equal(new PolynomialIdeal(x * y), ix.Intersect(iy));
        Assert.Equal(new PolynomialIdeal(x * y), ix * iy);
        Assert.Equal(new PolynomialIdeal(x, y), ix + iy);
        // <x^2> ∩ <x y> = <x^2 y>: the monomials divisible by both x^2 and xy
        Assert.Equal(new PolynomialIdeal(x * x * y), new PolynomialIdeal(x * x).Intersect(new PolynomialIdeal(x * y)));
        // x lies in the radical of <x^2, y^3> but not in the ideal
        var i = new PolynomialIdeal(x * x, y.Power(3));
        Assert.True(i.RadicalContains(x + y));
        Assert.False(i.Contains(x + y));
        Assert.False(i.RadicalContains(x + 1));
    }

    [Fact]
    public void Cyclic4_IsPositiveDimensional()
    {
        // cyclic 4-roots: the solution set contains the curves (a, -1/a, -a, 1/a) -> infinitely many points
        var ring = new MultivariatePolynomialRing("a", "b", "c", "d");
        var (a, b, c, d) = (ring.Variable("a"), ring.Variable("b"), ring.Variable("c"), ring.Variable("d"));
        var ideal = new PolynomialIdeal(a + b + c + d, a * b + b * c + c * d + d * a,
            a * b * c + b * c * d + c * d * a + d * a * b, a * b * c * d - 1);
        Assert.True(Groebner.IsGroebnerBasis(ideal.GroebnerBasis));
        Assert.All(ideal.Generators, g => Assert.True(ideal.Contains(g)));
        Assert.False(ideal.IsZeroDimensional);
        Assert.Throws<InvalidOperationException>(() => ideal.Solve());
        // the curve point a = 2: (2, -1/2, -2, 1/2) satisfies every basis element
        Assert.All(ideal.GroebnerBasis, g => Assert.Equal(Rational.Zero,
            g.Evaluate(("a", 2), ("b", new Rational(-1, 2)), ("c", -2), ("d", new Rational(1, 2)))));
    }

    [Fact]
    public void ExpressionRoundTrip_AndEvaluation()
    {
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, "x", "y");
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var p = ring.FromExpression((x + y).Power(2) - 3 * x / 2);
        Assert.Equal("x^2 + 2*x*y - 3/2*x + y^2", p.ToString());
        Assert.Equal(ring.FromExpression(p.ToExpression()), p);
        // (1 + 2)^2 - 3/2 = 15/2
        Assert.Equal(new Rational(15, 2), p.Evaluate(("x", 1), ("y", 2)));
        Assert.Throws<ArgumentException>(() => ring.FromExpression(x * Expression.Variable("z")));
    }

    [Fact]
    public void Buchberger_ReportsSteps()
    {
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, "x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var captured = Steps.Capture(() => Groebner.Basis([x * x + y * y - 1, x - y]));
        Assert.Contains("Reduced Gröbner basis", captured.Steps.ToString());
        // x - y and y^2 - 1/2 (substitute x = y into the circle)
        Assert.Equal(new[] { y * y - new Rational(1, 2), x - y }, captured.Value);
    }

    [Fact]
    public void F4_TwistedCubicBasisByHand()
    {
        // grevlex, x > y > z: from y - x^2 and z - x^3: x (x^2 - y) - (x^3 - z) = -(x y - z), and
        // y (x^2 - y) - x (x y - z) = x z - y^2, so the reduced basis is {y^2 - x z, x y - z, x^2 - y}
        // (all S-polynomials of these three reduce to 0)
        var ring = new MultivariatePolynomialRing(MonomialOrder.GradedReverseLex, "x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var f4 = Groebner.Basis([y - x * x, z - x.Power(3)], GroebnerAlgorithm.F4);
        Assert.Equal(new HashSet<MultivariatePolynomial<Rational>> { y * y - x * z, x * y - z, x * x - y }, f4.ToHashSet());
    }

    [Fact]
    public void F4_AgreesWithBuchberger()
    {
        // the reduced Gröbner basis is unique, so both algorithms must return the same list; Katsura-3 has 2^3 = 8 solutions
        // counted with multiplicity (Bezout bound 1 * 2 * 2 * 2 attained), cyclic-4 is one-dimensional
        var ring = new MultivariatePolynomialRing(MonomialOrder.GradedReverseLex, "a", "b", "c", "d");
        var (a, b, c, d) = (ring.Variable("a"), ring.Variable("b"), ring.Variable("c"), ring.Variable("d"));
        MultivariatePolynomial<Rational>[] katsura =
        [
            a + 2 * b + 2 * c + 2 * d - 1,
            a * a + 2 * b * b + 2 * c * c + 2 * d * d - a,
            2 * a * b + 2 * b * c + 2 * c * d - b,
            2 * a * c + b * b + 2 * b * d - c,
        ];
        MultivariatePolynomial<Rational>[] cyclic =
        [
            a + b + c + d, a * b + b * c + c * d + d * a, a * b * c + b * c * d + c * d * a + d * a * b, a * b * c * d - 1,
        ];
        foreach (var system in new[] { katsura, cyclic })
        {
            var f4 = Groebner.Basis(system, GroebnerAlgorithm.F4);
            Assert.Equal(Groebner.Basis(system), f4);
            Assert.True(Groebner.IsGroebnerBasis(f4));
        }
        Assert.Equal(8, new PolynomialIdeal(ring, katsura).QuotientDimension);
        Assert.False(new PolynomialIdeal(ring, cyclic).IsZeroDimensional);
        // lex order and an inconsistent system
        var lex = ring.WithOrder(MonomialOrder.Lex);
        Assert.Equal(Groebner.Basis(katsura.Select(lex.Embed)), Groebner.Basis(katsura.Select(lex.Embed), GroebnerAlgorithm.F4));
        Assert.Equal(new[] { ring.One }, Groebner.Basis([a * b - 1, a], GroebnerAlgorithm.F4));
    }

    [Fact]
    public void Basis_OverPrimeField()
    {
        // GF(7)[x, y], lex: x^2 + y^2 - 1 with x = y gives 2y^2 = 1, y^2 = 2^{-1} = 4 = -3, so G = {y^2 + 3, x - y}
        var f7 = AxiomSharp.Core.Algebra.WitnessField<GF<P7>, AxiomSharp.Core.Algebra.ElementField<GF<P7>>>.Instance;
        var ring = new MultivariatePolynomialRing<GF<P7>>(f7, MonomialOrder.Lex, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var generators = new[] { x * x + y * y - (GF<P7>)1, x - y };
        var expected = new[] { y * y + (GF<P7>)3, x - y };
        Assert.Equal(expected, Groebner.Basis(generators));
        Assert.Equal(expected, Groebner.Basis(generators, GroebnerAlgorithm.F4));
        Assert.True(Groebner.IsGroebnerBasis(expected));
    }

    [Fact]
    public void Basis_NeedsAField()
    {
        // over Z the leading coefficient 2 has no inverse
        var z = AxiomSharp.Core.Algebra.WitnessRing<System.Numerics.BigInteger, AxiomSharp.Core.Algebra.RingOf<System.Numerics.BigInteger>>.Instance;
        var ring = new MultivariatePolynomialRing<System.Numerics.BigInteger>(z, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        Assert.Throws<InvalidOperationException>(() => Groebner.Basis([2 * x + y, x * y - 1]));
    }

    [Fact]
    public void Ideal_OverPrimeField()
    {
        // GF(7)[x, y]: I = <x - y, y^2 - 2>; eliminating y leaves x^2 - 2, and x^2 - 2 lies in I; 3 = sqrt(2) mod 7 (9 = 2)
        var f7 = AxiomSharp.Core.Algebra.WitnessField<GF<P7>, AxiomSharp.Core.Algebra.ElementField<GF<P7>>>.Instance;
        var ring = new MultivariatePolynomialRing<GF<P7>>(f7, MonomialOrder.Lex, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var ideal = new PolynomialIdeal<GF<P7>>(x - y, y * y - (GF<P7>)2);
        Assert.True(ideal.Contains(x * x - (GF<P7>)2));
        Assert.True(ideal.IsZeroDimensional);
        Assert.Equal(2, ideal.QuotientDimension);
        var eliminated = ideal.Eliminate("y");
        Assert.Equal("x^2 + 5", Assert.Single(eliminated.GroebnerBasis).ToString());
        // (x - 3)(x + 3) = x^2 - 9 = x^2 - 2: the ideal is <x - 3, y - 3> ∩ <x + 3, y + 3>
        var a = new PolynomialIdeal<GF<P7>>(x - (GF<P7>)3, y - (GF<P7>)3);
        var b = new PolynomialIdeal<GF<P7>>(x + (GF<P7>)3, y + (GF<P7>)3);
        Assert.Equal(ideal, a.Intersect(b));
    }

    [Fact]
    public void GcdAndLcm_OverPrimeField()
    {
        // GF(7)[x, y]: a = (x + y)(x - 2y), b = (x + y)(y + 3); gcd = x + y, lcm = (x + y)(x - 2y)(y + 3)
        var f7 = AxiomSharp.Core.Algebra.WitnessField<GF<P7>, AxiomSharp.Core.Algebra.ElementField<GF<P7>>>.Instance;
        var ring = new MultivariatePolynomialRing<GF<P7>>(f7, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var g = x + y;
        var a = g * (x - (GF<P7>)2 * y);
        var b = g * (y + (GF<P7>)3);
        Assert.Equal(g, MultivariatePolynomials.Gcd(a, b));
        Assert.Equal((g * (x - (GF<P7>)2 * y) * (y + (GF<P7>)3)).MakeMonic(), MultivariatePolynomials.Lcm(a, b));
        Assert.Equal(ring.One, MultivariatePolynomials.Gcd(x - (GF<P7>)2 * y, y + (GF<P7>)3));
        Assert.Equal(a.MakeMonic(), MultivariatePolynomials.Gcd(a, ring.Zero));
    }

    [Fact]
    public void PolynomialRing_OverAWitnessDomain()
    {
        // the computational GF(7) works with the finite-field algorithms: x^2 + 1 is irreducible mod 7 (-1 is no square),
        // x^2 - 2 = (x - 3)(x + 3) since 3^2 = 9 = 2
        var f7 = AxiomSharp.Core.Algebra.WitnessField<GF<P7>, AxiomSharp.Core.Algebra.ElementField<GF<P7>>>.Instance;
        Assert.Equal(7, f7.Cardinality);
        Assert.Equal(7, ((AxiomSharp.Core.Algebra.ICoefficientRing<GF<P7>>)f7).Elements.Count());
        var ring = new PolynomialRing<GF<P7>>(f7);
        Assert.Single(ring.Factor(ring.Create((GF<P7>)1, (GF<P7>)0, (GF<P7>)1)).Factors);
        var split = ring.Factor(ring.Create((GF<P7>)(-2), (GF<P7>)0, (GF<P7>)1));
        Assert.Equal(2, split.Factors.Count);
        Assert.All(split.Factors, f => Assert.Equal(1, f.Factor.Degree));
    }

    [Fact]
    public void MultivariateFactor_OverPrimeField()
    {
        // GF(7)[x, y]: f = 3 (x + y)^2 (x y + 2) (y - 3)
        var f7 = AxiomSharp.Core.Algebra.WitnessField<GF<P7>, AxiomSharp.Core.Algebra.ElementField<GF<P7>>>.Instance;
        var ring = new MultivariatePolynomialRing<GF<P7>>(f7, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var a = x + y;
        var b = x * y + (GF<P7>)2;
        var c = y - (GF<P7>)3;
        var f = (GF<P7>)3 * a * a * b * c;
        var result = MultivariatePolynomials.Factor(f);
        Assert.True(result.IsComplete);
        Assert.Equal((GF<P7>)3, result.Unit);
        Assert.Equal(3, result.Factors.Count);
        Assert.Contains(result.Factors, p => p.Factor == a && p.Multiplicity == 2);
        Assert.Contains(result.Factors, p => p.Factor == b.MakeMonic() && p.Multiplicity == 1);
        Assert.Contains(result.Factors, p => p.Factor == c && p.Multiplicity == 1);
        var product = result.Factors.Aggregate(ring.Constant(result.Unit), (acc, p) => acc * p.Factor.Power(p.Multiplicity));
        Assert.Equal(f, product);
    }

    [Fact]
    public void FluentSystem_ThreeEquationsAndErrors()
    {
        var (x, y, z) = (Expression.Variable("x"), Expression.Variable("y"), Expression.Variable("z"));
        // elementary symmetric functions 6, 11, 6: the solutions are the 6 permutations of (1, 2, 3)
        var s = (x + y + z - 6, x * y + y * z + z * x - 11, x * y * z - 6).Solve(x, y, z);
        Assert.Equal(6, s.Solutions.Count);
        Expression[] line = [x - y, 2 * x - 2 * y];
        Assert.Throws<InvalidOperationException>(() => line.Solve(x, y));                                   // a whole line
        Assert.Throws<ArgumentException>(() => (x - z, y - 1).Solve(x, y));                                 // z is no unknown
        Assert.Throws<ArgumentException>(() => (new FunctionExpression("sin", x), y - 1).Solve(x, y));     // not polynomial
    }

    // three dense quadratics in three variables, coefficients of 1, x, x^2, xy, xz, y, y^2, yz, z, z^2 in this order
    private static MultivariatePolynomial<Rational>[] DenseQuadrics(MultivariatePolynomialRing<Rational> ring)
    {
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        MultivariatePolynomial<Rational>[] monomials = [ring.One, x, x * x, x * y, x * z, y, y * y, y * z, z, z * z];
        int[][] coefficients =
        [
            [3, -1, 4, 1, -5, 2, -2, 5, 3, -4],
            [-2, 5, 1, -3, 2, 4, 3, -1, -5, 1],
            [1, 2, -4, 5, 3, -3, 1, 2, 4, 5],
        ];
        return [.. coefficients.Select(row => row.Zip(monomials).Aggregate(ring.Zero, (sum, t) => sum + t.First * t.Second))];
    }

    [Theory]
    [InlineData(GroebnerAlgorithm.Buchberger)]
    [InlineData(GroebnerAlgorithm.F4)]
    public void Lex_DenseQuadrics_ConvertedBasis(GroebnerAlgorithm algorithm)
    {
        // Generic dense quadrics meet in 2^3 = 8 distinct points (Bezout) with distinct z, so the lex basis has the shape
        // {p(z), y - g(z), x - h(z)} with deg p = 8. Checks independent of the conversion: <G> = I (the generators reduce
        // to 0 modulo G, and G reduces to 0 modulo the grevlex basis of I), all S-polynomials reduce to 0, G is monic.
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, "x", "y", "z");
        var f = DenseQuadrics(ring);
        var g = Groebner.Basis(f, algorithm);
        Assert.Equal(new[] { new Monomial(0, 0, 8), new Monomial(0, 1, 0), new Monomial(1, 0, 0) }, g.Select(p => p.LeadingMonomial));
        Assert.All(g, p => Assert.Equal(Rational.One, p.LeadingCoefficient));
        Assert.All(g.Skip(1), p => Assert.All(p.Terms.Skip(1), t => Assert.Equal(t.Monomial[2], t.Monomial.TotalDegree)));
        Assert.All(f, p => Assert.True(Groebner.NormalForm(p, g).IsZero));
        Assert.True(Groebner.IsGroebnerBasis(g));

        var graded = ring.WithOrder(MonomialOrder.GradedReverseLex);
        var reference = Groebner.Basis(f.Select(graded.Embed));
        Assert.All(g, p => Assert.True(Groebner.NormalForm(graded.Embed(p), reference).IsZero));
    }

    [Fact]
    public void Solve_And_Eliminate_DenseQuadrics()
    {
        // 8 = 2^3 solutions (Bezout); the eliminant of x and y has degree 8 in z
        var ring = new MultivariatePolynomialRing("x", "y", "z");
        var ideal = new PolynomialIdeal(ring, DenseQuadrics(ring));
        var solution = ideal.Solve();
        Assert.True(solution.IsComplete);
        Assert.Equal(8, solution.Count);
        Assert.All(solution.AlgebraicSolutions, s => Assert.All(ideal.Generators, f => Assert.True(s.Evaluate(f).IsZero)));
        var eliminant = Assert.Single(ideal.Eliminate("x", "y").Generators);
        Assert.Equal(8, eliminant.TotalDegree);
    }

    [Fact]
    public void Lex_Conversion_SmallCases()
    {
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        // y = x^2 and x y = 1 give x^3 = 1, hence y^2 = x^4 = x and y^3 = x^6 = 1: {y^3 - 1, x - y^2}
        Assert.Equal(new[] { y.Power(3) - 1, x - y * y }, Groebner.Basis([x * x - y, x * y - 1]));
        // a fourfold point: y (x^2 - y^2) - x (x y) = -y^3, so {y^3, x y, x^2 - y^2} with standard monomials 1, y, y^2, x
        Assert.Equal(new[] { y.Power(3), x * y, x * x - y * y }, Groebner.Basis([x * x - y * y, x * y]));
        // (x y - 1) - (x y - 2) = 1: the whole ring
        Assert.Equal(new[] { ring.One }, Groebner.Basis([x * y - 1, x * y - 2]));
    }

    [Fact]
    public void Lex_PositiveDimension_StaysDirect()
    {
        // S(x y - z, x z - y) = z (x y - z) - y (x z - y) = y^2 - z^2, and S(x y - z, y^2 - z^2) = -z (x z - y) -> 0.
        // The solutions contain the line y = z = 0, so there is no finite quotient to convert in.
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, "x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var captured = Steps.Capture(() => Groebner.Basis([x * y - z, x * z - y]));
        Assert.Equal(new[] { y * y - z * z, x * z - y, x * y - z }, captured.Value);
        Assert.DoesNotContain("grevlex", captured.Steps.ToString());
    }

    [Fact]
    public void Lex_Conversion_OverAFiniteField_AndSteps()
    {
        // as over Q: {y^3 - 1, x - y^2}, now with coefficients in GF(7), where -1 = 6
        var f7 = AxiomSharp.Core.Algebra.WitnessField<GF<P7>, AxiomSharp.Core.Algebra.ElementField<GF<P7>>>.Instance;
        var ring = new MultivariatePolynomialRing<GF<P7>>(f7, MonomialOrder.Lex, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var captured = Steps.Capture(() => Groebner.Basis([x * x - y, x * y - (GF<P7>)1]));
        Assert.Equal(new[] { y.Power(3) - (GF<P7>)1, x - y * y }, captured.Value);
        Assert.Contains("FGLM", captured.Steps.ToString());
    }
}
