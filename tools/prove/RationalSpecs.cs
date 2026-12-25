using System.Numerics;

// Specs for the private fast paths of IntegerRationalKernel (methods extracted verbatim, see extract.sh).
static partial class IntegerRationalKernel
{
    [Prove]
    static bool Fits31Range(long v) => Fits31(v) == (v >= -Limit31 && v <= Limit31);

    // Half open: -2^62 passes although the remarks of the kernel say "magnitudes below 2^62".
    [Prove]
    static bool Fits62Range(long v) => Fits62(v) == (v >= -Limit62 && v < Limit62);

    // Expected to fail: the reading "|v| < 2^62" of the remarks.
    [ProveFails]
    static bool Fits62IsSymmetric(long v) => Fits62(v) == (v > -Limit62 && v < Limit62);

    [Prove]
    static bool GcdOfZero(ulong a) => Gcd(a, 0) == a & Gcd(0, a) == a;
}

static partial class RoundingKernel
{
    // bits: 53 mantissa bits and one rounding bit. Even: exact or rounded down. Odd: up if something follows, else to even.
    [Prove]
    static bool HalfToEvenIsNearest(long bits, bool sticky)
    {
        Prove.Assume(bits >= 0 & bits <= 1L << 54);
        long r = HalfToEven(bits, sticky);
        long error = 2 * r - bits;
        return (bits & 1) == 0 ? error == 0 : sticky ? error == 1 : (error == 1 | error == -1) & (r & 1) == 0;
    }
}
