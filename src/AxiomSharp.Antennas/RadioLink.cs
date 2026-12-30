using AxiomSharp.Units.Core;

namespace AxiomSharp.Antennas;

/// <summary>
/// A free-space radio link in the far field. With the wavelength $\lambda = c/f$ and the distance $r$ the ratio of received
/// to transmitted power is
/// $$\frac{P_r}{P_t} = G_t\, G_r \left(\frac{\lambda}{4\pi r}\right)^2 q,$$
/// where $G$ are gains as plain ratios and $0 \le q \le 1$ collects mismatch and polarisation factors.
/// </summary>
public sealed record RadioLink
{
    /// <summary>The speed of light in m/s.</summary>
    public const int SpeedOfLight = 299_792_458;

    private readonly Expression _transmit = One;
    private readonly Expression _receive = One;
    private readonly Expression _factor = One;

    /// <summary>A link with isotropic antennas, matched and aligned.</summary>
    /// <param name="frequency">The frequency.</param>
    /// <param name="distance">The distance between the antennas.</param>
    public RadioLink(Quantity frequency, Quantity distance)
    {
        Wavelength = WavelengthOf(frequency);
        Distance = Positive(distance, PhysicalUnit.Meter, nameof(distance));
        Frequency = frequency;
    }

    private static Expression One => Expression.Constant(Rational.One);

    /// <summary>The frequency.</summary>
    public Quantity Frequency { get; }

    /// <summary>The distance.</summary>
    public Quantity Distance { get; }

    /// <summary>$\lambda = c/f$, exact.</summary>
    public Quantity Wavelength { get; }

    /// <summary>Gain of the transmitting antenna as a ratio.</summary>
    public Expression TransmitGain { get => _transmit; init => _transmit = Ratio(value, nameof(TransmitGain)); }

    /// <summary>Gain of the receiving antenna as a ratio.</summary>
    public Expression ReceiveGain { get => _receive; init => _receive = Ratio(value, nameof(ReceiveGain)); }

    /// <summary>The product $q$ of mismatch, polarisation and loss factors.</summary>
    public Expression Factor { get => _factor; init => _factor = Ratio(value, nameof(Factor)); }

    private static Expression Ratio(Expression value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        var tidy = value.Tidy();
        return tidy is ConstantExpression { Value.IsNegative: true }
            ? throw new ArgumentOutOfRangeException(name, "A power ratio is not negative.")
            : tidy;
    }

    private static Quantity Positive(Quantity q, PhysicalUnit unit, string name)
    {
        ArgumentNullException.ThrowIfNull(q, name);
        var value = q.In(unit);   // throws for another dimension
        return value.IsZero || value.IsNegative
            ? throw new ArgumentOutOfRangeException(name, "A positive value is needed.")
            : q;
    }

    /// <summary>The wavelength $c/f$ of a frequency.</summary>
    public static Quantity WavelengthOf(Quantity frequency) =>
        new(SpeedOfLight / Positive(frequency, PhysicalUnit.Hertz, nameof(frequency)).In(PhysicalUnit.Hertz), PhysicalUnit.Meter);

    /// <summary>$A_e = \lambda^2 G/(4\pi)$ in square metres.</summary>
    public static Expression EffectiveArea(Expression gain, Quantity frequency)
    {
        var lambda = Expression.Constant(WavelengthOf(frequency).In(PhysicalUnit.Meter));
        return (Ratio(gain, nameof(gain)) * lambda * lambda / (4 * Fn.Pi)).Tidy();
    }

    /// <summary>$(\lambda/(4\pi r))^2$, the ratio between isotropic antennas.</summary>
    public Expression PathRatio()
    {
        var x = Expression.Constant(Wavelength.In(PhysicalUnit.Meter) / Distance.In(PhysicalUnit.Meter) / 4) / Fn.Pi;
        return (x * x).Tidy();
    }

    /// <summary>$P_r/P_t$.</summary>
    public Expression PowerRatio() => (TransmitGain * ReceiveGain * Factor * PathRatio()).Tidy();

    /// <summary>The received power in watts to <paramref name="digits"/> decimals.</summary>
    public Quantity ReceivedPower(Quantity transmitted, int digits = 24)
    {
        CheckDigits(digits);
        var sent = Positive(transmitted, PhysicalUnit.Watt, nameof(transmitted)).In(PhysicalUnit.Watt);
        var value = (Expression.Constant(sent) * PowerRatio()).Evaluate(EvaluationContext.Empty.WithDigits(digits + 30));
        return new(RationalMath.Round(value, digits), PhysicalUnit.Watt);
    }

    /// <summary>A power ratio in decibels, $10\lg x$, for display.</summary>
    public static Rational Decibels(Expression ratio, int digits = 2)
    {
        ArgumentNullException.ThrowIfNull(ratio);
        CheckDigits(digits);
        int w = digits + 40;
        var x = ratio.Evaluate(EvaluationContext.Empty.WithDigits(w));
        return x.IsZero || x.IsNegative
            ? throw new ArgumentOutOfRangeException(nameof(ratio), "The ratio is positive (at the working precision).")
            : RationalMath.Round(10 * RationalMath.Ln(x, w) / RationalMath.Ln(10, w), digits);
    }

    /// <summary>
    /// The polarisation factor $|h \cdot E|^2/(|h|^2 |E|^2)$. $E = (E_x, E_y)$ is the field of the arriving wave; $h$ is the
    /// field which the receiving antenna would radiate towards the source, in the same transverse coordinates. The match is
    /// perfect for $h \propto \bar E$.
    /// </summary>
    public static Expression PolarisationFactor(ComplexExpression ex, ComplexExpression ey, ComplexExpression hx, ComplexExpression hy)
    {
        ArgumentNullException.ThrowIfNull(ex);
        ArgumentNullException.ThrowIfNull(ey);
        ArgumentNullException.ThrowIfNull(hx);
        ArgumentNullException.ThrowIfNull(hy);
        static Expression Square(ComplexExpression z) => (z.Real * z.Real) + (z.Imaginary * z.Imaginary);
        var norm = ((Square(ex) + Square(ey)) * (Square(hx) + Square(hy))).Tidy();
        return norm is ConstantExpression { Value.IsZero: true }
            ? throw new ArgumentException("A polarisation vector is not zero.", nameof(ex))
            : (Square((hx * ex) + (hy * ey)) / norm).Tidy();
    }

    private static void CheckDigits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, Antenna.MaxDigits);
    }
}
