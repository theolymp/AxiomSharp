using System.Diagnostics.Contracts;
using System.Numerics;

// Assumption, not a proof: DotNetProve cannot read BitOperations.TrailingZeroCount (its software path uses a
// static table). This is the documented behaviour of the method; every proof that uses it says "conditional".
static class TrustedContracts
{
    [AssumeContract("System.Numerics.BitOperations::TrailingZeroCount")]
    static int TrailingZeros(ulong value)
    {
        Contract.Ensures(value == 0 ? Contract.Result<int>() == 64
            : Contract.Result<int>() >= 0 && Contract.Result<int>() < 64
              && (value >> Contract.Result<int>() & 1) == 1
              && (value & ((1UL << Contract.Result<int>()) - 1)) == 0);
        // Any body that meets the contract: it only shows that the contract can be satisfied.
        if (value == 0) return 64;
        int n = 0;
        if ((value & 0xFFFFFFFF) == 0) { n += 32; value >>= 32; }
        if ((value & 0xFFFF) == 0) { n += 16; value >>= 16; }
        if ((value & 0xFF) == 0) { n += 8; value >>= 8; }
        if ((value & 0xF) == 0) { n += 4; value >>= 4; }
        if ((value & 0x3) == 0) { n += 2; value >>= 2; }
        if ((value & 0x1) == 0) { n += 1; }
        return n;
    }
}

static partial class IntegerRationalKernel
{
    // The binary GCD returns what Euclid's algorithm returns, on all pairs below 2^4.
    [EquivalentTo(nameof(Euclid))]
    static ulong BinaryGcd(ulong a, ulong b)
    {
        Contract.Requires(a < 16 & b < 16);
        return Gcd(a, b);
    }

    static ulong Euclid(ulong a, ulong b) => Reference.Euclid(a, b);
}
