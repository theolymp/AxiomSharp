using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The linear-phase FIR low-pass of a sample rate change by the rational factor $L/M$: a sinc with its cutoff in the middle of the
/// transition band, multiplied by a Kaiser window whose shape follows from the stop band attenuation $A$. It works at the rate
/// $L f_{in}$, has the odd length $N \approx (A - 7.95)/(2.285\,\Delta\omega) + 1$ for the transition width $\Delta\omega$ in radians,
/// DC gain 1 and the delay $(N-1)/2$ samples at that rate. A sample rate is the number of samples per unit of the independent
/// variable: with a rate in hertz (per second) times are seconds and frequencies hertz, with samples per day they are days and
/// cycles per day, with samples per metre metres and cycles per metre.
/// </summary>
/// <remarks>
/// The formulas of the Kaiser window are estimates: a design meets the requested attenuation to within about a decibel, which
/// <see cref="Magnitude"/> shows. The pass band ripple equals the stop band ripple ($\delta = 10^{-A/20}$). The taps are computed in
/// double precision; <see cref="Apply"/> then filters an exact sequence with exactly these values.
/// </remarks>
/// <example><code>
/// var filter = ResampleFilter.Design(44100, 48000);   // L/M = 160/147
/// Rational delay = filter.DelaySeconds;
/// </code></example>
public sealed class ResampleFilter
{
    /// <summary>The largest numerator and denominator of the rate ratio.</summary>
    public const int MaxFactor = 1 << 16;

    /// <summary>The largest number of taps.</summary>
    public const int MaxTaps = (1 << 22) + 1;

    private const long MaxExactWork = 1L << 22;

    private readonly double[] _taps;

    private ResampleFilter(Rational inputRate, Rational outputRate, int up, int down, Rational pass, Rational stop, double attenuation, double[] taps) =>
        (InputRate, OutputRate, Up, Down, PassbandEdge, StopbandEdge, StopbandAttenuation, _taps) = (inputRate, outputRate, up, down, pass, stop, attenuation, taps);

    /// <summary>The input sample rate, in samples per unit of the independent variable.</summary>
    public Rational InputRate { get; }

    /// <summary>The output sample rate, in samples per unit of the independent variable.</summary>
    public Rational OutputRate { get; }

    /// <summary>The interpolation factor $L$.</summary>
    public int Up { get; }

    /// <summary>The decimation factor $M$.</summary>
    public int Down { get; }

    /// <summary>The end of the pass band in cycles per unit.</summary>
    public Rational PassbandEdge { get; }

    /// <summary>The start of the stop band in cycles per unit.</summary>
    public Rational StopbandEdge { get; }

    /// <summary>The requested stop band attenuation in decibels.</summary>
    public double StopbandAttenuation { get; }

    /// <summary>The taps at the rate $L f_{in}$ with DC gain 1.</summary>
    public ReadOnlySpan<double> Taps => _taps;

    /// <summary>The number of taps $N$.</summary>
    public int Length => _taps.Length;

    /// <summary>The group delay $(N-1)/2$ in samples at the rate $L f_{in}$.</summary>
    public int Delay => _taps.Length / 2;

    /// <summary>The exact group delay in units of the independent variable (seconds for a rate in hertz). The converters compensate it.</summary>
    public Rational DelaySeconds => Delay / (InputRate * Up);

