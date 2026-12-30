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
        if (size is ConstantExpression { Value: var v } && v <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(size), v, "A size is positive.");
        }

        Kind = kind;
        Size = size;
        Impedance = VacuumImpedance;
    }

    /// <summary>The measured impedance of free space, $376.730313412\,\Omega$.</summary>
    public static Expression VacuumImpedance { get; } = Expression.Constant(new Rational(376_730_313_412, 1_000_000_000));

    /// <summary>The kind of element.</summary>
    public AntennaKind Kind { get; }

    /// <summary>Length (dipole), height (monopole) or circumference (loop) in wavelengths.</summary>
    public Expression Size { get; }

    /// <summary>The wave impedance $\eta$ of the medium in ohms.</summary>
    public Expression Impedance { get; private init; }

    /// <summary>The same element in a medium with the wave impedance <paramref name="impedance"/> (size stays in wavelengths there).</summary>
    public Antenna InMedium(Expression impedance)
    {
        ArgumentNullException.ThrowIfNull(impedance);
        return impedance is ConstantExpression { Value: var v } && v <= Rational.Zero
            ? throw new ArgumentOutOfRangeException(nameof(impedance), v, "An impedance is positive.")
            : this with { Impedance = impedance };
    }

    /// <summary>A short element of the given length with a uniform current.</summary>
    public static Antenna Hertzian(Expression length) => new(AntennaKind.Hertzian, length);

    /// <summary>A short centre-fed dipole (triangular current); accurate for lengths far below a wavelength.</summary>
    public static Antenna ShortDipole(Expression length) => new(AntennaKind.ShortDipole, length);

    /// <summary>A thin dipole of the given length in wavelengths.</summary>
    public static Antenna Dipole(Expression length) => new(AntennaKind.Dipole, length);

    /// <summary>The dipole of half a wavelength.</summary>
    public static Antenna HalfWaveDipole { get; } = Dipole(Expression.Constant(new Rational(1, 2)));

    /// <summary>A small loop of the given circumference; accurate for circumferences far below a wavelength.</summary>
    public static Antenna SmallLoop(Expression circumference) => new(AntennaKind.SmallLoop, circumference);

    /// <summary>A thin monopole of the given height over a perfectly conducting infinite ground.</summary>
    public static Antenna Monopole(Expression height) => new(AntennaKind.Monopole, height);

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
    public ImmutableArray<Condition> Conditions => Size is ConstantExpression
        ? []
        : IsSinusoidal ? [Size > 0, DipoleLength <= 1] : [Size > 0];

    /// <summary>
    /// The shape of the far field $F(\theta)$, not normalised: $\sin\theta$ for the short elements, for a dipole the
    /// expression in the remarks (at $\theta = 0, \pi$ its limit is 0). A monopole has it for $\theta \le \pi/2$ only,
    /// there is no field below the ground.
    /// </summary>
    public Expression Pattern(Expression theta)
    {
        ArgumentNullException.ThrowIfNull(theta);
        if (!IsSinusoidal)
        {
            return Fn.Sin(theta);
        }

        var a = Fn.Pi * DipoleLength;
        return ((Fn.Cos(a * Fn.Cos(theta)) - Fn.Cos(a)) / Fn.Sin(theta)).Tidy();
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
    public Expression RadiationResistance()
    {
        var eta = Impedance;
        var value = Kind switch
        {
            AntennaKind.Hertzian => N(2, 3) * Fn.Pi * eta * Expression.Pow(Size, N(2)),
            AntennaKind.ShortDipole => N(1, 6) * Fn.Pi * eta * Expression.Pow(Size, N(2)),
            AntennaKind.SmallLoop => N(1, 6) * Fn.Pi * eta * Expression.Pow(Size, N(4)),
            AntennaKind.Dipole => eta * PowerIntegral() / (2 * Fn.Pi),
            _ => eta * PowerIntegral() / (4 * Fn.Pi),
        };
        Steps.Add("Radiation resistance", value, rule: "radiated power");
        return value.Tidy();
    }

    /// <summary>
    /// The radiation part of the input resistance: for a dipole or monopole $R_m/\sin^2(\pi \ell)$, $\ell$ the dipole length,
    /// because the feed current is $I_m \sin \pi\ell$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$\ell$ is an integer: the sinusoidal model has no feed current.</exception>
    public Expression InputResistance()
    {
        if (!IsSinusoidal)
        {
            return RadiationResistance();
        }

        CheckFed();
        var s = Fn.Sin(Fn.Pi * DipoleLength);
        return (RadiationResistance() / (s * s)).Tidy();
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
