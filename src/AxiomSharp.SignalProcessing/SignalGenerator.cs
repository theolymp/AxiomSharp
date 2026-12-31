using System.Numerics;
using System.Numerics.Tensors;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>How <see cref="SignalGenerator"/> draws the jumps of a sawtooth or square wave.</summary>
public enum JumpShape
{
    /// <summary>The samples of the ideal wave, with sharp jumps.</summary>
    Ideal,

    /// <summary>
    /// The jumps are smoothed by a polynomial band-limited step (PolyBLEP), which reduces aliasing but does not remove it.
    /// </summary>
    PolyBlep,
}

/// <summary>
/// Test signals as plain samples, for any sampled quantity (sound, vibration, temperature, position). A sample rate is the number
/// of samples per unit of the independent variable (second, day, metre) and a frequency is in cycles per the same unit, so only
/// their ratio matters. Sample $n$ lies at $t = n / f_s$. Amplitudes are exact <see cref="Rational"/> numbers (1 if omitted).
/// </summary>
/// <remarks>
/// <para>
/// The phase of periodic signals is computed from the exact ratio frequency / sample rate, so it does not drift. Where the values are
/// rational (ideal square and sawtooth, white noise) the overloads without a type argument return them exactly as a
/// <see cref="Sequence"/>; the generic overloads return or fill samples of a type <c>T</c> (<see cref="double"/>,
/// <see cref="float"/>, <see cref="Half"/> or <see cref="decimal"/>).
/// </para>
/// <para>
/// Sines and sweeps are evaluated in <see cref="double"/> and then converted, also for <see cref="decimal"/> samples. Noise comes
/// from an own generator: a seed gives the same white noise on every runtime.
/// </para>
/// </remarks>
/// <example><code>
/// double[] vibration = SignalGenerator.Sine&lt;double&gt;(1000, 2000, 25);                      // 25 cycles per unit, 2 units
/// Sequence exact = SignalGenerator.Square(8, 16, 1);                                       // 1, 1, 1, 1, -1, ...
/// </code></example>
public static class SignalGenerator
{
    /// <summary>A sine $a \sin(2\pi (f n / f_s + \varphi))$ with the phase $\varphi$ in periods, written into <paramref name="samples"/>.</summary>
    /// <param name="samples">The samples to fill.</param>
    /// <param name="sampleRate">$f_s$, samples per unit.</param>
    /// <param name="frequency">$f$, cycles per unit, from 0 to $f_s/2$.</param>
    /// <param name="amplitude">$a$, 1 if omitted.</param>
    /// <param name="phase">$\varphi$ in periods: 1/4 gives a cosine.</param>
    public static void Sine<T>(Span<T> samples, Rational sampleRate, Rational frequency, Rational? amplitude = null, Rational phase = default)
        where T : IFloatingPoint<T>
    {
        var step = Step(sampleRate, frequency, nameof(frequency));
        var turns = phase - Rational.Floor(phase);
        Sine(samples, step, Amplitude<T>(amplitude), 2 * Math.PI * turns.ToDouble());
    }

    /// <summary>The first <paramref name="count"/> samples of a sine (see the overload that fills a span).</summary>
    public static T[] Sine<T>(Rational sampleRate, int count, Rational frequency, Rational? amplitude = null, Rational phase = default)
        where T : IFloatingPoint<T>
    {
        var samples = Buffer<T>(count);
        Sine<T>(samples, sampleRate, frequency, amplitude, phase);
        return samples;
    }

    /// <summary>A sawtooth rising from $-a$ to $a$ once per period, written into <paramref name="samples"/>.</summary>
    public static void Sawtooth<T>(Span<T> samples, Rational sampleRate, Rational frequency, Rational? amplitude = null, JumpShape jumps = JumpShape.Ideal)
        where T : IFloatingPoint<T> =>
        Sawtooth(samples, Step(sampleRate, frequency, nameof(frequency)), Amplitude<T>(amplitude), jumps);

    /// <summary>The first <paramref name="count"/> samples of a sawtooth.</summary>
    public static T[] Sawtooth<T>(Rational sampleRate, int count, Rational frequency, Rational? amplitude = null, JumpShape jumps = JumpShape.Ideal)
        where T : IFloatingPoint<T>
    {
        var samples = Buffer<T>(count);
        Sawtooth<T>(samples, sampleRate, frequency, amplitude, jumps);
        return samples;
    }

    /// <summary>The ideal sawtooth exactly, $a (2 \{f n / f_s\} - 1)$ with $\{x\}$ the fractional part.</summary>
    public static Sequence Sawtooth(Rational sampleRate, int count, Rational frequency, Rational? amplitude = null)
    {
        var step = Step(sampleRate, frequency, nameof(frequency));
        var a = amplitude ?? Rational.One;
        return Exact(count, n => a * (2 * Fraction(n * step) - 1));
    }

