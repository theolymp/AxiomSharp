namespace AxiomSharp.Optics;

/// <summary>
/// Two parallel lossless mirrors of the same reflectance $R$: the transmission is $1/(1 + F\sin^2(\delta/2))$ with
/// $F = 4R/(1-R)^2$ and the round trip phase $\delta = 4\pi nL\cos\theta/\lambda$ (the phases of the mirrors left out).
/// </summary>
public sealed record FabryPerot
{
    private static readonly Rational SpeedOfLight = 299_792_458;

    /// <summary>Mirrors of the reflectance $0 \le R &lt; 1$.</summary>
    public FabryPerot(Expression reflectance)
    {
        OpticsMath.NotNegative(reflectance, nameof(reflectance));
        if (OpticsMath.Sign((reflectance - 1).Tidy()) is 0 or 1)
        {
            throw new ArgumentOutOfRangeException(nameof(reflectance), "The reflectance lies below one.");
        }

        Reflectance = reflectance;
    }

    /// <summary>$R$.</summary>
    public Expression Reflectance { get; }

    /// <summary>$F = 4R/(1-R)^2$.</summary>
    public Expression CoefficientOfFinesse => (4 * Reflectance / OpticsMath.Square(1 - Reflectance)).Tidy();

    /// <summary>The finesse $\pi\sqrt R/(1-R)$: spacing of the peaks over their width, for narrow peaks.</summary>
    public Expression Finesse => (Fn.Pi * Expression.Sqrt(Reflectance) / (1 - Reflectance)).Tidy();

    /// <summary>The round trip phase $4\pi nL\cos\theta/\lambda$; the angle is the one between the mirrors.</summary>
    public static Expression Phase(Expression index, Expression spacing, Expression wavelength, Expression? angle = null) =>
        (4 * Fn.Pi * OpticalSpacing(index, spacing, angle) / OpticsMath.Positive(wavelength, nameof(wavelength))).Tidy();

    /// <summary>The transmitted fraction at the round trip phase $\delta$.</summary>
    public Expression Transmission(Expression phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        var half = (phase / 2).Tidy();
        var sine = OpticsMath.CosSin(half).Sin;
        return (1 / (1 + (CoefficientOfFinesse * OpticsMath.Square(sine)))).Tidy();
    }

    /// <summary>The reflected fraction, $1 - T$.</summary>
    public Expression Reflection(Expression phase) => (1 - Transmission(phase)).Tidy();

    /// <summary>
    /// The full width at half maximum in phase, $4\arcsin(1/\sqrt F)$. Below $F = 1$ the transmission never falls to one
    /// half.
    /// </summary>
    public Expression HalfWidth()
    {
        var f = CoefficientOfFinesse;
        return OpticsMath.Sign((f - 1).Tidy()) is -1 || OpticsMath.IsZero(f)
            ? throw new InvalidOperationException("The transmission never falls to one half: the peaks have no half width.")
            : (4 * Fn.Asin((1 / Expression.Sqrt(f)).Tidy())).Tidy();
    }

    /// <summary>The resolving power of order $m$, $m$ times the finesse.</summary>
    public Expression ResolvingPower(int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        return (order * Finesse).Tidy();
    }

    /// <summary>The distance of two peaks in frequency, $c/(2nL\cos\theta)$, in hertz.</summary>
    public static Quantity FrequencySpacing(Quantity spacing, Rational index)
    {
        ArgumentNullException.ThrowIfNull(spacing);
        var length = spacing.In(PhysicalUnit.Meter);
        if (length <= Rational.Zero || index <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(spacing), "Spacing and index are positive.");
        }

        return new Quantity(SpeedOfLight / (2 * index * length), "Hz");
    }

    /// <summary>The distance of two peaks in wavelength, $\lambda^2/(2nL\cos\theta)$, for $\lambda \ll nL$.</summary>
    public static Expression WavelengthSpacing(Expression wavelength, Expression index, Expression spacing, Expression? angle = null) =>
        (OpticsMath.Square(OpticsMath.Positive(wavelength, nameof(wavelength))) / (2 * OpticalSpacing(index, spacing, angle))).Tidy();

    private static Expression OpticalSpacing(Expression index, Expression spacing, Expression? angle)
    {
        OpticsMath.Positive(index, nameof(index));
        OpticsMath.Positive(spacing, nameof(spacing));
        var cosine = (Expression)1;
        if (angle is not null)
        {
            cosine = OpticsMath.CosSin(OpticsMath.QuarterRange(angle, nameof(angle), grazing: false)).Cos;
        }

        return (index * spacing * cosine).Tidy();
    }
}
