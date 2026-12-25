using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The exact product of rational matrices in integers: row $i$ of $A$ is written over one denominator $L_i$, column $j$ of $B$
/// over one denominator $M_j$, the integer dot product is accumulated in <see cref="Int128"/> (spilling into
/// <see cref="BigInteger"/>) and the fraction over $L_i M_j$ is reduced once per entry.
/// </summary>
internal static class RationalProduct
{
    // scaled entries and denominators stay below 2^62, so a product is below 2^124
    private static readonly BigInteger Limit = BigInteger.One << 62;
    private static readonly Int128 Spill = Int128.One << 125;

    /// <summary>The $m \times n$ product in row-major order, or null if a row or column does not fit into 62 bits over one denominator.</summary>
    internal static Rational[]? TryMultiply(ReadOnlySpan<Rational> a, ReadOnlySpan<Rational> b, int m, int k, int n)
    {
        var left = new long[m * k];
        var leftDenominators = new long[m];
        for (int i = 0; i < m; i++)
        {
            if (!TryScale(a, i * k, 1, k, left, i * k, 1, out leftDenominators[i]))
            {
                return null;
            }
        }

        // columns of B, stored contiguously
        var right = new long[n * k];
        var rightDenominators = new long[n];
        for (int j = 0; j < n; j++)
        {
            if (!TryScale(b, j, n, k, right, j * k, 1, out rightDenominators[j]))
            {
                return null;
            }
        }

        var c = new Rational[m * n];
        for (int i = 0; i < m; i++)
        {
            var row = left.AsSpan(i * k, k);
            for (int j = 0; j < n; j++)
            {
                var column = right.AsSpan(j * k, k);
                Int128 sum = 0;
                BigInteger spilled = default;
                for (int t = 0; t < row.Length; t++)
                {
                    sum += Math.BigMul(row[t], column[t]);
                    if (sum > Spill || sum < -Spill)
                    {
                        spilled += sum;
                        sum = 0;
                    }
                }

                BigInteger numerator = spilled.IsZero ? sum : spilled + sum;
                long l = leftDenominators[i], r = rightDenominators[j];
                c[i * n + j] = l == 1 && r == 1 ? new Rational(numerator) : new Rational(numerator, (BigInteger)l * r);
            }
        }

        return c;
    }

    private static bool TryScale(ReadOnlySpan<Rational> source, int start, int stride, int count, long[] target, int targetStart,
        int targetStride, out long denominator)
    {
        denominator = 1;
        for (int t = 0; t < count; t++)
        {
            var d = source[start + t * stride].Denominator;
            if (d.IsOne)
            {
                continue;
            }

            if (d >= Limit)
            {
                return false;
            }

            long small = (long)d, g = (long)BigInteger.GreatestCommonDivisor(denominator, small);
            var lcm = (Int128)(denominator / g) * small;
            if (lcm >= (Int128)1 << 62)
            {
                return false;
            }

            denominator = (long)lcm;
        }

        for (int t = 0; t < count; t++)
        {
            var q = source[start + t * stride];
            var numerator = q.Numerator;
            if (BigInteger.Abs(numerator) >= Limit)
            {
                return false;
            }

            var scaled = (Int128)(long)numerator * (denominator / (long)q.Denominator);
            if (Int128.Abs(scaled) >= (Int128)1 << 62)
            {
                return false;
            }

            target[targetStart + t * targetStride] = (long)scaled;
        }

        return true;
    }
}
