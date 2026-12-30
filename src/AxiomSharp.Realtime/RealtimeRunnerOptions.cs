using System.Runtime;

namespace AxiomSharp.Realtime;

/// <summary>Settings of a <see cref="RealtimeRunner{T}"/>.</summary>
public sealed record RealtimeRunnerOptions
{
    /// <summary>
    /// The priority of the processing thread, by default <see cref="ThreadPriority.Highest"/>. On Linux it has no effect
    /// under the normal scheduling policy: the thread keeps its nice value and policy. Raising it there needs a real-time
    /// policy or a lower nice value, which the operating system grants to privileged processes and which this package does
    /// not set.
    /// </summary>
    public ThreadPriority Priority { get; init; } = ThreadPriority.Highest;

    /// <summary>
    /// A garbage collector latency mode for the time between start and stop, for example
    /// <see cref="GCLatencyMode.SustainedLowLatency"/>; null (the default) leaves it alone. The setting belongs to the whole
    /// process. On stop the old mode is restored only if the current mode is still the one the runner set; a change by other
    /// code stays. <see cref="GCLatencyMode.NoGCRegion"/> cannot be set this way.
    /// </summary>
    public GCLatencyMode? LatencyMode { get; init; }
}
