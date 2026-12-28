using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>A difference of loudness or a gain in loudness units (LU); 1 LU is 1 dB.</summary>
/// <param name="Value">The difference in decibels.</param>
public sealed record LoudnessUnits(Level Value)
{
    /// <summary>The value to <paramref name="digits"/> decimals.</summary>
    public Rational Evaluate(int digits = RationalMath.DefaultDigits) => Value.Evaluate(digits)!.Value;

    /// <summary>The value as <c>double</c>.</summary>
    public double ToDouble() => Value.ToDouble();

    /// <summary>The factor $10^{LU/20}$ for the samples, to <paramref name="digits"/> decimals.</summary>
    public Rational SampleFactor(int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        return RationalMath.Round(Levels.FieldRatio(Value.EvaluateCore(digits + 10)!.Value, digits), digits);
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Value} LU";
}

/// <summary>
/// A programme loudness in LUFS, $L_K = -0.691 + 10\log_{10}\sum_i G_i z_i$, where $z_i$ is the mean square of the K-weighted
/// channel $i$ and $G_i$ its weight (ITU-R BS.1770). Silence is $-\infty$.
/// </summary>
/// <param name="Level">The value as a level.</param>
public sealed record Loudness(Level Level)
{
    /// <summary>The target of EBU R 128, $-23$ LUFS.</summary>
    public static readonly Rational EbuR128Target = -23;

    internal static readonly Rational Offset = new(-691, 1000);

    /// <summary>The loudness of silence.</summary>
    public static Loudness Silence { get; } = new(Level.NegativeInfinity);

    /// <summary>Whether the loudness is $-\infty$.</summary>
    public bool IsSilent => Level.IsNegativeInfinity;

    /// <summary>The exact value in LUFS, <c>null</c> for silence.</summary>
    public Expression? Value => Level.Value;

    /// <summary>The value in LUFS to <paramref name="digits"/> decimals, <c>null</c> for silence.</summary>
    public Rational? Evaluate(int digits = RationalMath.DefaultDigits) => Level.Evaluate(digits);

    /// <summary>The value in LUFS as <c>double</c>.</summary>
    public double ToDouble() => Level.ToDouble();

    /// <summary>The loudness of the weighted sum $\sum_i G_i z_i$ of channel mean squares (K-weighted signals).</summary>
    public static Loudness Of(Rational weightedMeanSquare) => new(Level.Of(Offset, 10, weightedMeanSquare));

    /// <summary>The loudness of channels with K-weighted mean squares $z_i$ and weights $G_i$.</summary>
    public static Loudness Of(ReadOnlySpan<Rational> meanSquares, ReadOnlySpan<Rational> weights)
    {
        if (meanSquares.Length != weights.Length)
        {
            throw new ArgumentException("One weight per channel is needed.", nameof(weights));
        }

        var sum = Rational.Zero;
        for (int i = 0; i < weights.Length; i++)
        {
            sum += meanSquares[i].IsNegative || weights[i].IsNegative
                ? throw new ArgumentOutOfRangeException(nameof(meanSquares), "Mean squares and weights must not be negative.")
                : meanSquares[i] * weights[i];
        }

        return Of(sum);
    }

    /// <summary>The gain that brings this loudness to <paramref name="targetLufs"/>, <c>null</c> for silence.</summary>
    public LoudnessUnits? GainTo(Rational targetLufs) => Level.From(targetLufs) is { } gain ? new LoudnessUnits(gain) : null;

    /// <summary>The difference of two loudness values in LU.</summary>
    /// <exception cref="InvalidOperationException">One of them is silent.</exception>
    public static LoudnessUnits operator -(Loudness a, Loudness b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return new LoudnessUnits(a.Level.Minus(b.Level));
    }

    /// <summary>A loudness shifted by a number of LU.</summary>
    public static Loudness operator +(Loudness loudness, Rational loudnessUnits)
    {
        ArgumentNullException.ThrowIfNull(loudness);
        return new Loudness(loudness.Level + loudnessUnits);
    }

    /// <inheritdoc/>
    public override string ToString() => IsSilent ? "-∞ LUFS" : $"{Level} LUFS";
}

/// <summary>The channel weights $G_i$ of BS.1770 for common layouts.</summary>
public static class ChannelWeights
{
    /// <summary>One channel, weight 1.</summary>
    public static IReadOnlyList<Rational> Mono { get; } = [1];

    /// <summary>Left and right.</summary>
    public static IReadOnlyList<Rational> Stereo { get; } = [1, 1];

    /// <summary>5.1 in the order L, R, C, LFE, Ls, Rs: front 1, LFE left out (weight 0), surround 1.41.</summary>
    public static IReadOnlyList<Rational> Surround51 { get; } = [1, 1, 1, 0, new(141, 100), new(141, 100)];
}

