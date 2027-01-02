using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>What a <see cref="Si{TKind}"/> measures: its dimension, its name in messages and the units that say which quantity is meant.</summary>
public interface ISiKind
{
    /// <summary>The dimension.</summary>
    static abstract Dimensions Dimensions { get; }

    /// <summary>The name in messages.</summary>
    static abstract string Name { get; }

    /// <summary>False for a unit of the right dimension that means another quantity, such as N·m given as an energy.</summary>
    static virtual bool Accepts(PhysicalUnit unit) => true;

    /// <summary>What to give instead of a refused unit.</summary>
    static virtual string Hint => "";

    /// <summary>The symbol of the coherent SI unit in results; empty for the one of the dimension.</summary>
    static virtual string Symbol => "";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an acceleration.</summary>
public sealed class Acceleration : ISiKind
{
    private Acceleration() { }
    static Dimensions ISiKind.Dimensions => Acceleration<double>.QuantityDimensions;
    static string ISiKind.Name => "acceleration";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an area.</summary>
public sealed class Area : ISiKind
{
    private Area() { }
    static Dimensions ISiKind.Dimensions => Area<double>.QuantityDimensions;
    static string ISiKind.Name => "area";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a duration.</summary>
public sealed class Duration : ISiKind
{
    private Duration() { }
    static Dimensions ISiKind.Dimensions => Duration<double>.QuantityDimensions;
    static string ISiKind.Name => "duration";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an electric charge.</summary>
public sealed class ElectricCharge : ISiKind
{
    private ElectricCharge() { }
    static Dimensions ISiKind.Dimensions => ElectricCharge<double>.QuantityDimensions;
    static string ISiKind.Name => "electric charge";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an electric current.</summary>
public sealed class ElectricCurrent : ISiKind
{
    private ElectricCurrent() { }
    static Dimensions ISiKind.Dimensions => ElectricCurrent<double>.QuantityDimensions;
    static string ISiKind.Name => "electric current";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a voltage.</summary>
public sealed class ElectricPotential : ISiKind
{
    private ElectricPotential() { }
    static Dimensions ISiKind.Dimensions => ElectricPotential<double>.QuantityDimensions;
    static string ISiKind.Name => "voltage";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a resistance.</summary>
public sealed class ElectricResistance : ISiKind
{
    private ElectricResistance() { }
    static Dimensions ISiKind.Dimensions => ElectricResistance<double>.QuantityDimensions;
    static string ISiKind.Name => "resistance";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an energy.</summary>
public sealed class Energy : ISiKind
{
    private Energy() { }
    static Dimensions ISiKind.Dimensions => Energy<double>.QuantityDimensions;
    static string ISiKind.Name => "energy";
    static bool ISiKind.Accepts(PhysicalUnit unit) => SiUnits.IsNotTorque(unit);
    static string ISiKind.Hint => "a torque (force times length) is not an energy: give joules";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a force.</summary>
public sealed class Force : ISiKind
{
    private Force() { }
    static Dimensions ISiKind.Dimensions => Force<double>.QuantityDimensions;
    static string ISiKind.Name => "force";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a length.</summary>
public sealed class Length : ISiKind
{
    private Length() { }
    static Dimensions ISiKind.Dimensions => Length<double>.QuantityDimensions;
    static string ISiKind.Name => "length";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a mass.</summary>
public sealed class Mass : ISiKind
{
    private Mass() { }
    static Dimensions ISiKind.Dimensions => Mass<double>.QuantityDimensions;
    static string ISiKind.Name => "mass";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a power.</summary>
public sealed class Power : ISiKind
{
    private Power() { }
    static Dimensions ISiKind.Dimensions => Power<double>.QuantityDimensions;
    static string ISiKind.Name => "power";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a pressure.</summary>
public sealed class Pressure : ISiKind
{
    private Pressure() { }
    static Dimensions ISiKind.Dimensions => Pressure<double>.QuantityDimensions;
    static string ISiKind.Name => "pressure";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a speed.</summary>
public sealed class Speed : ISiKind
{
    private Speed() { }
    static Dimensions ISiKind.Dimensions => Speed<double>.QuantityDimensions;
    static string ISiKind.Name => "speed";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a temperature.</summary>
public sealed class Temperature : ISiKind
{
    private Temperature() { }
    static Dimensions ISiKind.Dimensions => Temperature<double>.QuantityDimensions;
    static string ISiKind.Name => "temperature";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a temperature interval.</summary>
public sealed class TemperatureInterval : ISiKind
{
    private TemperatureInterval() { }
    static Dimensions ISiKind.Dimensions => TemperatureInterval<double>.QuantityDimensions;
    static string ISiKind.Name => "temperature interval";
    static bool ISiKind.Accepts(PhysicalUnit unit) => !unit.IsAffine;
    static string ISiKind.Hint => "a scale temperature such as degrees Celsius is a point, not an interval: give kelvin";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a volume.</summary>
public sealed class Volume : ISiKind
{
    private Volume() { }
    static Dimensions ISiKind.Dimensions => Volume<double>.QuantityDimensions;
    static string ISiKind.Name => "volume";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a volumetric flow rate.</summary>
public sealed class VolumetricFlowRate : ISiKind
{
    private VolumetricFlowRate() { }
    static Dimensions ISiKind.Dimensions => VolumetricFlowRate<double>.QuantityDimensions;
    static string ISiKind.Name => "volumetric flow rate";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a capacitance.</summary>
public sealed class Capacitance : ISiKind
{
    private Capacitance() { }
    static Dimensions ISiKind.Dimensions => Capacitance<double>.QuantityDimensions;
    static string ISiKind.Name => "capacitance";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an inductance.</summary>
public sealed class Inductance : ISiKind
{
    private Inductance() { }
    static Dimensions ISiKind.Dimensions => Inductance<double>.QuantityDimensions;
    static string ISiKind.Name => "inductance";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a frequency.</summary>
public sealed class Frequency : ISiKind
{
    private Frequency() { }
    static Dimensions ISiKind.Dimensions => Frequency<double>.QuantityDimensions;
    static string ISiKind.Name => "frequency";
    static bool ISiKind.Accepts(PhysicalUnit unit) => !SiUnits.IsAngular(unit);
    static string ISiKind.Hint => "an angular unit such as rad/s is not a frequency: divide by 2 pi, or give hertz";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an angular frequency.</summary>
public sealed class AngularFrequency : ISiKind
{
    private AngularFrequency() { }
    static Dimensions ISiKind.Dimensions => AngularFrequency<double>.QuantityDimensions;
    static string ISiKind.Name => "angular frequency";
    static string ISiKind.Symbol => "rad/s";
    static bool ISiKind.Accepts(PhysicalUnit unit) => SiUnits.IsAngular(unit);
    static string ISiKind.Hint => "1/s and Hz do not say whether 2 pi is meant: give a frequency such as 50.Hertz() or a rate in rad/s";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an angle.</summary>
public sealed class Angle : ISiKind
{
    private Angle() { }
    static Dimensions ISiKind.Dimensions => Angle<double>.QuantityDimensions;
    static string ISiKind.Name => "angle";
    static string ISiKind.Symbol => "rad";
    static bool ISiKind.Accepts(PhysicalUnit unit) => SiUnits.IsAngle(unit);
    static string ISiKind.Hint => "give an angle unit such as degrees or radians";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a conductance.</summary>
public sealed class ElectricConductance : ISiKind
{
    private ElectricConductance() { }
    static Dimensions ISiKind.Dimensions => Dimensions.Dimensionless / Dimensions.ElectricResistanceDimension;
    static string ISiKind.Name => "conductance";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an inductance per length.</summary>
public sealed class InductancePerLength : ISiKind
{
    private InductancePerLength() { }
    static Dimensions ISiKind.Dimensions => Inductance<double>.QuantityDimensions / Dimensions.LengthDimension;
    static string ISiKind.Name => "inductance per length";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a capacitance per length.</summary>
public sealed class CapacitancePerLength : ISiKind
{
    private CapacitancePerLength() { }
    static Dimensions ISiKind.Dimensions => Dimensions.CapacitanceDimension / Dimensions.LengthDimension;
    static string ISiKind.Name => "capacitance per length";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a wavenumber or another quantity per length (rad/m, 1/m).</summary>
public sealed class Wavenumber : ISiKind
{
    private Wavenumber() { }
    static Dimensions ISiKind.Dimensions => Dimensions.Dimensionless / Dimensions.LengthDimension;
    static string ISiKind.Name => "wavenumber";
    static string ISiKind.Symbol => "rad/m";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an amount of substance.</summary>
public sealed class AmountOfSubstance : ISiKind
{
    private AmountOfSubstance() { }
    static Dimensions ISiKind.Dimensions => Dimensions.AmountOfSubstanceDimension;
    static string ISiKind.Name => "amount of substance";
    static string ISiKind.Symbol => "mol";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a molar heat capacity, such as the gas constant.</summary>
public sealed class MolarHeatCapacity : ISiKind
{
    private MolarHeatCapacity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.EnergyDimension / (Dimensions.AmountOfSubstanceDimension * Dimensions.TemperatureDimension);
    static string ISiKind.Name => "molar heat capacity";
    static string ISiKind.Symbol => "J/(mol·K)";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an amount concentration, in mol/m³.</summary>
public sealed class Concentration : ISiKind
{
    private Concentration() { }
    static Dimensions ISiKind.Dimensions => Dimensions.AmountOfSubstanceDimension / (Dimensions.LengthDimension * Dimensions.LengthDimension * Dimensions.LengthDimension);
    static string ISiKind.Name => "amount concentration";
    static string ISiKind.Symbol => "mol/m^3";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a molar mass, in kg/mol.</summary>
public sealed class MolarMass : ISiKind
{
    private MolarMass() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MassDimension / Dimensions.AmountOfSubstanceDimension;
    static string ISiKind.Name => "molar mass";
    static string ISiKind.Symbol => "kg/mol";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a molar energy, in J/mol.</summary>
public sealed class MolarEnergy : ISiKind
{
    private MolarEnergy() { }
    static Dimensions ISiKind.Dimensions => Dimensions.EnergyDimension / Dimensions.AmountOfSubstanceDimension;
    static string ISiKind.Name => "molar energy";
    static string ISiKind.Symbol => "J/mol";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a molar entropy, in J/(mol·K).</summary>
public sealed class MolarEntropy : ISiKind
{
    private MolarEntropy() { }
    static Dimensions ISiKind.Dimensions => Dimensions.EnergyDimension / (Dimensions.AmountOfSubstanceDimension * Dimensions.TemperatureDimension);
    static string ISiKind.Name => "molar entropy";
    static string ISiKind.Symbol => "J/(mol·K)";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a momentum.</summary>
public sealed class Momentum : ISiKind
{
    private Momentum() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MomentumDimension;
    static string ISiKind.Name => "momentum";
    static string ISiKind.Symbol => "kg·m/s";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for the stiffness of a spring, in newtons per metre.</summary>
public sealed class Stiffness : ISiKind
{
    private Stiffness() { }
    static Dimensions ISiKind.Dimensions => Dimensions.ForceDimension / Dimensions.LengthDimension;
    static string ISiKind.Name => "spring constant";
    static string ISiKind.Symbol => "N/m";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a torque, in newton metres.</summary>
public sealed class Torque : ISiKind
{
    private Torque() { }
    static Dimensions ISiKind.Dimensions => Dimensions.EnergyDimension;
    static string ISiKind.Name => "torque";
    static string ISiKind.Symbol => "N·m";
    static bool ISiKind.Accepts(PhysicalUnit unit) => !SiUnits.IsNotTorque(unit);
    static string ISiKind.Hint => "an energy is not a torque: give newton metres";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a moment of inertia.</summary>
public sealed class RotationalInertia : ISiKind
{
    private RotationalInertia() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MassDimension * Dimensions.AreaDimension;
    static string ISiKind.Name => "moment of inertia";
    static string ISiKind.Symbol => "kg·m^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an angular momentum.</summary>
public sealed class RotationalMomentum : ISiKind
{
    private RotationalMomentum() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MassDimension * Dimensions.AreaDimension / Dimensions.TimeDimension;
    static string ISiKind.Name => "angular momentum";
    static string ISiKind.Symbol => "kg·m^2/s";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an angular acceleration.</summary>
public sealed class AngularAcceleration : ISiKind
{
    private AngularAcceleration() { }
    static Dimensions ISiKind.Dimensions => Dimensions.Dimensionless / Dimensions.TimeDimension.Power(2);
    static string ISiKind.Name => "angular acceleration";
    static string ISiKind.Symbol => "rad/s^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a mass per length.</summary>
public sealed class LinearDensity : ISiKind
{
    private LinearDensity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MassDimension / Dimensions.LengthDimension;
    static string ISiKind.Name => "linear density";
    static string ISiKind.Symbol => "kg/m";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a power per area.</summary>
public sealed class Intensity : ISiKind
{
    private Intensity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.PowerDimension / Dimensions.AreaDimension;
    static string ISiKind.Name => "intensity";
    static string ISiKind.Symbol => "W/m^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for the constant of Coulomb's law, in N m^2/C^2.</summary>
public sealed class ElectricForceConstant : ISiKind
{
    private ElectricForceConstant() { }
    static Dimensions ISiKind.Dimensions => Dimensions.ForceDimension * Dimensions.AreaDimension / Dimensions.ElectricChargeDimension.Power(2);
    static string ISiKind.Name => "Coulomb constant";
    static string ISiKind.Symbol => "N·m^2/C^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a permittivity.</summary>
public sealed class Permittivity : ISiKind
{
    private Permittivity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.CapacitanceDimension / Dimensions.LengthDimension;
    static string ISiKind.Name => "permittivity";
    static string ISiKind.Symbol => "F/m";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a permeability.</summary>
public sealed class Permeability : ISiKind
{
    private Permeability() { }
    static Dimensions ISiKind.Dimensions => Dimensions.ForceDimension / Dimensions.ElectricCurrentDimension.Power(2);
    static string ISiKind.Name => "permeability";
    static string ISiKind.Symbol => "N/A^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an electric field strength.</summary>
public sealed class ElectricFieldStrength : ISiKind
{
    private ElectricFieldStrength() { }
    static Dimensions ISiKind.Dimensions => Dimensions.ElectricFieldDimension;
    static string ISiKind.Name => "electric field strength";
    static string ISiKind.Symbol => "V/m";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a magnetic flux density.</summary>
public sealed class MagneticFluxDensity : ISiKind
{
    private MagneticFluxDensity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MagneticFluxDensityDimension;
    static string ISiKind.Name => "magnetic flux density";
    static string ISiKind.Symbol => "T";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a magnetic flux.</summary>
public sealed class MagneticFlux : ISiKind
{
    private MagneticFlux() { }
    static Dimensions ISiKind.Dimensions => Dimensions.ElectricPotentialDimension * Dimensions.TimeDimension;
    static string ISiKind.Name => "magnetic flux";
    static string ISiKind.Symbol => "Wb";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a specific heat capacity.</summary>
public sealed class SpecificHeatCapacity : ISiKind
{
    private SpecificHeatCapacity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.EnergyDimension / (Dimensions.MassDimension * Dimensions.TemperatureDimension);
    static string ISiKind.Name => "specific heat capacity";
    static string ISiKind.Symbol => "J/(kg·K)";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a linear expansion coefficient, in 1/K.</summary>
public sealed class ExpansionCoefficient : ISiKind
{
    private ExpansionCoefficient() { }
    static Dimensions ISiKind.Dimensions => Dimensions.Dimensionless / Dimensions.TemperatureDimension;
    static string ISiKind.Name => "expansion coefficient";
    static string ISiKind.Symbol => "1/K";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a thermal conductivity.</summary>
public sealed class ThermalConductivity : ISiKind
{
    private ThermalConductivity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.PowerDimension / (Dimensions.LengthDimension * Dimensions.TemperatureDimension);
    static string ISiKind.Name => "thermal conductivity";
    static string ISiKind.Symbol => "W/(m·K)";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for an action, such as Planck's constant, in joule seconds.</summary>
public sealed class PhysicalAction : ISiKind
{
    private PhysicalAction() { }
    static Dimensions ISiKind.Dimensions => Dimensions.EnergyDimension * Dimensions.TimeDimension;
    static string ISiKind.Name => "action";
    static string ISiKind.Symbol => "J·s";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a refractive power, in 1/m.</summary>
public sealed class RefractivePower : ISiKind
{
    private RefractivePower() { }
    static Dimensions ISiKind.Dimensions => Dimensions.Dimensionless / Dimensions.LengthDimension;
    static string ISiKind.Name => "refractive power";
    static string ISiKind.Symbol => "1/m";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a gravitational parameter $\mu = GM$, in m³/s².</summary>
public sealed class GravitationalParameter : ISiKind
{
    private GravitationalParameter() { }
    static Dimensions ISiKind.Dimensions => Dimensions.LengthDimension.Power(3) / Dimensions.TimeDimension.Power(2);
    static string ISiKind.Name => "gravitational parameter";
    static string ISiKind.Symbol => "m^3/s^2";
}

/// <summary>
/// The kind of <see cref="Si{TKind}"/> for the constant of gravitation $G$, in m³/(kg s²). $G$ is a measured value and is not
/// shipped: the caller gives it.
/// </summary>
public sealed class GravitationalConstant : ISiKind
{
    private GravitationalConstant() { }
    static Dimensions ISiKind.Dimensions => Dimensions.LengthDimension.Power(3) / (Dimensions.MassDimension * Dimensions.TimeDimension.Power(2));
    static string ISiKind.Name => "constant of gravitation";
    static string ISiKind.Symbol => "m^3/(kg*s^2)";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a specific energy (energy per mass), in J/kg.</summary>
public sealed class SpecificEnergy : ISiKind
{
    private SpecificEnergy() { }
    static Dimensions ISiKind.Dimensions => Dimensions.EnergyDimension / Dimensions.MassDimension;
    static string ISiKind.Name => "specific energy";
    static string ISiKind.Symbol => "J/kg";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a specific angular momentum (angular momentum per mass), in m²/s.</summary>
public sealed class SpecificAngularMomentum : ISiKind
{
    private SpecificAngularMomentum() { }
    static Dimensions ISiKind.Dimensions => Dimensions.LengthDimension.Power(2) / Dimensions.TimeDimension;
    static string ISiKind.Name => "specific angular momentum";
    static string ISiKind.Symbol => "m^2/s";
}

internal static class SiUnits
{
    // the powers of pi of angle units (degree, turn, gon, arc minute) and rates of them; those of the parsec do not count
    private static int AnglePower(PhysicalUnit unit) => unit.PiPower + unit.ParsecPower;

