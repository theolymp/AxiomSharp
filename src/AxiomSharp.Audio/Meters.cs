using System.Runtime.InteropServices;
using System.Numerics;
using System.Numerics.Tensors;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>What a <see cref="LevelMeter"/> shows for one channel; levels are linear magnitudes, full scale 1.</summary>
/// <param name="SamplePeak">The largest sample magnitude since the reset.</param>
/// <param name="TruePeak">The largest magnitude of the oversampled signal since the reset (16 samples behind).</param>
/// <param name="HeldPeak">The peak indicator with hold and fall.</param>
/// <param name="Rms">The root mean square of the window.</param>
/// <param name="CrestFactor">Peak divided by RMS, both of the window; <c>null</c> for silence.</param>
/// <param name="Clipped">The samples since the reset whose magnitude reached the clip level.</param>
public readonly record struct ChannelLevels(
    double SamplePeak, double TruePeak, double HeldPeak, double Rms, double? CrestFactor, long Clipped)
{
    /// <summary>The sample peak in dBFS, $-\infty$ for silence.</summary>
    public double SamplePeakDb => 20 * Math.Log10(SamplePeak);

    /// <summary>The true peak in dBTP.</summary>
    public double TruePeakDb => 20 * Math.Log10(TruePeak);

    /// <summary>The held peak in dBFS.</summary>
    public double HeldPeakDb => 20 * Math.Log10(HeldPeak);

    /// <summary>The RMS in dBFS with a full-scale square wave at 0 (<see cref="DbfsConvention.SquareIsZero"/>).</summary>
    public double RmsDb => 20 * Math.Log10(Rms);
}

/// <summary>
/// Peak, true peak, RMS, crest factor, peak hold and clip counter of every channel of a running signal. Processing allocates
/// nothing and the results do not depend on the block sizes; a channel is read with the indexer. Not thread-safe.
/// Samples that are not finite count as 0.
/// </summary>
/// <remarks>
/// The held peak jumps to a new maximum at once, stays for the hold time and then falls by a constant number of dB per second.
/// The true peak is the estimate of <see cref="LoudnessMeter.TruePeak"/>.
/// </remarks>
/// <example><code>
/// var meter = new LevelMeter(48000);
/// meter.Process(block);                  // interleaved left, right
/// double left = meter[0].TruePeakDb;
/// </code></example>
public sealed class LevelMeter
{
    private readonly ChannelState[] _channels;
    private readonly int _holdFrames;
    private readonly double _fall;
    private readonly double _clip;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public LevelMeter(SamplingRate sampleRate, DurationValue window, int channels = 2, DurationValue? hold = null,
        Rational? fallRate = null, Rational? clipLevel = null)
        : this(sampleRate.Hertz, channels, window.Seconds, hold?.Seconds, fallRate, clipLevel)
    {
    }

    /// <summary>
    /// A meter for 1 to 64 channels. Defaults: RMS window 0.3 s, hold 1 s, fall 20 dB/s, clip level 1 (full scale).
    /// </summary>
    public LevelMeter(Rational sampleRate, int channels = 2, Rational? window = null, Rational? hold = null,
        Rational? fallRate = null, Rational? clipLevel = null)
    {
        if (!sampleRate.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channels, 64);
        SampleRate = sampleRate;
        Window = window ?? new Rational(3, 10);
        Hold = Checks.In(hold ?? 1, 0, 3600, nameof(hold));
        FallRate = Checks.In(fallRate ?? 20, 0, 100_000, nameof(fallRate));
        ClipLevel = clipLevel ?? 1;
        if (!ClipLevel.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(clipLevel), ClipLevel, "The clip level must be positive.");
        }

