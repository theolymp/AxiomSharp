using System.Numerics;
using AxiomSharp.Topology;

namespace AxiomSharp.Topology.Tests;

/// <summary>Integral homology with torsion via the Smith normal form; reference groups are the classical ones of each surface.</summary>
public class IntegerHomologyTests
{
    private static string[] Groups(SimplicialComplex k) => [.. k.IntegerHomology().Select(g => g.ToString())];

    [Fact]
    public void SmithNormalForm_InvariantFactors()
    {
        // [[2,4,4],[-6,6,12],[10,-4,-16]]: the gcd of the entries is d1 = 2, the gcd of the 2x2 minors is 12 = d1 d2
        // (so d2 = 6), and |det| = 144 = d1 d2 d3 gives d3 = 12
        var m = new[,] { { 2, 4, 4 }, { -6, 6, 12 }, { 10, -4, -16 } };
        Assert.Equal(new BigInteger[] { 2, 6, 12 }, SimplicialComplex.InvariantFactors(m));
        // a rank-deficient matrix: [[1, 2], [2, 4]] has the single invariant factor 1
        Assert.Equal(new BigInteger[] { 1 }, SimplicialComplex.InvariantFactors(new[,] { { 1, 2 }, { 2, 4 } }));
    }

    [Fact]
    public void Spheres_Torus_ProjectivePlane()
    {
        Assert.Equal(["Z", "Z"], Groups(SimplicialComplex.Sphere(1)));
        Assert.Equal(["Z", "0", "Z"], Groups(SimplicialComplex.Sphere(2)));
        Assert.Equal(["Z", "Z^2", "Z"], Groups(SimplicialComplex.Torus()));
        // RP^2: H_1 = Z/2 (the boundary of the Moebius band runs twice around the core), H_2 = 0 (non-orientable)
        Assert.Equal(["Z", "Z/2", "0"], Groups(SimplicialComplex.ProjectivePlane()));
        Assert.Equal(["Z", "0", "0", "0"], Groups(SimplicialComplex.Simplex(3)));
    }

    [Fact]
    public void KleinBottle_HasTwoTorsion()
    {
        // 3 x 3 grid on the square with (i, 3) ~ (i, 0) and (3, j) ~ (0, 3 - j) (the side identification is reversed)
        static int L(int i, int j)
        {
            if (i == 3)
            {
                (i, j) = (0, (3 - j) % 3);
            }

            j %= 3;
            return 3 * i + j;
        }
        var facets = new List<int[]>();
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                facets.Add([L(i, j), L(i + 1, j), L(i + 1, j + 1)]);
                facets.Add([L(i, j), L(i, j + 1), L(i + 1, j + 1)]);
            }
        }

        var k = SimplicialComplex.FromFacets([.. facets]);
        Assert.Equal(new[] { 9, 27, 18 }, k.FVector());
        Assert.Equal(0, k.EulerCharacteristic());
        // H_1(K) = Z + Z/2 (consistent with beta over Q = (1, 1, 0) and over Z/2 = (1, 2, 1))
        Assert.Equal(["Z", "Z + Z/2", "0"], Groups(k));
        Assert.Equal(new[] { 1, 1, 0 }, k.BettiNumbers());
        Assert.Equal(new[] { 1, 2, 1 }, k.BettiNumbers(2));
    }
}
