namespace AxiomSharp.Antennas;

/// <summary>The kinds of <see cref="Antenna"/>.</summary>
public enum AntennaKind
{
    /// <summary>A short element with a uniform current.</summary>
    Hertzian,

    /// <summary>A short centre-fed dipole with a triangular current.</summary>
    ShortDipole,

    /// <summary>A thin centre-fed dipole with a sinusoidal current.</summary>
    Dipole,

    /// <summary>A small loop with a uniform current.</summary>
    SmallLoop,

    /// <summary>A thin wire over a perfectly conducting ground, fed at the foot.</summary>
    Monopole,
}

/// <summary>
/// An antenna element in free space (or over perfect ground), lengths in wavelengths. The element lies on the $z$ axis
/// (the loop: with its axis along $z$), $\theta$ is the angle from that axis, and every pattern here is independent of
/// the azimuth.
/// </summary>
/// <remarks>
/// <para>
/// The dipole model takes the current $I(z) = I_m \sin k(l/2 - |z|)$, $k = 2\pi/\lambda$, on a filament. With
/// $\ell = l/\lambda$ and $a = k l = 2\pi\ell$ the far field has the shape
/// $F(\theta) = (\cos(\pi\ell\cos\theta) - \cos \pi\ell)/\sin\theta$ and the radiated power is
/// $P = |I_m|^2 \eta Q/(4\pi)$ with $Q = \int_0^\pi F^2 \sin\theta\,d\theta$,
/// $$Q = \operatorname{Cin} a + \tfrac12 \sin a\,(\operatorname{Si} 2a - 2 \operatorname{Si} a)
///   + \tfrac12 \cos a\,(2 \operatorname{Cin} a - \operatorname{Cin} 2a),$$
/// where $\operatorname{Cin} x = \int_0^x (1-\cos t)/t\,dt$. So the radiation resistance referred to the current maximum is
/// $R_m = \eta Q/(2\pi)$ and the directivity $D = 2 F_{max}^2/Q$.
/// </para>
/// <para>
/// The impedance of free space $\eta$ is a measured quantity; the default is $376.730313412\,\Omega$
/// (<see cref="VacuumImpedance"/>), so a value in ohms is never more accurate than that constant.
/// </para>
/// </remarks>
public sealed partial record Antenna
{
    /// <summary>The largest number of decimals of the <c>digits</c> overloads.</summary>
    public const int MaxDigits = 500;

    private Antenna(AntennaKind kind, Expression size)
    {
        ArgumentNullException.ThrowIfNull(size);
        _impedance = VacuumImpedance;
        if (size is ConstantExpression { Value: var v } && v <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(size), v, "A size is positive.");
        }

