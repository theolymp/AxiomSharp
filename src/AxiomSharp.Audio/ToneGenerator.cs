using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Audio;

/// <summary>
/// Test signals as mono buffers. The phase of periodic signals is computed from the exact ratio frequency / sample rate, so it does
/// not drift. Noise comes from an own generator: a seed gives the same samples on every runtime.
/// </summary>
public static class ToneGenerator
{
    /// <summary>A sine $a \sin(2\pi f n / f_s + \varphi)$.</summary>
    /// <example><code>var tone = ToneGenerator.Sine(48000, 48000, 997);   // one second</code></example>
    public static AudioBuffer<double> Sine(Rational sampleRate, int frames, Rational frequency, double amplitude = 1, double phase = 0)
    {
        CheckFinite(phase, nameof(phase));
        return Periodic(sampleRate, frames, frequency, amplitude, (t, _) => Math.Sin(2 * Math.PI * t + phase));
    }

    /// <summary>
    /// A rising sawtooth from $-a$ to $a$ whose jumps are smoothed by a polynomial band-limited step (PolyBLEP), which reduces
    /// aliasing but does not remove it.
    /// </summary>
    public static AudioBuffer<double> Sawtooth(Rational sampleRate, int frames, Rational frequency, double amplitude = 1) =>
        Periodic(sampleRate, frames, frequency, amplitude, (t, dt) => 2 * t - 1 - Blep(t, dt));

    /// <summary>A square wave with PolyBLEP-smoothed jumps, first half of each period positive.</summary>
    public static AudioBuffer<double> Square(Rational sampleRate, int frames, Rational frequency, double amplitude = 1) =>
        Periodic(sampleRate, frames, frequency, amplitude, (t, dt) => (t < 0.5 ? 1 : -1) + Blep(t, dt) - Blep((t + 0.5) % 1, dt));

    // t in [0, 1) is the position in the period, dt the phase step per sample
    private static AudioBuffer<double> Periodic(Rational sampleRate, int frames, Rational frequency, double amplitude, Func<double, double, double> wave)
    {
        CheckFrequency(sampleRate, frequency, nameof(frequency));
        CheckFinite(amplitude, nameof(amplitude));
        var step = frequency / sampleRate;
        var (p, q) = (step.Numerator, step.Denominator);
        double dt = step.ToDouble();
        return AudioBuffer<double>.Create(sampleRate, ChannelLayout.Mono, frames, (_, samples) =>
        {
            if (q <= long.MaxValue)
            {
                long period = (long)q, increment = (long)p, at = 0;
                for (int n = 0; n < samples.Length; n++)
                {
                    samples[n] = amplitude * wave((double)at / period, dt);
                    at = (long)(((Int128)at + increment) % period);
                }
            }
            else
            {
                for (int n = 0; n < samples.Length; n++)
                {
                    samples[n] = amplitude * wave(n * dt % 1, dt);
                }
            }
        });
    }

    // the difference between a band-limited and an ideal step of height 2 at t = 0
    private static double Blep(double t, double dt)
    {
        if (t < dt)
        {
            double x = t / dt;
            return x + x - x * x - 1;
        }

        if (t > 1 - dt)
        {
            double x = (t - 1) / dt;
            return x * x + x + x + 1;
        }

        return 0;
    }

    /// <summary>A sine whose frequency rises or falls linearly from <paramref name="from"/> to <paramref name="to"/> over the buffer.</summary>
    public static AudioBuffer<double> LinearSweep(Rational sampleRate, int frames, Rational from, Rational to, double amplitude = 1)
    {
        CheckFrequency(sampleRate, from, nameof(from));
        CheckFrequency(sampleRate, to, nameof(to));
        CheckFinite(amplitude, nameof(amplitude));
        double fs = sampleRate.ToDouble(), f0 = from.ToDouble(), f1 = to.ToDouble(), duration = frames / fs;
        return AudioBuffer<double>.Create(sampleRate, ChannelLayout.Mono, frames, (_, samples) =>
        {
            for (int n = 0; n < samples.Length; n++)
            {
                double t = n / fs;
                samples[n] = amplitude * Math.Sin(2 * Math.PI * (f0 * t + (f1 - f0) * t * t / (2 * duration)));
            }
        });
    }

