using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Peak, mean square, RMS and crest factor of the last $N$ samples of a stream of measured values. Processing only copies
/// into a ring, without allocation and with a result independent of the block sizes; a measure is computed when it is read,
/// from the window, so no rounding error accumulates. Not thread-safe. Samples that are not finite count as 0.
/// </summary>
/// <remarks>
/// Before $N$ samples have arrived the measures cover those seen so far. For exact values of a finite signal use
/// <see cref="Sequence.MeanSquare"/>, <see cref="Sequence.Peak"/> and <see cref="Sequence.CrestFactor()"/>.
/// </remarks>
public sealed class SlidingMeter
{
    private readonly double[] _ring;
    private int _at;

    /// <summary>A window of <paramref name="length"/> samples (1 to $2^{24}$).</summary>
    public SlidingMeter(int length)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, 1 << 24);
        _ring = new double[length];
    }

    /// <summary>A window of a duration in seconds, rounded to whole samples.</summary>
    public SlidingMeter(Rational sampleRate, Rational seconds)
        : this(SamplesIn(sampleRate, seconds))
    {
    }

    /// <summary>The window length $N$ in samples.</summary>
    public int Length => _ring.Length;

    /// <summary>The number of samples in the window, at most <see cref="Length"/>.</summary>
    public int Count { get; private set; }

    /// <summary>The largest magnitude in the window, 0 without samples.</summary>
    public double Peak => Count == 0 ? 0 : Rms.Peak(Window);

    /// <summary>The mean of the squares in the window, 0 without samples.</summary>
    public double MeanSquare => Count == 0 ? 0 : Rms.MeanSquare(Window);

    /// <summary>The root mean square of the window.</summary>
    public double RootMeanSquare => Math.Sqrt(MeanSquare);

    /// <summary>Peak divided by RMS, <c>null</c> for silence and without samples.</summary>
    public double? CrestFactor => Count == 0 ? null : Rms.CrestFactor(Window);

    // the order inside the window does not matter for these measures
    private ReadOnlySpan<double> Window => _ring.AsSpan(0, Count);

    /// <summary>Adds one sample.</summary>
    public void Add(double sample)
    {
        _ring[_at] = double.IsFinite(sample) ? sample : 0;
        _at = _at + 1 == _ring.Length ? 0 : _at + 1;
        if (Count < _ring.Length)
        {
            Count++;
        }
    }

    /// <summary>Adds a block of samples.</summary>
    public void Process<T>(ReadOnlySpan<T> block)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        foreach (var sample in block)
        {
            Add(double.CreateTruncating(sample));
        }
    }

    /// <summary>Empties the window.</summary>
    public void Reset() => (_at, Count) = (0, 0);

    internal static int SamplesIn(Rational sampleRate, Rational seconds)
    {
        if (!sampleRate.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive.");
        }

        var samples = Rational.Floor(seconds * sampleRate + new Rational(1, 2));
        return samples >= 1 && samples <= 1 << 24
            ? (int)samples.Numerator
            : throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The window must hold between 1 and 2^24 samples.");
    }
}

/// <summary>The second moments of two signals $x$ and $y$ over a window, about zero (no mean is removed).</summary>
/// <param name="Count">The number of sample pairs; all means are 0 if it is 0.</param>
/// <param name="MeanSquareX">$\overline{x^2}$.</param>
/// <param name="MeanSquareY">$\overline{y^2}$.</param>
/// <param name="MeanProduct">$\overline{xy}$.</param>
/// <param name="MeanSquareMid">The mean square of the mid signal $(x+y)/2$.</param>
/// <param name="MeanSquareSide">The mean square of the side signal $(x-y)/2$.</param>
public readonly record struct PairStatistics(
    int Count, double MeanSquareX, double MeanSquareY, double MeanProduct, double MeanSquareMid, double MeanSquareSide)
{
    /// <summary>
    /// The correlation coefficient $\overline{xy}/\sqrt{\overline{x^2}\,\overline{y^2}}$ in $[-1, 1]$, <c>null</c> if one of the
    /// signals is silent in the window.
    /// </summary>
    public double? Coefficient => MeanSquareX > 0 && MeanSquareY > 0
        ? Math.Clamp(MeanProduct / (Math.Sqrt(MeanSquareX) * Math.Sqrt(MeanSquareY)), -1, 1)
        : null;
}