        _holdFrames = checked((int)Rational.Floor((Hold * sampleRate) + new Rational(1, 2)).Numerator);
        _fall = Math.Pow(10, -(FallRate / sampleRate).ToDouble() / 20);
        _clip = ClipLevel.ToDouble();
        _channels = new ChannelState[channels];
        for (int c = 0; c < channels; c++)
        {
            _channels[c] = new ChannelState(new SlidingMeter(sampleRate, Window));
        }
    }

    /// <summary>Frames per second.</summary>
    public Rational SampleRate { get; }

    /// <summary>The number of channels.</summary>
    public int Channels => _channels.Length;

    /// <summary>The window of RMS and crest factor in seconds.</summary>
    public Rational Window { get; }

    /// <summary>How long the held peak stays, in seconds.</summary>
    public Rational Hold { get; }

    /// <summary>The fall of the held peak after the hold time, in dB per second.</summary>
    public Rational FallRate { get; }

    /// <summary>The magnitude from which a sample counts as clipped.</summary>
    public Rational ClipLevel { get; }

    /// <summary>The values of a channel.</summary>
    public ChannelLevels this[int channel]
    {
        get
        {
            var s = _channels[channel];
            return new(s.Peak, s.TruePeak.Peak, s.Held, s.Window.RootMeanSquare, s.Window.CrestFactor, s.Clipped);
        }
    }

    /// <summary>Adds whole interleaved frames.</summary>
    public void Process<T>(ReadOnlySpan<T> interleaved)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        int channels = Channels;
        Checks.WholeFrames(interleaved.Length, channels);
        for (int c = 0; c < channels; c++)
        {
            for (int i = c; i < interleaved.Length; i += channels)
            {
                Add(_channels[c], double.CreateTruncating(interleaved[i]));
            }
        }
    }

    /// <summary>Adds a buffer with the sample rate and channel count of the meter.</summary>
    public void Process<T>(AudioBuffer<T> buffer)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        Checks.Matches(buffer, SampleRate, Channels);
        for (int c = 0; c < Channels; c++)
        {
            foreach (var sample in buffer[c])
            {
                Add(_channels[c], double.CreateTruncating(sample));
            }
        }
    }

    /// <summary>Forgets everything.</summary>
    public void Reset()
    {
        foreach (var s in _channels)
        {
            s.Window.Reset();
            s.TruePeak.Reset();
            (s.Peak, s.Held, s.HoldLeft, s.Clipped) = (0, 0, 0, 0);
        }
    }

    private void Add(ChannelState s, double sample)
    {
        double x = double.IsFinite(sample) ? sample : 0;
        double magnitude = Math.Abs(x);
        s.Window.Add(x);
        s.TruePeak.Add(x);
        s.Peak = Math.Max(s.Peak, magnitude);
        if (magnitude >= _clip)
        {
            s.Clipped++;
        }

        double held = s.HoldLeft > 0 ? s.Held : s.Held * _fall;
        if (magnitude >= held)
        {
            (s.Held, s.HoldLeft) = (magnitude, _holdFrames);
            return;
        }

        s.Held = held < 1e-30 ? 0 : held;
        if (s.HoldLeft > 0)
        {
            s.HoldLeft--;
        }
    }

    private sealed class ChannelState(SlidingMeter window)
    {
        public readonly SlidingMeter Window = window;
        public readonly TruePeakStream TruePeak = new();
        public double Peak;
        public double Held;
        public int HoldLeft;
        public long Clipped;
    }
}

/// <summary>What a <see cref="StereoMeter"/> shows.</summary>
/// <param name="Correlation">$\sum LR/\sqrt{\sum L^2\sum R^2}$ in $[-1, 1]$, <c>null</c> if a channel is silent in the window.</param>
/// <param name="Balance">
/// $10\log_{10}(\sum R^2/\sum L^2)$ in dB: positive if the right channel is louder, infinite if one channel is silent,
/// <c>null</c> if both are.
/// </param>
/// <param name="Mid">The RMS of $(L+R)/2$ in dBFS (square wave at 0), $-\infty$ for silence.</param>
/// <param name="Side">The RMS of $(L-R)/2$ in dBFS.</param>
public readonly record struct StereoReading(double? Correlation, double? Balance, double Mid, double Side);

/// <summary>
/// Correlation, balance and mid/side levels of a running stereo signal over a window. Processing allocates nothing and the
/// results do not depend on the block sizes. Not thread-safe.
/// </summary>
/// <remarks>A correlation below 0 warns that parts of the signal cancel when both channels are added to mono.</remarks>
public sealed class StereoMeter
{
    private readonly SlidingCorrelation _pair;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public StereoMeter(SamplingRate sampleRate, DurationValue window)
        : this(sampleRate.Hertz, window.Seconds)
    {
    }

    /// <summary>A meter with a window in seconds, 0.3 s by default.</summary>
    public StereoMeter(Rational sampleRate, Rational? window = null)
    {
        SampleRate = sampleRate;
        Window = window ?? new Rational(3, 10);
        _pair = new SlidingCorrelation(sampleRate, Window);
    }

