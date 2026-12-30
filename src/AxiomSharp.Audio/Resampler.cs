using System.Numerics;
using System.Numerics.Tensors;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>
/// A sample rate converter for one channel with state: feed blocks of any size to <see cref="Process"/> and finish with
/// <see cref="Flush"/>. The output does not depend on the block sizes, the delay of the filter is compensated (output sample 0
/// belongs to input time 0) and nothing is allocated per block. Use one instance per channel.
/// </summary>
public abstract class SampleConverter<T> : IBlockProcessor<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private const int Chunk = 4096;

    private T[] _buffer = [];
    private int _window;
    private long _input;
    private long _output;

    private protected SampleConverter() { }

    // the output m needs the 'window' input samples ending at Last(m); samples before 0 and behind the end are zero
    private protected void Initialize(int window)
    {
        _window = window;
        _buffer = new T[window - 1 + Chunk];
    }

    private protected abstract long Last(long output);

    private protected abstract T Compute(long output, ReadOnlySpan<T> window);

    // the number of outputs for a finished input
    private protected abstract long Total(long input);

    // the number of outputs m with Last(m) < input
    private long Ready(long input)
    {
        long low = _output, high = Total(input);
        while (low < high)
        {
            long middle = low + (high - low) / 2;
            if (Last(middle) < input)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <inheritdoc/>
    public int OutputCount(int inputSamples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputSamples);
        return checked((int)(Ready(_input + inputSamples) - _output));
    }

    /// <summary>The number of samples that <see cref="Flush"/> returns now.</summary>
    public int FlushCount => checked((int)(Total(_input) - _output));

    /// <summary>Consumes the whole block and writes the samples that are complete; returns their number.</summary>
    /// <remarks>Input and output must not overlap.</remarks>
    /// <exception cref="ArgumentException">The output is shorter than <see cref="OutputCount"/>.</exception>
    public int Process(ReadOnlySpan<T> input, Span<T> output)
    {
        int count = OutputCount(input.Length);
        if (output.Length < count)
        {
            throw new ArgumentException($"The output needs room for {count} samples.", nameof(output));
        }

        int written = 0;
        while (!input.IsEmpty)
        {
            int n = Math.Min(input.Length, Chunk);
            input[..n].CopyTo(_buffer.AsSpan(_window - 1));
            written += Produce(n, output[written..], Ready(_input + n));
            input = input[n..];
        }

        return written;
    }

    /// <summary>Writes the last samples (the input continues with zeros) and resets the converter.</summary>
    /// <exception cref="ArgumentException">The output is shorter than <see cref="FlushCount"/>.</exception>
    public int Flush(Span<T> output)
    {
        int count = FlushCount;
        if (output.Length < count)
        {
            throw new ArgumentException($"The output needs room for {count} samples.", nameof(output));
        }

        long end = _output + count;
        int written = 0;
        while (written < count)
        {
            _buffer.AsSpan(_window - 1).Clear();
            written += Produce(Chunk, output[written..], Math.Min(end, Ready(_input + Chunk)));
        }

        Reset();
        return count;
    }

    // 'n' new samples sit behind the history; computes the outputs up to 'end' and keeps the last samples as history
    private int Produce(int n, Span<T> output, long end)
    {
        long first = _input - (_window - 1);
        int written = 0;
        for (; _output < end; _output++, written++)
        {
            output[written] = Compute(_output, _buffer.AsSpan((int)(Last(_output) - _window + 1 - first), _window));
        }

        _input += n;
        _buffer.AsSpan(n, _window - 1).CopyTo(_buffer);
        return written;
    }

    /// <inheritdoc/>
    public void Reset()
    {
        _buffer.AsSpan().Clear();
        _input = _output = 0;
    }
}

/// <summary>
/// Sample rate conversion by the rational factor $L/M$ in polyphase form: each output is one dot product of about $N/L$ taps with
/// the input.
/// </summary>
/// <example><code>
/// var converter = new Resampler&lt;float&gt;(ResampleFilter.Design(44100, 48000));
/// int n = converter.Process(block, output);
/// </code></example>
public sealed class Resampler<T> : SampleConverter<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly T[][] _phases;
    private readonly ResampleFilter _filter;

    /// <summary>A converter with the given filter.</summary>
    public Resampler(ResampleFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        _filter = filter;
        int up = filter.Up, window = (filter.Length + up - 1) / up;
        _phases = new T[up][];
        for (int p = 0; p < up; p++)
        {
            var phase = _phases[p] = new T[window];
            for (int k = 0, j = p; j < filter.Length; k++, j += up)
            {
                phase[window - 1 - k] = T.CreateTruncating(up * filter.Taps[j]);
            }
        }

        Initialize(window);
    }

    /// <summary>The filter.</summary>
    public ResampleFilter Filter => _filter;

    private protected override long Last(long output) => (output * _filter.Down + _filter.Delay) / _filter.Up;

    private protected override T Compute(long output, ReadOnlySpan<T> window) =>
        TensorPrimitives.Dot(window, _phases[(int)((output * _filter.Down + _filter.Delay) % _filter.Up)]);

    private protected override long Total(long input) => _filter.OutputLength(input);
}

