namespace AxiomSharp.Realtime;

/// <summary>
/// A clock that moves only when told to, for tests without real timing. Its timestamps count ticks of 100 ns. May be used
/// from several threads.
/// </summary>
public sealed class SimulatedClock : TimeProvider
{
    private long _ticks;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override long GetTimestamp() => Volatile.Read(ref _ticks);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(GetTimestamp());

    /// <summary>Moves the clock forward.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A negative time.</exception>
    public void Advance(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, TimeSpan.Zero);
        Interlocked.Add(ref _ticks, time.Ticks);
    }

    // forward to a timestamp, never back
    internal void AdvanceTo(long timestamp)
    {
        long now;
        while ((now = Volatile.Read(ref _ticks)) < timestamp && Interlocked.CompareExchange(ref _ticks, timestamp, now) != now)
        {
        }
    }
}
