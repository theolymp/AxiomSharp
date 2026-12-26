using System.Buffers.Binary;
using System.Numerics;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The exact product of large integer matrices by residues: the factors are reduced modulo primes $p = 2^{61} - c$, the
/// products modulo each prime run in machine words, and every entry is recovered from its residues by the Chinese
/// remainder theorem (mixed radix). Since $|c_{ij}| \le k \max|a| \max|b|$, primes with a product above twice that bound
/// determine the entry, sign included.
/// </summary>
internal static class MultiModularProduct
{
    private const ulong Mask = (1UL << 61) - 1;

    // every prime lies above 2^60, so a product of s primes exceeds 2^(60 s)
    internal const int BitsPerPrime = 60;
    private const int MaxPrimes = 256;    // of a product
    internal const int MaxBasis = 1024;   // of a determinant or solve

    // Measured: below this smallest dimension, or with more primes per unit of it, the BigInteger dot products are as fast
    // (the recovery of an entry costs about the square of the number of primes, its dot product saves once per term).
    private const int MinDimension = 16;
    private const int PrimesPerDimension = 2;

    /// <summary>The number of primes for the $m \times k$ times $k \times n$ product of entries with at most
    /// <paramref name="leftBits"/> resp. <paramref name="rightBits"/> bits, or 0 if the residues do not pay off.</summary>
    internal static int PrimeCount(int m, int k, int n, long leftBits, long rightBits)
    {
        int smallest = Math.Min(m, Math.Min(k, n));
        if (smallest < MinDimension)
        {
            return 0;
        }

        // one bit for the sign, bit length of k for the sum of k terms
        long bound = leftBits + rightBits + (32 - BitOperations.LeadingZeroCount((uint)k)) + 1;
        long primes = (bound + BitsPerPrime - 1) / BitsPerPrime;
        return primes <= Math.Min(MaxPrimes, (long)PrimesPerDimension * smallest) ? (int)primes : 0;
    }

