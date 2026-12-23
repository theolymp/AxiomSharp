#nullable enable

using System.Buffers.Binary;
using System.Numerics;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Minimal in-place fixed-point kernel for the power series of <see cref="RationalMath"/>: non-negative
/// integers as fixed-width little-endian spans of 64-bit limbs, plus accumulators in two's complement.
/// </summary>
/// <remarks>
/// <para>
/// A series step such as $t_{k+1} = \lfloor \lfloor t_k \cdot z \cdot 2^{-w} \rfloor / n \rfloor$ costs several
/// immutable <see cref="BigInteger"/> operations, each allocating a result and (on .NET 11) zeroing a 512-byte
/// scratch buffer on the stack. At the working precisions of typical requests (2–10 limbs) that fixed overhead
/// dominates; the kernel works in reusable buffers instead and needs no allocation per term.
/// </para>
/// <para>
/// All operations are exact integer operations on magnitudes. Truncating a magnitude equals truncation toward
/// zero of the signed value, so the series produce bit-identical results to the <see cref="BigInteger"/> versions.
/// </para>
/// </remarks>
internal static class FixedPointLimbs
{
    /// <summary>Above this operand size (in limbs) products are delegated to <see cref="BigInteger"/> (sub-quadratic multiplication).</summary>
    private const int SchoolbookLimit = 32;

    /// <summary>Number of limbs that holds every value below $2^{bits}$ with one spare limb.</summary>
    public static int LimbsFor(int bits) => bits / 64 + 2;

    /// <summary>Writes $|v|$ into <paramref name="dst"/> (all limbs overwritten).</summary>
    public static void Load(BigInteger v, Span<ulong> dst)
    {
        dst.Clear();
        if (v.IsZero)
        {
            return;
        }

        var abs = BigInteger.Abs(v);
        int byteCount = abs.GetByteCount(isUnsigned: true);
        if (byteCount > dst.Length * 8)
        {
            throw new InvalidOperationException("Fixed-point buffer too small.");
        }

        Span<byte> bytes = byteCount <= 512 ? stackalloc byte[byteCount] : new byte[byteCount];
        abs.TryWriteBytes(bytes, out int written, isUnsigned: true, isBigEndian: false);
        int i = 0;
        for (; (i + 1) * 8 <= written; i++)
        {
            dst[i] = BinaryPrimitives.ReadUInt64LittleEndian(bytes.Slice(i * 8));
        }

        if (i * 8 < written)
        {
            ulong limb = 0;
            for (int b = written - 1; b >= i * 8; b--)
            {
                limb = (limb << 8) | bytes[b];
            }

            dst[i] = limb;
        }
    }

    /// <summary>The magnitude <paramref name="mag"/> with the given sign as a <see cref="BigInteger"/>.</summary>
    public static BigInteger ToBigInteger(ReadOnlySpan<ulong> mag, bool negative = false)
    {
        int n = Used(mag);
        if (n == 0)
        {
            return BigInteger.Zero;
        }

        if (n == 1)
        {
            var single = new BigInteger(mag[0]);
            return negative ? -single : single;
        }
        Span<byte> bytes = n <= 64 ? stackalloc byte[n * 8] : new byte[n * 8];
        for (int i = 0; i < n; i++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.Slice(i * 8), mag[i]);
        }

