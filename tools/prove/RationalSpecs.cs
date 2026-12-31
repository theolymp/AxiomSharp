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

    // Euclid's loop against the definition, on all pairs below 2^4.
    [Prove]
    static bool GcdIsGreatestCommonDivisor(ulong a, ulong b, ulong k)
    {
        Prove.Assume(a < 16 & b < 16 & (a | b) != 0 & k > 0 & k < 16);
        ulong g = Gcd(a, b);
        return g > 0 && a % g == 0 & b % g == 0 & (a % k != 0 | b % k != 0 | k <= g);
    }

    // All words: the sum is returned exactly when it lies in [-long.MaxValue, long.MaxValue].
    [Prove]
    static bool TryAddWordsAddsOrReportsOverflow(long a, long b)
    {
        Prove.Assume(a != long.MinValue & b != long.MinValue);
        bool overflows = a > 0 & b > long.MaxValue - a | a < 0 & b < -long.MaxValue - a;
        bool ok = TryAddWords(a, b, out long sum);
        return ok == !overflows && (!ok || sum - a == b);
    }

    [Prove]
    static bool IsWordOfTheHalves(long high, long low)
        => IsWord(high, low) == (high == 0 & low >= 0 | high == -1 & low < 0 & low != long.MinValue);

    [Prove]
    static bool IsWordValueRange(long v) => IsWordValue(v) == (v != long.MinValue) && !IsWordValue((Int128)long.MaxValue + 1);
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
