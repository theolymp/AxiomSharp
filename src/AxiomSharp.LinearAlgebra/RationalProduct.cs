using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The exact product of rational matrices in integers: row $i$ of $A$ is written over one denominator $L_i$, column $j$ of $B$
/// over one denominator $M_j$, the integer dot product is accumulated and the fraction over $L_i M_j$ is reduced once per entry.
/// If all scaled entries and denominators fit into 62 bits, the dot product runs in <see cref="Int128"/> (spilling into
/// <see cref="BigInteger"/>), otherwise in <see cref="BigInteger"/> or, for large entries and dimensions, by
/// <see cref="MultiModularProduct"/>.
/// </summary>
internal static class RationalProduct
{
    // scaled entries and denominators stay below 2^62, so a product is below 2^124
    private static readonly Int128 Spill = Int128.One << 125;

    // A common denominator may have at most LcmAllowance bits plus a factor times the bits of the largest numerator or
    // denominator of its row or column. With dense matrices the integer product stays ahead far beyond the common
    // denominators of 16 unrelated entries; with mostly zero matrices an entry has only few terms, which the term-by-term
    // product adds without ever seeing the other denominators of the line.
    private const long LcmAllowance = 256;
    internal const long DenseLcmFactor = 32;
    private const long SparseLcmFactor = 2;

    /// <summary>The $m \times n$ product in row-major order, or null if the common denominator of some row or column is far larger
    /// than its entries, so that the term-by-term product is the better choice.</summary>
    internal static Rational[]? TryMultiply(ReadOnlySpan<Rational> a, ReadOnlySpan<Rational> b, int m, int k, int n)
        => TryMultiplySmall(a, b, m, k, n) ?? TryMultiplyBig(a, b, m, k, n);

    // null if a scaled entry or a common denominator does not fit into 62 bits
    private static Rational[]? TryMultiplySmall(ReadOnlySpan<Rational> a, ReadOnlySpan<Rational> b, int m, int k, int n)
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

        bool narrow = IsBelow31Bits(left) && IsBelow31Bits(right);
        var c = new Rational[m * n];
        for (int i = 0; i < m; i++)
        {
            var row = left.AsSpan(i * k, k);
            for (int j = 0; j < n; j++)
            {
                var column = right.AsSpan(j * k, k);
                BigInteger numerator = narrow ? (BigInteger)SmallIntegerDot.Sum(row, column) : WideSum(row, column);
                long l = leftDenominators[i], r = rightDenominators[j];
                c[i * n + j] = l == 1 && r == 1 ? new Rational(numerator) : new Rational(numerator, (BigInteger)l * r);
            }
        }