    /// <summary>A square wave, $a$ in the first half of each period and $-a$ in the second, written into <paramref name="samples"/>.</summary>
    public static void Square<T>(Span<T> samples, Rational sampleRate, Rational frequency, Rational? amplitude = null, JumpShape jumps = JumpShape.Ideal)
        where T : IFloatingPoint<T> =>
        Square(samples, Step(sampleRate, frequency, nameof(frequency)), Amplitude<T>(amplitude), jumps);

    /// <summary>The first <paramref name="count"/> samples of a square wave.</summary>
    public static T[] Square<T>(Rational sampleRate, int count, Rational frequency, Rational? amplitude = null, JumpShape jumps = JumpShape.Ideal)
        where T : IFloatingPoint<T>
    {
        var samples = Buffer<T>(count);
        Square<T>(samples, sampleRate, frequency, amplitude, jumps);
        return samples;
    }

    /// <summary>The ideal square wave exactly: $a$ where $\{f n / f_s\} \lt 1/2$, else $-a$.</summary>
    public static Sequence Square(Rational sampleRate, int count, Rational frequency, Rational? amplitude = null)
    {
        var step = Step(sampleRate, frequency, nameof(frequency));
        var a = amplitude ?? Rational.One;
        var half = new Rational(1, 2);
        return Exact(count, n => Fraction(n * step) < half ? a : -a);
    }

    /// <summary>
    /// A sine whose frequency changes linearly from <paramref name="from"/> to <paramref name="to"/> over the length of
    /// <paramref name="samples"/>. Its exact phase is <see cref="LinearSweepPhase"/>.
    /// </summary>
    public static void LinearSweep<T>(Span<T> samples, Rational sampleRate, Rational from, Rational to, Rational? amplitude = null)
        where T : IFloatingPoint<T>
    {
        CheckSweep(sampleRate, from, to);
        LinearSweep(samples, sampleRate.ToDouble(), from.ToDouble(), to.ToDouble(), Amplitude<T>(amplitude));
    }

    /// <summary>The first <paramref name="count"/> samples of a linear sweep over these samples.</summary>
    public static T[] LinearSweep<T>(Rational sampleRate, int count, Rational from, Rational to, Rational? amplitude = null)
        where T : IFloatingPoint<T>
    {
        var samples = Buffer<T>(count);
        LinearSweep<T>(samples, sampleRate, from, to, amplitude);
        return samples;
    }

    /// <summary>
    /// The exact phase of a linear sweep in periods, $f_0 t + (f_1 - f_0) t^2 / (2 D)$ at $t = n / f_s$ with $D = $
    /// <paramref name="count"/> $/ f_s$; the samples of the sweep are $a \sin(2\pi\,\text{phase})$.
    /// </summary>
    public static Sequence LinearSweepPhase(Rational sampleRate, int count, Rational from, Rational to)
    {
        CheckSweep(sampleRate, from, to);
        return Exact(count, n =>
        {
            var t = n / sampleRate;
            return from * t + (to - from) * t * t * sampleRate / (2 * count);
        });
    }

    /// <summary>
    /// A sine whose frequency changes exponentially (equal length per factor of two) from <paramref name="from"/> to
    /// <paramref name="to"/>, both positive, over the length of <paramref name="samples"/>. Its exact phase is
    /// <see cref="ExponentialSweepPhase"/>.
    /// </summary>
    public static void ExponentialSweep<T>(Span<T> samples, Rational sampleRate, Rational from, Rational to, Rational? amplitude = null)
        where T : IFloatingPoint<T>
    {
        CheckExponentialSweep(sampleRate, from, to);
        ExponentialSweep(samples, sampleRate, from, to, Amplitude<T>(amplitude));
    }

    /// <summary>The first <paramref name="count"/> samples of an exponential sweep over these samples.</summary>
    public static T[] ExponentialSweep<T>(Rational sampleRate, int count, Rational from, Rational to, Rational? amplitude = null)
        where T : IFloatingPoint<T>
    {
        var samples = Buffer<T>(count);
        ExponentialSweep<T>(samples, sampleRate, from, to, amplitude);
        return samples;
    }

    /// <summary>
    /// The exact phase of sample <paramref name="n"/> of an exponential sweep in periods,
    /// $\frac{f_0 D}{\ln r} (r^{n/N} - 1)$ with $r = f_1 / f_0$, $N = $ <paramref name="count"/> and $D = N / f_s$; for $r = 1$ it is $f_0 n / f_s$.
    /// </summary>
    public static Expression ExponentialSweepPhase(Rational sampleRate, int count, Rational from, Rational to, int n)
    {
        CheckExponentialSweep(sampleRate, from, to);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        if (from == to)
        {
            return Expression.Constant(from * n / sampleRate);
        }

        var r = Expression.Constant(to / from);
        var power = Expression.Pow(r, Expression.Constant(new Rational(n, count)));
        return (Expression.Constant(from * count / sampleRate) * (power - 1) / Expression.Log(r)).Simplify();
    }

