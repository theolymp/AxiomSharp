namespace AxiomSharp.Optics;

/// <summary>
/// Two parallel lossless mirrors of the same reflectance $R$: the transmission is $1/(1 + F\sin^2(\delta/2))$ with
/// $F = 4R/(1-R)^2$ and the round trip phase $\delta = 4\pi nL\cos\theta/\lambda$ (the phases of the mirrors left out).
/// </summary>
/// <remarks>Parameters with a unit take quantities such as <c>500.Nanometers()</c> or <c>30.Degrees()</c>; a plain length is in metres and a plain angle is in radians.</remarks>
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
    public static SiResult<AngleKind> Phase(Expression index, Si<LengthKind> spacing, Si<LengthKind> wavelength, Si<AngleKind>? angle = null) =>
        new((4 * Fn.Pi * OpticalSpacing(index, spacing, angle) / OpticsMath.Positive(wavelength, nameof(wavelength))).Tidy());

    /// <summary>The transmitted fraction at the round trip phase $\delta$.</summary>
    public Expression Transmission(Si<AngleKind> phase)
    {
        var half = (OpticsMath.Given(phase, nameof(phase)) / 2).Tidy();
        var sine = OpticsMath.CosSin(half).Sin;
        return (1 / (1 + (CoefficientOfFinesse * OpticsMath.Square(sine)))).Tidy();
    }

    /// <summary>The reflected fraction, $1 - T$.</summary>
    public Expression Reflection(Si<AngleKind> phase) => (1 - Transmission(phase)).Tidy();

    /// <summary>
    /// The full width at half maximum in phase, $4\arcsin(1/\sqrt F)$. Below $F = 1$ the transmission never falls to one
    /// half.
    /// </summary>
    public SiResult<AngleKind> HalfWidth()
    {
        var f = CoefficientOfFinesse;
        return OpticsMath.Sign((f - 1).Tidy()) is -1 || OpticsMath.IsZero(f)
            ? throw new InvalidOperationException("The transmission never falls to one half: the peaks have no half width.")
            : new((4 * Fn.Asin((1 / Expression.Sqrt(f)).Tidy())).Tidy());
    }

    /// <summary>The resolving power of order $m$, $m$ times the finesse.</summary>
    public Expression ResolvingPower(int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        return (order * Finesse).Tidy();
    }

    /// <summary>The distance of two peaks in frequency, $c/(2nL\cos\theta)$, in hertz.</summary>
    public static Quantity FrequencySpacing(Si<LengthKind> spacing, Rational index)
    {
        if (OpticsMath.Given(spacing, nameof(spacing)).Simplify() is not ConstantExpression { Value: var length })
        {
            throw new ArgumentException($"A quantity needs a rational spacing, not {spacing}.", nameof(spacing));
        }

        if (length <= Rational.Zero || index <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(spacing), "Spacing and index are positive.");
        }

        return new Quantity(SpeedOfLight / (2 * index * length), "Hz");
    }

    /// <summary>The distance of two peaks in wavelength, $\lambda^2/(2nL\cos\theta)$, for $\lambda \ll nL$.</summary>
    public static SiResult<LengthKind> WavelengthSpacing(Si<LengthKind> wavelength, Expression index, Si<LengthKind> spacing, Si<AngleKind>? angle = null) =>
        new((OpticsMath.Square(OpticsMath.Positive(wavelength, nameof(wavelength))) / (2 * OpticalSpacing(index, spacing, angle))).Tidy());

    private static Expression OpticalSpacing(Expression index, Si<LengthKind> spacing, Si<AngleKind>? angle)
    {
        OpticsMath.Positive(index, nameof(index));
        var length = OpticsMath.Positive(spacing, nameof(spacing));
        var cosine = (Expression)1;
        if (angle?.ValueOrNull is { } tilt)
        {
            cosine = OpticsMath.CosSin(OpticsMath.QuarterRange(tilt, nameof(angle), grazing: false)).Cos;
        }

        return (index * length * cosine).Tidy();
    }
}
