using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The time weightings of a sound level meter (IEC 61672-1).</summary>
public enum TimeWeighting
{
    /// <summary>Time constant 125 ms.</summary>
    Fast,

    /// <summary>Time constant 1 s.</summary>
    Slow,
}

/// <summary>
/// Exponential time weighting: the first-order average $y_n = \alpha\,y_{n-1} + (1-\alpha)\,x_n^2$ of the squared signal with
/// $\alpha = e^{-1/(f_s\tau)}$ and $\tau$ = 125 ms (Fast) or 1 s (Slow).
/// </summary>
public static class ExponentialAveraging
{
    /// <summary>The time constant in seconds, 1/8 or 1.</summary>
    public static Rational TimeConstant(TimeWeighting weighting) => weighting switch
    {
        TimeWeighting.Fast => new Rational(1, 8),
        TimeWeighting.Slow => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(weighting)),
    };

    /// <summary>The pole $\alpha = e^{-1/(f_s\tau)}$.</summary>
    public static Expression Pole(TimeWeighting weighting, Rational sampleRate) =>
        Expression.Exp(Expression.Constant(Exponent(weighting, sampleRate)));

    /// <summary>
    /// The averaging filter to be applied to the <em>squared</em> signal, with $\alpha$ rounded to <paramref name="digits"/> decimals
    /// (its DC gain is exactly 1).
    /// </summary>
    public static DigitalFilter Filter(TimeWeighting weighting, Rational sampleRate, int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        var alpha = RationalMath.Exp(Exponent(weighting, sampleRate), digits);
        return DigitalFilter.Of([1 - alpha], [1, -alpha]);
    }

    /// <summary>The time-weighted mean square of measured samples after each sample, starting from silence.</summary>
    public static double[] MeanSquares(ReadOnlySpan<double> x, TimeWeighting weighting, double sampleRate)
    {
        if (!(sampleRate > 0 && double.IsFinite(sampleRate)))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive and finite.");
        }

        double alpha = Math.Exp(-1 / (sampleRate * TimeConstant(weighting).ToDouble()));
        var y = new double[x.Length];
        double state = 0;
        for (int n = 0; n < x.Length; n++)
        {
            state = alpha * state + (1 - alpha) * x[n] * x[n];
            y[n] = state;
        }

        return y;
    }

    private static Rational Exponent(TimeWeighting weighting, Rational sampleRate) => sampleRate.IsPositive
        ? -1 / (sampleRate * TimeConstant(weighting))
        : throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive.");
}