    /// <summary>White noise, uniform in $[-a, a)$, written into <paramref name="samples"/>.</summary>
    public static void WhiteNoise<T>(Span<T> samples, ulong seed, Rational? amplitude = null)
        where T : IFloatingPoint<T> =>
        WhiteNoise(samples, seed, Amplitude<T>(amplitude));

    /// <summary>The first <paramref name="count"/> samples of white noise.</summary>
    public static T[] WhiteNoise<T>(int count, ulong seed, Rational? amplitude = null)
        where T : IFloatingPoint<T>
    {
        var samples = Buffer<T>(count);
        WhiteNoise<T>(samples, seed, amplitude);
        return samples;
    }

    /// <summary>White noise as exact dyadic rationals; the same numbers as the <see cref="double"/> samples for amplitude 1.</summary>
    public static Sequence WhiteNoise(int count, ulong seed, Rational? amplitude = null)
    {
        var a = amplitude ?? Rational.One;
        ulong state = seed;
        var half = new Rational(1L << 52);
        return Exact(count, _ => a * ((long)(Next(ref state) >> 11) / half - 1));
    }

    /// <summary>
    /// Pink noise (power density about $1/f$), scaled to the sample peak <paramref name="amplitude"/>: white noise through a chain of
    /// first-order sections whose poles lie two octaves apart, each followed by a zero one octave above, between
    /// $2 \cdot 10^{-5}$ and $0.33$ cycles per sample.
    /// </summary>
    public static void PinkNoise<T>(Span<T> samples, ulong seed, Rational? amplitude = null)
        where T : IFloatingPoint<T>
    {
        var a = Amplitude<T>(amplitude);
        if (typeof(T) == typeof(double))
        {
            PinkNoise(System.Runtime.InteropServices.MemoryMarshal.CreateSpan(
                ref System.Runtime.CompilerServices.Unsafe.As<T, double>(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(samples)),
                samples.Length), seed, (double)(object)a);
            return;
        }

        var unit = new double[samples.Length];
        PinkNoise(unit, seed, 1);
        for (int n = 0; n < unit.Length; n++)
        {
            samples[n] = a * T.CreateTruncating(unit[n]);
        }
    }

    /// <summary>The first <paramref name="count"/> samples of pink noise.</summary>
    public static T[] PinkNoise<T>(int count, ulong seed, Rational? amplitude = null)
        where T : IFloatingPoint<T>
    {
        var samples = Buffer<T>(count);
        PinkNoise<T>(samples, seed, amplitude);
        return samples;
    }

    // ---- the shared kernels; ToneGenerator calls them with a double amplitude

    internal static void Sine<T>(Span<T> samples, Rational step, T amplitude, double radians)
        where T : IFloatingPoint<T> =>
        Periodic(samples, step, (t, _) => amplitude * T.CreateTruncating(Math.Sin(2 * Math.PI * t + radians)));

