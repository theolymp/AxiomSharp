using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// How 0 dBFS is defined for RMS levels, with full scale = a sample value of magnitude 1.
/// </summary>
public enum DbfsConvention
{
    /// <summary>A full-scale sine (RMS $1/\sqrt2$) is 0 dBFS (the convention of AES17); a full-scale square wave is $+3.01$ dBFS.</summary>
    SineIsZero,

    /// <summary>A full-scale square wave (RMS 1) is 0 dBFS; a full-scale sine is $-3.01$ dBFS.</summary>
    SquareIsZero,
}

/// <summary>The shape of a source for the distance law in a free field.</summary>
public enum SourceShape
{
    /// <summary>A point source: the sound pressure falls like $1/r$, $-6.02$ dB per doubled distance.</summary>
    Point,

    /// <summary>A long line source: the sound pressure falls like $1/\sqrt r$, $-3.01$ dB per doubled distance.</summary>
    Line,
}

/// <summary>
/// The alignment between a digital and an analog level, given by the caller: the signal at <paramref name="Dbfs"/> dBFS
/// corresponds to <paramref name="Dbu"/> dBu (for example $-20$ dBFS = $+4$ dBu). Both refer to the same <see cref="DbfsConvention"/>.
/// </summary>
public sealed record LevelAlignment(Rational Dbu, Rational Dbfs);

/// <summary>
/// Decibels, nepers and the common reference levels, sums and means of levels, and the distance law.
/// </summary>
/// <remarks>
/// A <em>power</em> quantity (power, intensity, mean square) has $L = 10\log_{10}(P/P_0)$, a <em>field</em> quantity
/// (voltage, pressure, amplitude) $L = 20\log_{10}\lvert u/u_0\rvert$. Levels of a ratio are <see cref="Level"/> values, so the ratio 0 gives
/// $-\infty$. The reference values are exact rationals: $u_0 = \sqrt{3/5}$ V (dBu, about 0.7746 V), 1 V (dBV), 1 mW (dBm) and
/// $20\,\mu$Pa (sound pressure).
/// </remarks>
public static class Levels
{
    private const int MaxDecibels = 10_000;

    private static readonly Rational Reference600 = new(3, 5);      // u_0^2 of dBu in V^2
    private static readonly Rational PressureSquared = new(1, 2_500_000_000L); // (20 uPa)^2
    private static readonly Rational Milliwatt = new(1, 1000);

    /// <summary>$10\log_{10} r$ for the ratio $r \ge 0$ of two power quantities.</summary>
    public static Level Power(Rational ratio) => Level.Of(0, 10, ratio);

    /// <summary>$10\log_{10} r$ to <paramref name="digits"/> decimals, <c>null</c> for $r = 0$ ($-\infty$).</summary>
    public static Rational? Power(Rational ratio, int digits) => Power(ratio).Evaluate(digits);