    /// <summary>The $m \times n$ product in row-major order of the rows of $A$ and the columns of $B$ (each stored
    /// contiguously), with <paramref name="count"/> primes as given by <see cref="PrimeCount"/>.</summary>
    internal static BigInteger[] Multiply(ReadOnlySpan<BigInteger> rows, ReadOnlySpan<BigInteger> columns, int m, int k, int n, int count)
    {
        var left = new Magnitudes(rows);
        var right = new Magnitudes(columns);
        var x = new ulong[m * k];
        var y = new ulong[n * k];
        var residues = new ulong[m * n * count];
        var basis = Basis.Of(count);
        for (int s = 0; s < count; s++)
        {
            ulong c = basis.Offsets[s];
            left.Reduce(x, c);
            right.Reduce(y, c);
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    residues[(i * n + j) * count + s] = Dot(x.AsSpan(i * k, k), y.AsSpan(j * k, k), c);
                }
            }
        }

        return Combine(residues, count);
    }

    // the fewest primes above 2^60 whose product exceeds twice 2^bits
    internal static long PrimesFor(long bits) => (bits + BitsPerPrime) / BitsPerPrime;

    // p - x for a residue x of p = 2^61 - c
    internal static ulong Negate(ulong x, ulong c) => (1UL << 61) - c - x;

    // one step of the reduction modulo p = 2^61 - c, using 2^61 = c mod p
    private static UInt128 Fold(UInt128 x, ulong c) => (x >> 61) * c + ((ulong)x & Mask);

    // x mod p for p = 2^61 - c, 0 < c < 2^16: three folds leave less than 2 p
    internal static ulong Reduce(UInt128 x, ulong c)
    {
        ulong r = (ulong)Fold(Fold(Fold(x, c), c), c), p = (1UL << 61) - c;
        return r >= p ? r - p : r;
    }

    internal static ulong MulMod(ulong a, ulong b, ulong c) => Reduce(Product(a, b), c);

    internal static UInt128 Product(ulong a, ulong b)
    {
        ulong high = Math.BigMul(a, b, out ulong low);
        return new UInt128(high, low);
    }

    // sum of x_t y_t mod p for residues below 2^61: a term is below 2^122, so 32 of them fit beside a reduced sum
    private static ulong Dot(ReadOnlySpan<ulong> x, ReadOnlySpan<ulong> y, ulong c)
    {
        y = y[..x.Length];
        UInt128 sum = 0;
        for (int t = 0; t < x.Length; t++)
        {
            sum += Product(x[t], y[t]);
            if ((t & 31) == 31)
            {
                sum = Reduce(sum, c);
            }
        }

        return Reduce(sum, c);
    }

    internal static ulong Power(ulong value, ulong exponent, ulong c)
    {
        ulong result = 1;
        for (; exponent != 0; exponent >>= 1)
        {
            if ((exponent & 1) != 0)
            {
                result = MulMod(result, value, c);
            }

            value = MulMod(value, value, c);
        }

        return result;
    }

    // mixed radix: v = d_0 + d_1 p_0 + d_2 p_0 p_1 + ..., then the representative of v of smallest absolute value
    internal static BigInteger[] Combine(ulong[] residues, int count)
    {
        var basis = Basis.Of(count);
        var modulus = BigInteger.One;
        for (int s = 0; s < count; s++)
        {
            modulus *= (1UL << 61) - basis.Offsets[s];
        }

        var half = modulus >> 1;
        var result = new BigInteger[residues.Length / count];
        Span<ulong> digits = stackalloc ulong[count];
        Span<ulong> limbs = stackalloc ulong[count];
        Span<byte> bytes = stackalloc byte[count * sizeof(ulong)];
        for (int e = 0; e < result.Length; e++)
        {
            var residue = residues.AsSpan(e * count, count);
            for (int s = 0; s < count; s++)
            {
                ulong c = basis.Offsets[s], p = (1UL << 61) - c;
                ulong lower = Dot(digits[..s], basis.Radices[s], c);
                ulong difference = residue[s] >= lower ? residue[s] - lower : residue[s] + p - lower;
                digits[s] = MulMod(difference, basis.Inverses[s], c);
            }

            // Horner in 64-bit limbs, from the highest digit down
            int length = 0;
            for (int s = count - 1; s >= 0; s--)
            {
                ulong p = (1UL << 61) - basis.Offsets[s], carry = digits[s];
                for (int l = 0; l < length; l++)
                {
                    UInt128 t = Product(limbs[l], p) + carry;
                    limbs[l] = (ulong)t;
                    carry = (ulong)(t >> 64);
                }

                if (carry != 0)
                {
                    limbs[length++] = carry;
                }
            }

            for (int l = 0; l < length; l++)
            {
                BinaryPrimitives.WriteUInt64LittleEndian(bytes[(l * sizeof(ulong))..], limbs[l]);
            }

            var v = new BigInteger(bytes[..(length * sizeof(ulong))], isUnsigned: true);
            result[e] = v > half ? v - modulus : v;
        }

        return result;
    }

    // the absolute values of the entries as 64-bit limbs, least significant first, and their signs
    internal readonly struct Magnitudes
    {
        private readonly ulong[] _limbs;
        private readonly bool[] _negative;
        private readonly int _width;

        public Magnitudes(ReadOnlySpan<BigInteger> entries)
        {
            long bits = 1;
            foreach (var v in entries)
            {
                bits = Math.Max(bits, BigInteger.Abs(v).GetBitLength());
            }

            _width = (int)((bits + 63) / 64);
            _limbs = new ulong[entries.Length * _width];
            _negative = new bool[entries.Length];
            var bytes = new byte[_width * sizeof(ulong)];
            for (int e = 0; e < entries.Length; e++)
            {
                _negative[e] = entries[e].Sign < 0;
                Array.Clear(bytes);
                BigInteger.Abs(entries[e]).TryWriteBytes(bytes, out _, isUnsigned: true);
                for (int l = 0; l < _width; l++)
                {
                    _limbs[e * _width + l] = BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(l * sizeof(ulong)));
                }
            }
        }

        public void Reduce(ulong[] target, ulong c)
        {
            ulong p = (1UL << 61) - c, word = 8 * c; // 2^64 = 8 c mod p
            for (int e = 0; e < target.Length; e++)
            {
                ulong r = 0;
                for (int l = _width - 1; l >= 0; l--)
                {
                    r = MultiModularProduct.Reduce(Product(r, word) + _limbs[e * _width + l], c);
                }

                target[e] = _negative[e] && r != 0 ? p - r : r;
            }
        }
    }

    // the primes and the constants of the mixed radix, built on first use and enlarged when a larger bound needs it
    internal sealed class Basis
    {
        internal readonly ulong[] Offsets;
        internal readonly ulong[][] Radices;  // p_0 ... p_{t-1} mod p_s for t < s
        internal readonly ulong[] Inverses;   // (p_0 ... p_{s-1})^-1 mod p_s

        private static Basis? _shared;

        /// <summary>A basis of at least <paramref name="count"/> primes (at most <see cref="MaxBasis"/>).</summary>
        internal static Basis Of(int count)
        {
            var basis = Volatile.Read(ref _shared);
            if (basis is null || basis.Offsets.Length < count)
            {
                // a race only builds the same table twice
                basis = new Basis((int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(count, MaxPrimes)));
                Volatile.Write(ref _shared, basis);
            }

            return basis;
        }

        private Basis(int size)
        {
            Offsets = FindOffsets(size);
            Radices = new ulong[size][];
            Inverses = new ulong[size];
            for (int s = 0; s < size; s++)
            {
                ulong c = Offsets[s], p = (1UL << 61) - c, product = 1;
                Radices[s] = new ulong[s];
                for (int t = 0; t < s; t++)
                {
                    Radices[s][t] = product;
                    product = MulMod(product, Reduce((1UL << 61) - Offsets[t], c), c);
                }

                Inverses[s] = Power(product, p - 2, c);
            }
        }

        // the c of the largest primes 2^61 - c, by Miller-Rabin with the first twelve primes (exact below 2^64)
        private static ulong[] FindOffsets(int size)
        {
            var offsets = new ulong[size];
            int found = 0;
            for (ulong c = 1; found < size; c += 2)
            {
                if (IsPrime(c))
                {
                    offsets[found++] = c;
                }
            }

            return offsets;
        }

        private static bool IsPrime(ulong c)
        {
            ulong p = (1UL << 61) - c, odd = p - 1;
            int twos = BitOperations.TrailingZeroCount(odd);
            odd >>= twos;
            foreach (ulong witness in (ReadOnlySpan<ulong>)[2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37])
            {
                ulong z = Power(witness, odd, c);
                bool passes = z == 1 || z == p - 1;
                for (int i = 1; i < twos && !passes; i++)
                {
                    z = MulMod(z, z, c);
                    passes = z == p - 1;
                }

                if (!passes)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