/// <summary>
/// The K-weighting of BS.1770: a high shelf followed by a high-pass, then the gating of integrated loudness and loudness range.
/// Exact arithmetic for block values and short sequences; <see cref="LoudnessMeter"/> measures audio in floating point.
/// </summary>
/// <remarks>
/// At 48 kHz the published coefficients are used as exact decimals. For other rates the two filters are derived by the bilinear
/// transform from the prototype parameters in use in open-source meters ($f_0 = 1681.974450955533$ Hz, $G = 3.999843853973347$ dB,
/// $Q = 0.7071752369554196$ for the shelf, $f_0 = 38.13547087602444$ Hz, $Q = 0.5003270373238773$ for the high-pass); these
/// parameters are not part of the standard. With them the 48 kHz coefficients are reproduced to about $10^{-12}$.
/// </remarks>
public static class KWeighting
{
    /// <summary>The largest sequence length of <see cref="Loudness(IReadOnlyList{Sequence}, IReadOnlyList{Rational}, Rational?)"/> (exact recursion).</summary>
    public const int MaxExactLength = 512;

    private const int MinRate = 8000;
    private const int MaxRate = 768_000;

    private static Rational D(string s) => Rational.Parse(s);

    private static readonly Rational[] ShelfB48 =
        [D("153512485958697/100000000000000"), D("-269169618940638/100000000000000"), D("119839281085285/100000000000000")];

    private static readonly Rational[] ShelfA48 = [1, D("-169065929318241/100000000000000"), D("73248077421585/100000000000000")];
    private static readonly Rational[] PassB48 = [1, -2, 1];
    private static readonly Rational[] PassA48 = [1, D("-199004745483398/100000000000000"), D("99007225036621/100000000000000")];

    /// <summary>The first stage, the high shelf, at a sample rate (8 kHz to 768 kHz).</summary>
    public static DigitalFilter Shelf(Rational sampleRate, int digits = RationalMath.DefaultDigits)
    {
        Check(sampleRate);
        Precise.CheckDigits(digits);
        return ShelfCore(sampleRate, digits);
    }

    private static DigitalFilter ShelfCore(Rational sampleRate, int digits)
    {
        if (sampleRate == 48000)
        {
            return Section(ShelfB48, ShelfA48);
        }

        int work = digits + 10;
        var k = Tan(D("1681974450955533/1000000000000") / sampleRate, work);
        var q = D("7071752369554196/10000000000000000");
        var vh = Precise.Exp10(D("3999843853973347/1000000000000000") / 20, work);
        var vb = RationalMath.Pow(vh, D("4996667741545416/10000000000000000"), work);
        var k2 = RationalMath.Round(k * k, work);
        var a0 = 1 + k / q + k2;
        return Section(
            [Round((vh + vb * k / q + k2) / a0, digits), Round(2 * (k2 - vh) / a0, digits), Round((vh - vb * k / q + k2) / a0, digits)],
            [1, Round(2 * (k2 - 1) / a0, digits), Round((1 - k / q + k2) / a0, digits)]);
    }

    /// <summary>The second stage, the high-pass (numerator $1, -2, 1$), at a sample rate (8 kHz to 768 kHz).</summary>
    /// <remarks>
    /// The numerator is the same at every rate, as is usual in meters. The pass band gain therefore depends slightly on the
    /// rate: against 48 kHz about 0.004 dB more at 44.1 kHz, 0.09 dB more at 16 kHz and 0.21 dB more at 8 kHz.
    /// </remarks>
    public static DigitalFilter HighPass(Rational sampleRate, int digits = RationalMath.DefaultDigits)
    {
        Check(sampleRate);
        Precise.CheckDigits(digits);
        return HighPassCore(sampleRate, digits);
    }

    private static DigitalFilter HighPassCore(Rational sampleRate, int digits)
    {
        if (sampleRate == 48000)
        {
            return Section(PassB48, PassA48);
        }

        int work = digits + 10;
        var k = Tan(D("3813547087602444/100000000000000") / sampleRate, work);
        var q = D("5003270373238773/10000000000000000");
        var k2 = RationalMath.Round(k * k, work);
        var a0 = 1 + k / q + k2;
        return Section(PassB48, [1, Round(2 * (k2 - 1) / a0, digits), Round((1 - k / q + k2) / a0, digits)]);
    }

    /// <summary>The power gain of both stages at a frequency, evaluated from the filter coefficients.</summary>
    public static Rational PowerGain(Rational frequency, Rational sampleRate, int digits = RationalMath.DefaultDigits)
    {
        if (frequency.IsNegative || 2 * frequency > sampleRate)
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency must be between 0 and the Nyquist frequency.");
        }