/// <summary>
/// The correlation of two signals over the last $N$ sample pairs of a stream: $+1$ for equal signals, $0$ for sines a quarter
/// period apart (over whole periods), $-1$ for opposite signals. Processing allocates nothing and the result does not depend
/// on the block sizes. Not thread-safe. Samples that are not finite count as 0.
/// </summary>
/// <remarks>The mean is not subtracted, so this is the cosine of the angle between the two windows, not Pearson's coefficient.</remarks>
public sealed class SlidingCorrelation
{
    private readonly double[] _x;
    private readonly double[] _y;
    private int _at;
    private int _count;

    /// <summary>A window of <paramref name="length"/> sample pairs (1 to $2^{24}$).</summary>
    public SlidingCorrelation(int length)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, 1 << 24);
        _x = new double[length];
        _y = new double[length];
    }

    /// <summary>A window of a duration in seconds, rounded to whole samples.</summary>
    public SlidingCorrelation(Rational sampleRate, Rational seconds)
        : this(SlidingMeter.SamplesIn(sampleRate, seconds))
    {
    }

    /// <summary>The window length $N$ in sample pairs.</summary>
    public int Length => _x.Length;

    /// <summary>The correlation coefficient of the window, see <see cref="PairStatistics.Coefficient"/>.</summary>
    public double? Coefficient => Read().Coefficient;

    /// <summary>
    /// The exact correlation $\sum x y/\sqrt{\sum x^2 \sum y^2}$ of two sequences of equal length, <c>null</c> if one is silent.
    /// </summary>
    public static Expression? Of(Sequence x, Sequence y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        if (x.Length != y.Length)
        {
            throw new ArgumentException("The sequences must have the same length.", nameof(y));
        }

        var (xx, yy, xy) = (Rational.Zero, Rational.Zero, Rational.Zero);
        for (int i = 0; i < x.Length; i++)
        {
            xx += x[i] * x[i];
            yy += y[i] * y[i];
            xy += x[i] * y[i];
        }

        if (xx.IsZero || yy.IsZero)
        {
            return null;
        }

        var root = Expression.Sqrt(Expression.Constant(xy * xy / (xx * yy))).Simplify();
        return xy.IsNegative ? (-root).Simplify() : root;
    }

    /// <summary>Adds one sample pair.</summary>
    public void Add(double x, double y)
    {
        _x[_at] = double.IsFinite(x) ? x : 0;
        _y[_at] = double.IsFinite(y) ? y : 0;
        _at = _at + 1 == _x.Length ? 0 : _at + 1;
        if (_count < _x.Length)
        {
            _count++;
        }
    }

    /// <summary>Adds two blocks of equal length.</summary>
    public void Process<T>(ReadOnlySpan<T> x, ReadOnlySpan<T> y)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        if (x.Length != y.Length)
        {
            throw new ArgumentException("The blocks must have the same length.", nameof(y));
        }

        for (int i = 0; i < x.Length; i++)
        {
            Add(double.CreateTruncating(x[i]), double.CreateTruncating(y[i]));
        }
    }

    /// <summary>The second moments of the window.</summary>
    public PairStatistics Read()
    {
        if (_count == 0)
        {
            return default;
        }

        double xx = 0, yy = 0, xy = 0, mid = 0, side = 0;
        for (int i = 0; i < _count; i++)
        {
            var (x, y) = (_x[i], _y[i]);
            xx += x * x;
            yy += y * y;
            xy += x * y;
            double sum = (x + y) / 2, difference = (x - y) / 2;
            mid += sum * sum;
            side += difference * difference;
        }

        return new(_count, xx / _count, yy / _count, xy / _count, mid / _count, side / _count);
    }

    /// <summary>Empties the window.</summary>
    public void Reset() => (_at, _count) = (0, 0);
}
