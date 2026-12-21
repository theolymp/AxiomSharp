namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>A deliberately broken module: r·x = r²x violates (r + s)x = rx + sx.</summary>
public sealed class SquaringModule : Module<FiniteVector, int>
{
    private readonly IntegerModuloRing _ring = new(6);
    public override IEnumerable<FiniteVector> Elements => Enumerable.Range(0, 6).Select(k => (FiniteVector)new[] { k });
    public override int? Order => 6;
    public override IRing<int> ScalarRing => _ring;
    public override FiniteVector Zero => new[] { 0 };
    public override bool Contains(FiniteVector element) => element.Length == 1 && _ring.Contains(element[0]);
    public override FiniteVector Add(FiniteVector left, FiniteVector right) => new[] { _ring.Add(left[0], right[0]) };
    public override FiniteVector ScalarMultiply(int scalar, FiniteVector element) => new[] { scalar * scalar * element[0] % 6 };
    public override FiniteVector AdditiveInverse(FiniteVector element) => new[] { _ring.AdditiveInverse(element[0]) };
}

public class LinearStructureTests
{
    private static readonly FiniteVectorSpace F3Cubed = new(new FiniteField(3), 3);

    [Fact]
    public void FiniteVectorSpaceOrderDoesNotOverflow()
    {
        // 7^20 = 79 792 266 297 612 001 > int.MaxValue: Order is null, but the space is finite
        var big = new FiniteVectorSpace(new FiniteField(7), 20);
        Assert.Equal(BigInteger.Parse("79792266297612001"), big.Cardinality);
        Assert.Null(big.Order);
        Assert.True(((IAlgebraicStructure<FiniteVector>)big).IsFinite);
        Assert.Equal(27, F3Cubed.Order);
        // value equality: two separately built vectors are equal and hash alike
        FiniteVector a = [1, 2, 0];
        Assert.Equal(new FiniteVector(1, 2, 0), a);
        Assert.Equal(new FiniteVector(1, 2, 0).GetHashCode(), a.GetHashCode());
        Assert.Equal(27, F3Cubed.Elements.Distinct().Count());
    }

    [Fact]
    public void LinearIndependenceByElimination()
    {
        // det [[1,1,0],[0,1,1],[1,0,1]] = 1·(1 - 0) - 1·(0 - 1) + 0 = 2: non-zero mod 3, zero mod 2
        FiniteVector u = [1, 1, 0], v = [0, 1, 1], w = [1, 0, 1];
        Assert.True(F3Cubed.AreLinearlyIndependent([u, v, w]));
        Assert.False(new FiniteVectorSpace(new FiniteField(2), 3).AreLinearlyIndependent([u, v, w]));   // u + v + w = 0 mod 2
        Assert.Equal(2, new FiniteVectorSpace(new FiniteField(2), 3).Rank([u, v, w]));
        // four vectors in a 3-dimensional space are always dependent; the empty family is independent
        Assert.False(F3Cubed.AreLinearlyIndependent([u, v, w, u]));
        Assert.True(F3Cubed.AreLinearlyIndependent([]));
        // a space without coordinate override (F_5^3 of records, coordinates looked up): (2,4,1) = 2·(1,2,3) mod 5
        var f5 = new F5Cubed();
        Assert.False(f5.AreLinearlyIndependent([new V3(1, 2, 3), new V3(2, 4, 1)]));
        Assert.True(f5.AreLinearlyIndependent([new V3(1, 2, 3), new V3(2, 4, 2)]));
    }