    public static bool IsAngular(PhysicalUnit unit) => AnglePower(unit) != 0 || unit.Symbol.Contains("rad", StringComparison.Ordinal);

    public static bool IsAngle(PhysicalUnit unit) =>
        unit.Dimensions == Dimensions.Dimensionless && (AnglePower(unit) == 1 || unit.Symbol.EndsWith("rad", StringComparison.Ordinal));

    public static bool IsNotTorque(PhysicalUnit unit)
    {
        var factors = unit.Symbol.Split(['·', '*', '/', '(', ')', ' '], StringSplitOptions.RemoveEmptyEntries);
        bool force = factors.Any(f => f.EndsWith('N') || f is "lbf" or "kgf" or "dyn");
        bool length = factors.Any(f => f is "m" or "cm" or "mm" or "km" or "in" or "ft");
        return !(force && length);
    }
}

/// <summary>
/// A physical parameter in its coherent SI unit: a typed quantity, a <see cref="Quantity"/>, or a plain number or expression, which
/// already means that unit. A method that takes <c>Si&lt;ElectricResistance&gt;</c> therefore accepts <c>4.7.Kiloohms()</c>, <c>4700</c>
/// and a letter, and a typed quantity of another kind does not compile.
/// </summary>
/// <remarks>
/// The value is exact: <see cref="Rational"/> and decimal input is taken as it is, a plain <c>double</c> is read as
/// <see cref="Rational.FromDouble(double)"/> reads it, a typed <c>double</c> quantity with 15 significant digits (its unit factor was
/// applied in binary), and a unit with a factor $\pi$ stays an expression: $45^\circ = \pi/4$, $50\,\mathrm{Hz} = 100\pi\,\mathrm{rad/s}$.
/// </remarks>
public readonly struct Si<TKind> : IDimensional, IEquatable<Si<TKind>>
    where TKind : ISiKind
{
    private readonly Expression? _value;

    internal Si(Expression? value) => _value = value;

    /// <summary>The value in the coherent SI unit.</summary>
    /// <exception cref="InvalidOperationException">No value was given.</exception>
    public Expression Value => _value ?? throw new InvalidOperationException($"No {TKind.Name} was given (default value).");

    /// <summary>The value, or null if none was given; for optional parameters.</summary>
    public Expression? ValueOrNull => _value;

    private static Si<TKind> Of(Rational value) => new(Expression.Constant(value));

    /// <summary>A value in the coherent SI unit; null means not given.</summary>
    public static implicit operator Si<TKind>(Expression? value) => new(value);

    /// <summary>A value in the coherent SI unit.</summary>
    public static implicit operator Si<TKind>(int value) => Of(new Rational(value));

    /// <summary>A value in the coherent SI unit.</summary>
    public static implicit operator Si<TKind>(long value) => Of(new Rational(value));

    /// <summary>A value in the coherent SI unit.</summary>
    public static implicit operator Si<TKind>(BigInteger value) => Of(new Rational(value));

    /// <summary>A value in the coherent SI unit.</summary>
    public static implicit operator Si<TKind>(Rational value) => Of(value);

    /// <summary>A value in the coherent SI unit.</summary>
    public static implicit operator Si<TKind>(decimal value) => Of(Rational.FromDecimal(value));

    /// <summary>A value in the coherent SI unit.</summary>
    public static implicit operator Si<TKind>(double value) => double.IsFinite(value) ? Of(Rational.FromDouble(value)) : throw NotFinite(value);

    /// <summary>A value in the coherent SI unit, read as its shortest decimal form.</summary>
    public static implicit operator Si<TKind>(float value) => float.IsFinite(value) ? Of(QuantityNumbers.ToRational(SiReading.Single(value))) : throw NotFinite(value);

    /// <summary>A quantity with a unit, converted exactly.</summary>
    /// <exception cref="ArgumentException">The unit is of another dimension, or does not say that this quantity is meant.</exception>
    public static implicit operator Si<TKind>(Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        var unit = quantity.Unit;
        if (unit.Dimensions != TKind.Dimensions || !TKind.Accepts(unit))
        {
            var why = unit.Dimensions == TKind.Dimensions ? $" ({TKind.Hint})" : "";
            throw new ArgumentException($"{quantity} is not {Article} {TKind.Name}{why}.", nameof(quantity));
        }

        return new(SiReading.Of(quantity));
    }

    private static string Article => "aeiou".Contains(TKind.Name[0]) ? "an" : "a";

    private static ArgumentException NotFinite(double value) => new($"{value} is not a finite number for {Article} {TKind.Name}.", nameof(value));

    // the typed quantities convert with this
    internal static Si<TKind> FromSI<TNumber>(TNumber value) where TNumber : INumber<TNumber> => Of(value switch
    {
        double d => double.IsFinite(d) ? SiReading.Binary(d) : throw NotFinite(d),
        float f => float.IsFinite(f) ? SiReading.Binary(SiReading.Single(f)) : throw NotFinite(f),
        _ => QuantityNumbers.ToRational(value),
    });

    /// <summary>The dimension of the kind.</summary>
    public Dimensions GetDimensions() => TKind.Dimensions;

    /// <inheritdoc/>
    public bool Equals(Si<TKind> other) => Equals(_value, other._value);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Si<TKind> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _value?.GetHashCode() ?? 0;

    /// <inheritdoc/>
    public override string ToString() => _value is null ? $"no {TKind.Name}" : _value.ToString()!;
}

internal static class SiReading
{
    // the shortest decimal form of a float: widened in binary, 4.7f would be read as 4.69999980926514
    public static double Single(float value) => double.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    // a double whose unit factor was applied in binary is read with 15 significant digits, so that 4.Nanoseconds() is exactly 4/10^9
    public static Rational Binary(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentException($"{value} is not a finite number.", nameof(value));
        }

