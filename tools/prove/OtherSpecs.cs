using System.Diagnostics.Contracts;
using System.Numerics;

static partial class ModularKernel
{
    [Prove]
    static bool ModAddSmall(long a, long b, long m)
    {
        Prove.Assume(m > 0 & m < 8 & a > -8 & a < 8 & b > -8 & b < 8);
        long r = ModAdd(a, b, m);
        return r >= 0 && r < m && (r - (a + b)) % m == 0;
    }

    [Prove]
    static bool ModSubSmall(long a, long b, long m)
    {
        Prove.Assume(m > 0 & m < 8 & a > -8 & a < 8 & b > -8 & b < 8);
        long r = ModSub(a, b, m);
        return r >= 0 && r < m && (r - (a - b)) % m == 0;
    }
}

static partial class TheoreticKernel
{
    [Prove]
    static bool MagnitudeIsAbsoluteValue(long v) => Magnitude(v) == (v < 0 ? unchecked((ulong)(-v)) : (ulong)v);

    [Prove]
    static bool GcdUIsEuclid(ulong a, ulong b)
    {
        Prove.Assume(a < 8 & b < 8);
        return GcdU(a, b) == Reference.Euclid(a, b);
    }
}

static partial class PlaneKernel
{
    [Prove]
    static bool PlaneGcdIsEuclid(int a, int b)
    {
        Prove.Assume(a > 0 & a < 8 & b > 0 & b < 8);
        return Gcd(a, b) == (int)Reference.Euclid((ulong)a, (ulong)b);
    }
}

static partial class KarnaughKernel
{
    // Neighbouring cells of a Karnaugh map differ in exactly one variable.
    [Prove]
    static bool GrayNeighboursDifferInOneBit(int i)
    {
        Prove.Assume(i >= 0 & i < int.MaxValue);
        int x = Gray(i) ^ Gray(i + 1);
        return x != 0 && (x & (x - 1)) == 0;
    }

    // The map wraps around: the last and the first code of n bits are neighbours too.
    [Prove]
    static bool GrayWrapsAround(int n)
    {
        Prove.Assume(n > 0 & n < 31);
        int x = Gray((1 << n) - 1) ^ Gray(0);
        return x != 0 && (x & (x - 1)) == 0;
    }
}

static partial class SatKernel
{
    [Prove]
    static bool NegationFlipsTheLowBit(int l)
    {
        Prove.Assume(l != 0 & l > -(1 << 30) & l < (1 << 30));
        return Code(-l) == (Code(l) ^ 1) && Code(l) >= 0 && (Code(l) >> 1) + 1 == (l < 0 ? -l : l);
    }
}

static partial class StatisticsKernel
{
    // x stands for any number between v and the result: none of them has as many one bits as v.
    [Prove]
    static bool NextSameBitCountSmall(int v, int x)
    {
        Prove.Assume(v > 0 & v < 64);
        int w = NextSameBitCount(v);
        bool between = x > v & x < w;
        return w > v && BitOperations.PopCount((uint)w) == BitOperations.PopCount((uint)v)
            && (!between || BitOperations.PopCount((uint)x) != BitOperations.PopCount((uint)v));
    }
}

static partial class FftKernel
{
    [Prove]
    static bool PowerOfTwoHasOneBit(int n) => IsPowerOfTwo(n) == (n > 0 && BitOperations.PopCount((uint)n) == 1);
}

static partial class ResidueKernel
{
    // The result is a canonical residue of p = 2^61 - c, for every 128-bit argument.
    [Prove]
    static bool ReduceIsBelowThePrime(ulong high, ulong low, ulong c)
    {
        Prove.Assume(c > 0 & c < 65536);
        return Reduce(new UInt128(high, low), c) < (1UL << 61) - c;
    }

    // A fold subtracts quotient times p = 2^61 - c, so the residue stays. The product with p is written out as two terms.
    [Prove]
    static bool FoldSubtractsAMultipleOfThePrime(ulong high, ulong low, ulong c)
    {
        Prove.Assume(c > 0 & c < 65536);
        var x = new UInt128(high, low);
        UInt128 quotient = x >> 61;
        return x - Fold(x, c) == (quotient << 61) - quotient * c;
    }

    [Prove]
    static bool NegateIsTheAdditiveInverse(ulong x, ulong c)
    {
        Prove.Assume(c > 0 & c < 65536);
        Prove.Assume(x > 0 & x < (1UL << 61) - c);
        ulong negated = Negate(x, c);
        return negated < (1UL << 61) - c && negated + x == (1UL << 61) - c;
    }

    // bounds below 2^24 bits: enough primes, and not one more than needed
    [Prove]
    static bool PrimesCoverTheBound(long bits)
    {
        Prove.Assume(bits >= 0 & bits < 16777216);
        long primes = PrimesFor(bits);
        return primes * 60 >= bits + 1 && (primes - 1) * 60 < bits + 1;
    }
}

// Residue arithmetic of the modular Groebner bases: primes below 2^31 (the bounds are stated openly), residues in [0, p).
static partial class GroebnerResidueKernel
{
    [Prove]
    static bool GroebnerAddModIsTheSum(long a, long b, long p)
    {
        Prove.Assume(p > 1 & p < int.MaxValue & a >= 0 & a < p & b >= 0 & b < p);
        long r = AddMod(a, b, p);
        return r >= 0 && r < p && (r - (a + b)) % p == 0;
    }

    [Prove]
    static bool GroebnerSubModIsTheDifference(long a, long b, long p)
    {
        Prove.Assume(p > 1 & p < int.MaxValue & a >= 0 & a < p & b >= 0 & b < p);
        long r = SubMod(a, b, p);
        return r >= 0 && r < p && (r - (a - b)) % p == 0;
    }

    [Prove]
    static bool GroebnerNegModIsTheInverse(long a, long p)
    {
        Prove.Assume(p > 1 & p < int.MaxValue & a >= 0 & a < p);
        long r = NegMod(a, p);
        return r >= 0 && r < p && (r + a) % p == 0;
    }

    // Nonlinear: proved for operands below 8 only (z3 does not decide the 31-bit case); the product of residues below 2^31
    // fits a long, which the unit tests cover.
    [Prove]
    static bool GroebnerMulModSmall(long a, long b, long p)
    {
        Prove.Assume(p > 1 & p < 8 & a >= 0 & a < p & b >= 0 & b < p);
        long r = MulMod(a, b, p);
        return r >= 0 && r < p && (r - a * b) % p == 0;
    }
}

static partial class DotKernel
{
    // The split of a product into a high and a low half, as the vector lanes of SmallIntegerDot form it, is undone by Join.
    [Prove]
    static bool JoinOfTheSplitProductIsTheProduct(long x, long y)
    {
        Prove.Assume(x > -16 & x < 16 & y > -16 & y < 16);
        long p = x * y;
        return Join(p >> 32, p & 0xFFFFFFFFL) == p;
    }
}
