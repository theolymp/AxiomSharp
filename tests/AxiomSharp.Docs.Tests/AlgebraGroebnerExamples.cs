using System.Numerics;
using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the multivariate polynomial, Gröbner basis and lattice sections of docs/modules/algebraic-structures.md.</summary>
public class AlgebraGroebnerExamples
{
    [Fact]
    public void ParametricRankCases()
    {
        #region ParametricRankCases
        var a = Var.New();
        var b = Var.New();
        Expression C(int n) => n;
        // det [[a,1,1],[1,b,1],[1,1,1]] = (a - 1)(b - 1); all 2x2 minors vanish only at a = b = 1
        var m = new AxiomSharp.LinearAlgebra.Matrix(new[,] { { a, C(1), C(1) }, { C(1), b, C(1) }, { C(1), C(1), C(1) } });
        var cases = ParametricLinearAlgebra.RankCases(m, a, b);
        // rank 3: no equation; rank 2: a b - a - b + 1 = 0 but not a = b = 1; rank 1: a - 1 = 0, b - 1 = 0
        int rankAt = cases.Single(c => c.Contains(a.Is(1), b.Is(7))).Rank;      // 2
        #endregion

        Assert.Equal([3, 2, 1], cases.Select(c => c.Rank));
        Assert.Equal(2, rankAt);
        Assert.Equal(1, cases.Single(c => c.Contains(("a", 1), ("b", 1))).Rank);
        Assert.Equal(3, cases.Single(c => c.Contains(("a", 2), ("b", 3))).Rank);
    }

    [Fact]
    public void GroebnerBasisAndMembership()
    {
        #region GroebnerBasisAndMembership
        var ring = new MultivariatePolynomialRing(MonomialOrder.GradedLex, "x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");
        var f1 = x.Power(3) - 2 * x * y;
        var f2 = x * x * y - 2 * y * y + x;

        // reduced Groebner basis for grlex: { y^2 - 1/2 x, x y, x^2 }
        var basis = Groebner.Basis([f1, f2]);

        // ideal membership by the normal form: x^2 = x f2 - y f1 lies in the ideal, x + y does not
        var ideal = new PolynomialIdeal(f1, f2);
        bool inIdeal = ideal.Contains(x * x);
        bool notInIdeal = ideal.Contains(x + y);
        var normalForm = ideal.NormalForm(y.Power(3));          // y^3 = y (y^2 - x/2) + (1/2) x y  ->  0
        #endregion

        Assert.Equal("y^2 - 1/2*x, x*y, x^2", string.Join(", ", basis));
        Assert.True(inIdeal);
        Assert.False(notInIdeal);
        Assert.True(normalForm.IsZero);
    }