    [Fact]
    public void RankNullityOfALinearMap()
    {
        // T(x,y,z) = (x + y, y + z, x + 2z) over F_3, matrix [[1,1,0],[0,1,1],[1,0,2]] with det 1·2 - 1·(0 - 1) = 3 = 0:
        // reduction mod 3 gives pivots in columns 1, 2 and x = -2z = z, y = -z = 2z, so ker T = span{(1,2,1)}
        var t = new LinearMap<FiniteVector, int>(F3Cubed, F3Cubed,
            v => new[] { (v[0] + v[1]) % 3, (v[1] + v[2]) % 3, (v[0] + 2 * v[2]) % 3 });
        Assert.Equal(2, t.Rank());
        Assert.Equal(1, t.Nullity());
        Assert.Equal([new FiniteVector(1, 2, 1)], t.KernelBasis());
        Assert.Equal([new FiniteVector(1, 0, 1), new FiniteVector(1, 1, 0)], t.ImageBasis());   // T(e0), T(e1)
        Assert.Equal(3, t.Kernel().Count());            // |ker T| = 3^1
        Assert.True(t.VerifyRankNullityTheorem());       // 2 + 1 = 3
        // the zero map and the identity: rank 0 / nullity 3 and rank 3 / nullity 0
        Assert.Equal(0, new LinearMap<FiniteVector, int>(F3Cubed, F3Cubed, _ => new[] { 0, 0, 0 }).Rank());
        Assert.Equal(0, new LinearMap<FiniteVector, int>(F3Cubed, F3Cubed, v => v).Nullity());
        // (x0², x1, x2) is not linear: T(2e0) = (1,0,0) but 2T(e0) = (2,0,0)
        Assert.Throws<ArgumentException>(() => new LinearMap<FiniteVector, int>(F3Cubed, F3Cubed,
            v => new[] { v[0] * v[0] % 3, v[1], v[2] }));
    }

    [Fact]
    public void LinearMapOnSpaceWithLookedUpCoordinates()
    {
        // projection onto the first two coordinates of F_5^3 has rank 2 and kernel span{e3}
        var f5 = new F5Cubed();
        var p = new LinearMap<V3, int>(f5, f5, v => new V3(v.X, v.Y, 0));
        Assert.Equal(2, p.Rank());
        Assert.Equal([new V3(0, 0, 1)], p.KernelBasis());
        Assert.True(p.VerifyRankNullityTheorem());
    }

    [Fact]
    public void ModuleAxiomsAreChecked()
    {
        // (Z/6Z)^2 is a module; the annihilator of (3, 0) is {0, 2, 4} because 2·3 = 6 = 0
        var m = new FreeResidueModule(6, 2);
        Assert.Equal(36, m.Order);
        Assert.True(m.VerifyAxioms());
        Assert.Equal([0, 2, 4], m.Annihilator([3, 0]));
        // r·x = r²x: (1 + 1)·1 = 4 but 1·1 + 1·1 = 2
        Assert.False(new SquaringModule().VerifyAxioms());
    }

    [Fact]
    public void FieldLinearAlgebraOverRationals()
    {
        // [[2,1],[1,1]] has determinant 1 and inverse [[1,-1],[-1,2]]
        var q = RationalField.Instance;
        IReadOnlyList<Rational>[] g = [[2, 1], [1, 1]];
        var inv = FieldLinearAlgebra.Inverse(q, g);
        Assert.Equal([new Rational(1), new Rational(-1)], inv[0]);
        Assert.Equal([new Rational(-1), new Rational(2)], inv[1]);
        // [[1,2,3],[2,4,6]] has rank 1 and the null space basis (-2,1,0), (-3,0,1)
        IReadOnlyList<Rational>[] a = [[1, 2, 3], [2, 4, 6]];
        Assert.Equal(1, FieldLinearAlgebra.Rank(q, a));
        var kernel = FieldLinearAlgebra.NullSpace(q, a, 3);
        Assert.Equal([new Rational(-2), new Rational(1), Rational.Zero], kernel[0]);
        Assert.Equal([new Rational(-3), Rational.Zero, new Rational(1)], kernel[1]);
        Assert.Throws<ArgumentException>(() => FieldLinearAlgebra.Inverse(q, a.Take(2).Select(r => (IReadOnlyList<Rational>)r.Take(2).ToArray()).ToArray()));
    }
}
