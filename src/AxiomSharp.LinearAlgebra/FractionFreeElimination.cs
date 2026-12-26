using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Exact elimination of rational matrices in integers. Every row is multiplied once by the least common denominator $L_i$
/// of its entries; the forward elimination is fraction-free,
/// $a_{ik} \leftarrow (p\, a_{ik} - a_{ic} a_{rk}) / p'$ with the pivot $p$ and the previous pivot $p'$, where the division is exact
/// because every intermediate entry is a minor of the scaled matrix. The determinant is the last pivot over $\prod L_i$, and
/// the reduced row echelon form follows by back substitution over the last pivot $d$, whose numerators $d\, x$ are integers.
/// </summary>
internal static class FractionFreeElimination
{
    /// <summary>
    /// Replaces <c>Elimination.Run</c> for rationals. Returns false, leaving <paramref name="a"/> unchanged, if the pivot block
    /// is mostly zero or the common denominator of some row is far larger than its entries; elimination in rationals is then
    /// the better choice. With <paramref name="full"/> the array becomes the reduced row echelon form over the first
    /// <paramref name="pivotCols"/> columns; otherwise it is left unchanged and only pivots and determinant are computed.
    /// </summary>
    public static bool TryRun(Rational[] a, int rows, int cols, int pivotCols, bool full, List<int> pivots, out Rational det)
    {
        det = Rational.Zero;
        if (!TryScale(a, rows, cols, pivotCols, out var m, out var scale))
        {
            return false;
        }

        // large square systems with a non-singular matrix go by residues: determinant, solve and inverse
        if (rows == pivotCols && ModularElimination.TrySolve(m, rows, cols) is { } residues)
        {
            det = new Rational(residues[0], Product(scale));
            for (int c = 0; c < pivotCols; c++)
            {
                pivots.Add(c);
            }

            if (full)
            {
                Solution(a, residues, rows, cols);
            }

            return true;
        }

        var (rank, sign) = Eliminate(m, rows, cols, pivotCols, pivots, scale);
        BigInteger d = rank == 0 ? BigInteger.One : m[(rank - 1) * cols + pivots[rank - 1]];
        if (rank == rows && rank == pivotCols)
        {
            det = new Rational(sign < 0 ? -d : d, Product(scale));
        }

        if (full)
        {
            ReducedForm(a, m, rows, cols, pivots, d, scale);
        }

        return true;
    }

    private static BigInteger Product(BigInteger[] factors)
    {
        var product = BigInteger.One;
        foreach (var f in factors)
        {
            product *= f;
        }

        return product;
    }

    // (I | X) from det A and (det A) X
    private static void Solution(Rational[] a, BigInteger[] residues, int n, int cols)
    {
        int rhs = cols - n;
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < n; k++)
            {
                a[i * cols + k] = i == k ? Rational.One : Rational.Zero;
            }

            for (int k = 0; k < rhs; k++)
            {
                a[i * cols + n + k] = new Rational(residues[1 + i * rhs + k], residues[0]);
            }
        }
    }

    /// <summary>The rank if a single prime proves it to be the largest possible one for a large matrix.</summary>
    public static bool TryFullRank(Rational[] a, int rows, int cols, out int rank)
    {
        rank = Math.Min(rows, cols);
        return rank >= ModularElimination.MinDimension && TryScale(a, rows, cols, cols, out var m, out _)
            && ModularElimination.HasFullRank(m, rows, cols);
    }

    // the rows over their common denominators; false if elimination in integers does not pay off
    private static bool TryScale(Rational[] a, int rows, int cols, int pivotCols, out BigInteger[] m, out BigInteger[] scale)
    {
        m = [];
        scale = [];
        int zeros = 0;
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < pivotCols; j++)
            {
                if (a[i * cols + j].Numerator.IsZero)
                {
                    zeros++;
                }
            }
        }

        if (zeros > rows * pivotCols / 2)
        {
            return false;
        }

        m = new BigInteger[rows * cols];
        scale = new BigInteger[rows];
        for (int i = 0; i < rows; i++)
        {
            if (!RationalProduct.TryScale(a, i * cols, 1, cols, RationalProduct.DenseLcmFactor, m.AsSpan(i * cols, cols), out scale[i]))
            {
                return false;
            }
        }

        return true;
    }

    // forward elimination in place; scale follows the row exchanges. The pivot is the first non-zero entry of the column.
    private static (int Rank, int Sign) Eliminate(BigInteger[] m, int rows, int cols, int pivotCols, List<int> pivots, BigInteger[] scale)
    {
        int r = 0, sign = 1;
        var previous = BigInteger.One;
        for (int c = 0; c < pivotCols && r < rows; c++)
        {
            int p = r;
            while (p < rows && m[p * cols + c].IsZero)
            {
                p++;
            }

            if (p == rows)
            {
                continue;
            }

            if (p != r)
            {
                for (int k = 0; k < cols; k++)
                {
                    (m[r * cols + k], m[p * cols + k]) = (m[p * cols + k], m[r * cols + k]);
                }

                (scale[r], scale[p]) = (scale[p], scale[r]);
                sign = -sign;
            }

            var pivot = m[r * cols + c];
            for (int i = r + 1; i < rows; i++)
            {
                var factor = m[i * cols + c];
                for (int k = c + 1; k < cols; k++)
                {
                    var value = m[i * cols + k];
                    var upper = m[r * cols + k];
                    if (factor.IsZero || upper.IsZero)
                    {
                        if (!value.IsZero)
                        {
                            m[i * cols + k] = Divide(value * pivot, previous);
                        }
                    }
                    else
                    {
                        m[i * cols + k] = Divide(value * pivot - factor * upper, previous);
                    }
                }

                m[i * cols + c] = BigInteger.Zero;
            }

            previous = pivot;
            pivots.Add(c);
            r++;
        }

        return (r, sign);
    }

    private static BigInteger Divide(BigInteger value, BigInteger divisor) => divisor.IsOne ? value : value / divisor;

    // pivot columns become unit vectors; every other column k is solved from the triangular rows as d x, all integers
    private static void ReducedForm(Rational[] a, BigInteger[] m, int rows, int cols, List<int> pivots, BigInteger d, BigInteger[] scale)
    {
        int rank = pivots.Count;
        var numerators = new BigInteger[rank];
        for (int k = 0, next = 0; k < cols; k++)
        {
            if (next < rank && pivots[next] == k)
            {
                for (int i = 0; i < rows; i++)
                {
                    a[i * cols + k] = i == next ? Rational.One : Rational.Zero;
                }

                next++;
                continue;
            }

            // below the pivot rows: the residual of a right-hand side, the minor over d and the row denominator
            for (int i = rank; i < rows; i++)
            {
                var residual = m[i * cols + k];
                a[i * cols + k] = residual.IsZero ? Rational.Zero : new Rational(residual, d * scale[i]);
            }

            // only the rows with a pivot left of column k have a non-zero entry
            for (int i = rank - 1; i >= 0; i--)
            {
                if (pivots[i] > k)
                {
                    numerators[i] = BigInteger.Zero;
                    a[i * cols + k] = Rational.Zero;
                    continue;
                }

                var sum = d * m[i * cols + k];
                for (int j = i + 1; j < next; j++)
                {
                    sum -= m[i * cols + pivots[j]] * numerators[j];
                }

                numerators[i] = sum / m[i * cols + pivots[i]];
                a[i * cols + k] = new Rational(numerators[i], d);
            }
        }
    }
}