/// <summary>
/// Sample rate conversion by any ratio $r = f_{out}/f_{in}$ by band-limited interpolation: output $m$ is the input, convolved
/// with a Kaiser-windowed sinc, at the time $m/r$. The kernel is tabulated at 1024 points per input sample and interpolated
/// linearly between them; for a tone below the stop band edge the interpolation error is at most about
/// $(\pi/1024)^2/8$ (about $-118$ dB) on top of the filter design. Ratios below one use proportionally fewer phases (at least 64).
/// </summary>
/// <remarks>
/// The pass band ends at $0.9 \cdot \min(1, r)/2$ cycles per input sample, the stop band starts at $\min(1, r)/2$.
/// For ratios of small integers <see cref="Resampler{T}"/> is faster and exact in time.
/// </remarks>
public sealed class ArbitraryResampler<T> : SampleConverter<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    // fewer phases suffice when the band shrinks with the ratio
    private readonly int _phases;

    private readonly T[][] _table;
    private readonly double _step;
    private readonly int _half;

    /// <summary>A converter for the ratio output rate / input rate between 1/32 and 32.</summary>
    public ArbitraryResampler(double ratio, double attenuation = 100)
    {
        if (!(ratio >= 1.0 / 32 && ratio <= 32))
        {
            throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "The ratio must be between 1/32 and 32.");
        }

        ResampleFilter.CheckAttenuation(attenuation);
        Ratio = ratio;
        _step = 1 / ratio;
        double stop = 0.5 * Math.Min(1, ratio);
        _phases = Math.Max(64, (int)Math.Ceiling(1024 * Math.Min(1, ratio)));
        var kernel = ResampleFilter.Kaiser(0.9 * stop / _phases, stop / _phases, attenuation);
        int centre = kernel.Length / 2;
        _half = (centre + _phases - 1) / _phases;
        _table = new T[_phases + 1][];
        for (int p = 0; p <= _phases; p++)
        {
            var row = _table[p] = new T[2 * _half + 2];
            for (int j = 0; j < row.Length; j++)
            {
                long at = centre + p + (long)(_half - j) * _phases;
                if (at >= 0 && at < kernel.Length)
                {
                    row[j] = T.CreateTruncating(_phases * kernel[at]);
                }
            }
        }

        Initialize(2 * _half + 2);
    }

    /// <summary>The ratio output rate / input rate.</summary>
    public double Ratio { get; }

    // the position of output m is computed from m, not accumulated, so it does not depend on the blocks
    private protected override long Last(long output) => (long)(output * _step) + _half + 1;

    private protected override T Compute(long output, ReadOnlySpan<T> window)
    {
        double time = output * _step;
        double phase = (time - Math.Floor(time)) * _phases;
        int p = Math.Min((int)phase, _phases - 1);
        var a = T.CreateTruncating(phase - p);
        var low = TensorPrimitives.Dot(window, _table[p]);
        return low + a * (TensorPrimitives.Dot(window, _table[p + 1]) - low);
    }

    private protected override long Total(long input)
    {
        long n = (long)Math.Ceiling(input * Ratio);
        while (n > 0 && (n - 1) * _step >= input)
        {
            n--;
        }

        while (n * _step < input)
        {
            n++;
        }

        return n;
    }
}

public sealed partial class AudioBuffer<T>
{
    /// <summary>The signal at another sample rate, through a <see cref="ResampleFilter"/> designed for both rates.</summary>
    public AudioBuffer<T> Resample(Rational sampleRate, double attenuation = 100) =>
        Resample(ResampleFilter.Design(SampleRate, sampleRate, attenuation));

    /// <summary>The signal converted with the given filter, whose input rate must be the rate of the signal.</summary>
    public AudioBuffer<T> Resample(ResampleFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.InputRate != SampleRate)
        {
            throw new ArgumentException("The filter is designed for another input rate.", nameof(filter));
        }

        var converter = new Resampler<T>(filter);
        var data = new T[Channels][];
        for (int c = 0; c < Channels; c++)
        {
            data[c] = converter.Run(this[c]);
        }

        return new(filter.OutputRate, Layout, data, 0, data[0].Length);
    }
}
