using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The width of a fractional-octave band.</summary>
public enum BandWidth
{
    /// <summary>Octave bands.</summary>
    Octave,

    /// <summary>One-third-octave bands.</summary>
    ThirdOctave,
}

/// <summary>
/// A base-10 octave or one-third-octave band (IEC 61260-1): mid frequency $1000\cdot10^{x/10}$ Hz for the third-octave index $x$
/// (octave bands use $x = 3k$), edges $f_m\cdot10^{\mp1/20}$ (thirds) or $f_m\cdot10^{\mp3/20}$ (octaves).
/// </summary>
public readonly record struct OctaveBand
{
    private static readonly Rational[] Preferred =
        [1, new(5, 4), new(8, 5), 2, new(5, 2), new(63, 20), 4, 5, new(63, 10), 8];

    private const int MaxIndex = 200;

    private OctaveBand(BandWidth width, int index)
    {
        Width = width;
        Index = index;
    }

    /// <summary>Octave or one-third octave.</summary>
    public BandWidth Width { get; }

    /// <summary>The band number $k$ relative to the band at 1 kHz ($k = 0$), counted in bands of this width.</summary>
    public int Index { get; }

    private int Thirds => Width == BandWidth.Octave ? 3 * Index : Index;

    private int HalfWidth => Width == BandWidth.Octave ? 3 : 1; // in twentieths of a decade

    /// <summary>The band with number <paramref name="index"/> (0 is the band at 1 kHz).</summary>
    public static OctaveBand At(BandWidth width, int index)
    {
        if (width is not (BandWidth.Octave or BandWidth.ThirdOctave))
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        return Math.Abs((long)index) <= (width == BandWidth.Octave ? MaxIndex / 3 : MaxIndex)
            ? new OctaveBand(width, index)
            : throw new ArgumentOutOfRangeException(nameof(index), index, "The band number is too large.");
    }

    /// <summary>The bands from number <paramref name="first"/> to <paramref name="last"/>; audio range is -17..13 for thirds and -5..4 for octaves.</summary>
    public static IReadOnlyList<OctaveBand> Range(BandWidth width, int first, int last) =>
        [.. Enumerable.Range(first, Math.Max(0, last - first + 1)).Select(i => At(width, i))];

    /// <summary>The band that contains the frequency $f > 0$.</summary>
    public static OctaveBand Containing(BandWidth width, Rational frequency)
    {
        if (!frequency.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency must be positive.");
        }

        // (f/1000)^20 against 10^(2x +- 1) or 10^(6k +- 3), exact; no rational frequency lies on an edge
        double estimate = 10 * Math.Log10(frequency.ToDouble() / 1000);
        int index = (int)Math.Round(width == BandWidth.Octave ? estimate / 3 : estimate);
        var band = At(width, index);
        var power = Rational.Pow(frequency / 1000, 20);
        while (power < band.EdgePower(-1))
        {
            band = At(width, band.Index - 1);
        }

        while (power > band.EdgePower(1))
        {
            band = At(width, band.Index + 1);
        }

        return band;
    }

    /// <summary>Whether the frequency lies in the band (exact).</summary>
    public bool Contains(Rational frequency)
    {
        if (!frequency.IsPositive)
        {
            return false;
        }

        var power = Rational.Pow(frequency / 1000, 20);
        return power > EdgePower(-1) && power < EdgePower(1);
    }

    /// <summary>The exact mid frequency $1000\cdot10^{x/10}$ Hz.</summary>
    public Expression Mid => Frequency(new Rational(Thirds, 10));

    /// <summary>The exact lower edge in Hz.</summary>
    public Expression Lower => Frequency(new Rational(2 * Thirds - HalfWidth, 20));

    /// <summary>The exact upper edge in Hz.</summary>
    public Expression Upper => Frequency(new Rational(2 * Thirds + HalfWidth, 20));

    /// <summary>The nominal mid frequency of the labels (1, 1.25, 1.6, 2, 2.5, 3.15, 4, 5, 6.3, 8 per decade), for example 31.5 or 1250.</summary>
    public Rational Nominal
    {
        get
        {
            int x = Thirds + 30;
            int digit = ((x % 10) + 10) % 10;
            return Preferred[digit] * Rational.Pow(10, (x - digit) / 10);
        }
    }

    private static Expression Frequency(Rational exponent) => exponent.IsInteger
        ? Expression.Constant(1000 * Rational.Pow(10, (int)exponent.Numerator))
        : 1000 * Expression.Pow(Expression.Constant(new Rational(10)), Expression.Constant(exponent));

    private Rational EdgePower(int side) => Rational.Pow(10, 2 * Thirds + side * HalfWidth);

    /// <inheritdoc/>
    public override string ToString() => $"{Nominal.ToDouble().ToString(System.Globalization.CultureInfo.InvariantCulture)} Hz";
}