        var value = new BigInteger(bytes, isUnsigned: true, isBigEndian: false);
        return negative ? -value : value;
    }

    /// <summary>A two's-complement accumulator (sign = top bit of the last limb) as a <see cref="BigInteger"/>.</summary>
    public static BigInteger TwosComplementToBigInteger(Span<ulong> acc)
    {
        if ((long)acc[^1] >= 0)
        {
            return ToBigInteger(acc);
        }

        Negate(acc);
        var value = -ToBigInteger(acc);
        Negate(acc);
        return value;
    }

    /// <summary>True if the accumulator (two's complement) is negative.</summary>
    public static bool IsNegative(ReadOnlySpan<ulong> acc) => (long)acc[^1] < 0;

    /// <summary>Number of limbs up to and including the most significant non-zero one.</summary>
    public static int Used(ReadOnlySpan<ulong> a) => a.LastIndexOfAnyExcept(0UL) + 1;

    public static bool IsZero(ReadOnlySpan<ulong> a) => a.IndexOfAnyExcept(0UL) < 0;

    /// <summary>Two's-complement negation in place.</summary>
    public static void Negate(Span<ulong> a)
    {
        ulong carry = 1;
        for (int i = 0; i < a.Length; i++)
        {
            ulong v = ~a[i] + carry;
            carry = v < carry ? 1UL : 0UL;
            a[i] = v;
        }
    }

    /// <summary><paramref name="acc"/> += <paramref name="mag"/> (modulo $2^{64\,len}$, i.e. also for two's complement).</summary>
    public static void Add(Span<ulong> acc, ReadOnlySpan<ulong> mag)
    {
        int n = Used(mag);
        ulong carry = 0;
        int i = 0;
        for (; i < n; i++)
        {
            ulong a = acc[i], s = a + mag[i];
            ulong c1 = s < a ? 1UL : 0UL;
            s += carry;
            ulong c2 = s < carry ? 1UL : 0UL;
            acc[i] = s;
            carry = c1 | c2;
        }
        for (; carry != 0 && i < acc.Length; i++)
        {
            acc[i]++;
            carry = acc[i] == 0 ? 1UL : 0UL;
        }
    }

    /// <summary><paramref name="acc"/> -= <paramref name="mag"/> (modulo $2^{64\,len}$, i.e. also for two's complement).</summary>
    public static void Subtract(Span<ulong> acc, ReadOnlySpan<ulong> mag)
    {
        int n = Used(mag);
        ulong borrow = 0;
        int i = 0;
        for (; i < n; i++)
        {
            ulong a = acc[i], m = mag[i];
            ulong d = a - m;
            ulong b1 = a < m ? 1UL : 0UL;
            ulong d2 = d - borrow;
            ulong b2 = d < borrow ? 1UL : 0UL;
            acc[i] = d2;
            borrow = b1 | b2;
        }
        for (; borrow != 0 && i < acc.Length; i++)
        {
            borrow = acc[i] == 0 ? 1UL : 0UL;
            acc[i]--;
        }
    }

    /// <summary>Compares two magnitudes of equal buffer length.</summary>
    public static int Compare(ReadOnlySpan<ulong> a, ReadOnlySpan<ulong> b)
    {
        for (int i = a.Length - 1; i >= 0; i--)
        {
            if (a[i] != b[i])
            {
                return a[i] < b[i] ? -1 : 1;
            }
        }

        return 0;
    }

    /// <summary><paramref name="a"/> ← ⌊a / d⌋ in place for 0 &lt; d.</summary>
    public static void DivideInPlace(Span<ulong> a, ulong d)
    {
        int n = Used(a);
        if (d <= uint.MaxValue)
        {
            // Two 64/32-bit steps per limb (remainder < d < 2^32, so each partial dividend fits 64 bits).
            ulong rem = 0;
            for (int i = n - 1; i >= 0; i--)
            {
                ulong limb = a[i];
                ulong hi = (rem << 32) | (limb >> 32);
                ulong q1 = hi / d;
                rem = hi - q1 * d;
                ulong lo = (rem << 32) | (uint)limb;
                ulong q0 = lo / d;
                rem = lo - q0 * d;
                a[i] = (q1 << 32) | q0;
            }
        }
        else
        {
            UInt128 rem = 0;
            for (int i = n - 1; i >= 0; i--)
            {
                UInt128 cur = (rem << 64) | a[i];
                ulong q = (ulong)(cur / d);
                rem = cur - (UInt128)q * d;
                a[i] = q;
            }
        }
    }

    /// <summary>
    /// <paramref name="dst"/> ← ⌊a·b / 2^shift⌋ for magnitudes; <paramref name="scratch"/> needs
    /// <c>a.Length + b.Length</c> limbs. <paramref name="dst"/> may alias <paramref name="a"/> or <paramref name="b"/>.
    /// </summary>
    public static void MultiplyShiftRight(ReadOnlySpan<ulong> a, ReadOnlySpan<ulong> b, int shift, Span<ulong> dst, Span<ulong> scratch)
    {
        int na = Used(a), nb = Used(b);
        if (na == 0 || nb == 0)
        {
            dst.Clear();
            return;
        }

        if (na > SchoolbookLimit && nb > SchoolbookLimit)
        {
            Load((ToBigInteger(a) * ToBigInteger(b)) >> shift, dst);
            return;
        }

        int np = na + nb;
        Span<ulong> p = scratch.Slice(0, np);
        p.Clear();
        for (int i = 0; i < na; i++)
        {
            ulong ai = a[i];
            if (ai == 0)
            {
                continue;
            }

            ulong carry = 0;
            for (int j = 0; j < nb; j++)
            {
                ulong hi = Math.BigMul(ai, b[j], out ulong lo);
                lo += carry;
                hi += lo < carry ? 1UL : 0UL;
                ulong s = p[i + j];
                lo += s;
                hi += lo < s ? 1UL : 0UL;
                p[i + j] = lo;
                carry = hi;
            }
            p[i + nb] = carry;
        }

        int limbShift = shift >> 6, bitShift = shift & 63;
        int used = Used(p);
        long resultBits = (used - 1) * 64L + (64 - BitOperations.LeadingZeroCount(p[used - 1])) - shift;
        if (resultBits > dst.Length * 64L)
        {
            throw new InvalidOperationException("Fixed-point buffer too small.");
        }

        for (int k = 0; k < dst.Length; k++)
        {
            int src = k + limbShift;
            ulong lo = src < np ? p[src] : 0;
            if (bitShift != 0)
            {
                ulong hi = src + 1 < np ? p[src + 1] : 0;
                lo = (lo >> bitShift) | (hi << (64 - bitShift));
            }
            dst[k] = lo;
        }
    }
}
