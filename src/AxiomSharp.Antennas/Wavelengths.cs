namespace AxiomSharp.Antennas;

// lengths with units become numbers of wavelengths here
internal static class Wavelengths
{
    public static Expression Angle(Si<AngleKind> angle, string name) => angle.ValueOrNull ?? throw new ArgumentNullException(name);

    // the wavelength in metres
    public static Expression Of(Si<LengthKind> wavelength) =>
        Positive(wavelength.ValueOrNull ?? throw new ArgumentNullException(nameof(wavelength)), nameof(wavelength));

    public static bool IsFrequency(Quantity wave, string name)
    {
        ArgumentNullException.ThrowIfNull(wave, name);
        var dimensions = wave.Unit.Dimensions;
        return dimensions == Dimensions.FrequencyDimension ? true
            : dimensions == Dimensions.LengthDimension ? false
            : throw new ArgumentException($"{wave} is neither a wavelength nor a frequency.", name);
    }

    // c/f in vacuum
    public static Expression OfFrequency(Si<FrequencyKind> frequency)
    {
        var f = Positive(frequency.ValueOrNull ?? throw new ArgumentNullException(nameof(frequency)), nameof(frequency));
        return (Expression.Constant(new Rational(RadioLink.SpeedOfLight)) / f).Tidy();
    }

    public static Expression Count(PhysicalLength length, Expression wavelength, bool positive, string name)
    {
        var metres = positive ? Positive(length.Metres, name) : length.Metres;
        return (metres / wavelength).Tidy();
    }

    public static Rational Number(PhysicalLength length, Expression wavelength, bool positive, string name)
    {
        var count = Count(length, wavelength, positive, name);
        return count is ConstantExpression { Value: var v }
            ? v
            : throw new ArgumentException($"A number of wavelengths is needed, not {count}.", name);
    }

    private static Expression Positive(Expression value, string name) =>
        value.Tidy() is ConstantExpression { Value: var v } && v <= Rational.Zero
            ? throw new ArgumentOutOfRangeException(name, v, "A positive value is needed.")
            : value;
}