    /// <summary>$20\log_{10} r$ for the ratio $r \ge 0$ of the magnitudes of two field quantities.</summary>
    public static Level Field(Rational ratio) => ratio.IsNegative
        ? throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "Pass the magnitude of the ratio.")
        : Level.Of(0, 20, ratio);

    /// <summary>$20\log_{10} r$ to <paramref name="digits"/> decimals, <c>null</c> for $r = 0$ ($-\infty$).</summary>
    public static Rational? Field(Rational ratio, int digits) => Field(ratio).Evaluate(digits);

    /// <summary>The power ratio $10^{L/10}$.</summary>
    public static Expression PowerRatio(Rational decibels) => TenTo(Check(decibels) / 10);

    /// <summary>The power ratio $10^{L/10}$ with an absolute error below $10^{-d}$ (exact if $L/10$ is an integer).</summary>
    public static Rational PowerRatio(Rational decibels, int digits)
    {
        Precise.CheckDigits(digits);
        return TenTo(Check(decibels) / 10, digits);
    }

    /// <summary>The field ratio $10^{L/20}$.</summary>
    public static Expression FieldRatio(Rational decibels) => TenTo(Check(decibels) / 20);

    /// <summary>The field ratio $10^{L/20}$ with an absolute error below $10^{-d}$ (exact if $L/20$ is an integer).</summary>
    public static Rational FieldRatio(Rational decibels, int digits)
    {
        Precise.CheckDigits(digits);
        return TenTo(Check(decibels) / 20, digits);
    }

    /// <summary>A level in decibels in nepers: $L_{Np} = L_{dB}\,\ln 10 / 20$ (1 Np is a field ratio $e$).</summary>
    public static Expression NepersFromDecibels(Rational decibels) =>
        Expression.Constant(decibels / 20) * Expression.Log(Expression.Constant(new Rational(10)));

    /// <summary>A level in decibels in nepers to <paramref name="digits"/> decimals.</summary>
    public static Rational NepersFromDecibels(Rational decibels, int digits)
    {
        Precise.CheckDigits(digits);
        var factor = decibels / 20;
        return RationalMath.Round(factor * RationalMath.Ln(10, digits + Precise.Magnitude(factor) + 4), digits);
    }

    /// <summary>A level in nepers in decibels: $L_{dB} = 20\,L_{Np}/\ln 10$.</summary>
    public static Expression DecibelsFromNepers(Rational nepers) =>
        Expression.Constant(20 * nepers) / Expression.Log(Expression.Constant(new Rational(10)));

    /// <summary>A level in nepers in decibels to <paramref name="digits"/> decimals.</summary>
    public static Rational DecibelsFromNepers(Rational nepers, int digits)
    {
        Precise.CheckDigits(digits);
        return RationalMath.Round(20 * nepers / RationalMath.Ln(10, digits + Precise.Magnitude(20 * nepers) + 4), digits);
    }

    /// <summary>The level of an RMS voltage in dBu (reference $\sqrt{0.6}$ V).</summary>
    public static Level Dbu(Rational rmsVolts) => Power(rmsVolts * rmsVolts / Reference600);

    /// <summary>The level of an RMS voltage in dBV (reference 1 V).</summary>
    public static Level Dbv(Rational rmsVolts) => Power(rmsVolts * rmsVolts);

    /// <summary>The level of a power in dBm (reference 1 mW).</summary>
    public static Level Dbm(Rational watts) => Power(watts / Milliwatt);

    /// <summary>The level in dBm of an RMS voltage across a resistive load of <paramref name="loadOhms"/> ohms.</summary>
    public static Level Dbm(Rational rmsVolts, Rational loadOhms) => Dbm(rmsVolts * rmsVolts / Load(loadOhms));

    /// <summary>The sound pressure level of an RMS pressure in pascals, dB SPL (reference $20\,\mu$Pa).</summary>
    public static Level SoundPressureLevel(Rational rmsPascals) => Power(rmsPascals * rmsPascals / PressureSquared);

    /// <summary>The RMS voltage $\sqrt{3/5}\cdot10^{L/20}$ of a level in dBu.</summary>
    public static Expression VoltsFromDbu(Rational dbu) => Expression.Sqrt(Expression.Constant(Reference600)) * FieldRatio(dbu);

    /// <summary>The RMS voltage of a level in dBu to <paramref name="digits"/> decimals.</summary>
    public static Rational VoltsFromDbu(Rational dbu, int digits)
    {
        Precise.CheckDigits(digits);
        int work = digits + Math.Max(0, (int)Rational.Ceiling(Check(dbu) / 20).Numerator) + 4;
        return RationalMath.Round(RationalMath.Sqrt(Reference600, work) * TenTo(dbu / 20, work), digits);
    }

    /// <summary>The same voltage in dBV: $L_{dBV} = L_{dBu} + 10\log_{10}(3/5)$.</summary>
    public static Level DbuToDbv(Rational dbu) => Level.Of(dbu, 10, Reference600);

    /// <summary>The same voltage in dBu: $L_{dBu} = L_{dBV} + 10\log_{10}(5/3)$.</summary>
    public static Level DbvToDbu(Rational dbv) => Level.Of(dbv, 10, 1 / Reference600);

    /// <summary>The power in dBm of a voltage given in dBu across <paramref name="loadOhms"/> ohms ($600\,\Omega$ gives the same number).</summary>
    public static Level DbuToDbm(Rational dbu, Rational loadOhms) => Level.Of(dbu, 10, Reference600 / (Load(loadOhms) * Milliwatt));

    /// <summary>The analog level of a digital level for the alignment given by the caller.</summary>
    public static Rational DbfsToDbu(Rational dbfs, LevelAlignment alignment)
    {
        ArgumentNullException.ThrowIfNull(alignment);
        return dbfs - alignment.Dbfs + alignment.Dbu;
    }

    /// <summary>The digital level of an analog level for the alignment given by the caller.</summary>
    public static Rational DbuToDbfs(Rational dbu, LevelAlignment alignment)
    {
        ArgumentNullException.ThrowIfNull(alignment);
        return dbu - alignment.Dbu + alignment.Dbfs;
    }

    /// <summary>The RMS level in dBFS of a signal with the given mean square (full scale 1).</summary>
    public static Level Dbfs(Rational meanSquare, DbfsConvention convention) => Power(convention switch
    {
        DbfsConvention.SineIsZero => 2 * meanSquare,
        DbfsConvention.SquareIsZero => meanSquare,
        _ => throw new ArgumentOutOfRangeException(nameof(convention)),
    });

    /// <summary>The peak level $20\log_{10}\lvert x\rvert_{\max}$ in dBFS (independent of the RMS convention).</summary>
    public static Level PeakDbfs(Rational peak) => Field(Rational.Abs(peak));

    /// <summary>
    /// The level of the sum of uncorrelated sources (their powers add): $10\log_{10}\sum_i 10^{L_i/10}$; $-\infty$ without sources.
    /// </summary>
    public static Level SumUncorrelated(params ReadOnlySpan<Rational> levels) => Combine(levels, 10, 10, null);

    /// <summary>The level of the sum of uncorrelated sources to <paramref name="digits"/> decimals, <c>null</c> without sources.</summary>
    public static Rational? SumUncorrelated(ReadOnlySpan<Rational> levels, int digits) => SumUncorrelated(levels).Evaluate(digits);

    /// <summary>
    /// The level of the sum of coherent sources in phase (their field quantities add): $20\log_{10}\sum_i 10^{L_i/20}$; $-\infty$ without sources.
    /// </summary>
    public static Level SumCoherent(params ReadOnlySpan<Rational> levels) => Combine(levels, 20, 20, null);

    /// <summary>The level of the sum of coherent sources to <paramref name="digits"/> decimals, <c>null</c> without sources.</summary>
    public static Rational? SumCoherent(ReadOnlySpan<Rational> levels, int digits) => SumCoherent(levels).Evaluate(digits);

    /// <summary>
    /// The equivalent continuous level of levels that last for given durations,
    /// $L_{eq} = 10\log_{10}\big(\sum_i t_i\,10^{L_i/10} / \sum_i t_i\big)$. A silent stretch is a duration with no level,
    /// added by <paramref name="silence"/>.
    /// </summary>
    /// <exception cref="ArgumentException">A negative duration or a total duration of 0.</exception>
    public static Level Equivalent(ReadOnlySpan<(Rational Level, Rational Duration)> segments, Rational silence = default)
    {
        var total = silence;
        if (silence.IsNegative)
        {
            throw new ArgumentException("Durations must not be negative.", nameof(silence));
        }

        foreach (var (_, t) in segments)
        {
            total += t.IsNegative ? throw new ArgumentException("Durations must not be negative.", nameof(segments)) : t;
        }

        if (total.IsZero)
        {
            throw new ArgumentException("The total duration must be positive.", nameof(segments));
        }

        var levels = new List<Rational>(segments.Length);
        var weights = new List<Rational>(segments.Length);
        foreach (var (level, t) in segments)
        {
            if (!t.IsZero)
            {
                levels.Add(level);
                weights.Add(t / total);
            }
        }

        return Combine(levels.ToArray(), 10, 10, weights);
    }

    /// <summary>
    /// The level at the distance <paramref name="to"/> of a source that has the level <paramref name="level"/> at the distance
    /// <paramref name="from"/>, in a free field: $L - 20\log_{10}(r_2/r_1)$ for a point source, $L - 10\log_{10}(r_2/r_1)$ for a line source.
    /// </summary>
    public static Level AtDistance(Rational level, Rational from, Rational to, SourceShape shape = SourceShape.Point)
    {
        if (!from.IsPositive || !to.IsPositive)
        {
            throw new ArgumentOutOfRangeException(from.IsPositive ? nameof(to) : nameof(from), "Distances must be positive.");
        }

        return Level.Of(level, shape switch
        {
            SourceShape.Point => 20,
            SourceShape.Line => 10,
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        }, from / to);
    }

    private static Level Combine(ReadOnlySpan<Rational> levels, Rational factor, Rational divisor, List<Rational>? weights)
    {
        if (levels.Length == 0)
        {
            return Level.NegativeInfinity;
        }

        var max = Check(levels[0]);
        foreach (var level in levels)
        {
            if (Check(level) > max)
            {
                max = level;
            }
        }

        var terms = new (Rational, Rational)[levels.Length];
        for (int i = 0; i < levels.Length; i++)
        {
            terms[i] = (weights?[i] ?? Rational.One, (levels[i] - max) / divisor);
        }

        return Level.Sum(max, factor, terms);
    }

    private static Rational Load(Rational ohms) =>
        ohms.IsPositive ? ohms : throw new ArgumentOutOfRangeException(nameof(ohms), ohms, "The load must be positive.");

    private static Rational Check(Rational decibels) => Rational.Abs(decibels) <= MaxDecibels
        ? decibels
        : throw new ArgumentOutOfRangeException(nameof(decibels), decibels, $"Levels are limited to ±{MaxDecibels} dB.");

    private static Expression TenTo(Rational exponent) => exponent.IsInteger
        ? Expression.Constant(Rational.Pow(10, (int)exponent.Numerator))
        : Expression.Pow(Expression.Constant(new Rational(10)), Expression.Constant(exponent));

    private static Rational TenTo(Rational exponent, int digits)
    {
        return exponent.IsInteger ? Rational.Pow(10, (int)exponent.Numerator)
            : Precise.Exp10(exponent, digits + Math.Max(0, (int)Rational.Ceiling(exponent).Numerator) + 2);
    }
}
