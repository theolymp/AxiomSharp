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