    internal static void Sawtooth<T>(Span<T> samples, Rational step, T amplitude, JumpShape jumps)
        where T : IFloatingPoint<T>
    {
        switch (jumps)
        {
            case JumpShape.Ideal:
                // (2 at - period) / period in T, so that decimal samples are not rounded to double first
                Ideal(samples, step, (at, period) => amplitude * (T.CreateTruncating(2 * (Int128)at - period) / T.CreateTruncating(period)));
                break;
            case JumpShape.PolyBlep:
                Periodic(samples, step, (t, dt) => amplitude * T.CreateTruncating(2 * t - 1 - Blep(t, dt)));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(jumps), jumps, "Unknown jump shape.");
        }
    }

    internal static void Square<T>(Span<T> samples, Rational step, T amplitude, JumpShape jumps)
        where T : IFloatingPoint<T>
    {
        switch (jumps)
        {
            case JumpShape.Ideal:
                var low = -amplitude;
                Ideal(samples, step, (at, period) => 2 * (Int128)at < period ? amplitude : low);
                break;
            case JumpShape.PolyBlep:
                Periodic(samples, step, (t, dt) => amplitude * T.CreateTruncating((t < 0.5 ? 1 : -1) + Blep(t, dt) - Blep((t + 0.5) % 1, dt)));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(jumps), jumps, "Unknown jump shape.");
        }
    }

    internal static void LinearSweep<T>(Span<T> samples, double fs, double f0, double f1, T amplitude)
        where T : IFloatingPoint<T>
    {
        double duration = samples.Length / fs;
        for (int n = 0; n < samples.Length; n++)
        {
            double t = n / fs;
            samples[n] = amplitude * T.CreateTruncating(Math.Sin(2 * Math.PI * (f0 * t + (f1 - f0) * t * t / (2 * duration))));
        }
    }

    internal static void ExponentialSweep<T>(Span<T> samples, Rational sampleRate, Rational from, Rational to, T amplitude)
        where T : IFloatingPoint<T>
    {
        if (from == to)
        {
            Sine(samples, from / sampleRate, amplitude, 0);
            return;
        }

        double fs = sampleRate.ToDouble(), f0 = from.ToDouble(), rate = Math.Log((to / from).ToDouble()), duration = samples.Length / fs;
        for (int n = 0; n < samples.Length; n++)
        {
            double x = n / fs / duration;
            samples[n] = amplitude * T.CreateTruncating(Math.Sin(2 * Math.PI * f0 * duration / rate * (Math.Exp(rate * x) - 1)));
        }
    }

    internal static void WhiteNoise<T>(Span<T> samples, ulong seed, T amplitude)
        where T : IFloatingPoint<T>
    {
        ulong state = seed;
        for (int n = 0; n < samples.Length; n++)
        {
            samples[n] = amplitude * T.CreateTruncating(Uniform(ref state));
        }
    }

    internal static void PinkNoise(Span<double> samples, ulong seed, double amplitude)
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
            TensorPrimitives.Multiply(samples, amplitude / peak, samples);
        }
    }

    internal static Rational Step(Rational sampleRate, Rational frequency, string name)
    {
        if (sampleRate <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "The sample rate must be positive.");
        }

        if (frequency < Rational.Zero || frequency * 2 > sampleRate)
        {
            throw new ArgumentOutOfRangeException(name, "The frequency must be between 0 and half the sample rate.");
        }

        return frequency / sampleRate;
    }

    internal static void CheckSweep(Rational sampleRate, Rational from, Rational to)
    {
        Step(sampleRate, from, nameof(from));
        Step(sampleRate, to, nameof(to));
    }

    internal static void CheckExponentialSweep(Rational sampleRate, Rational from, Rational to)
    {
        CheckSweep(sampleRate, from, to);
        if (from == Rational.Zero || to == Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(from == Rational.Zero ? nameof(from) : nameof(to), "An exponential sweep cannot start or end at frequency 0.");
        }
    }

    private static T Amplitude<T>(Rational? amplitude)
        where T : IFloatingPoint<T>
    {
        if (amplitude is not { } a)
        {
            return T.One;
        }

        // decimal keeps more digits than the way through double would
        var value = typeof(T) == typeof(decimal)
            ? (T)(object)((decimal)a.Numerator / (decimal)a.Denominator)
            : T.CreateTruncating(a.ToDouble());
        return T.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(amplitude), amplitude, "The amplitude is too large for the sample type.");
    }

    private static T[] Buffer<T>(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return new T[count];
    }

    private static Rational Fraction(Rational x) => x - Rational.Floor(x);

    private static Sequence Exact(int count, Func<int, Rational> value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, Sequence.MaxLength);
        var values = new Rational[count];
        for (int n = 0; n < count; n++)
        {
            values[n] = value(n);
        }

        return Sequence.From(values);
    }

    // wave(at, period): the position in the period is at / period exactly
    private static void Ideal<T>(Span<T> samples, Rational step, Func<long, long, T> wave)
    {
        var (p, q) = (step.Numerator, step.Denominator);
        if (q <= long.MaxValue)
        {
            long period = (long)q, increment = (long)p, at = 0;
            for (int n = 0; n < samples.Length; n++)
            {
                samples[n] = wave(at, period);
                at = (long)(((Int128)at + increment) % period);
            }
        }
        else
        {
            for (int n = 0; n < samples.Length; n++)
            {
                BigInteger at = n * p % q;
                samples[n] = wave((long)((at << 62) / q), 1L << 62);
            }
        }
    }

    // wave(t, dt): t in [0, 1) is the position in the period, dt the phase step per sample
    private static void Periodic<T>(Span<T> samples, Rational step, Func<double, double, T> wave)
    {
        var (p, q) = (step.Numerator, step.Denominator);
        double dt = step.ToDouble();
        if (q <= long.MaxValue)
        {
            long period = (long)q, increment = (long)p, at = 0;
            for (int n = 0; n < samples.Length; n++)
            {
                samples[n] = wave((double)at / period, dt);
                at = (long)(((Int128)at + increment) % period);
            }
        }
        else
        {
            for (int n = 0; n < samples.Length; n++)
            {
                samples[n] = wave(n * dt % 1, dt);
            }
        }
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

    // SplitMix64
    private static ulong Next(ref ulong state)
    {
        ulong z = state += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }

    // mapped to [-1, 1)
    private static double Uniform(ref ulong state) => (Next(ref state) >> 11) * (1.0 / (1UL << 52)) - 1;
}