        // the poles of the high-pass are close to z = 1: keep many more digits than asked for
        Precise.CheckDigits(digits);
        Check(sampleRate);
        int work = digits + 20;
        var c = Precise.CosTurn(frequency / sampleRate, work);
        var gain = ShelfCore(sampleRate, work).MagnitudeSquared().Evaluate(c) * HighPassCore(sampleRate, work).MagnitudeSquared().Evaluate(c);
        return RationalMath.Round(gain, digits);
    }

    /// <summary>The exact K-weighted signal of a short sequence (the output has the length of the input).</summary>
    public static Sequence Apply(Sequence x, Rational sampleRate)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Length > MaxExactLength)
        {
            throw new ArgumentException($"Exact K-weighting is limited to {MaxExactLength} samples; use LoudnessMeter.", nameof(x));
        }

        return HighPass(sampleRate).Apply(Shelf(sampleRate).Apply(x));
    }

    /// <summary>The ungated loudness of one block: K-weighting, mean square per channel, weighted sum.</summary>
    public static Loudness Loudness(IReadOnlyList<Sequence> channels, IReadOnlyList<Rational> weights, Rational? sampleRate = null)
    {
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(weights);
        if (channels.Count != weights.Count || channels.Count == 0)
        {
            throw new ArgumentException("One weight per channel is needed.", nameof(weights));
        }

        var rate = sampleRate ?? 48000;
        return SignalProcessing.Loudness.Of([.. channels.Select(c => Apply(c, rate).MeanSquare)], [.. weights]);
    }

    private static DigitalFilter Section(Rational[] b, Rational[] a) => DigitalFilter.Unreduced(Polynomial.Of(b), Polynomial.Of(a));

    private static Rational Round(Rational x, int digits) => RationalMath.Round(x, digits);

    // tan(pi r)
    private static Rational Tan(Rational r, int digits) => RationalMath.Round(Precise.Prewarp(r, digits), digits);

    private static void Check(Rational sampleRate)
    {
        if (sampleRate < MinRate || sampleRate > MaxRate)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, $"The sample rate must be between {MinRate} and {MaxRate} Hz.");
        }
    }
}

/// <summary>Gating of block powers (the weighted mean squares $\sum_i G_i z_i$ of overlapping blocks) with exact arithmetic.</summary>
public static class LoudnessGating
{
    /// <summary>
    /// The integrated loudness from the powers of the 400 ms blocks (75 % overlap): blocks above $-70$ LUFS, then above the
    /// loudness of their mean minus 10 LU (a power ratio of exactly 1/10). <see cref="Loudness.Silence"/> if no block passes.
    /// </summary>
    public static Loudness Integrated(IReadOnlyList<Rational> blockPowers)
    {
        var gated = Gate(blockPowers, new Rational(1, 10));
        return gated.Count == 0 ? Loudness.Silence : Loudness.Of(Mean(gated));
    }

    /// <summary>
    /// The loudness range (EBU Tech 3342) from the powers of 3 s windows taken at least every 100 ms: gates at $-70$ LUFS and
    /// 20 LU below the mean, then the difference between the 95th and the 10th percentile (the element with the rounded index
    /// $(n-1)p$ of the sorted values). <c>null</c> if no window passes.
    /// </summary>
    public static LoudnessUnits? Range(IReadOnlyList<Rational> shortTermPowers)
    {
        var gated = Gate(shortTermPowers, new Rational(1, 100));
        if (gated.Count == 0)
        {
            return null;
        }

        gated.Sort();
        int Index(int percent) => (int)(((gated.Count - 1L) * percent + 50) / 100);
        return new LoudnessUnits(Levels.Power(gated[Index(95)] / gated[Index(10)]));
    }

    private static List<Rational> Gate(IReadOnlyList<Rational> powers, Rational relative)
    {
        ArgumentNullException.ThrowIfNull(powers);
        var loud = powers.Where(AboveAbsoluteGate).ToList();
        if (loud.Count == 0)
        {
            return loud;
        }

        var threshold = Mean(loud) * relative;
        return [.. loud.Where(p => p > threshold)];
    }

    // -0.691 + 10 log10 p > -70, that is p > 10^(-6.9309); the threshold is irrational, so enough digits decide
    private static bool AboveAbsoluteGate(Rational power)
    {
        if (power.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(power), "Powers must not be negative.");
        }

        for (int digits = 30; ; digits *= 2)
        {
            var threshold = Precise.Exp10(new Rational(-69309, 10000), digits);
            var error = Rational.Pow(10, 1 - digits);
            if (Rational.Abs(power - threshold) > error || digits > 400)
            {
                return power > threshold;
            }
        }
    }

    private static Rational Mean(List<Rational> values)
    {
        var sum = Rational.Zero;
        foreach (var v in values)
        {
            sum += v;
        }

        return sum / values.Count;
    }
}