/// <summary>The mean square within a band and its level.</summary>
/// <param name="Band">The band.</param>
/// <param name="MeanSquare">The mean square of the spectrum within the band.</param>
/// <param name="Level">$10\log_{10}$ of the mean square over the reference.</param>
public sealed record BandLevel(OctaveBand Band, Rational MeanSquare, Level Level);

/// <summary>Band levels from power spectra and totals from bands.</summary>
public static class BandAnalysis
{
    /// <summary>
    /// The levels of the bands in a spectrum (each bin belongs to the band that contains its frequency; the DC bin to none),
    /// relative to <paramref name="referenceMeanSquare"/>. Bands without bins are silent.
    /// </summary>
    public static IReadOnlyList<BandLevel> Bands(this ExactPowerSpectrum spectrum, IReadOnlyList<OctaveBand> bands, Rational referenceMeanSquare)
    {
        ArgumentNullException.ThrowIfNull(spectrum);
        ArgumentNullException.ThrowIfNull(bands);
        if (!referenceMeanSquare.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(referenceMeanSquare), "The reference must be positive.");
        }

        var step = spectrum.Step();
        var result = new List<BandLevel>(bands.Count);
        foreach (var band in bands)
        {
            var sum = Rational.Zero;
            for (int k = 0; k < spectrum.Power.Length; k++)
            {
                if (band.Contains(spectrum.Frequency[k]))
                {
                    sum += spectrum.Power[k];
                }
            }

            sum *= step;
            result.Add(new BandLevel(band, sum, Levels.Power(sum / referenceMeanSquare)));
        }

        return result;
    }

    /// <summary>The band mean squares of a measured spectrum, in the order of the bands.</summary>
    public static double[] BandMeanSquares(this PowerSpectrum spectrum, IReadOnlyList<OctaveBand> bands)
    {
        ArgumentNullException.ThrowIfNull(spectrum);
        ArgumentNullException.ThrowIfNull(bands);
        double step = spectrum.Step();
        var result = new double[bands.Count];
        for (int k = 0; k < spectrum.Power.Length; k++)
        {
            double f = spectrum.Frequency[k];
            if (!(f > 0))
            {
                continue;
            }

            for (int b = 0; b < bands.Count; b++)
            {
                double mid = 1000 * Math.Pow(10, (bands[b].Width == BandWidth.Octave ? 3 * bands[b].Index : bands[b].Index) / 10.0);
                double half = Math.Pow(10, (bands[b].Width == BandWidth.Octave ? 3 : 1) / 20.0);
                if (f >= mid / half && f < mid * half)
                {
                    result[b] += spectrum.Power[k] * step;
                }
            }
        }

        return result;
    }

    /// <summary>The total level of bands: the level of the sum of their mean squares (the bands must not overlap).</summary>
    public static Level Total(this IReadOnlyList<BandLevel> bands, Rational referenceMeanSquare)
    {
        ArgumentNullException.ThrowIfNull(bands);
        if (!referenceMeanSquare.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(referenceMeanSquare), "The reference must be positive.");
        }

        var sum = Rational.Zero;
        foreach (var band in bands)
        {
            sum += band.MeanSquare;
        }

        return Levels.Power(sum / referenceMeanSquare);
    }
}