    /// <summary>Frames per second.</summary>
    public Rational SampleRate { get; }

    /// <summary>The window in seconds.</summary>
    public Rational Window { get; }

    /// <summary>Adds whole interleaved frames (left, right).</summary>
    public void Process<T>(ReadOnlySpan<T> interleaved)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        Checks.WholeFrames(interleaved.Length, 2);
        for (int i = 0; i < interleaved.Length; i += 2)
        {
            _pair.Add(double.CreateTruncating(interleaved[i]), double.CreateTruncating(interleaved[i + 1]));
        }
    }

    /// <summary>Adds a stereo buffer with the sample rate of the meter.</summary>
    public void Process<T>(AudioBuffer<T> buffer)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        Checks.Matches(buffer, SampleRate, 2);
        _pair.Process(buffer[0], buffer[1]);
    }

    /// <summary>The values of the window.</summary>
    public StereoReading Read()
    {
        var s = _pair.Read();
        double? balance = s.MeanSquareX == 0 && s.MeanSquareY == 0 ? null : 10 * Math.Log10(s.MeanSquareY / s.MeanSquareX);
        return new(s.Coefficient, balance, 10 * Math.Log10(s.MeanSquareMid), 10 * Math.Log10(s.MeanSquareSide));
    }

    /// <summary>Forgets everything.</summary>
    public void Reset() => _pair.Reset();
}

/// <summary>
/// <see cref="LoudnessMeter"/> for a running signal: momentary (400 ms), short-term (3 s), gated integrated loudness, loudness
/// range and true peak. After the same samples <see cref="Report"/> gives the values of <see cref="LoudnessMeter"/>, in any
/// block sizes. Not thread-safe. Samples that are not finite count as 0.
/// </summary>
/// <remarks>
/// New momentary and short-term values appear every 100 ms. Processing allocates nothing for the reserved duration (one hour by
/// default); beyond it the store of block powers doubles. <see cref="Integrated"/> and <see cref="Range"/> go through all blocks
/// when read: read them at display rate, not per sample.
/// </remarks>
/// <example><code>
/// var meter = new LiveLoudness(48000);
/// meter.Process(block);                  // interleaved left, right
/// double? now = meter.Momentary;         // LUFS
/// double whole = meter.Integrated;
/// </code></example>
public sealed class LiveLoudness
{
    private readonly double[] _weights;
    private readonly Section _shelf;
    private readonly Section _pass;
    private readonly double[] _state;
    private readonly TruePeakStream[] _peaks;
    private readonly double[] _energy;
    private readonly double[] _frame;
    private readonly int _momentarySize;
    private readonly int _hop;
    private BlockPowers _momentary;
    private BlockPowers _shortTerm;
    private double[] _scratch;
    private long _frames;
    private int _at;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public LiveLoudness(SamplingRate sampleRate, DurationValue reserve, int channels = 2, IReadOnlyList<Rational>? weights = null)
        : this(sampleRate.Hertz, channels, weights, reserve.Seconds)
    {
    }

    /// <summary>
    /// A meter at 8 to 768 kHz. Without weights one channel is mono, two are stereo and six are 5.1 (L, R, C, LFE, Ls, Rs);
    /// <paramref name="reserve"/> is the duration in seconds (at most a day) whose blocks are stored without allocating.
    /// </summary>
    public LiveLoudness(Rational sampleRate, int channels = 2, IReadOnlyList<Rational>? weights = null, Rational? reserve = null)
    {
        if (sampleRate < 8000 || sampleRate > 768_000)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be between 8000 and 768000 Hz.");
        }

        weights ??= channels switch
        {
            1 => ChannelWeights.Mono,
            2 => ChannelWeights.Stereo,
            6 => ChannelWeights.Surround51,
            _ => throw new ArgumentException("Give the channel weights for this layout.", nameof(weights)),
        };
        if (channels < 1 || weights.Count != channels)
        {
            throw new ArgumentException("One weight per channel is needed.", nameof(weights));
        }

        if (weights.Any(w => w.IsNegative))
        {
            throw new ArgumentOutOfRangeException(nameof(weights), "The channel weights must not be negative.");
        }