    /// <summary>A sine whose frequency changes exponentially (equal time per octave); both frequencies must be positive.</summary>
    public static AudioBuffer<double> ExponentialSweep(Rational sampleRate, int frames, Rational from, Rational to, double amplitude = 1)
    {
        CheckFrequency(sampleRate, from, nameof(from));
        CheckFrequency(sampleRate, to, nameof(to));
        if (from == Rational.Zero || to == Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(from == Rational.Zero ? nameof(from) : nameof(to), "An exponential sweep cannot start or end at 0 Hz.");
        }

        if (from == to)
        {
            return Sine(sampleRate, frames, from, amplitude);
        }

        CheckFinite(amplitude, nameof(amplitude));
        double fs = sampleRate.ToDouble(), f0 = from.ToDouble(), rate = Math.Log((to / from).ToDouble()), duration = frames / fs;
        return AudioBuffer<double>.Create(sampleRate, ChannelLayout.Mono, frames, (_, samples) =>
        {
            for (int n = 0; n < samples.Length; n++)
            {
                double x = n / fs / duration;
                samples[n] = amplitude * Math.Sin(2 * Math.PI * f0 * duration / rate * (Math.Exp(rate * x) - 1));
            }
        });
    }

    /// <summary>White noise, uniform in $[-a, a)$.</summary>
    public static AudioBuffer<double> WhiteNoise(Rational sampleRate, int frames, ulong seed, double amplitude = 1)
    {
        CheckFinite(amplitude, nameof(amplitude));
        return AudioBuffer<double>.Create(sampleRate, ChannelLayout.Mono, frames, (_, samples) =>
        {
            ulong state = seed;
            for (int n = 0; n < samples.Length; n++)
            {
                samples[n] = amplitude * Uniform(ref state);
            }
        });
    }

    /// <summary>
    /// Pink noise (power density about $1/f$), scaled to the sample peak <paramref name="amplitude"/>: white noise through a chain of
    /// first-order sections whose poles lie two octaves apart, each followed by a zero one octave above, between
    /// $2 \cdot 10^{-5}$ and $0.33$ cycles per sample.
    /// </summary>
    public static AudioBuffer<double> PinkNoise(Rational sampleRate, int frames, ulong seed, double amplitude = 1)
    {
        CheckFinite(amplitude, nameof(amplitude));
        return AudioBuffer<double>.Create(sampleRate, ChannelLayout.Mono, frames, (_, samples) =>
        {
            ulong state = seed;
            Span<double> pole = stackalloc double[8], zero = stackalloc double[8], memory = stackalloc double[8];
            memory.Clear();
            for (int k = 0; k < pole.Length; k++)
            {
                double f = 2e-5 * Math.Pow(4, k);
                pole[k] = Math.Exp(-2 * Math.PI * f);
                zero[k] = Math.Exp(-4 * Math.PI * f);
            }

            // run in before the first sample so that the slow sections have settled
            const int WarmUp = 1 << 15;
            double peak = 0;
            for (int n = -WarmUp; n < samples.Length; n++)
            {
                double v = Uniform(ref state);
                for (int k = 0; k < pole.Length; k++)
                {
                    double y = v + memory[k];
                    memory[k] = pole[k] * y - zero[k] * v;
                    v = y;
                }

                if (n >= 0)
                {
                    samples[n] = v;
                    peak = Math.Max(peak, Math.Abs(v));
                }
            }

            if (peak > 0)
            {
                System.Numerics.Tensors.TensorPrimitives.Multiply(samples, amplitude / peak, samples);
            }
        });
    }

    // SplitMix64, mapped to [-1, 1)
    private static double Uniform(ref ulong state)
    {
        ulong z = state += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        z ^= z >> 31;
        return (z >> 11) * (1.0 / (1UL << 52)) - 1;
    }

    private static void CheckFrequency(Rational sampleRate, Rational frequency, string name)
    {
        if (sampleRate <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "The sample rate must be positive.");
        }

        if (frequency < Rational.Zero || frequency * 2 > sampleRate)
        {
            throw new ArgumentOutOfRangeException(name, "The frequency must be between 0 and half the sample rate.");
        }
    }

    private static void CheckFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "The value must be finite.");
        }
    }
}