        Kind = kind;
        Size = size;
    }

    private Antenna(AntennaKind kind, PhysicalLength length, (Expression Metres, bool Vacuum) wave)
        : this(kind, Wavelengths.Count(length, wave.Metres, positive: true, nameof(length)))
    {
        _fromFrequency = wave.Vacuum;
        _wavelength = wave.Metres;
    }

    private readonly Expression _impedance;
    private readonly bool _fromFrequency;
    private readonly Expression? _wavelength;

    /// <summary>The measured impedance of free space, $376.730313412\,\Omega$.</summary>
    public static SiResult<ResistanceKind> VacuumImpedance { get; } = new(Expression.Constant(new Rational(376_730_313_412, 1_000_000_000)));

    /// <summary>The kind of element.</summary>
    public AntennaKind Kind { get; }

    /// <summary>Length (dipole), height (monopole) or circumference (loop) in wavelengths.</summary>
    public Expression Size { get; }

    /// <summary>The wave impedance $\eta$ of the medium in ohms.</summary>
    public SiResult<ResistanceKind> Impedance => new(_impedance);

    /// <summary>
    /// The same element in a medium with the wave impedance <paramref name="impedance"/> in ohms (size stays in wavelengths there).
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The element was built from a length and a frequency, so its size rests on the speed of light in vacuum.
    /// </exception>
    public Antenna InMedium(Si<ResistanceKind> impedance)
    {
        var value = impedance.ValueOrNull ?? throw new ArgumentNullException(nameof(impedance));
        if (_fromFrequency)
        {
            throw new InvalidOperationException(
                "The size of this antenna was computed from a frequency with the speed of light in vacuum; give the wavelength in the medium instead.");
        }

        if (value is ConstantExpression { Value: var v } && v <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(impedance), v, "An impedance is positive.");
        }

        return new Antenna(this, value);
    }

    private Antenna(Antenna other, Expression impedance)
    {
        (Kind, Size, _impedance, _fromFrequency, _wavelength) = (other.Kind, other.Size, impedance, other._fromFrequency, other._wavelength);
    }

    /// <summary>True for the same kind, size and wave impedance, however the size was given.</summary>
    public bool Equals(Antenna? other) =>
        other is not null && Kind == other.Kind && Size.Equals(other.Size) && _impedance.Equals(other._impedance);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Kind, Size, _impedance);

    /// <summary>A short element with a uniform current. A plain number or expression is the length in wavelengths, not in metres.</summary>
    public static Antenna Hertzian(Expression length) => new(AntennaKind.Hertzian, length);

    /// <summary>A short element with a uniform current. The length is given with its unit, together with the wavelength in the medium (a plain number: metres).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The length or the wavelength is not positive.</exception>
    public static Antenna Hertzian(PhysicalLength length, Si<LengthKind> wavelength) =>
        new(AntennaKind.Hertzian, length, (Wavelengths.Of(wavelength), false));

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static Antenna Hertzian(PhysicalLength length, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? Hertzian(length, (Si<FrequencyKind>)wavelengthOrFrequency)
            : Hertzian(length, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary>
    /// A short element with a uniform current. The length is given with its unit, together with the frequency (a plain number: hertz); the wavelength is
    /// $c/f$ in vacuum.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The length or the frequency is not positive.</exception>
    public static Antenna Hertzian(PhysicalLength length, Si<FrequencyKind> frequency) =>
        new(AntennaKind.Hertzian, length, (Wavelengths.OfFrequency(frequency), true));

    /// <summary>A short centre-fed dipole (triangular current); accurate for lengths far below a wavelength. A plain number or expression is the length in wavelengths, not in metres.</summary>
    public static Antenna ShortDipole(Expression length) => new(AntennaKind.ShortDipole, length);

    /// <summary>A short centre-fed dipole (triangular current); accurate for lengths far below a wavelength. The length is given with its unit, together with the wavelength in the medium (a plain number: metres).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The length or the wavelength is not positive.</exception>
    public static Antenna ShortDipole(PhysicalLength length, Si<LengthKind> wavelength) =>
        new(AntennaKind.ShortDipole, length, (Wavelengths.Of(wavelength), false));

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static Antenna ShortDipole(PhysicalLength length, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? ShortDipole(length, (Si<FrequencyKind>)wavelengthOrFrequency)
            : ShortDipole(length, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary>
    /// A short centre-fed dipole (triangular current); accurate for lengths far below a wavelength. The length is given with its unit, together with the frequency (a plain number: hertz); the wavelength is
    /// $c/f$ in vacuum.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The length or the frequency is not positive.</exception>
    public static Antenna ShortDipole(PhysicalLength length, Si<FrequencyKind> frequency) =>
        new(AntennaKind.ShortDipole, length, (Wavelengths.OfFrequency(frequency), true));

    /// <summary>A thin centre-fed dipole. A plain number or expression is the length in wavelengths, not in metres.</summary>
    public static Antenna Dipole(Expression length) => new(AntennaKind.Dipole, length);

    /// <summary>A thin centre-fed dipole. The length is given with its unit, together with the wavelength in the medium (a plain number: metres).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The length or the wavelength is not positive.</exception>
    public static Antenna Dipole(PhysicalLength length, Si<LengthKind> wavelength) =>
        new(AntennaKind.Dipole, length, (Wavelengths.Of(wavelength), false));

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static Antenna Dipole(PhysicalLength length, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? Dipole(length, (Si<FrequencyKind>)wavelengthOrFrequency)
            : Dipole(length, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary>
    /// A thin centre-fed dipole. The length is given with its unit, together with the frequency (a plain number: hertz); the wavelength is
    /// $c/f$ in vacuum.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The length or the frequency is not positive.</exception>
    public static Antenna Dipole(PhysicalLength length, Si<FrequencyKind> frequency) =>
        new(AntennaKind.Dipole, length, (Wavelengths.OfFrequency(frequency), true));

    /// <summary>The dipole of half a wavelength.</summary>
    public static Antenna HalfWaveDipole { get; } = Dipole(Expression.Constant(new Rational(1, 2)));

    /// <summary>A small loop; accurate for circumferences far below a wavelength. A plain number or expression is the circumference in wavelengths, not in metres.</summary>
    public static Antenna SmallLoop(Expression circumference) => new(AntennaKind.SmallLoop, circumference);

    /// <summary>A small loop; accurate for circumferences far below a wavelength. The circumference is given with its unit, together with the wavelength in the medium (a plain number: metres).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The circumference or the wavelength is not positive.</exception>
    public static Antenna SmallLoop(PhysicalLength circumference, Si<LengthKind> wavelength) =>
        new(AntennaKind.SmallLoop, circumference, (Wavelengths.Of(wavelength), false));

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static Antenna SmallLoop(PhysicalLength circumference, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? SmallLoop(circumference, (Si<FrequencyKind>)wavelengthOrFrequency)
            : SmallLoop(circumference, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary>
    /// A small loop; accurate for circumferences far below a wavelength. The circumference is given with its unit, together with the frequency (a plain number: hertz); the wavelength is
    /// $c/f$ in vacuum.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The circumference or the frequency is not positive.</exception>
    public static Antenna SmallLoop(PhysicalLength circumference, Si<FrequencyKind> frequency) =>
        new(AntennaKind.SmallLoop, circumference, (Wavelengths.OfFrequency(frequency), true));

    /// <summary>A thin monopole over a perfectly conducting infinite ground. A plain number or expression is the height in wavelengths, not in metres.</summary>
    public static Antenna Monopole(Expression height) => new(AntennaKind.Monopole, height);

    /// <summary>A thin monopole over a perfectly conducting infinite ground. The height is given with its unit, together with the wavelength in the medium (a plain number: metres).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The height or the wavelength is not positive.</exception>
    public static Antenna Monopole(PhysicalLength height, Si<LengthKind> wavelength) =>
        new(AntennaKind.Monopole, height, (Wavelengths.Of(wavelength), false));

    /// <summary>The same with the wavelength (a length) or the frequency given as a <see cref="Quantity"/>; its unit decides.</summary>
    /// <exception cref="ArgumentException">The unit is neither a length nor a frequency.</exception>
    public static Antenna Monopole(PhysicalLength height, Quantity wavelengthOrFrequency) =>
        Wavelengths.IsFrequency(wavelengthOrFrequency, nameof(wavelengthOrFrequency))
            ? Monopole(height, (Si<FrequencyKind>)wavelengthOrFrequency)
            : Monopole(height, (Si<LengthKind>)wavelengthOrFrequency);

    /// <summary>
    /// A thin monopole over a perfectly conducting infinite ground. The height is given with its unit, together with the frequency (a plain number: hertz); the wavelength is
    /// $c/f$ in vacuum.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The height or the frequency is not positive.</exception>
    public static Antenna Monopole(PhysicalLength height, Si<FrequencyKind> frequency) =>
        new(AntennaKind.Monopole, height, (Wavelengths.OfFrequency(frequency), true));

    /// <summary>The monopole of a quarter wavelength.</summary>
    public static Antenna QuarterWaveMonopole { get; } = Monopole(Expression.Constant(new Rational(1, 4)));

    private bool IsSinusoidal => Kind is AntennaKind.Dipole or AntennaKind.Monopole;

    // length of the dipole that radiates the pattern (the monopole with its image)
    private Expression DipoleLength => Kind == AntennaKind.Monopole ? (2 * Size).Tidy() : Size;

    private static Expression N(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    /// <summary>
    /// The conditions under which the closed forms with letters hold: positive size; for a dipole or monopole in
    /// addition $\ell \le 1$ for <see cref="Directivity()"/> (the maximum is then broadside).
    /// </summary>
    public ImmutableArray<Condition> Conditions
    {
        get
        {
            ImmutableArray<Condition> wave = _wavelength is { } w && w.GetVariables().Count > 0 ? [w > 0] : [];
            return Size is ConstantExpression
                ? wave
                : IsSinusoidal ? [.. wave, Size > 0, DipoleLength <= 1] : [.. wave, Size > 0];
        }
    }

    /// <summary>
    /// The shape of the far field $F(\theta)$, not normalised: $\sin\theta$ for the short elements, for a dipole the
    /// expression in the remarks (at $\theta = 0, \pi$ its limit is 0). A monopole has it for $\theta \le \pi/2$ only,
    /// there is no field below the ground.
    /// </summary>
    public Expression Pattern(Si<AngleKind> theta)
    {
        var angle = theta.ValueOrNull ?? throw new ArgumentNullException(nameof(theta));
        if (!IsSinusoidal)
        {
            return Fn.Sin(angle);
        }

        var a = Fn.Pi * DipoleLength;
        return ((Fn.Cos(a * Fn.Cos(angle)) - Fn.Cos(a)) / Fn.Sin(angle)).Tidy();
    }

    // Q of the remarks
    private Expression PowerIntegral()
    {
        var a = (2 * Fn.Pi * DipoleLength).Tidy();
        var twice = (4 * Fn.Pi * DipoleLength).Tidy();
        Expression Si(Expression x) => Expression.Function("Si", x);
        Expression Cin(Expression x) => Expression.Function("Cin", x);
        return (Cin(a) + N(1, 2) * Fn.Sin(a) * (Si(twice) - 2 * Si(a))
            + N(1, 2) * Fn.Cos(a) * (2 * Cin(a) - Cin(twice))).Tidy();
    }

    /// <summary>
    /// The radiation resistance in ohms, referred to the current maximum (dipole, monopole) or to the feed current
    /// (short elements): $\eta 2\pi\ell^2/3$, $\eta\pi\ell^2/6$, $\eta\pi c^4/6$ for the circumference $c$, and
    /// $\eta Q/(2\pi)$; half of it for the monopole over ground.
    /// </summary>
    public SiResult<ResistanceKind> RadiationResistance()
    {
        var eta = _impedance;
        var value = Kind switch
        {
            AntennaKind.Hertzian => N(2, 3) * Fn.Pi * eta * Expression.Pow(Size, N(2)),
            AntennaKind.ShortDipole => N(1, 6) * Fn.Pi * eta * Expression.Pow(Size, N(2)),
            AntennaKind.SmallLoop => N(1, 6) * Fn.Pi * eta * Expression.Pow(Size, N(4)),
            AntennaKind.Dipole => eta * PowerIntegral() / (2 * Fn.Pi),
            _ => eta * PowerIntegral() / (4 * Fn.Pi),
        };
        Steps.Add("Radiation resistance", value, rule: "radiated power");
        return new(value.Tidy());
    }

    /// <summary>
    /// The radiation part of the input resistance: for a dipole or monopole $R_m/\sin^2(\pi \ell)$, $\ell$ the dipole length,
    /// because the feed current is $I_m \sin \pi\ell$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$\ell$ is an integer: the sinusoidal model has no feed current.</exception>
    public SiResult<ResistanceKind> InputResistance()
    {
        if (!IsSinusoidal)
        {
            return RadiationResistance();
        }

        CheckFed();
        var s = Fn.Sin(Fn.Pi * DipoleLength);
        return new((RadiationResistance().Value / (s * s)).Tidy());
    }

    private void CheckFed()
    {
        if (DipoleLength is ConstantExpression { Value.IsInteger: true })
        {
            throw new InvalidOperationException("A sinusoidal current has a node at the feed of a dipole of a whole number of wavelengths.");
        }
    }

    /// <summary>
    /// The directivity as an expression: 3/2 for the short elements, $2(1-\cos\pi\ell)^2/Q$ for a dipole with
    /// $\ell \le 1$, twice that for the monopole.
    /// </summary>
    /// <exception cref="InvalidOperationException">$\ell \gt 1$: the maximum has no closed form, use <see cref="Directivity(int)"/>.</exception>
    public Expression Directivity()
    {
        if (!IsSinusoidal)
        {
            return N(3, 2);
        }

        if (DipoleLength is ConstantExpression { Value: var l } && l > Rational.One)
        {
            throw new InvalidOperationException("Beyond one wavelength the direction of the maximum has no closed form; use Directivity(digits).");
        }

        var max = 1 - Fn.Cos(Fn.Pi * DipoleLength);
        var d = 2 * max * max / PowerIntegral();
        return (Kind == AntennaKind.Monopole ? 2 * d : d).Tidy();
    }
}