        var seconds = Checks.In(reserve ?? 3600, 0, 86_400, nameof(reserve));
        SampleRate = sampleRate;
        double fs = sampleRate.ToDouble();
        _weights = [.. weights.Select(w => w.ToDouble())];
        (_shelf, _pass) = LoudnessMeter.Filters(fs);
        _state = new double[4 * channels];
        _peaks = new TruePeakStream[channels];
        for (int c = 0; c < channels; c++)
        {
            _peaks[c] = new TruePeakStream();
        }

        _frame = new double[channels];
        _momentarySize = (int)Math.Round(0.4 * fs);
        _hop = (int)Math.Round(0.1 * fs);
        _energy = new double[(int)Math.Round(3.0 * fs)];
        int blocks = (int)Rational.Ceiling(seconds * 10).Numerator + 1;
        _momentary = new BlockPowers(blocks);
        _shortTerm = new BlockPowers(blocks);
        _scratch = new double[blocks];
    }

    /// <summary>Frames per second.</summary>
    public Rational SampleRate { get; }

    /// <summary>The number of channels.</summary>
    public int Channels => _weights.Length;

    /// <summary>The exact duration of the signal since the reset, in seconds.</summary>
    public Rational Duration => _frames / SampleRate;

    /// <summary>The loudness of the last 400 ms block in LUFS, <c>null</c> before the first.</summary>
    public double? Momentary => _momentary.Count == 0 ? null : LoudnessMeter.Lufs(_momentary.Last);

    /// <summary>The loudness of the last 3 s window, <c>null</c> before the first.</summary>
    public double? ShortTerm => _shortTerm.Count == 0 ? null : LoudnessMeter.Lufs(_shortTerm.Last);

    /// <summary>The largest momentary loudness, <c>null</c> before the first block.</summary>
    public double? MaxMomentary => _momentary.Count == 0 ? null : LoudnessMeter.Lufs(_momentary.Largest);

    /// <summary>The largest short-term loudness, <c>null</c> before the first window.</summary>
    public double? MaxShortTerm => _shortTerm.Count == 0 ? null : LoudnessMeter.Lufs(_shortTerm.Largest);

    /// <summary>The gated integrated loudness so far, $-\infty$ for silence and before the first block.</summary>
    public double Integrated => LoudnessMeter.IntegratedOf(_momentary.Values, _scratch);

    /// <summary>The loudness range in LU so far, <c>null</c> without a gated 3 s window.</summary>
    public double? Range => LoudnessMeter.RangeOf(_shortTerm.Values, _scratch);

    /// <summary>The largest true peak of all channels in dBTP so far (16 samples behind, see <see cref="Report"/>).</summary>
    public double MaxTruePeak
    {
        get
        {
            double peak = 0;
            foreach (var p in _peaks)
            {
                peak = Math.Max(peak, p.Peak);
            }

            return 20 * Math.Log10(peak);
        }
    }

    /// <summary>Adds whole interleaved frames.</summary>
    public void Process<T>(ReadOnlySpan<T> interleaved)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        int channels = Channels;
        Checks.WholeFrames(interleaved.Length, channels);
        for (int i = 0; i < interleaved.Length; i += channels)
        {
            for (int c = 0; c < channels; c++)
            {
                _frame[c] = double.CreateTruncating(interleaved[i + c]);
            }

            AddFrame();
        }
    }

    /// <summary>Adds a buffer with the sample rate and channel count of the meter.</summary>
    public void Process<T>(AudioBuffer<T> buffer)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        Checks.Matches(buffer, SampleRate, Channels);
        for (int n = 0; n < buffer.Frames; n++)
        {
            for (int c = 0; c < Channels; c++)
            {
                _frame[c] = double.CreateTruncating(buffer[c][n]);
            }

            AddFrame();
        }
    }

    /// <summary>
    /// Everything measured so far as <see cref="LoudnessMeter"/> reports it, the true peak as if the signal ended here.
    /// Allocates the report; the meter can go on.
    /// </summary>
    public LoudnessReport Report()
    {
        double peak = 0;
        foreach (var p in _peaks)
        {
            peak = Math.Max(peak, p.PeakAtEnd());
        }

        return new LoudnessReport(
            Integrated, ImmutableCollectionsMarshal.AsImmutableArray(Loudnesses(_momentary.Values)), ImmutableCollectionsMarshal.AsImmutableArray(Loudnesses(_shortTerm.Values)), Range, 20 * Math.Log10(peak));
    }

    /// <summary>Starts a new measurement.</summary>
    public void Reset()
    {
        Array.Clear(_state);
        Array.Clear(_energy);
        foreach (var p in _peaks)
        {
            p.Reset();
        }

        _momentary.Clear();
        _shortTerm.Clear();
        (_frames, _at) = (0, 0);
    }

    private static double[] Loudnesses(ReadOnlySpan<double> powers)
    {
        var result = new double[powers.Length];
        for (int i = 0; i < powers.Length; i++)
        {
            result[i] = LoudnessMeter.Lufs(powers[i]);
        }

        return result;
    }

    private void AddFrame()
    {
        double energy = 0;
        for (int c = 0; c < _frame.Length; c++)
        {
            double x = double.IsFinite(_frame[c]) ? _frame[c] : 0;
            _peaks[c].Add(x);
            if (_weights[c] == 0)
            {
                continue;
            }

            var state = _state.AsSpan(4 * c, 4);
            double y = _pass.Step(_shelf.Step(x, ref state[0], ref state[1]), ref state[2], ref state[3]);
            energy += _weights[c] * y * y;
            foreach (ref var s in state)
            {
                // the filters ring out into subnormal numbers, which are slow
                if (Math.Abs(s) < 1e-200)
                {
                    s = 0;
                }
            }
        }

        _energy[_at] = energy;
        _at = _at + 1 == _energy.Length ? 0 : _at + 1;
        _frames++;
        if (_frames >= _momentarySize && (_frames - _momentarySize) % _hop == 0)
        {
            Store(ref _momentary, MeanOfLast(_momentarySize));
        }

        if (_frames >= _energy.Length && (_frames - _energy.Length) % _hop == 0)
        {
            Store(ref _shortTerm, MeanOfLast(_energy.Length));
        }
    }

    private double MeanOfLast(int size)
    {
        int start = _at - size;
        double sum = start >= 0
            ? TensorPrimitives.Sum<double>(_energy.AsSpan(start, size))
            : TensorPrimitives.Sum<double>(_energy.AsSpan(_energy.Length + start)) + TensorPrimitives.Sum<double>(_energy.AsSpan(0, _at));
        return sum / size;
    }

    private void Store(ref BlockPowers powers, double power)
    {
        powers.Add(power);
        if (powers.Capacity > _scratch.Length)
        {
            _scratch = new double[powers.Capacity];
        }
    }

    private struct BlockPowers(int capacity)
    {
        private double[] _values = new double[capacity];

        public int Count { get; private set; }

        public double Largest { get; private set; }

        public readonly int Capacity => _values.Length;

        public readonly double Last => _values[Count - 1];

        public readonly ReadOnlySpan<double> Values => _values.AsSpan(0, Count);

        public void Add(double power)
        {
            if (Count == _values.Length)
            {
                Array.Resize(ref _values, 2 * _values.Length);
            }

            _values[Count++] = power;
            Largest = Math.Max(Largest, power);
        }

        public void Clear() => (Count, Largest) = (0, 0);
    }
}

