using System.Numerics.Tensors;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Floating-point operations on sample arrays (<c>double</c>), vectorised with <see cref="TensorPrimitives"/>.
/// The exact counterparts on rational samples are the members of <see cref="Sequence"/>.
/// </summary>
public static class Signal
{
    private const long MaxProduct = 1L << 30;

    /// <summary>The convolution $(x * y)[n] = \sum_k x[k]\,y[n-k]$, of length $N + M - 1$ (floating point).</summary>
    /// <exception cref="ArgumentException">A sequence is longer than $2^{20}$ or the product of the lengths exceeds $2^{30}$.</exception>
    public static double[] Convolve(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        Sequence.CheckLength(x.Length, nameof(x));
        Sequence.CheckLength(y.Length, nameof(y));
        if (x.Length == 0 || y.Length == 0)
        {
            return [];
        }

        if ((long)x.Length * y.Length > MaxProduct)
        {
            throw new ArgumentException("The convolution is limited to 2^30 products; use the FFT for longer inputs.");
        }

        var r = new double[x.Length + y.Length - 1];
        for (int i = 0; i < x.Length; i++)
        {
            var slice = r.AsSpan(i, y.Length);
            TensorPrimitives.MultiplyAdd(y, x[i], slice, slice);
        }
        return r;
    }

    /// <summary>The cross-correlation $r[\ell] = \sum_n x[n + \ell]\,y[n]$ with index $m = \ell + M - 1$ (the convolution with the reversed $y$).</summary>
    public static double[] Correlate(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        var reversed = y.ToArray();
        Array.Reverse(reversed);
        return Convolve(x, reversed);
    }

    /// <summary>The causal moving average over <paramref name="window"/> samples (zero before the first sample), the same length as the input.</summary>
    public static double[] MovingAverage(ReadOnlySpan<double> x, int window)
    {
        Sequence.CheckLength(x.Length, nameof(x));
        if (window < 1 || window > Sequence.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(window), window, "The window must be between 1 and 2^20.");
        }

        var r = new double[x.Length];
        double running = 0;
        for (int n = 0; n < r.Length; n++)
        {
            running += x[n];
            if (n >= window)
            {
                running -= x[n - window];
            }

            r[n] = running / window;
        }
        return r;
    }

    /// <summary>The backward difference $y[n] = x[n] - x[n-1]$ (with $x[-1] = 0$), the same length as the input.</summary>
    public static double[] Difference(ReadOnlySpan<double> x)
    {
        Sequence.CheckLength(x.Length, nameof(x));
        var r = new double[x.Length];
        for (int n = 0; n < r.Length; n++)
        {
            r[n] = n == 0 ? x[0] : x[n] - x[n - 1];
        }

        return r;
    }

    /// <summary>The running sum $y[n] = \sum_{k \le n} x[k]$.</summary>
    public static double[] Cumulate(ReadOnlySpan<double> x)
    {
        Sequence.CheckLength(x.Length, nameof(x));
        var r = new double[x.Length];
        double sum = 0;
        for (int n = 0; n < r.Length; n++)
        {
            r[n] = sum += x[n];
        }

        return r;
    }
}