        return c;
    }

    // sum of products of entries below 2^62, spilling into a BigInteger before the 128-bit accumulator overflows
    private static BigInteger WideSum(ReadOnlySpan<long> row, ReadOnlySpan<long> column)
    {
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

        return spilled.IsZero ? sum : spilled + sum;
    }

    // all magnitudes below 2^31
    private static bool IsBelow31Bits(ReadOnlySpan<long> values)
    {
        ulong bits = 0;
        foreach (long v in values)
        {
            bits |= (ulong)Math.Abs(v);
        }

        return bits <= int.MaxValue;
    }

    private static bool TryScale(ReadOnlySpan<Rational> source, int start, int stride, int count, long[] target, int targetStart,
        int targetStride, out long denominator)
    {
        denominator = 1;
        for (int t = 0; t < count; t++)
        {
            if (!source[start + t * stride].TryGetWords(out _, out long d))
            {
                return false;
            }

            if (d == 1)
            {
                continue;
            }

            if (d >= 1L << 62)
            {
                return false;
            }

            long g = (long)IntegerRationalKernel.Gcd((ulong)d, (ulong)denominator);
            var lcm = Math.BigMul(denominator / g, d, out long low);
            if (lcm != 0 || (ulong)low >= 1UL << 62)
            {
                return false;
            }

            denominator = low;
        }

        for (int t = 0; t < count; t++)
        {
            source[start + t * stride].TryGetWords(out long numerator, out long d);
            if (Math.Abs(numerator) >= 1L << 62)
            {
                return false;
            }

            long high = Math.BigMul(numerator, denominator / d, out long scaled);
            // |scaled| < 2^62
            if (high != scaled >> 63 || scaled >= 1L << 62 || scaled <= -(1L << 62))
            {
                return false;
            }

            target[targetStart + t * targetStride] = scaled;
        }

        return true;
    }

    private static Rational[]? TryMultiplyBig(ReadOnlySpan<Rational> a, ReadOnlySpan<Rational> b, int m, int k, int n)
    {
        long factor = IsMostlyZero(a) || IsMostlyZero(b) ? SparseLcmFactor : DenseLcmFactor;
        var left = new BigInteger[m * k];
        var leftDenominators = new BigInteger[m];
        for (int i = 0; i < m; i++)
        {
            if (!TryScale(a, i * k, 1, k, factor, left.AsSpan(i * k, k), out leftDenominators[i]))
            {
                return null;
            }
        }

        // columns of B, stored contiguously
        var right = new BigInteger[n * k];
        var rightDenominators = new BigInteger[n];
        for (int j = 0; j < n; j++)
        {
            if (!TryScale(b, j, n, k, factor, right.AsSpan(j * k, k), out rightDenominators[j]))
            {
                return null;
            }
        }

        // residues do the same work for zero entries, which the dot products skip
        int primes = factor == DenseLcmFactor ? MultiModularProduct.PrimeCount(m, k, n, MaxBits(left), MaxBits(right)) : 0;
        var numerators = primes > 0 ? MultiModularProduct.Multiply(left, right, m, k, n, primes) : DotProducts(left, right, m, k, n);
        var c = new Rational[m * n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                BigInteger numerator = numerators[i * n + j], l = leftDenominators[i], r = rightDenominators[j];
                c[i * n + j] = l.IsOne && r.IsOne ? new Rational(numerator) : new Rational(numerator, l * r);
            }
        }

        return c;
    }

    // rows of A times columns of B (each stored contiguously)
    private static BigInteger[] DotProducts(ReadOnlySpan<BigInteger> rows, ReadOnlySpan<BigInteger> columns, int m, int k, int n)
    {
        var products = new BigInteger[m * n];
        for (int i = 0; i < m; i++)
        {
            var row = rows.Slice(i * k, k);
            for (int j = 0; j < n; j++)
            {
                var column = columns.Slice(j * k, k);
                BigInteger sum = 0;
                for (int t = 0; t < row.Length; t++)
                {
                    if (!row[t].IsZero && !column[t].IsZero)
                    {
                        sum += row[t] * column[t];
                    }
                }

                products[i * n + j] = sum;
            }
        }

        return products;
    }

    private static long MaxBits(ReadOnlySpan<BigInteger> entries)
    {
        long bits = 0;
        foreach (var v in entries)
        {
            bits = Math.Max(bits, BigInteger.Abs(v).GetBitLength());
        }

        return bits;
    }

    private static bool IsMostlyZero(ReadOnlySpan<Rational> entries)
    {
        int zeros = 0;
        foreach (var q in entries)
        {
            if (q.IsZero)
            {
                zeros++;
            }
        }

        return zeros > entries.Length / 2;
    }

    // writes source[start + t * stride], t < count, over their least common denominator
    internal static bool TryScale(ReadOnlySpan<Rational> source, int start, int stride, int count, long factor,
        Span<BigInteger> target, out BigInteger denominator)
    {
        long entryBits = 0;
        for (int t = 0; t < count; t++)
        {
            var q = source[start + t * stride];
            entryBits = Math.Max(entryBits, Math.Max(BigInteger.Abs(q.Numerator).GetBitLength(), q.Denominator.GetBitLength()));
        }

        long limit = LcmAllowance + factor * entryBits;
        denominator = BigInteger.One;
        for (int t = 0; t < count; t++)
        {
            var d = source[start + t * stride].Denominator;
            if (d.IsOne || d == denominator)
            {
                continue;
            }

            denominator = denominator / BigInteger.GreatestCommonDivisor(denominator, d) * d;
            if (denominator.GetBitLength() > limit)
            {
                return false;
            }
        }

        for (int t = 0; t < count; t++)
        {
            var q = source[start + t * stride];
            target[t] = denominator.IsOne || q.Numerator.IsZero ? q.Numerator : q.Numerator * (denominator / q.Denominator);
        }

        return true;
    }
}
