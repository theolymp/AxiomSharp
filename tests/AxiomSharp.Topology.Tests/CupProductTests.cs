using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Topology;

namespace AxiomSharp.Topology.Tests;

/// <summary>
/// Cup products on simplicial cohomology. Reference facts (basis-independent): on a closed connected surface the product
/// $H^1 \times H^1 \to H^2 \cong F$ is a nondegenerate bilinear form (Poincaré duality); it is alternating for orientable
/// surfaces, while $a \smile a = w_1 \smile a \ne 0$ for some $a$ over $\mathbb{Z}/2$ on non-orientable ones; a wedge of spheres
/// has trivial products in positive degrees.
/// </summary>
public class CupProductTests
{
    // S^1 v S^1 v S^2 glued at vertex 0: same Betti numbers (1, 2, 1) as the torus
    private static SimplicialComplex Wedge() => SimplicialComplex.FromFacets(
        [0, 1], [1, 2], [0, 2], [0, 3], [3, 4], [0, 4], [0, 5, 6], [0, 5, 7], [0, 6, 7], [5, 6, 7]);

    private static Rational[,] Form(CupProductTable t)
    {
        var n = t.BasisK.Count;
        var m = new Rational[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                m[i, j] = t.Coefficients[i, j, 0];
            }
        }

        return m;
    }

    private static Rational Det2(Rational[,] m, int? p)
    {
        var d = m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0];
        if (p is { } q)
        {
            d = new Rational(((d.Numerator % q) + q) % q);
        }

        return d;
    }

    [Fact]
    public void Torus_H1Product_IsAlternatingAndNondegenerate()
    {
        var t = SimplicialComplex.Torus().CupProductTable(1, 1);
        Assert.Equal(2, t.BasisK.Count);
        Assert.Single(t.BasisKL);
        var m = Form(t);
        Assert.True(m[0, 0].IsZero && m[1, 1].IsZero);          // a ∪ a = 0
        Assert.Equal(m[0, 1], -m[1, 0]);                          // graded commutativity, (-1)^{1·1}
        Assert.False(Det2(m, null).IsZero);                       // Poincaré duality
    }

    [Fact]
    public void Wedge_HasTheHomologyOfTheTorus_ButTrivialProducts()
    {
        var w = Wedge();
        Assert.Equal(SimplicialComplex.Torus().BettiNumbers(), w.BettiNumbers());
        Assert.True(w.CupProductTable(1, 1).IsTrivial);
    }

    [Fact]
    public void ProjectivePlane_OverZ2_HasNonzeroSquare()
    {
        // H^*(RP^2; Z/2) = Z/2[a]/(a^3): a ∪ a generates H^2
        var t = SimplicialComplex.ProjectivePlane().CupProductTable(1, 1, modulus: 2);
        Assert.Single(t.BasisK);
        Assert.Equal(Rational.One, t.Coefficients[0, 0, 0]);
        // over Q, H^1(RP^2) = 0
        Assert.Empty(SimplicialComplex.ProjectivePlane().CupProductTable(1, 1).BasisK);
    }

    [Fact]
    public void KleinBottle_And_Torus_DifferOverZ2()
    {
        // both have Z/2 Betti numbers (1, 2, 1); the Klein bottle's form is nondegenerate but not alternating
        var k = SimplicialComplex.KleinBottle().CupProductTable(1, 1, modulus: 2);
        var mk = Form(k);
        Assert.False(Det2(mk, 2).IsZero);
        Assert.True(!mk[0, 0].IsZero || !mk[1, 1].IsZero);

        var mt = Form(SimplicialComplex.Torus().CupProductTable(1, 1, modulus: 2));
        Assert.True(mt[0, 0].IsZero && mt[1, 1].IsZero);
        Assert.False(Det2(mt, 2).IsZero);
    }

    [Fact]
    public void ConstantCochain_IsTheUnit()
    {
        // H^0 of a connected complex is spanned by the constant 1, the unit of the ring: 1 ∪ f_j = f_j
        var t = SimplicialComplex.Torus().CupProductTable(0, 1);
        Assert.Single(t.BasisK);
        Assert.All(t.BasisK[0], v => Assert.Equal(Rational.One, v));
        for (var j = 0; j < 2; j++)
        {
            for (var m = 0; m < 2; m++)
            {
                Assert.Equal(j == m ? Rational.One : Rational.Zero, t.Coefficients[0, j, m]);
            }
        }

        Assert.Equal([Rational.Zero, Rational.One], t.Multiply([1], [0, 1]));
    }

    [Fact]
    public void CupProduct_OfCochains_UsesFrontAndBackFaces()
    {
        // on the 2-simplex [0, 1, 2]: (phi ∪ psi)[0,1,2] = phi[0,1] psi[1,2]; edges in order [0,1], [0,2], [1,2]
        var s = SimplicialComplex.Simplex(2);
        var phi = new Rational[] { 3, 5, 7 };
        var psi = new Rational[] { 11, 13, 17 };
        Assert.Equal([new Rational(3 * 17)], s.CupProduct(1, phi, 1, psi));
    }
}
