using System.Diagnostics.Contracts;

// The classes of the deadline histogram of AxiomSharp.Realtime.
static partial class HistogramKernel
{
    [Prove]
    static bool ClassHoldsItsDuration(long nanoseconds)
    {
        Prove.Assume(nanoseconds >= 0 && nanoseconds <= Limit);
        int index = Index(nanoseconds);
        long upper = Upper(index);
        return index >= 0 && index < Size && upper >= nanoseconds && upper - nanoseconds <= nanoseconds / 32;
    }
}
