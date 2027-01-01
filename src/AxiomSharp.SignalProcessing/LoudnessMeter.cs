using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Numerics.Tensors;

namespace AxiomSharp.SignalProcessing;

/// <summary>The result of <see cref="LoudnessMeter"/>; loudness in LUFS (<see cref="double.NegativeInfinity"/> for silence).</summary>
/// <param name="Integrated">The gated integrated loudness; also $-\infty$ if the signal is shorter than one 400 ms block.</param>
/// <param name="Momentary">The loudness of every 400 ms block, 100 ms apart (empty if the signal is shorter).</param>
/// <param name="ShortTerm">The loudness of every 3 s window, 100 ms apart (empty if the signal is shorter).</param>
/// <param name="Range">The loudness range in LU, <c>null</c> without a gated 3 s window.</param>
/// <param name="TruePeak">The true peak in dBTP.</param>
public sealed partial record LoudnessReport(double Integrated, ImmutableArray<double> Momentary, ImmutableArray<double> ShortTerm, double? Range, double TruePeak)
{
    /// <summary>The largest momentary loudness, <c>null</c> if the signal is shorter than 400 ms.</summary>
    public double? MaxMomentary => Momentary.Length == 0 ? null : Momentary.Max();

    /// <summary>The largest short-term loudness, <c>null</c> if the signal is shorter than 3 s.</summary>
    public double? MaxShortTerm => ShortTerm.Length == 0 ? null : ShortTerm.Max();

    /// <summary>The gain in LU that brings the integrated loudness to the target, <c>null</c> for silence and signals shorter than 400 ms.</summary>
    public double? GainTo(double targetLufs) => double.IsFinite(Integrated) ? targetLufs - Integrated : null;
}

/// <summary>
/// Loudness of measured audio in floating point after ITU-R BS.1770 and EBU R 128: K-weighting, momentary (400 ms),
/// short-term (3 s) and integrated loudness, loudness range and true peak. Sample value 1 is full scale.
/// </summary>
public static class LoudnessMeter
{
    private const int Oversampling = 4;
    private const int HalfTaps = 16;

    /// <summary>The samples of the window of <see cref="InterpolatedPeak"/>.</summary>
    internal const int TruePeakTaps = 2 * HalfTaps;

    private static readonly double[][] Phases = BuildPhases();

    /// <summary>Measures one channel.</summary>
    public static LoudnessReport Measure(ReadOnlySpan<double> mono, double sampleRate) =>
        Measure([mono.ToArray()], sampleRate, [1.0]);

    /// <summary>
    /// Measures channels of equal length. Without weights one channel is mono, two are stereo and six are 5.1 (L, R, C, LFE, Ls, Rs).
    /// </summary>
    public static LoudnessReport Measure(IReadOnlyList<double[]> channels, double sampleRate, IReadOnlyList<double>? weights = null)
    {
        ArgumentNullException.ThrowIfNull(channels);
        weights ??= channels.Count switch
        {
            1 => [1.0],
            2 => [1.0, 1.0],
            6 => [1.0, 1.0, 1.0, 0.0, 1.41, 1.41],
            _ => throw new ArgumentException("Give the channel weights for this layout.", nameof(weights)),
        };
        if (channels.Count == 0 || weights.Count != channels.Count || channels.Any(c => c is null || c.Length != channels[0].Length))
        {
            throw new ArgumentException("Channels of equal length and one weight per channel are needed.", nameof(channels));
        }

        if (weights.Any(w => !(w >= 0 && double.IsFinite(w))))
        {
            throw new ArgumentOutOfRangeException(nameof(weights), "The channel weights must be finite and not negative.");
        }

        if (!(sampleRate >= 8000 && sampleRate <= 768_000))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be between 8000 and 768000 Hz.");
        }

        int length = channels[0].Length;
        var energy = new double[length];
        double peak = 0;
        var (shelf, pass) = Filters(sampleRate);
        for (int c = 0; c < channels.Count; c++)
        {
            peak = Math.Max(peak, TruePeakOf(channels[c]));
            if (weights[c] == 0)
            {
                continue;
            }

            var y = channels[c].ToArray();
            shelf.Run(y);
            pass.Run(y);
            for (int n = 0; n < length; n++)
            {
                energy[n] += weights[c] * y[n] * y[n];
            }
        }

