namespace AxiomSharp.Realtime;

/// <summary>
/// A summary of measured durations, one per block, compared with the duration of their block.
/// </summary>
/// <param name="Count">The number of blocks measured.</param>
/// <param name="Missed">The number of blocks whose measured duration was longer than the block lasts.</param>
/// <param name="P50">The median.</param>
/// <param name="P99">The 99th percentile.</param>
/// <param name="Max">The longest duration.</param>
/// <remarks>
/// A percentile $p$ of $n$ values is the value of rank $\lceil p n \rceil$ in ascending order. The values are counted in a
/// fixed histogram, so <see cref="P50"/> and <see cref="P99"/> are upper bounds: at least the true value and at most
/// $1 + 1/32$ times it (up to the 100 ns steps of <see cref="TimeSpan"/>), and never above <see cref="Max"/>.
/// Durations from $2^{40}$ ns (about 18 minutes) on share one class and are reported as <see cref="Max"/>.
/// </remarks>
public readonly record struct TimingStatistics(long Count, long Missed, TimeSpan P50, TimeSpan P99, TimeSpan Max);
