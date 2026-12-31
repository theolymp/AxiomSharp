#nullable enable

using System.Numerics;
using System.Runtime.CompilerServices;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Allocation-free kernels for <c>Rational&lt;Integer&gt;</c> (the generated generic rational calls them when its
/// numerator and denominator type is <see cref="Integer"/>). They mirror the fast paths of <see cref="Rational"/>:
/// gcd-of-denominators addition, cross-cancelling multiplication and cross-multiplying comparison.
/// </summary>
/// <remarks>
/// Two tiers, both entered only when every operand is held inline: all magnitudes below $2^{31}$ run in plain 64-bit
/// arithmetic (products and the sum of two products stay below $2^{63}$), magnitudes below $2^{62}$ run in
/// <see cref="Int128"/> (the sum of two products stays below $2^{125}$). Everything else returns <c>false</c> and the
/// caller uses the general path. Results are returned as numerator and <i>denominator minus one</i> (the stored form).
/// </remarks>
internal static class IntegerRationalKernel
{
    private const long Limit31 = int.MaxValue;   // |value| <= 2^31 - 1
    private const long Limit62 = 1L << 62;       // -2^62 <= value < 2^62

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool Fits31(long v) => (ulong)(v + Limit31) <= 2UL * Limit31;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Fits62(long v) => (ulong)(v + Limit62) < (1UL << 63);

    // Euclid's algorithm: a hardware division removes many bits at once, the first step also handles operands of very
    // different size.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static ulong Gcd(ulong a, ulong b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a;
    }

    // ---- words ----------------------------------------------------------------------------------
    // A word is a value of [-long.MaxValue, long.MaxValue]: long.MinValue is excluded, so that words can be negated.

    /// <summary>The sum of two words, false when it is not a word.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryAddWords(long a, long b, out long sum)
    {
        sum = unchecked(a + b);
        return ((a ^ sum) & (b ^ sum)) >= 0 && sum != long.MinValue;
    }

    /// <summary>Whether the 128-bit number with these halves is a word.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsWord(long high, long low) => high == low >> 63 && low != long.MinValue;

    /// <summary>Whether a 128-bit number is a word.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsWordValue(Int128 value) => value > long.MinValue && value <= long.MaxValue;

    // ---- addition: a/(b0+1) + c/(d0+1) ----------------------------------------------------------

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryAdd(in Integer an, in Integer bm1, in Integer cn, in Integer dm1, out Integer n, out Integer dm1Out)
    {
        if (an.TryGetInt64(out long a) && bm1.TryGetInt64(out long b0) && cn.TryGetInt64(out long c) && dm1.TryGetInt64(out long d0))
        {
            if (Fits31(a) && Fits31(c) && (ulong)b0 < (ulong)Limit31 && (ulong)d0 < (ulong)Limit31)
            {
                AddSmall(a, b0 + 1, c, d0 + 1, out long rn, out long rd);
                n = Integer.FromInt64(rn); dm1Out = Integer.FromInt64(rd - 1);
                return true;
            }
            if (Fits62(a) && Fits62(c) && (ulong)b0 < (ulong)Limit62 && (ulong)d0 < (ulong)Limit62)
            {
                AddWide(a, b0 + 1, c, d0 + 1, out Int128 wn, out Int128 wd);
                n = Integer.FromInt128(wn); dm1Out = Integer.FromInt128(wd - 1);
                return true;
            }
        }
        n = default; dm1Out = default;
        return false;
    }

    internal static void AddSmall(long a, long b, long c, long d, out long n, out long den)
    {
        if (b == d)
        {
            long s = a + c;
            if (s == 0) { n = 0; den = 1; return; }
            long gs = (long)Gcd((ulong)Math.Abs(s), (ulong)b);
            n = s / gs; den = b / gs;
            return;
        }
        long g = (long)Gcd((ulong)b, (ulong)d);
        if (g == 1) { n = a * d + c * b; den = b * d; return; }
        long bg = b / g, dg = d / g;
        long t = a * dg + c * bg;
        if (t == 0) { n = 0; den = 1; return; }
        long g2 = (long)Gcd((ulong)Math.Abs(t), (ulong)g);
        if (g2 == 1) { n = t; den = b * dg; }
        else { n = t / g2; den = bg * (d / g2); }
    }

    // a/b + c/d for words (b, d > 0, both fractions reduced): the result is reduced. Where an intermediate value fits
    // 64 bits, the gcd and the divisions run there: 128-bit division has no hardware instruction.
    internal static void AddWide(long a, long b, long c, long d, out Int128 n, out Int128 den)
    {
        if (b == d)
        {
            Int128 s = (Int128)a + c;
            if (s == 0) { n = 0; den = 1; return; }
            ulong gs = GcdWide(s, (ulong)b);
            n = Quotient(s, gs); den = b / (long)gs;
            return;
        }
        ulong g = Gcd((ulong)b, (ulong)d);
        if (g == 1) { n = (Int128)a * d + (Int128)c * b; den = (Int128)b * d; return; }
        long bg = b / (long)g, dg = d / (long)g;
        Int128 t = (Int128)a * dg + (Int128)c * bg;
        if (t == 0) { n = 0; den = 1; return; }
        ulong g2 = GcdWide(t, g);
        if (g2 == 1) { n = t; den = (Int128)b * dg; }
        else { n = Quotient(t, g2); den = (Int128)bg * (d / (long)g2); }
    }

    // gcd(|x|, g) for g > 0
    private static ulong GcdWide(Int128 x, ulong g)
    {
        UInt128 magnitude = (UInt128)Int128.Abs(x);
        ulong rest = magnitude <= ulong.MaxValue ? (ulong)magnitude % g : (ulong)(magnitude % g);
        return Gcd(g, rest);
    }

    // x / g for a divisor g of x
    private static Int128 Quotient(Int128 x, ulong g)
        => g == 1 ? x : x >= long.MinValue && x <= long.MaxValue ? (long)x / (long)g : x / (long)g;

    // ---- multiplication: (a/b)(c/d) -------------------------------------------------------------

    /// <summary>Product of <c>a/(b0+1)</c> and <c>c/(d0+1)</c>.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryMul(in Integer an, in Integer bm1, in Integer cn, in Integer dm1, out Integer n, out Integer dm1Out)
    {
        if (an.TryGetInt64(out long a) && bm1.TryGetInt64(out long b0) && cn.TryGetInt64(out long c) && dm1.TryGetInt64(out long d0)
            && (ulong)b0 < (ulong)Limit62 && (ulong)d0 < (ulong)Limit62)
        {
            return MulLongs(a, b0 + 1, c, d0 + 1, out n, out dm1Out);
        }

        n = default; dm1Out = default;
        return false;
    }

    /// <summary>Quotient of <c>a/(b0+1)</c> by <c>c/(d0+1)</c>; <paramref name="cn"/> must be non-zero.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryDiv(in Integer an, in Integer bm1, in Integer cn, in Integer dm1, out Integer n, out Integer dm1Out)
    {
        // (a/b) / (c/d) = (a/b) * (d/c) with the sign moved to the numerator.
        if (an.TryGetInt64(out long a) && bm1.TryGetInt64(out long b0) && cn.TryGetInt64(out long c) && dm1.TryGetInt64(out long d0)
            && (ulong)b0 < (ulong)Limit62 && (ulong)d0 < (ulong)Limit62 && Fits62(c))
        {
            long num = d0 + 1, den = c;
            if (den < 0) { num = -num; den = -den; }
            return MulLongs(a, b0 + 1, num, den, out n, out dm1Out);
        }
        n = default; dm1Out = default;
        return false;
    }

    // b, d > 0, gcd(|a|, b) = gcd(|c|, d) = 1: cross-cancel, then the product is already reduced.
    private static bool MulLongs(long a, long b, long c, long d, out Integer n, out Integer dm1Out)
    {
        if (Fits31(a) && Fits31(c) && b <= Limit31 && d <= Limit31)
        {
            if (a == 0 || c == 0) { n = default; dm1Out = default; return true; }
            long g1 = d == 1 ? 1 : (long)Gcd((ulong)Math.Abs(a), (ulong)d);
            long g2 = b == 1 ? 1 : (long)Gcd((ulong)Math.Abs(c), (ulong)b);
            n = Integer.FromInt64((a / g1) * (c / g2));
            dm1Out = Integer.FromInt64((b / g2) * (d / g1) - 1);
            return true;
        }
        if (Fits62(a) && Fits62(c))
        {
            if (a == 0 || c == 0) { n = default; dm1Out = default; return true; }
            long g1 = (long)Gcd((ulong)Math.Abs(a), (ulong)d), g2 = (long)Gcd((ulong)Math.Abs(c), (ulong)b);
            n = Integer.FromInt128((Int128)(a / g1) * (c / g2));
            dm1Out = Integer.FromInt128((Int128)(b / g2) * (d / g1) - 1);
            return true;
        }
        n = default; dm1Out = default;
        return false;
    }

    // ---- comparison -----------------------------------------------------------------------------

    /// <summary>Compares <c>a/(b0+1)</c> with <c>c/(d0+1)</c>; false when an operand is not small.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TryCompare(in Integer an, in Integer bm1, in Integer cn, in Integer dm1, out int result)
    {
        if (an.TryGetInt64(out long a) && bm1.TryGetInt64(out long b0) && cn.TryGetInt64(out long c) && dm1.TryGetInt64(out long d0))
        {
            if (b0 == d0) { result = a.CompareTo(c); return true; }
            if (Fits31(a) && Fits31(c) && (ulong)b0 < (ulong)Limit31 && (ulong)d0 < (ulong)Limit31)
            {
                result = (a * (d0 + 1)).CompareTo(c * (b0 + 1));
                return true;
            }
            if (Fits62(a) && Fits62(c) && (ulong)b0 < (ulong)Limit62 && (ulong)d0 < (ulong)Limit62)
            {
                result = ((Int128)a * (d0 + 1)).CompareTo((Int128)c * (b0 + 1));
                return true;
            }
        }
        result = 0;
        return false;
    }
}