        var momentary = Windows(energy, sampleRate, 0.4);
        var shortTerm = Windows(energy, sampleRate, 3.0);
        var scratch = new double[momentary.Length];
        return new LoudnessReport(
            IntegratedOf(momentary, scratch), ImmutableCollectionsMarshal.AsImmutableArray(Array.ConvertAll(momentary, Lufs)), ImmutableCollectionsMarshal.AsImmutableArray(Array.ConvertAll(shortTerm, Lufs)),
            RangeOf(shortTerm, scratch), 20 * Math.Log10(peak));
    }

    /// <summary>The gated integrated loudness of the block powers; the scratch space is at least as long as the powers.</summary>
    internal static double IntegratedOf(ReadOnlySpan<double> momentary, Span<double> scratch)
    {
        int count = Gate(momentary, 0.1, scratch);
        return count == 0 ? double.NegativeInfinity : Lufs(Mean(scratch[..count]));
    }

    /// <summary>The loudness range of the 3 s window powers; the scratch space is at least as long as the powers.</summary>
    internal static double? RangeOf(ReadOnlySpan<double> shortTerm, Span<double> scratch)
    {
        var spread = scratch[..Gate(shortTerm, 0.01, scratch)];
        if (spread.IsEmpty)
        {
            return null;
        }

        spread.Sort();
        return 10 * Math.Log10(spread[(int)(((spread.Length - 1L) * 95 + 50) / 100)] / spread[(int)(((spread.Length - 1L) * 10 + 50) / 100)]);
    }

    /// <summary>
    /// The true peak in dBTP: the largest magnitude after 4-fold oversampling with a Hann-windowed sinc of 32 taps per phase
    /// (the signal is 0 outside), including the samples themselves; <see cref="double.NegativeInfinity"/> for silence.
    /// </summary>
    public static double TruePeak(ReadOnlySpan<double> x) => 20 * Math.Log10(TruePeakOf(x));

    private static double TruePeakOf(ReadOnlySpan<double> x)
    {
        if (x.IsEmpty)
        {
            return 0;
        }

        double peak = Math.Abs(TensorPrimitives.MaxMagnitude(x));
        var padded = new double[x.Length + 4 * HalfTaps];
        x.CopyTo(padded.AsSpan(2 * HalfTaps));
        for (int n = HalfTaps; n < x.Length + 2 * HalfTaps; n++)
        {
            peak = Math.Max(peak, InterpolatedPeak(padded.AsSpan(n, TruePeakTaps)));
        }

        return peak;
    }

    /// <summary>The largest interpolated magnitude between the two middle samples of a window of <see cref="TruePeakTaps"/> samples.</summary>
    internal static double InterpolatedPeak(ReadOnlySpan<double> window)
    {
        double peak = 0;
        foreach (var phase in Phases)
        {
            peak = Math.Max(peak, Math.Abs(TensorPrimitives.Dot(window, (ReadOnlySpan<double>)phase)));
        }

        return peak;
    }

    // taps for the positions n + j/4 between the samples n + HalfTaps - 1 and n + HalfTaps of the window
    private static double[][] BuildPhases()
    {
        var phases = new double[Oversampling - 1][];
        for (int j = 1; j < Oversampling; j++)
        {
            var taps = new double[2 * HalfTaps];
            for (int i = 0; i < taps.Length; i++)
            {
                double t = i - (HalfTaps - 1) - (double)j / Oversampling;
                double window = 0.5 + 0.5 * Math.Cos(Math.PI * t / HalfTaps);
                taps[i] = Math.Sin(Math.PI * t) / (Math.PI * t) * window;
            }

            double sum = taps.Sum();
            phases[j - 1] = Array.ConvertAll(taps, v => v / sum);
        }

        return phases;
    }

    internal static (Section Shelf, Section Pass) Filters(double fs)
    {
        if (fs == 48000)
        {
            return (new(1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585),
                new(1, -2, 1, -1.99004745483398, 0.99007225036621));
        }

        double k = Math.Tan(Math.PI * 1681.974450955533 / fs), q = 0.7071752369554196;
        double vh = Math.Pow(10, 3.999843853973347 / 20), vb = Math.Pow(vh, 0.4996667741545416);
        double a0 = 1 + k / q + k * k;
        var shelf = new Section((vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0,
            2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);
        k = Math.Tan(Math.PI * 38.13547087602444 / fs);
        q = 0.5003270373238773;
        a0 = 1 + k / q + k * k;
        return (shelf, new Section(1, -2, 1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0));
    }

    // mean of the energy over windows of the given length, every 100 ms
    private static double[] Windows(double[] energy, double fs, double seconds)
    {
        int size = (int)Math.Round(seconds * fs), hop = (int)Math.Round(0.1 * fs);
        if (energy.Length < size)
        {
            return [];
        }

        var result = new double[(energy.Length - size) / hop + 1];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = TensorPrimitives.Sum((ReadOnlySpan<double>)energy.AsSpan(i * hop, size)) / size;
        }

        return result;
    }

    // the powers above -70 LUFS and above the given fraction of their mean, written to kept
    private static int Gate(ReadOnlySpan<double> powers, double relative, Span<double> kept)
    {
        int loud = 0;
        foreach (var p in powers)
        {
            if (Lufs(p) > -70)
            {
                kept[loud++] = p;
            }
        }

        if (loud == 0)
        {
            return 0;
        }

        double threshold = Mean(kept[..loud]) * relative;
        int count = 0;
        for (int i = 0; i < loud; i++)
        {
            if (kept[i] > threshold)
            {
                kept[count++] = kept[i];
            }
        }

        return count;
    }

    // summed one by one: the order decides the last bits, and live and offline values use the same
    private static double Mean(ReadOnlySpan<double> values)
    {
        double sum = 0;
        foreach (var v in values)
        {
            sum += v;
        }

        return sum / values.Length;
    }

    internal static double Lufs(double power) => -0.691 + 10 * Math.Log10(power);
}
