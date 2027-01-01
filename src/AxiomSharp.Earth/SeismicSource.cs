using AxiomSharp.Units.Core;

namespace AxiomSharp.Earth;

/// <summary>The kind of <see cref="Si{TKind}"/> for a seismic moment, in N·m.</summary>
public sealed class SeismicMoment : ISiKind
{
    private SeismicMoment() { }
    static Dimensions ISiKind.Dimensions => Dimensions.EnergyDimension;
    static string ISiKind.Name => "seismic moment";
    static string ISiKind.Symbol => "N*m";
}

/// <summary>
/// The size of a quake: the seismic moment and the moment magnitude of the IASPEI standard,
/// $M_w = \frac23(\log_{10} M_0 - 9.1)$ with $M_0$ in N·m (after Kanamori 1977 and Hanks and Kanamori 1979).
/// </summary>
public static class SeismicSource
{
    private static Expression Offset => EarthMath.Constant(new Rational(91, 10));

    /// <summary>$M_0 = \mu A D$ from rigidity, area of the fault and mean slip.</summary>
    public static SiResult<SeismicMoment> Moment(Si<Pressure> rigidity, Si<Area> area, Si<Length> slip) =>
        new((Inputs.Positive(rigidity.Value, "rigidity") * Inputs.Positive(area.Value, "area")
            * Inputs.Positive(slip.Value, "slip")).Simplify());

    /// <summary>$M_w$ of a moment; exact for a power of ten, else with the logarithm.</summary>
    public static Expression Magnitude(Si<SeismicMoment> moment)
    {
        var m0 = Inputs.Positive(moment.Value, "seismic moment");
        var log = Log10(m0) ?? (Fn.Ln(m0) / Fn.Ln(EarthMath.Constant(new Rational(10)))).Simplify();
        return (EarthMath.Constant(new Rational(2, 3)) * (log - Offset)).Simplify();
    }

    /// <summary>$M_0 = 10^{1.5 M_w + 9.1}$.</summary>
    public static SiResult<SeismicMoment> MomentOf(Expression magnitude)
    {
        ArgumentNullException.ThrowIfNull(magnitude);
        return new(PowerOfTen(EarthMath.Constant(new Rational(3, 2)) * magnitude + Offset));
    }

    /// <summary>
    /// How many times the moment, and with a constant stress drop the radiated energy, of the first quake exceeds that of the
    /// second: $10^{1.5(M_1 - M_2)}$.
    /// </summary>
    public static Expression EnergyRatio(Expression first, Expression second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return PowerOfTen(EarthMath.Constant(new Rational(3, 2)) * (first - second));
    }

    private static Expression PowerOfTen(Expression exponent) =>
        Expression.Pow(EarthMath.Constant(new Rational(10)), exponent.Simplify()).Simplify();

    // n for 10^n, else null
    private static Expression? Log10(Expression value)
    {
        if (value is not ConstantExpression { IsApproximate: false, Value: var x } || !x.Denominator.IsOne)
        {
            return null;
        }

        var number = x.Numerator;
        int n = 0;
        while (number > 1 && (number % 10).IsZero)
        {
            number /= 10;
            n++;
        }

        return number.IsOne ? EarthMath.Constant(new Rational(n)) : null;
    }
}
