namespace AxiomSharp.Realtime;

/// <summary>
/// Durations in nanoseconds in a histogram of fixed size: exact below 64, then 32 classes per power of two. One thread
/// records, any thread reads; neither allocates nor locks.
/// </summary>
internal sealed class TimingHistogram
{
    internal const int Size = 1152;
    internal const long Limit = (1L << 40) - 1;

    private readonly long[] _buckets = new long[Size];
    private long _missed;
    private long _max;

    // the order of the writes (maximum, class, missed) and the opposite order of the reads keep
    // Missed <= Count and P99 <= Max in a summary taken while blocks are recorded
    public void Record(long nanoseconds, bool missed)
    {
        nanoseconds = Math.Max(0, nanoseconds);
        if (nanoseconds > _max)
        {
            Volatile.Write(ref _max, nanoseconds);
        }

        ref long bucket = ref _buckets[Index(nanoseconds)];
        Volatile.Write(ref bucket, bucket + 1);
        if (missed)
        {
            Volatile.Write(ref _missed, _missed + 1);
        }
    }

    // for the recording thread only
    public void Clear()
    {
        Volatile.Write(ref _missed, 0);
        for (int i = 0; i < Size; i++)
        {
            Volatile.Write(ref _buckets[i], 0);
        }

        Volatile.Write(ref _max, 0);
    }

    public TimingStatistics Read()
    {
        long missed = Volatile.Read(ref _missed);
        Span<long> copy = stackalloc long[Size];
        long count = 0;
        for (int i = 0; i < Size; i++)
        {
            copy[i] = Volatile.Read(ref _buckets[i]);
            count += copy[i];
        }

        long max = Volatile.Read(ref _max);
        return new TimingStatistics(count, missed, Span(Percentile(copy, count, 50, max)), Span(Percentile(copy, count, 99, max)), Span(max));
    }

    /// <summary>The class of a duration.</summary>
    internal static int Index(long nanoseconds)
    {
        long v = Math.Min(nanoseconds, Limit);
        if (v < 64)
        {
            return (int)v;
        }

        // floor(log2 v) - 5 by halving; BitOperations is outside what tools/prove can follow
        int shift = 0;
        if ((v >> shift) >= 1L << 37) { shift += 32; }
        if ((v >> shift) >= 1L << 21) { shift += 16; }
        if ((v >> shift) >= 1L << 13) { shift += 8; }
        if ((v >> shift) >= 1L << 9) { shift += 4; }
        if ((v >> shift) >= 1L << 7) { shift += 2; }
        if ((v >> shift) >= 1L << 6) { shift += 1; }

        return (shift * 32) + (int)(v >> shift);
    }

    /// <summary>The largest duration of a class.</summary>
    internal static long Upper(int index)
    {
        if (index < 64)
        {
            return index;
        }

        int shift = (index / 32) - 1;
        return ((long)(index - (shift * 32) + 1) << shift) - 1;
    }

    private static long Percentile(ReadOnlySpan<long> buckets, long count, int percent, long max)
    {
        if (count == 0)
        {
            return 0;
        }

        long rank = (long)((((Int128)count * percent) + 99) / 100);
        long seen = 0;
        for (int i = 0; i < Size - 1; i++)
        {
            seen += buckets[i];
            if (seen >= rank)
            {
                return Math.Min(Upper(i), max);
            }
        }

        return max;
    }

    // rounded up to the 100 ns of a TimeSpan tick
    private static TimeSpan Span(long nanoseconds) => new((nanoseconds / 100) + (nanoseconds % 100 == 0 ? 0 : 1));
}
