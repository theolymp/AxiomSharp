#nullable enable

namespace AxiomSharp.TestSupport;

/// <summary>Measures what a piece of code allocates on the calling thread.</summary>
internal static class Allocated
{
    /// <summary>The bytes that <paramref name="run"/> allocates in the steady state; warm it up before.</summary>
    // GC.GetAllocatedBytesForCurrentThread can jump by up to 8 KB, the unused rest of the allocation buffer of the thread,
    // while another thread allocates large objects, even if this thread allocates nothing. Tests run in parallel, so one
    // measurement is not reliable. What the code really allocates shows up in every measurement, hence the minimum.
    public static long Bytes(Action run)
    {
        long least = long.MaxValue;
        for (int i = 0; i < 10 && least != 0; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            run();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return least;
    }
}
