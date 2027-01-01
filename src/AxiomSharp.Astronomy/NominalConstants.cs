using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>
/// The nominal solar and planetary constants of resolution B3 (2015) of the International Astronomical Union. They are
/// conversion constants fixed by definition, chosen close to the measured values: a radius of $2\,R^N_\odot$ means exactly
/// $1.3914 \cdot 10^9$ m, however well the radius of the Sun is measured. No measured masses, radii or orbits are included.
/// </summary>
public static class NominalConstants
{
    /// <summary>The nominal solar gravitational parameter $(GM)^N_\odot = 1.3271244 \cdot 10^{20}\ \mathrm{m^3/s^2}$.</summary>
    public static SiResult<GravitationalParameter> SolarGravitationalParameter { get; } = new(Expression.Constant(new Rational(13_271_244 * BigInteger.Pow(10, 13))));

    /// <summary>The nominal solar radius $R^N_\odot = 6.957 \cdot 10^8\ \mathrm{m}$.</summary>
    public static SiResult<Length> SolarRadius { get; } = new(Expression.Constant(new Rational(695_700_000)));

    /// <summary>The nominal solar luminosity $L^N_\odot = 3.828 \cdot 10^{26}\ \mathrm{W}$.</summary>
    public static SiResult<Power> SolarLuminosity { get; } = new(Expression.Constant(new Rational(3828 * BigInteger.Pow(10, 23))));

    /// <summary>The nominal solar effective temperature $T^N_{\mathrm{eff}\,\odot} = 5772\ \mathrm{K}$.</summary>
    public static SiResult<Temperature> SolarEffectiveTemperature { get; } = new(Expression.Constant(new Rational(5772)));

    /// <summary>The nominal terrestrial gravitational parameter $(GM)^N_E = 3.986004 \cdot 10^{14}\ \mathrm{m^3/s^2}$.</summary>
    public static SiResult<GravitationalParameter> TerrestrialGravitationalParameter { get; } = new(Expression.Constant(new Rational(3_986_004 * BigInteger.Pow(10, 8))));

    /// <summary>The nominal terrestrial equatorial radius $R^N_{eE} = 6.3781 \cdot 10^6\ \mathrm{m}$.</summary>
    public static SiResult<Length> TerrestrialEquatorialRadius { get; } = new(Expression.Constant(new Rational(6_378_100)));

    /// <summary>The nominal jovian gravitational parameter $(GM)^N_J = 1.2668653 \cdot 10^{17}\ \mathrm{m^3/s^2}$.</summary>
    public static SiResult<GravitationalParameter> JovianGravitationalParameter { get; } = new(Expression.Constant(new Rational(12_668_653 * BigInteger.Pow(10, 10))));

    /// <summary>The nominal jovian equatorial radius $R^N_{eJ} = 7.1492 \cdot 10^7\ \mathrm{m}$.</summary>
    public static SiResult<Length> JovianEquatorialRadius { get; } = new(Expression.Constant(new Rational(71_492_000)));
}
