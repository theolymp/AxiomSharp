using AxiomSharp.TestSupport;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Upper bounds for what elimination allocates: the working copy comes from the pool.</summary>
public class AllocationTests
{
    // 50 double are 424 B; before: 21.6 KB
    [Fact]
    public void SolveInDoubleAllocatesTheSolutionOnly()
    {
        var (a, b) = System(50);
        _ = a.Solve(b);
        Assert.InRange(Allocated.Bytes(() => _ = a.Solve(b)), 0, 4_000);
    }

    // 2500 double are 20 KB; before: 60 KB
    [Fact]
    public void InverseInDoubleAllocatesTheInverseOnly()
    {
        var (a, _) = System(50);
        _ = a.Inverse();
        Assert.InRange(Allocated.Bytes(() => _ = a.Inverse()), 0, 26_000);
    }

    // diagonally dominant, so that it is regular
    private static (Matrix<double> A, Vector<double> B) System(int n) =>
        (Matrix<double>.FromFunction(n, n, (i, j) => Math.Sin(3 * i + 7 * j) + (i == j ? n : 0)), new Vector<double>([.. Enumerable.Range(1, n).Select(i => (double)i)]));
}
