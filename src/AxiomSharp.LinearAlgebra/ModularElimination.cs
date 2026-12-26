using System.Numerics;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Determinant and linear solves of large integer matrices by residues. Modulo every prime $p = 2^{61} - c$ of
/// <see cref="MultiModularProduct"/> the system $A X = B$ is eliminated in machine words, giving $\det A$ and
/// $Y = (\det A) X$, which are integers (Cramer's rule: every entry of $Y$ is a determinant of $A$ with one column replaced).
/// The Hadamard inequality bounds all of them, so primes with a product above twice the bound determine them by the Chinese
/// remainder theorem.
/// </summary>
internal static class ModularElimination
{
    // Measured: below this dimension, or if fewer primes suffice, the fraction-free elimination is as fast.
    internal const int MinDimension = 12;
    private const int MinPrimes = 3;

    /// <summary>The determinant and $(\det A) X$ in row-major order for the $n \times w$ integer matrix $(A \mid B)$, or null if
    /// the residues do not apply: a small or singular $A$, a prime dividing $\det A$, or a bound beyond the primes.</summary>
    internal static BigInteger[]? TrySolve(ReadOnlySpan<BigInteger> m, int n, int w)
    {
        if (n < MinDimension)
        {
            return null;
        }

        long bits = BoundBits(m, n, w);
        long count = MultiModularProduct.PrimesFor(bits);
        if (count < MinPrimes || count > MultiModularProduct.MaxBasis)
        {
            return null;
        }

        var basis = MultiModularProduct.Basis.Of((int)count);
        var entries = new MultiModularProduct.Magnitudes(m);
        int rhs = w - n, values = 1 + n * rhs;
        var a = new ulong[m.Length];
        var residues = new ulong[values * count];
        for (int s = 0; s < count; s++)
        {
            ulong c = basis.Offsets[s], p = (1UL << 61) - c;
            entries.Reduce(a, c);
            var (rank, det) = Forward(a, n, w, n, c);
            if (rank < n)
            {
                return null;
            }

            residues[s] = det;

            // the pivot rows are scaled to 1, so back substitution needs no division
            for (int i = n - 2; i >= 0; i--)
            {
                for (int j = i + 1; j < n; j++)
                {
                    SubtractMultiple(a.AsSpan(i * w + n, rhs), a.AsSpan(j * w + n, rhs), a[i * w + j], c);
                }
            }

            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < rhs; k++)
                {
                    residues[(1 + i * rhs + k) * count + s] = MultiModularProduct.MulMod(det, a[i * w + n + k], c);
                }
            }
        }

        return MultiModularProduct.Combine(residues, (int)count);
    }

    /// <summary>True if the matrix has the largest possible rank modulo the first prime, which proves that rank over the
    /// rationals; false decides nothing.</summary>
    internal static bool HasFullRank(ReadOnlySpan<BigInteger> m, int rows, int cols)
    {
        ulong c = MultiModularProduct.Basis.Of(1).Offsets[0];
        var a = new ulong[m.Length];
        new MultiModularProduct.Magnitudes(m).Reduce(a, c);
        return Forward(a, rows, cols, cols, c).Rank == Math.Min(rows, cols);
    }

    // forward elimination modulo p with pivot rows scaled to 1; det is the sign times the product of the pivots
    private static (int Rank, ulong Det) Forward(ulong[] a, int rows, int cols, int pivotCols, ulong c)
    {
        ulong p = (1UL << 61) - c, det = 1;
        int r = 0;
        for (int col = 0; col < pivotCols && r < rows; col++)
        {
            int best = r;
            while (best < rows && a[best * cols + col] == 0)
            {
                best++;
            }

            if (best == rows)
            {
                continue;
            }

            if (best != r)
            {
                for (int k = col; k < cols; k++)
                {
                    (a[r * cols + k], a[best * cols + k]) = (a[best * cols + k], a[r * cols + k]);
                }

                det = p - det;
            }

            ulong pivot = a[r * cols + col];
            det = MultiModularProduct.MulMod(det, pivot, c);
            ulong inverse = MultiModularProduct.Power(pivot, p - 2, c);
            var row = a.AsSpan(r * cols + col + 1, cols - col - 1);
            for (int k = 0; k < row.Length; k++)
            {
                row[k] = MultiModularProduct.MulMod(row[k], inverse, c);
            }

            for (int i = r + 1; i < rows; i++)
            {
                SubtractMultiple(a.AsSpan(i * cols + col + 1, row.Length), row, a[i * cols + col], c);
            }

            r++;
        }

        return (r, det);
    }

    // target -= factor * source mod p, all residues
    private static void SubtractMultiple(Span<ulong> target, ReadOnlySpan<ulong> source, ulong factor, ulong c)
    {
        if (factor == 0)
        {
            return;
        }

        ulong negated = MultiModularProduct.Negate(factor, c);
        source = source[..target.Length];
        for (int k = 0; k < target.Length; k++)
        {
            target[k] = MultiModularProduct.Reduce(MultiModularProduct.Product(negated, source[k]) + target[k], c);
        }
    }

    // Hadamard: a number of bits above |det A| and above every entry of (det A) X, the smaller of the bounds by rows and
    // by columns. A norm with squared length below 2^L is below 2^ceil(L / 2).
    private static long BoundBits(ReadOnlySpan<BigInteger> m, int n, int w)
    {
        long byRows = 0;
        var columns = new BigInteger[w];
        for (int i = 0; i < n; i++)
        {
            BigInteger row = 0, largest = 0;
            for (int k = 0; k < w; k++)
            {
                var square = m[i * w + k] * m[i * w + k];
                columns[k] += square;
                if (k < n)
                {
                    row += square;
                }
                else
                {
                    largest = BigInteger.Max(largest, square);
                }
            }

            byRows += HalfBits(row + largest);
        }

        long byColumns = 0, smallest = long.MaxValue, replacement = 0;
        for (int k = 0; k < w; k++)
        {
            long half = HalfBits(columns[k]);
            if (k < n)
            {
                byColumns += half;
                smallest = Math.Min(smallest, half);
            }
            else
            {
                replacement = Math.Max(replacement, half);
            }
        }

        return Math.Min(byRows, byColumns + Math.Max(0, replacement - smallest));
    }

    private static long HalfBits(BigInteger square) => (square.GetBitLength() + 1) / 2;
}
