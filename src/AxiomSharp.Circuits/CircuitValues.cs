using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Circuits;

// where the numbers of a time come from: needed by the HDL export, where a plain number counts in HdlOptions.Unit
[Flags]
internal enum TimeSource
{
    None = 0,
    Plain = 1,
    Quantity = 2,
}

/// <summary>
/// A time: a quantity such as <c>4.Nanoseconds()</c>, or a plain number or expression, which means seconds. A double quantity is
/// read with 15 significant digits; <see cref="Rational"/> and decimal quantities are exact.
/// </summary>
public readonly struct TimeValue
{
    private readonly Expression? _seconds;

    private TimeValue(Expression seconds, TimeSource source) => (_seconds, Source) = (seconds, source);

    /// <summary>The time in seconds.</summary>
    /// <exception cref="InvalidOperationException">The value was never set.</exception>
    public Expression Seconds => _seconds ?? throw new InvalidOperationException("No time was given (default(TimeValue)).");

    internal TimeSource Source { get; }

    internal static TimeSource SourceOfPlain(Expression value) =>
        value is ConstantExpression { Value: var v } && v.IsZero ? TimeSource.None : TimeSource.Plain;

    private static TimeValue Quantity(Rational seconds) =>
        new(Expression.Constant(seconds), seconds.IsZero ? TimeSource.None : TimeSource.Quantity);

    /// <summary>A plain time in seconds.</summary>
    public static implicit operator TimeValue(Expression seconds)
    {
        ArgumentNullException.ThrowIfNull(seconds);
        return new(seconds, SourceOfPlain(seconds));
    }

    /// <summary>A plain time in seconds.</summary>
    public static implicit operator TimeValue(int seconds) => (Expression)Expression.Constant(new Rational(seconds));

    /// <summary>A plain time in seconds.</summary>
    public static implicit operator TimeValue(Rational seconds) => (Expression)Expression.Constant(seconds);

    /// <summary>A plain time in seconds.</summary>
    public static implicit operator TimeValue(long seconds) => (Expression)Expression.Constant(new Rational(seconds));

    /// <summary>A plain time in seconds.</summary>
    public static implicit operator TimeValue(decimal seconds) => (Expression)Expression.Constant(Rational.FromDecimal(seconds));

    /// <summary>A plain time in seconds.</summary>
    public static implicit operator TimeValue(double seconds) => (Expression)Expression.Constant(Rational.FromDouble(seconds));

    /// <summary>A duration.</summary>
    public static implicit operator TimeValue(Duration<double> time) => Quantity(SiReading.Binary(time.AsBaseUnit()));

    /// <summary>A duration.</summary>
    public static implicit operator TimeValue(Duration<Rational> time) => Quantity(time.AsBaseUnit());

    /// <summary>A duration.</summary>
    public static implicit operator TimeValue(Duration<decimal> time) => Quantity(Rational.FromDecimal(time.AsBaseUnit()));
}
