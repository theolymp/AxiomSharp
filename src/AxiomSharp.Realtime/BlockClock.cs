using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Realtime;

/// <summary>A sample rate against the timestamps of a clock, in integers, so that comparisons are exact.</summary>
internal readonly struct BlockClock
{
    private readonly long _rate;          // samples per second = _rate / _perSecond
    private readonly long _perSecond;
    private readonly long _frequency;     // timestamps per second

    /// <summary>The same with the sample rate given with its unit, such as <c>48.Kilohertz()</c>.</summary>
    public BlockClock(HertzValue sampleRate, TimeProvider time)
        : this(sampleRate.Hertz, time)
    {
    }

    public BlockClock(Rational sampleRate, TimeProvider time)
    {
        if (sampleRate <= Rational.Zero || sampleRate.Numerator > int.MaxValue || sampleRate.Denominator > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate),
                "The sample rate is positive, with numerator and denominator below 2^31.");
        }

        _rate = (long)sampleRate.Numerator;
        _perSecond = (long)sampleRate.Denominator;
        _frequency = time.TimestampFrequency;
    }

    /// <summary>True if <paramref name="ticks"/> timestamps last longer than <paramref name="frames"/> samples.</summary>
    public bool Exceeds(long ticks, int frames) => (Int128)ticks * _rate > (Int128)frames * _perSecond * _frequency;

    /// <summary>The whole timestamps within <paramref name="frames"/> samples.</summary>
    public long Ticks(long frames) => (long)((Int128)frames * _perSecond * _frequency / _rate);

    public long Nanoseconds(long ticks) => (long)Int128.Min((Int128)ticks * 1_000_000_000 / _frequency, long.MaxValue);
}
