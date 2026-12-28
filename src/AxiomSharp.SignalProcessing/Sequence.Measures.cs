using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

// mean, mean square, RMS, peak and crest factor
public sealed partial class Sequence
{
    /// <summary>The arithmetic mean $\frac1N\sum_n x[n]$.</summary>
    /// <exception cref="InvalidOperationException">The sequence is empty.</exception>
    public Rational Mean
    {
        get
        {
            RequireSamples();
            var sum = Rational.Zero;
            foreach (var v in _values)
            {
                sum += v;
            }

            return sum / _values.Length;
        }
    }

    /// <summary>The mean square $\frac1N\sum_n x[n]^2$.</summary>
    /// <exception cref="InvalidOperationException">The sequence is empty.</exception>
    public Rational MeanSquare
    {
        get
        {
            RequireSamples();
            return Energy / _values.Length;
        }
    }

    /// <summary>The peak $\max_n\lvert x[n]\rvert$.</summary>
    /// <exception cref="InvalidOperationException">The sequence is empty.</exception>
    public Rational Peak
    {
        get
        {
            RequireSamples();
            return Precise.Peak(this);
        }
    }

    /// <summary>The root mean square $\sqrt{\frac1N\sum_n x[n]^2}$ as an exact expression.</summary>
    public Expression Rms() => Expression.Sqrt(Expression.Constant(MeanSquare)).Simplify();

    /// <summary>The root mean square to <paramref name="digits"/> decimals.</summary>
    public Rational Rms(int digits)
    {
        Precise.CheckDigits(digits);
        return RationalMath.Sqrt(MeanSquare, digits);
    }

    /// <summary>The crest factor peak / RMS as an exact expression $\sqrt{x_{peak}^2/\overline{x^2}}$, <c>null</c> for silence.</summary>
    public Expression? CrestFactor()
    {
        var square = MeanSquare;
        return square.IsZero ? null : Expression.Sqrt(Expression.Constant(Peak * Peak / square)).Simplify();
    }

    /// <summary>The crest factor to <paramref name="digits"/> decimals, <c>null</c> for silence.</summary>
    public Rational? CrestFactor(int digits)
    {
        Precise.CheckDigits(digits);
        var square = MeanSquare;
        return square.IsZero ? null : RationalMath.Sqrt(Peak * Peak / square, digits);
    }

    private void RequireSamples()
    {
        if (_values.Length == 0)
        {
            throw new InvalidOperationException("An empty sequence has no mean or peak.");
        }
    }
}