    [Fact]
    public void DecomposePositiveDimension()
    {
        #region DecomposePositiveDimension
        // x y = x z = 0: the plane x = 0 together with the line y = z = 0
        var ring = new MultivariatePolynomialRing("x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var set = new PolynomialIdeal(x * y, x * z).Decompose();   // dimension 2, two cells

        // a x = b has x = b / a for a != 0; the cell for a = 0 needs b = 0 and leaves x free
        var p = new MultivariatePolynomialRing("x", "a", "b");
        var line = new PolynomialIdeal(p.Variable("a") * p.Variable("x") - p.Variable("b")).Decompose();
        var xOfAB = line.Cells[0].Parametrisation!["x"];           // b / a
        #endregion

        Assert.Equal(2, set.Dimension);
        Assert.True(set.Contains(("x", 0), ("y", 3), ("z", -1)));
        Assert.True(set.Contains(("x", 5), ("y", 0), ("z", 0)));
        Assert.False(set.Contains(("x", 1), ("y", 1), ("z", 0)));
        Assert.Equal(new Rational(3, 2), xOfAB.Evaluate(("a", 2), ("b", 3)));
    }

    [Fact]
    public void SolvePolynomialSystem()
    {
        #region SolvePolynomialSystem
        // shortest form, with ordinary expressions: each entry of the tuple is an equation f = 0
        var (a, b) = (Expression.Variable("a"), Expression.Variable("b"));
        var direct = (a * a + b * b - 5, a * b - 2).Solve(a, b);     // (a, b) = (1, 2), (2, 1), (-1, -2), (-2, -1)

        var ring = new MultivariatePolynomialRing("x", "y");
        var X = ring.Variable("x");
        var Y = ring.Variable("y");

        // x^2 + y^2 = 5, x y = 2: the lex basis contains the eliminant y^4 - 5 y^2 + 4 = (y^2 - 1)(y^2 - 4)
        var system = new PolynomialIdeal(X * X + Y * Y - 5, X * Y - 2);
        var solution = system.Solve();                        // (1, 2), (2, 1), (-1, -2), (-2, -1)

        // eliminating t from x = t^2, y = t^3 gives the implicit equation of the cusp
        var t = Var.New();
        var x = Var.New();
        var y = Var.New();
        var withT = new MultivariatePolynomialRing(t, x, y);
        var cusp = new PolynomialIdeal(withT.FromExpression(x - t * t), withT.FromExpression(y - Expression.Pow(t, 3)))
            .Eliminate(t);                                    // < x^3 - y^2 >
        #endregion

        Assert.True(direct.IsComplete);
        Assert.Equal(4, direct.Solutions.Count);
        Assert.Contains(direct.Solutions, p => p["a"] == 1 && p["b"] == 2);
        Assert.True(solution.IsComplete);
        Assert.Equal(4, solution.Solutions.Count);
        Assert.Contains(solution.Solutions, s => s["x"] == 1 && s["y"] == 2);
        Assert.Contains(solution.Solutions, s => s["x"] == -2 && s["y"] == -1);
        Assert.Single(cusp.GroebnerBasis);
        var c = cusp.Ring;
        Assert.Equal((c.Variable("x").Power(3) - c.Variable("y").Power(2)).MakeMonic(), cusp.GroebnerBasis[0]);
    }

    [Fact]
    public void SolveAlgebraicSolutions()
    {
        #region SolveAlgebraicSolutions
        var ring = new MultivariatePolynomialRing("x", "y");
        var x = ring.Variable("x");
        var y = ring.Variable("y");

        // x^2 + y^2 = 4, x y = 1: four irrational points. y is a root of the irreducible y^4 - 4y^2 + 1,
        // and x = 1/y = 4y - y^3, so the solutions are (4θ - θ^3, θ) for the four roots θ.
        var solution = new PolynomialIdeal(x * x + y * y - 4, x * y - 1).Solve();
        var family = solution.AlgebraicSolutions[0];
        var q = family.MinimalPolynomial;                    // x^4 - 4x^2 + 1
        var xOfTheta = family.Coordinates["x"];              // -θ^3 + 4θ
        int count = solution.Count;                          // 4 complex solutions, none rational

        // x^2 = 2, y^2 = 3: no variable separates the points, the linear form u = x + y does
        var both = new PolynomialIdeal(x * x - 2, y * y - 3).Solve();
        var sqrt2 = both.AlgebraicSolutions[0].Coordinates["x"];    // (θ^3 - 9θ)/2 for θ = x + y = √2 + √3
        var points = both.AlgebraicSolutions[0].Points();           // (±√2, ±√3), approximated with error bounds
        #endregion

        Assert.True(solution.IsComplete);
        Assert.Empty(solution.Solutions);
        Assert.Equal(Polynomial.Of(1, 0, -4, 0, 1), q);
        Assert.Equal("-θ^3 + 4θ", AlgebraicNumberField.Format(xOfTheta, latex: false));
        Assert.Equal(4, count);
        Assert.Equal("1/2θ^3 - 9/2θ", AlgebraicNumberField.Format(sqrt2, latex: false));
        Assert.Equal(4, points.Count);
    }

    [Fact]
    public void LatticeReduction()
    {
        #region LatticeReduction
        // LLL reduction of the basis (1, 1, 1), (-1, 0, 2), (3, 5, 6) of a lattice of determinant 3
        var reduced = IntegerLattice.Lll([[1, 1, 1], [-1, 0, 2], [3, 5, 6]]);    // (0, 1, 0), (1, 0, 1), (-1, 0, 2)
        var shortest = reduced[0];                                                      // squared length 1
        #endregion

        Assert.Equal(new BigInteger[] { 0, 1, 0 }, reduced[0]);
        Assert.Equal(new BigInteger[] { 1, 0, 1 }, reduced[1]);
        Assert.Equal(new BigInteger[] { -1, 0, 2 }, reduced[2]);
        Assert.Equal(BigInteger.One, shortest.Aggregate(BigInteger.Zero, (s, v) => s + v * v));
    }

    [Fact]
    public void MultivariateFactorization()
    {
        #region MultivariateFactorization
        var ring = new MultivariatePolynomialRing("x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var f = 3 * (x * y + 1) * (y * x * x + z) * (x + y + z).Power(2);
        var result = MultivariatePolynomials.Factor(f);     // 3 (x + y + z)^2 (x y + 1) (x^2 y + z)
        var g = MultivariatePolynomials.Gcd(f, (x * y + 1) * (x - z));          // x y + 1
        bool irreducible = MultivariatePolynomials.IsIrreducible(x * x - 2 * y * y);   // true: sqrt 2 is irrational
        #endregion

        Assert.Equal((Rational)3, result.Unit);
        Assert.Equal(f, result.Expand(ring));
        Assert.Equal(3, result.Factors.Count);
        Assert.Contains(result.Factors, p => p.Factor == x + y + z && p.Multiplicity == 2);
        Assert.Equal(x * y + 1, g);
        Assert.True(irreducible);
    }

    [Fact]
    public void GroebnerF4()
    {
        #region GroebnerF4
        var ring = new MultivariatePolynomialRing(MonomialOrder.GradedReverseLex, "x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        MultivariatePolynomial<Rational>[] generators = [x * x + y * y + z * z - 1, x * y - z, x - y + z];
        var f4 = Groebner.Basis(generators, GroebnerAlgorithm.F4);
        var buchberger = Groebner.Basis(generators);       // the reduced basis is unique: same result
        #endregion

        Assert.Equal(buchberger, f4);
        Assert.True(Groebner.IsGroebnerBasis(f4));
    }

    [Fact]
    public void OverFiniteFields()
    {
        #region OverFiniteFields
        var f7 = WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance;
        var ring = new MultivariatePolynomialRing<GF<P7>>(f7, MonomialOrder.Lex, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));

        var basis = Groebner.Basis([x * x + y * y - (GF<P7>)1, x - y]);       // {y^2 + 3, x - y}: 2y^2 = 1, y^2 = 4
        var ideal = new PolynomialIdeal<GF<P7>>(x - y, y * y - (GF<P7>)2);
        bool member = ideal.Contains(x * x - (GF<P7>)2);                      // true

        var g = x + y;
        var gcd = MultivariatePolynomials.Gcd(g * (x - y), g * (y + (GF<P7>)3));   // x + y
        var factors = MultivariatePolynomials.Factor((GF<P7>)3 * g * g * (y - (GF<P7>)3));
        // unit 3, factors (x + y)^2 and (y + 4)

        var univariate = new PolynomialRing<GF<P7>>(f7);                        // F_7[x] from the same domain
        var split = univariate.Factor(univariate.Create((GF<P7>)(-2), (GF<P7>)0, (GF<P7>)1));   // (x + 3)(x + 4)
        #endregion
        Assert.Equal([y * y + (GF<P7>)3, x - y], basis);
        Assert.True(member);
        Assert.Equal(g, gcd);
        Assert.Equal((GF<P7>)3, factors.Unit);
        Assert.Contains(factors.Factors, p => p.Factor == g && p.Multiplicity == 2);
        Assert.Contains(factors.Factors, p => p.Factor == y - (GF<P7>)3 && p.Multiplicity == 1);
        Assert.Equal(2, split.Factors.Count);
    }
}
