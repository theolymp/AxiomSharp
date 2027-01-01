using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>
/// Test signals as mono buffers: <see cref="SignalGenerator"/> put into an <see cref="AudioBuffer{T}"/> of
/// <see cref="double"/> samples. Sawtooth and square have smoothed jumps (<see cref="JumpShape.PolyBlep"/>).
/// </summary>
public static class ToneGenerator
{
    /// <summary>The same with the frequencies given with their unit, such as <c>440.Hertz()</c>.</summary>
    public static AudioBuffer<double> Sine(SamplingRate sampleRate, int frames, HertzValue frequency, double amplitude = 1, double phase = 0) =>
        Sine(sampleRate.Hertz, frames, frequency.Hertz, amplitude, phase);

    /// <summary>A sine $a \sin(2\pi f n / f_s + \varphi)$.</summary>
    /// <example><code>var tone = ToneGenerator.Sine(48000, 48000, 997);   // one second</code></example>
    public static AudioBuffer<double> Sine(Rational sampleRate, int frames, Rational frequency, double amplitude = 1, double phase = 0)
    {
        CheckFinite(phase, nameof(phase));
        var step = SignalGenerator.Step(sampleRate, frequency, nameof(frequency));
        CheckFinite(amplitude, nameof(amplitude));
        return Mono(sampleRate, frames, samples => SignalGenerator.Sine(samples, step, amplitude, phase));
    }

    /// <summary>The same with the frequencies given with their unit, such as <c>440.Hertz()</c>.</summary>
    public static AudioBuffer<double> Sawtooth(SamplingRate sampleRate, int frames, HertzValue frequency, double amplitude = 1) =>
        Sawtooth(sampleRate.Hertz, frames, frequency.Hertz, amplitude);

    /// <summary>
    /// A rising sawtooth from $-a$ to $a$ whose jumps are smoothed by a polynomial band-limited step (PolyBLEP), which reduces
    /// aliasing but does not remove it.
    /// </summary>
    public static AudioBuffer<double> Sawtooth(Rational sampleRate, int frames, Rational frequency, double amplitude = 1)
    {
        var step = SignalGenerator.Step(sampleRate, frequency, nameof(frequency));
        CheckFinite(amplitude, nameof(amplitude));
        return Mono(sampleRate, frames, samples => SignalGenerator.Sawtooth(samples, step, amplitude, JumpShape.PolyBlep));
    }

    /// <summary>The same with the frequencies given with their unit, such as <c>440.Hertz()</c>.</summary>
    public static AudioBuffer<double> Square(SamplingRate sampleRate, int frames, HertzValue frequency, double amplitude = 1) =>
        Square(sampleRate.Hertz, frames, frequency.Hertz, amplitude);

    /// <summary>A square wave with PolyBLEP-smoothed jumps, first half of each period positive.</summary>
    public static AudioBuffer<double> Square(Rational sampleRate, int frames, Rational frequency, double amplitude = 1)
    {
        var step = SignalGenerator.Step(sampleRate, frequency, nameof(frequency));
        CheckFinite(amplitude, nameof(amplitude));
        return Mono(sampleRate, frames, samples => SignalGenerator.Square(samples, step, amplitude, JumpShape.PolyBlep));
    }

    /// <summary>The same with the frequencies given with their unit, such as <c>440.Hertz()</c>.</summary>
    public static AudioBuffer<double> LinearSweep(SamplingRate sampleRate, int frames, HertzValue from, HertzValue to, double amplitude = 1) =>
        LinearSweep(sampleRate.Hertz, frames, from.Hertz, to.Hertz, amplitude);

    /// <summary>A sine whose frequency rises or falls linearly from <paramref name="from"/> to <paramref name="to"/> over the buffer.</summary>
    public static AudioBuffer<double> LinearSweep(Rational sampleRate, int frames, Rational from, Rational to, double amplitude = 1)
    {
        SignalGenerator.CheckSweep(sampleRate, from, to);
        CheckFinite(amplitude, nameof(amplitude));
        double fs = sampleRate.ToDouble(), f0 = from.ToDouble(), f1 = to.ToDouble();
        return Mono(sampleRate, frames, samples => SignalGenerator.LinearSweep(samples, fs, f0, f1, amplitude));
    }

    /// <summary>The same with the frequencies given with their unit, such as <c>440.Hertz()</c>.</summary>
    public static AudioBuffer<double> ExponentialSweep(SamplingRate sampleRate, int frames, HertzValue from, HertzValue to, double amplitude = 1) =>
        ExponentialSweep(sampleRate.Hertz, frames, from.Hertz, to.Hertz, amplitude);

    /// <summary>A sine whose frequency changes exponentially (equal time per octave); both frequencies must be positive.</summary>
    public static AudioBuffer<double> ExponentialSweep(Rational sampleRate, int frames, Rational from, Rational to, double amplitude = 1)
    {
        SignalGenerator.CheckExponentialSweep(sampleRate, from, to);
        CheckFinite(amplitude, nameof(amplitude));
        return Mono(sampleRate, frames, samples => SignalGenerator.ExponentialSweep(samples, sampleRate, from, to, amplitude));
    }

    /// <summary>White noise, uniform in $[-a, a)$.</summary>
    public static AudioBuffer<double> WhiteNoise(Rational sampleRate, int frames, ulong seed, double amplitude = 1)
    {
        CheckFinite(amplitude, nameof(amplitude));
        return Mono(sampleRate, frames, samples => SignalGenerator.WhiteNoise(samples, seed, amplitude));
    }

    /// <summary>Pink noise (power density about $1/f$), scaled to the sample peak <paramref name="amplitude"/>; see <c>SignalGenerator.PinkNoise</c>.</summary>
    public static AudioBuffer<double> PinkNoise(Rational sampleRate, int frames, ulong seed, double amplitude = 1)
    {
        CheckFinite(amplitude, nameof(amplitude));
        return Mono(sampleRate, frames, samples => SignalGenerator.PinkNoise(samples, seed, amplitude));
    }

    private static AudioBuffer<double> Mono(Rational sampleRate, int frames, Action<Span<double>> fill) =>
        AudioBuffer<double>.Create(sampleRate, ChannelLayout.Mono, frames, (_, samples) => fill(samples));

    private static void CheckFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "The value must be finite.");
        }
    }
}