    /// <summary>The number of output samples for <paramref name="inputSamples"/> input samples, $\lceil n L / M \rceil$.</summary>
    public long OutputLength(long inputSamples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputSamples);
        return checked(inputSamples * Up + Down - 1) / Down;
    }

    /// <summary>Designs the filter.</summary>
    /// <param name="inputRate">The input sample rate, in samples per unit.</param>
    /// <param name="outputRate">The output sample rate, in samples per unit.</param>
    /// <param name="attenuation">The stop band attenuation in decibels, 20 to 180.</param>
    /// <param name="passbandEdge">The end of the pass band in cycles per unit; by default 0.9 times the lower of both Nyquist frequencies.</param>
    /// <param name="stopbandEdge">The start of the stop band in cycles per unit; by default the lower Nyquist frequency.</param>
    /// <exception cref="ArgumentException">The ratio or the filter is too large, or the edges are not ordered.</exception>
    public static ResampleFilter Design(Rational inputRate, Rational outputRate, double attenuation = 100,
        Rational? passbandEdge = null, Rational? stopbandEdge = null)
    {
        if (inputRate <= Rational.Zero || outputRate <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(inputRate <= Rational.Zero ? nameof(inputRate) : nameof(outputRate), "The sample rates must be positive.");
        }

        CheckAttenuation(attenuation);
        var ratio = outputRate / inputRate;
        if (ratio.Numerator > MaxFactor || ratio.Denominator > MaxFactor)
        {
            throw new ArgumentException($"The rate ratio {ratio} has a numerator or denominator above {MaxFactor}; use ArbitraryResampler.", nameof(outputRate));
        }

        int up = (int)ratio.Numerator, down = (int)ratio.Denominator;
        var nyquist = (inputRate < outputRate ? inputRate : outputRate) / 2;
        var stop = stopbandEdge ?? nyquist;
        var pass = passbandEdge ?? nyquist * new Rational(9, 10);
        if (!(pass > Rational.Zero && pass < stop && stop <= inputRate / 2))
        {
            throw new ArgumentException("The edges must satisfy 0 < passband < stopband <= input rate / 2.", nameof(passbandEdge));
        }

        if (up == 1 && down == 1 && passbandEdge is null && stopbandEdge is null)
        {
            return new(inputRate, outputRate, 1, 1, pass, stop, attenuation, [1.0]);
        }

        var filterRate = inputRate * up;
        var taps = Kaiser((pass / filterRate).ToDouble(), (stop / filterRate).ToDouble(), attenuation);
        return new(inputRate, outputRate, up, down, pass, stop, attenuation, taps);
    }

    internal static void CheckAttenuation(double attenuation)
    {
        if (!(attenuation >= 20 && attenuation <= 180))
        {
            throw new ArgumentOutOfRangeException(nameof(attenuation), attenuation, "The attenuation must be between 20 and 180 dB.");
        }
    }

    // edges in cycles per sample; odd length, sum 1
    internal static double[] Kaiser(double pass, double stop, double attenuation)
    {
        double estimate = Math.Ceiling((attenuation - 7.95) / (2.285 * 2 * Math.PI * (stop - pass))) + 1;
        if (!(estimate < MaxTaps))
        {
            throw new ArgumentException($"The transition band is too narrow: more than {MaxTaps} taps.", nameof(stop));
        }

        int length = Math.Max(3, (int)estimate) | 1;
        double beta = attenuation > 50 ? 0.1102 * (attenuation - 8.7)
            : attenuation > 21 ? 0.5842 * Math.Pow(attenuation - 21, 0.4) + 0.07886 * (attenuation - 21)
            : 0;
        double cutoff = (pass + stop) / 2, scale = BesselI0(beta);
        var h = new double[length];
        int centre = length / 2;
        for (int k = 0; k <= centre; k++)
        {
            double r = (double)k / centre;
            double window = BesselI0(beta * Math.Sqrt(Math.Max(0, 1 - r * r))) / scale;
            double sinc = k == 0 ? 2 * cutoff : Math.Sin(2 * Math.PI * cutoff * k) / (Math.PI * k);
            h[centre - k] = h[centre + k] = sinc * window;
        }

        double sum = System.Numerics.Tensors.TensorPrimitives.Sum<double>(h);
        System.Numerics.Tensors.TensorPrimitives.Divide(h, sum, h);
        return h;
    }

    // the modified Bessel function of order 0 by its power series
    private static double BesselI0(double x)
    {
        double sum = 1, term = 1;
        for (int k = 1; term > 1e-18 * sum; k++)
        {
            double f = x / (2 * k);
            term *= f * f;
            sum += term;
        }

        return sum;
    }

    /// <summary>The magnitude of the frequency response at <paramref name="frequency"/> cycles per unit, relative to DC.</summary>
    public double Magnitude(double frequency)
    {
        // symmetric taps: the response is real up to the linear phase
        double w = 2 * Math.PI * frequency / (InputRate.ToDouble() * Up);
        double sum = _taps[Delay];
        for (int k = 1; k <= Delay; k++)
        {
            sum += 2 * _taps[Delay + k] * Math.Cos(w * k);
        }

        return Math.Abs(sum);
    }

    /// <summary>The taps as an exact sequence (the binary values of the computed numbers).</summary>
    /// <exception cref="InvalidOperationException">More taps than <see cref="Sequence.MaxLength"/>.</exception>
    public Sequence ToSequence() => Length <= Sequence.MaxLength
        ? Sequence.From(_taps.Select(t => Rational.FromDouble(t, 0)))
        : throw new InvalidOperationException("The filter is too long for a sequence.");

    /// <summary>
    /// The rate change of an exact sequence, without any rounding for the stated taps:
    /// $y[m] = L \sum_i h[mM + D - iL]\,x[i]$ with the delay $D$ compensated and $\lceil n L / M \rceil$ values.
    /// </summary>
    /// <exception cref="ArgumentException">The result or the number of products (limit $2^{22}$) is too large.</exception>
    public Sequence Apply(Sequence x)
    {
        ArgumentNullException.ThrowIfNull(x);
        long length = OutputLength(x.Length);
        if (length > Sequence.MaxLength || length * ((Length + Up - 1) / Up) > MaxExactWork)
        {
            throw new ArgumentException("The exact conversion is too large.", nameof(x));
        }

        var taps = new Rational[Length];
        for (int j = 0; j < taps.Length; j++)
        {
            taps[j] = Rational.FromDouble(_taps[j], 0);
        }

        var y = new Rational[length];
        for (int m = 0; m < y.Length; m++)
        {
            long t = (long)m * Down + Delay;
            var sum = Rational.Zero;
            for (long i = Math.Min(t / Up, x.Length - 1); i >= 0 && t - i * Up < Length; i--)
            {
                sum += taps[t - i * Up] * x[(int)i];
            }

            y[m] = Up * sum;
        }

        return Sequence.From(y);
    }
}
