using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Lattice basis reduction (Lenstra–Lenstra–Lovász) over $\mathbb{Z}$ with exact integer arithmetic.
/// </summary>
/// <remarks>
/// A basis $b_1, \dots, b_m$ with Gram–Schmidt vectors $b_i^*$ and coefficients $\mu_{ij} = \langle b_i, b_j^*\rangle / \lVert b_j^*\rVert^2$
/// is LLL-reduced (with $\delta = 3/4$) if $|\mu_{ij}| \le 1/2$ for $j \lt i$ and
/// $\lVert b_i^*\rVert^2 \ge (\delta - \mu_{i,i-1}^2)\lVert b_{i-1}^*\rVert^2$. Then $\lVert b_1\rVert \le 2^{(m-1)/2}\lVert v\rVert$
/// for every non-zero lattice vector $v$.
/// </remarks>
public static class IntegerLattice
{
    /// <summary>
    /// The LLL-reduced basis ($\delta = 3/4$) of the lattice spanned by the linearly independent integer
    /// vectors <paramref name="basis"/> (the input is not modified).
    /// </summary>
    /// <exception cref="ArgumentException">The vectors are linearly dependent or have different lengths.</exception>
    public static BigInteger[][] Lll(IReadOnlyList<BigInteger[]> basis)
    {
        ArgumentNullException.ThrowIfNull(basis);
        if (basis.Count > 0 && basis.Any(v => v.Length != basis[0].Length))
        {
            throw new ArgumentException("All vectors must have the same length.", nameof(basis));
        }

        var rows = basis.Select(v => (BigInteger[])v.Clone()).ToList();
        var d = LatticeReducer.ReduceInPlace(rows);
        if (Steps.IsRecording)
        {
            Steps.Add($"LLL reduction of {rows.Count} vectors; squared Gram–Schmidt norms " +
                string.Join(", ", Enumerable.Range(1, rows.Count).Select(i => LatexFormatter.Format(new Rational(d[i], d[i - 1])))),
                rule: "LLL reduction");
        }

        return [.. rows];
    }
}
