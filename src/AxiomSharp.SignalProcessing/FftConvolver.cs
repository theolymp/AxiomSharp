using System.Numerics;
using AxiomSharp.Streaming;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Convolution of a signal of any length with a fixed finite impulse response $h$, block by block: uniformly partitioned FFT
/// (overlap-save with a frequency delay line). The output is $y_n = \sum_k h_k x_{n-k}$, the same as direct convolution up to
/// rounding in double precision.
/// </summary>
/// <remarks>
/// The <see cref="IBlockProcessor{T}"/> methods compensate the delay: output sample 0 belongs to input sample 0, a sample comes
/// out <see cref="Partition"/> samples after it went in, and <see cref="Flush"/> returns the rest of the convolution, so that all
/// calls together give $N + L - 1$ samples for $N &gt; 0$ input samples and $L$ taps. The output does not depend on the block
/// sizes. Input values that are not finite count as zero. Nothing is allocated per block. Use one instance per signal.
/// </remarks>
/// <example><code>
/// var convolver = new FftConvolver&lt;double&gt;(taps);
/// double[] y = convolver.Run(x);   // x.Length + taps.Length - 1 values
/// </code></example>
public sealed class FftConvolver<T> : IBlockProcessor<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>The longest impulse response.</summary>
    public const int MaxLength = 1 << 22;

    private readonly Complex[][] _response;
    private readonly Complex[][] _history;
    private readonly Complex[] _twiddle;
    private readonly Complex[] _work;
    private readonly double[] _in;
    private readonly double[] _out;
    private int _fill;
    private int _head;
    private long _pushed;

    /// <summary>A convolver for the impulse response <paramref name="impulseResponse"/>.</summary>
    /// <param name="impulseResponse">1 to <see cref="MaxLength"/> finite taps.</param>
    /// <param name="partition">The partition length, a power of 2 from 2 to 65536.</param>
    /// <exception cref="ArgumentException">The impulse response is empty, too long or not finite, or the partition is not allowed.</exception>
    public FftConvolver(ReadOnlySpan<T> impulseResponse, int partition = 256)
    {
        if (partition is < 2 or > 1 << 16 || !BitOperations.IsPow2(partition))
        {
            throw new ArgumentOutOfRangeException(nameof(partition), partition, "The partition is a power of 2 from 2 to 65536.");
        }

        if (impulseResponse.Length is < 1 or > MaxLength)
        {
            throw new ArgumentException($"Between 1 and {MaxLength} samples are needed.", nameof(impulseResponse));
        }

        (Partition, Length) = (partition, impulseResponse.Length);
        int size = 2 * partition;
        _twiddle = new Complex[partition];
        for (int k = 0; k < partition; k++)
        {
            _twiddle[k] = Complex.FromPolarCoordinates(1, -2 * Math.PI * k / size);
        }

        int count = (impulseResponse.Length + partition - 1) / partition;
        _response = new Complex[count][];
        _history = new Complex[count][];
        for (int p = 0; p < count; p++)
        {
            var h = new Complex[size];
            for (int i = 0; i < partition && (p * partition) + i < impulseResponse.Length; i++)
            {
                double v = double.CreateTruncating(impulseResponse[(p * partition) + i]);
                h[i] = double.IsFinite(v) ? v : throw new ArgumentException("The samples must be finite.", nameof(impulseResponse));
            }

            Transform(h, false);
            _response[p] = h;
            _history[p] = new Complex[size];
        }

        _work = new Complex[size];
        _in = new double[size];
        _out = new double[partition];
    }

    /// <summary>A convolver for an exact sequence, rounded to the sample type.</summary>
    public static FftConvolver<T> Of(Sequence impulseResponse, int partition = 256) => new(Round(impulseResponse), partition);

    /// <summary>The number of taps $L$.</summary>
    public int Length { get; }

    /// <summary>The partition length: the number of samples by which the output follows the input.</summary>
    public int Partition { get; }

    internal static T[] Round(Sequence impulseResponse)
    {
        ArgumentNullException.ThrowIfNull(impulseResponse);
        var h = new T[impulseResponse.Length];
        for (int i = 0; i < h.Length; i++)
        {
            h[i] = T.CreateTruncating(impulseResponse[i].ToDouble());
        }

        return h;
    }

    /// <inheritdoc/>
    public int OutputCount(int inputSamples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputSamples);
        return checked((int)(Math.Max(0, _pushed + inputSamples - Partition) - Math.Max(0, _pushed - Partition)));
    }

    /// <summary>The number of samples that <see cref="Flush"/> returns now.</summary>
    public int FlushCount => _pushed == 0 ? 0 : checked((int)(_pushed + Length - 1 - Math.Max(0, _pushed - Partition)));

    /// <inheritdoc/>
    /// <remarks>Input and output must not overlap.</remarks>
    public int Process(ReadOnlySpan<T> input, Span<T> output)
    {
        if (output.Length < OutputCount(input.Length))
        {
            throw new ArgumentException($"The output needs room for {OutputCount(input.Length)} samples.", nameof(output));
        }

        int written = 0;
        foreach (var sample in input)
        {
            bool ready = _pushed >= Partition;
            double y = Push(double.CreateTruncating(sample));
            if (ready)
            {
                output[written++] = T.CreateTruncating(y);
            }
        }

        return written;
    }

    /// <summary>Writes the rest of the convolution (the input continues with zeros) and resets the convolver.</summary>
    /// <exception cref="ArgumentException">The output is shorter than <see cref="FlushCount"/>.</exception>
    public int Flush(Span<T> output)
    {
        int count = FlushCount;
        if (output.Length < count)
        {
            throw new ArgumentException($"The output needs room for {count} samples.", nameof(output));
        }

        for (int written = 0; written < count;)
        {
            bool ready = _pushed >= Partition;
            double y = Push(0);
            if (ready)
            {
                output[written++] = T.CreateTruncating(y);
            }
        }

        Reset();
        return count;
    }

    // one sample in, the convolution of 'Partition' samples earlier out (zero at the start)
    internal double Push(double x)
    {
        _in[Partition + _fill] = double.IsFinite(x) ? x : 0;
        double y = _out[_fill];
        _pushed++;
        if (++_fill == Partition)
        {
            Block();
            _fill = 0;
        }

        return y;
    }

    private void Block()
    {
        var newest = _history[_head];
        for (int i = 0; i < newest.Length; i++)
        {
            newest[i] = _in[i];
        }

        Transform(newest, false);
        Array.Clear(_work);
        for (int p = 0; p < _response.Length; p++)
        {
            var x = _history[(_head - p + _history.Length) % _history.Length];
            var h = _response[p];
            for (int i = 0; i < _work.Length; i++)
            {
                _work[i] += x[i] * h[i];
            }
        }

        Transform(_work, true);
        for (int i = 0; i < Partition; i++)
        {
            _out[i] = _work[Partition + i].Real / _work.Length;
        }

        Array.Copy(_in, Partition, _in, 0, Partition);
        _head = (_head + 1) % _history.Length;
    }

    // radix 2 in place, unscaled, with the twiddles computed once
    private void Transform(Complex[] a, bool inverse)
    {
        int n = a.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }

            j |= bit;
            if (i < j)
            {
                (a[i], a[j]) = (a[j], a[i]);
            }
        }

        for (int half = 1; half < n; half <<= 1)
        {
            int stride = n / (2 * half);
            for (int start = 0; start < n; start += 2 * half)
            {
                for (int k = 0; k < half; k++)
                {
                    var w = _twiddle[k * stride];
                    var t = (inverse ? Complex.Conjugate(w) : w) * a[start + half + k];
                    a[start + half + k] = a[start + k] - t;
                    a[start + k] += t;
                }
            }
        }
    }

    /// <inheritdoc/>
    public void Reset()
    {
        foreach (var h in _history)
        {
            Array.Clear(h);
        }

        Array.Clear(_in);
        Array.Clear(_out);
        (_fill, _head, _pushed) = (0, 0, 0);
    }
}