// the true peak of LoudnessMeter, sample by sample
internal sealed class TruePeakStream
{
    private const int Taps = LoudnessMeter.TruePeakTaps;

    // every sample twice, so that the last Taps samples are contiguous
    private readonly double[] _history = new double[2 * Taps];
    private int _at;
    private long _count;

    public double Peak { get; private set; }

    public void Add(double sample)
    {
        Peak = Math.Max(Peak, Math.Abs(sample));
        Peak = Math.Max(Peak, Push(_history, ref _at, _count++, sample));
    }

    // the peak if only zeros followed; the state does not change
    public double PeakAtEnd()
    {
        if (_count == 0)
        {
            return 0;
        }

        Span<double> history = stackalloc double[2 * Taps];
        _history.CopyTo(history);
        int at = _at;
        double peak = Peak;
        for (int k = 0; k < Taps - 1; k++)
        {
            peak = Math.Max(peak, Push(history, ref at, _count + k, 0));
        }

        return peak;
    }

    public void Reset()
    {
        Array.Clear(_history);
        (_at, _count, Peak) = (0, 0, 0);
    }

    // the windows of LoudnessMeter start half a window before the first sample, not earlier
    private static double Push(Span<double> history, ref int at, long index, double sample)
    {
        history[at] = history[at + Taps] = sample;
        at = at + 1 == Taps ? 0 : at + 1;
        return index >= (Taps / 2) - 1 ? LoudnessMeter.InterpolatedPeak(history.Slice(at, Taps)) : 0;
    }
}
