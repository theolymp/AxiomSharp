using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>Musical intervals, note frequencies and the perceptual mel and Bark scales.</summary>
public static class PitchScales
{
    private static readonly Rational A4 = 440;

    /// <summary>The interval from $f_1$ to $f_2$ in octaves, $\log_2(f_2/f_1)$ (a rational constant for powers of two).</summary>
    public static Expression Octaves(Rational from, Rational to) => Log2(Ratio(from, to), 1);

    /// <summary>The interval in cents, $1200\log_2(f_2/f_1)$.</summary>
    public static Expression Cents(Rational from, Rational to) => Log2(Ratio(from, to), 1200);

    /// <summary>The interval in cents to <paramref name="digits"/> decimals.</summary>
    public static Rational Cents(Rational from, Rational to, int digits)
    {
        Precise.CheckDigits(digits);
        var ratio = Ratio(from, to);
        return PowerOfTwo(ratio) is { } k ? 1200 * k : RationalMath.Round(1200 * RationalMath.Log(ratio, 2, digits + 8), digits);
    }

    /// <summary>
    /// The frequency of a MIDI note in equal temperament, $f = f_{A4}\cdot2^{(n-69)/12}$ with note 69 = A4, tuned to
    /// <paramref name="tuning"/> (440 Hz by default).
    /// </summary>
    public static Expression MidiFrequency(int note, Rational? tuning = null)
    {
        var (a4, exponent) = Midi(note, tuning);
        return exponent.IsInteger
            ? Expression.Constant(a4 * Rational.Pow(2, (int)exponent.Numerator))
            : a4 * Expression.Pow(Expression.Constant(new Rational(2)), Expression.Constant(exponent));
    }

    /// <summary>
    /// The frequency of a MIDI note for the tuning <paramref name="tuning"/> of A4 in hertz, to <paramref name="digits"/> decimals.
    /// </summary>
    public static Rational MidiFrequency(int note, Rational tuning, int digits)
    {
        Precise.CheckDigits(digits);
        var (a4, exponent) = Midi(note, tuning);
        return exponent.IsInteger
            ? a4 * Rational.Pow(2, (int)exponent.Numerator)
            : RationalMath.Round(a4 * RationalMath.Pow(2, exponent, digits + Precise.Magnitude(a4) + 8), digits);
    }

    /// <summary>The mel value $m = 2595\log_{10}(1+f/700)$ (one of several mel formulas in use) to <paramref name="digits"/> decimals.</summary>
    public static Rational Mel(Rational frequency, int digits)
    {
        Precise.CheckDigits(digits);
        return RationalMath.Round(2595 * RationalMath.Log(1 + NotNegative(frequency) / 700, 10, digits + 8), digits);
    }

    /// <summary>The frequency $700\,(10^{m/2595}-1)$ of a mel value to <paramref name="digits"/> decimals.</summary>
    public static Rational FrequencyFromMel(Rational mel, int digits)
    {
        Precise.CheckDigits(digits);
        var exponent = NotNegative(mel) / 2595;
        return exponent > 100
            ? throw new ArgumentOutOfRangeException(nameof(mel), mel, "The mel value is too large.")
            : RationalMath.Round(700 * (Precise.Exp10(exponent, digits + (int)Rational.Ceiling(exponent).Numerator + 8) - 1), digits);
    }

    /// <summary>
    /// The Bark value by Traunmüller's formula $z = 26.81 f/(1960+f) - 0.53$ (without the end corrections), exact.
    /// </summary>
    public static Rational Bark(Rational frequency)
    {
        var f = NotNegative(frequency);
        return new Rational(2681, 100) * f / (1960 + f) - new Rational(53, 100);
    }

    /// <summary>The frequency $1960\,(z+0.53)/(26.28-z)$ of a Bark value, the inverse of <see cref="Bark"/>.</summary>
    public static Rational FrequencyFromBark(Rational bark)
    {
        var shifted = bark + new Rational(53, 100);
        return !shifted.IsNegative && shifted < new Rational(2681, 100)
            ? 1960 * shifted / (new Rational(2681, 100) - shifted)
            : throw new ArgumentOutOfRangeException(nameof(bark), bark, "Bark values run from -0.53 up to, but not including, 26.28.");
    }

    private static (Rational, Rational) Midi(int note, Rational? tuning)
    {
        var a4 = tuning ?? A4;
        if (!a4.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(tuning), a4, "The tuning must be positive.");
        }

        return note is >= 0 and <= 127
            ? (a4, new Rational(note - 69, 12))
            : throw new ArgumentOutOfRangeException(nameof(note), note, "MIDI notes run from 0 to 127.");
    }

    private static Rational Ratio(Rational from, Rational to) => from.IsPositive && to.IsPositive
        ? to / from
        : throw new ArgumentOutOfRangeException(from.IsPositive ? nameof(to) : nameof(from), "Frequencies must be positive.");

    private static Rational NotNegative(Rational x) =>
        x.IsNegative ? throw new ArgumentOutOfRangeException(nameof(x), x, "The value must not be negative.") : x;

    private static int? PowerOfTwo(Rational r)
    {
        var (n, sign) = r.Numerator == 1 ? (r.Denominator, -1) : r.Denominator == 1 ? (r.Numerator, 1) : (0, 0);
        return sign != 0 && n.IsPowerOfTwo ? sign * (int)System.Numerics.BigInteger.Log2(n) : null;
    }

    private static Expression Log2(Rational ratio, int scale) => PowerOfTwo(ratio) is { } k
        ? Expression.Constant(new Rational(scale * k))
        : scale * Expression.Log(Expression.Constant(ratio)) / Expression.Log(Expression.Constant(new Rational(2)));
}
