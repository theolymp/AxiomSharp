using System.Diagnostics.Contracts;

// Assumption, not a proof (pass "modular"): the gcd of a positive b lies in [1, b] and divides both. With it
// AddSmall can be checked without unfolding the binary gcd, which the solver cannot finish.
static class GcdContract
{
    [AssumeContract("IntegerRationalKernel::Gcd")]
    static ulong Gcd(ulong a, ulong b)
    {
        Contract.Requires(b > 0);
        Contract.Ensures(Contract.Result<ulong>() > 0 && Contract.Result<ulong>() <= b);
        Contract.Ensures(a % Contract.Result<ulong>() == 0 && b % Contract.Result<ulong>() == 0);
        return 1;
    }
}

static partial class IntegerRationalKernel
{
    // Integers, not reduced fractions: the result is a*d + c*b over b*d.
    [Prove]
    static bool AddSmallValue(long a, long b, long c, long d)
    {
        Prove.Assume(a > -4 & a < 4 & c > -4 & c < 4 & b > 0 & b < 4 & d > 0 & d < 4);
        AddSmall(a, b, c, d, out long n, out long den);
        return den > 0 && n * (b * d) == (a * d + c * b) * den;
    }
}
