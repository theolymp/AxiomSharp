using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>
/// A feedback delay network (wet signal only; combine with <see cref="AudioEffect{T}.Mix"/>): $N$ delay lines of $d_i$ samples,
/// each with the gain $g_i = 10^{-3 d_i/(f_s T_{60})}$, coupled by the Householder matrix $U = I - \tfrac2N J$; the output is the
/// mean of the lines.
/// </summary>
/// <remarks>
/// A round trip through line $i$ lowers the level by exactly $60\,d_i/(f_s T_{60})$ dB, so every path loses 60 dB in $T_{60}$.
/// $U$ is orthogonal, hence the loop matrix has norm $\max g_i \lt 1$: stable for every $T_{60} \gt 0$. All frequencies decay
/// alike (no damping filters).
/// </remarks>
public sealed class FdnReverb<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private static readonly int[] Defaults = [1423, 1867, 2131, 2473, 2789, 3181, 3559, 3907];
    private readonly DelayLine[] _lines;
    private readonly int[] _delays;
    private readonly Ramp[] _gains;
    private readonly double[] _v;
    private Rational _t60;

    /// <summary>A reverberator with decay time <paramref name="seconds"/>; default delays are 8 primes scaled to the rate.</summary>
    public FdnReverb(Rational sampleRate, Rational seconds, ReadOnlySpan<int> delays = default)
        : base(sampleRate, 1, 1)
    {
        _delays = delays.IsEmpty
            ? [.. Defaults.Select(d => Math.Max(1, (int)Rational.Floor(d * sampleRate / 48000).Numerator))]
            : delays.ToArray();
        if (_delays.Length is < 2 or > 64 || _delays.Any(d => d is < 1 or > 1 << 22))
        {
            throw new ArgumentException("2 to 64 delays between 1 and 2^22 samples are needed.", nameof(delays));
        }

        _lines = [.. _delays.Select(d => new DelayLine(d))];
        _gains = new Ramp[_delays.Length];
        _v = new double[_delays.Length];
        _t60 = seconds;
        for (int i = 0; i < _delays.Length; i++)
        {
            _gains[i] = new Ramp(Value(i, seconds));
        }
    }

    /// <summary>The delay lengths in samples.</summary>
    public IReadOnlyList<int> Delays => _delays;

    /// <summary>The time in seconds in which the reverberation falls by 60 dB.</summary>
    public Rational DecayTime
    {
        get => _t60;
        set
        {
            for (int i = 0; i < _delays.Length; i++)
            {
                _gains[i].Set(Value(i, value), RampFrames);
            }

            _t60 = value;
        }
    }

    /// <summary>The exact gain $10^{-3 d_i/(f_s T_{60})}$ of line <paramref name="line"/>.</summary>
    public Expression LineGain(int line) =>
        Expression.Pow(Expression.Constant(new Rational(10)), Expression.Constant(Exponent(line, _t60))).Simplify();

    /// <inheritdoc/>
    public override int Tail => checked((int)Rational.Ceiling(_t60 * SampleRate).Numerator);

    private Rational Exponent(int line, Rational seconds) => -3 * _delays[line] / (SampleRate * seconds);

    private double Value(int line, Rational seconds)
    {
        if (!seconds.IsPositive || seconds > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The decay time lies between 0 and 1000 s.");
        }

        double g = Math.Pow(10, Exponent(line, seconds).ToDouble());
        return g < 1 - 1e-12 ? g : throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The loop gain is not below 1 in double.");
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        int lines = _lines.Length;
        for (int n = 0; n < frames; n++)
        {
            double x = double.CreateTruncating(input[n]);
            double outSum = 0, loopSum = 0;
            for (int i = 0; i < lines; i++)
            {
                double v = _lines[i].Read(_delays[i]);
                outSum += v;
                _v[i] = v * _gains[i].Next();
                loopSum += _v[i];
            }

            double shift = 2 * loopSum / lines;
            for (int i = 0; i < lines; i++)
            {
                _lines[i].Write(x + _v[i] - shift);
            }

            output[n] = T.CreateTruncating(outSum / lines);
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        for (int i = 0; i < _lines.Length; i++)
        {
            _lines[i].Clear();
            _gains[i].Finish();
        }
    }
}

/// <summary>
/// Convolution with an impulse response by uniformly partitioned FFT (overlap-save, frequency delay line), wet signal only. The
/// latency is one partition; the result equals direct convolution up to rounding.
/// </summary>
public sealed class ConvolutionReverb<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>The longest impulse response.</summary>
    public const int MaxLength = 1 << 22;

    private readonly int _block;
    private readonly int _length;
    private readonly Complex[][] _response;
    private readonly Complex[][] _history;
    private readonly Complex[] _twiddle;
    private readonly Complex[] _work;
    private readonly double[] _in;
    private readonly double[] _out;
    private int _fill;
    private int _head;

    /// <summary>Convolution with sampled values.</summary>
    public ConvolutionReverb(Rational sampleRate, ReadOnlySpan<T> impulseResponse, int partition = 256)
        : base(sampleRate, 1, 1)
    {
        if (partition is < 2 or > 1 << 16 || !BitOperations.IsPow2(partition))
        {
            throw new ArgumentOutOfRangeException(nameof(partition), partition, "The partition is a power of 2 from 2 to 65536.");
        }

        if (impulseResponse.Length is < 1 or > MaxLength)
        {
            throw new ArgumentException($"Between 1 and {MaxLength} samples are needed.", nameof(impulseResponse));
        }

        (_block, _length) = (partition, impulseResponse.Length);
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

    /// <summary>Convolution with an exact sequence (rounded to the sample type).</summary>
    public static ConvolutionReverb<T> Of(Rational sampleRate, Sequence impulseResponse, int partition = 256)
    {
        ArgumentNullException.ThrowIfNull(impulseResponse);
        var h = new T[impulseResponse.Length];
        for (int i = 0; i < h.Length; i++)
        {
            h[i] = T.CreateTruncating(impulseResponse[i].ToDouble());
        }

        return new(sampleRate, h, partition);
    }

    /// <inheritdoc/>
    public override int Latency => _block;

    /// <inheritdoc/>
    public override int Tail => _length - 1;

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double x = double.CreateTruncating(input[n]);
            _in[_block + _fill] = double.IsFinite(x) ? x : 0;
            output[n] = T.CreateTruncating(_out[_fill]);
            if (++_fill == _block)
            {
                Partition();
                _fill = 0;
            }
        }
    }

    private void Partition()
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
        for (int i = 0; i < _block; i++)
        {
            _out[i] = _work[_block + i].Real / _work.Length;
        }

        Array.Copy(_in, _block, _in, 0, _block);
        _head = (_head + 1) % _history.Length;
    }

    // radix 2 in place, unscaled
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
    public override void Reset()
    {
        foreach (var h in _history)
        {
            Array.Clear(h);
        }

        Array.Clear(_in);
        Array.Clear(_out);
        (_fill, _head) = (0, 0);
    }
}