        var text = value.ToString("E14", CultureInfo.InvariantCulture);
        int split = text.IndexOf('E');
        var mantissa = Rational.FromDecimal(decimal.Parse(text.AsSpan(0, split), NumberStyles.Float, CultureInfo.InvariantCulture));
        int exponent = int.Parse(text.AsSpan(split + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var power = new Rational(BigInteger.Pow(10, Math.Abs(exponent)), BigInteger.One);
        return exponent < 0 ? mantissa / power : mantissa * power;
    }

    // the value in the coherent SI unit; a unit with a factor pi gives an expression
    public static Expression Exact(Rational value, PhysicalUnit unit) => Converted(Expression.Constant(value), value, unit);

    // the SI value of a quantity; a rounded quantity stays marked as rounded
    public static Expression Of(Quantity quantity)
    {
        var number = (quantity.Value + quantity.Unit.Offset) * quantity.Unit.Factor;
        return !quantity.IsApproximate
            ? Exact(quantity.Value, quantity.Unit)
            : Converted(ConstantExpression.Approximately(number, quantity.ApproximateDigits), null, quantity.Unit);
    }

    private static Expression Converted(Expression constant, Rational? value, PhysicalUnit unit)
    {
        var number = value is { } v ? Expression.Constant((v + unit.Offset) * unit.Factor) : constant;
        return unit.PiPower == 0 || number.IsZero
            ? number
            : (number * Expression.Pow(Expression.Pi, Expression.Constant(new Rational(unit.PiPower)))).Simplify();
    }
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a circulation or a source strength per length.</summary>
public sealed class Circulation : ISiKind
{
    private Circulation() { }
    static Dimensions ISiKind.Dimensions => Dimensions.AreaDimension / Dimensions.TimeDimension;
    static string ISiKind.Name => "circulation";
    static string ISiKind.Symbol => "m^2/s";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a force per length.</summary>
public sealed class ForcePerLength : ISiKind
{
    private ForcePerLength() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MassDimension / Dimensions.TimeDimension.Power(2);
    static string ISiKind.Name => "force per length";
    static string ISiKind.Symbol => "N/m";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for the density of a fluid, a mass per volume.</summary>
public sealed class FluidDensity : ISiKind
{
    private FluidDensity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.MassDimension / Dimensions.VolumeDimension;
    static string ISiKind.Name => "fluid density";
    static string ISiKind.Symbol => "kg/m^3";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a heat capacity or an entropy.</summary>
public sealed class HeatCapacity : ISiKind
{
    private HeatCapacity()
    {
    }

    static Dimensions ISiKind.Dimensions =>
        Dimensions.MassDimension * Dimensions.AreaDimension / Dimensions.TimeDimension.Power(2) / Dimensions.TemperatureDimension;

    static string ISiKind.Name => "heat capacity";
    static string ISiKind.Symbol => "J/K";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a number of particles per volume.</summary>
public sealed class NumberDensity : ISiKind
{
    private NumberDensity()
    {
    }

    static Dimensions ISiKind.Dimensions => Dimensions.AreaDimension.Power(0) / Dimensions.VolumeDimension;
    static string ISiKind.Name => "number density";
    static string ISiKind.Symbol => "1/m^3";
}
