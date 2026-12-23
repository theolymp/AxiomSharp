using System.Diagnostics.Contracts;

// Plain versions the optimised kernels are compared with.
static class Reference
{
    internal static ulong Euclid(ulong a, ulong b)
    {
        while (b != 0)
            (a, b) = (b, a % b);
        return a;
    }
}

// Canary: a false postcondition must be refuted. Without CONTRACTS_FULL all contracts vanish silently, this check
// no longer fails as expected and the run turns red.
static class Canary
{
    [ProveFails]
    static long FalseEnsures(long x)
    {
        Contract.Ensures(Contract.Result<long>() > x);
        return x;
    }
}
