using AxiomSharp.Topology;

namespace AxiomSharp.Topology.Tests;

public class CubicalHomologyTests
{
    [Fact]
    public void Ring_of_pixels_has_one_hole()
    {
        // eight pixels around an empty centre: an annulus, H_0 = Z (connected), H_1 = Z (one hole)
        var ring = CubicalComplex.FromImage(new bool[,] { { true, true, true }, { true, false, true }, { true, true, true } });
        Assert.Equal([1, 1, 0], ring.BettiNumbers());
        // 16 vertices, 24 edges, 8 squares: χ = 0 = β_0 - β_1
        Assert.Equal([16, 24, 8], ring.FVector());
        Assert.Equal(0, ring.EulerCharacteristic());
    }

    [Fact]
    public void Corner_contact_connects()
    {
        // two pixels meeting in one corner are connected and contractible
        var diagonal = CubicalComplex.FromImage(new bool[,] { { true, false }, { false, true } });
        Assert.Equal([1, 0, 0], diagonal.BettiNumbers());
    }

    [Fact]
    public void Hollow_cube_encloses_a_cavity()
    {
        // 26 voxels around an empty centre: the boundary of a cube up to homotopy, a 2-sphere: β = (1, 0, 1, 0), no torsion
        var shell = new bool[3, 3, 3];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                for (int k = 0; k < 3; k++)
                {
                    shell[i, j, k] = (i, j, k) != (1, 1, 1);
                }
            }
        }

        var homology = CubicalComplex.FromImage(shell).IntegerHomology();
        Assert.Equal([1, 0, 1, 0], homology.Select(h => h.Rank));
        Assert.All(homology, h => Assert.Empty(h.Torsion));
    }

    [Fact]
    public void Boundary_of_boundary_vanishes_and_faces_are_added()
    {
        // the boundary of the unit square as four edges: a circle; the faces (corners) come in by themselves
        var circle = CubicalComplex.FromCubes([(0, 1), (0, 0)], [(0, 1), (1, 1)], [(0, 0), (0, 1)], [(1, 1), (0, 1)]);
        Assert.Equal([4, 4], circle.FVector());
        Assert.Equal([1, 1], circle.BettiNumbers());
        var cube = CubicalComplex.FromCubes([(0, 1), (0, 1), (0, 1)]);
        var (d1, d2) = (cube.BoundaryMatrix(2), cube.BoundaryMatrix(3));
        for (int i = 0; i < d1.GetLength(0); i++)
        {
            for (int j = 0; j < d2.GetLength(1); j++)
            {
                Assert.Equal(0, Enumerable.Range(0, d1.GetLength(1)).Sum(m => d1[i, m] * d2[m, j]));
            }
        }

        Assert.Equal([1, 0, 0, 0], cube.BettiNumbers());
        Assert.Throws<ArgumentException>(() => CubicalComplex.FromCubes([(0, 2)]));
    }
}
