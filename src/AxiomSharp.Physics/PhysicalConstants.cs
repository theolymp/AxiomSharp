namespace AxiomSharp.Physics;

/// <summary>
/// Physical constants as exact <see cref="Rational"/> values. Only constants that are <em>defined exactly</em>
/// in the SI (2019 revision) or by international agreement are listed, so every value here is exact:
/// the speed of light, Planck constant, elementary charge, Boltzmann constant, Avogadro constant (and the
/// molar gas constant $R = N_A k_B$ derived from them), the standard acceleration of gravity and the standard atmosphere.
/// </summary>
public static class PhysicalConstants
{
    private static Rational Scaled(long mantissa, int decimalExponent)
        => decimalExponent >= 0
            ? new Rational(mantissa * BigInteger.Pow(10, decimalExponent), BigInteger.One)
            : new Rational(mantissa, BigInteger.Pow(10, -decimalExponent));

    /// <summary>Speed of light in vacuum, $c = 299\,792\,458\ \mathrm{m/s}$ (exact).</summary>
    public static Rational SpeedOfLight { get; } = new(299_792_458);

    /// <summary>Planck constant, $h = 6.626\,070\,15\times10^{-34}\ \mathrm{J\,s}$ (exact).</summary>
    public static Rational Planck { get; } = Scaled(662_607_015, -42);

    /// <summary>Elementary charge, $e = 1.602\,176\,634\times10^{-19}\ \mathrm{C}$ (exact).</summary>
    public static Rational ElementaryCharge { get; } = Scaled(1_602_176_634, -28);

    /// <summary>Boltzmann constant, $k_B = 1.380\,649\times10^{-23}\ \mathrm{J/K}$ (exact).</summary>
    public static Rational Boltzmann { get; } = Scaled(1_380_649, -29);

    /// <summary>Avogadro constant, $N_A = 6.022\,140\,76\times10^{23}\ \mathrm{mol^{-1}}$ (exact).</summary>
    public static Rational Avogadro { get; } = Scaled(602_214_076, 15);

    /// <summary>
    /// Molar gas constant $R = N_A k_B = 8.314\,462\,618\,153\,24\ \mathrm{J/(mol\,K)}$ (exact, since both factors are exact).
    /// </summary>
    public static Rational GasConstant { get; } = Avogadro * Boltzmann;

    /// <summary>Standard acceleration of gravity, $g_n = 9.806\,65\ \mathrm{m/s^2}$ (exact by definition).</summary>
    public static Rational StandardGravity { get; } = new(980_665, 100_000);

    /// <summary>Standard atmosphere, $101\,325\ \mathrm{Pa}$ (exact by definition).</summary>
    public static Rational StandardAtmosphere { get; } = new(101_325);
}
