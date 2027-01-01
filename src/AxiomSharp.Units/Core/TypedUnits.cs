#nullable enable

using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Units.Core;

/// <summary>
/// The shared unit kernel of the typed quantities: every unit enum value is a <see cref="PhysicalUnit"/> of the catalog,
/// and the typed quantities convert with its exact factor (one table of definitions for typed and run-time units).
/// </summary>
public static class TypedUnits
{
    private static readonly PhysicalUnit[] AccelerationUnits = Parse("m/s^2", "ft/s^2", "gn");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this AccelerationUnit unit) => AccelerationUnits[(int)unit];

    private static readonly PhysicalUnit[] AreaUnits = Parse("m^2", "km^2", "cm^2", "mm^2", "ft^2", "in^2", "ha", "ac");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this AreaUnit unit) => AreaUnits[(int)unit];

    private static readonly PhysicalUnit[] DurationUnits = Parse("s", "ms", "μs", "ns", "min", "h", "d", "wk", "ps", "yr");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this DurationUnit unit) => DurationUnits[(int)unit];

    private static readonly PhysicalUnit[] AmountOfSubstanceUnits = Parse("mol", "mmol", "μmol", "kmol");
    private static readonly PhysicalUnit[] ConcentrationUnits = Parse("mol/m^3", "mol/L", "mmol/L", "μmol/L");
    private static readonly PhysicalUnit[] MolarMassUnits = Parse("kg/mol", "g/mol");
    private static readonly PhysicalUnit[] MolarEnergyUnits = Parse("J/mol", "kJ/mol");
    private static readonly PhysicalUnit[] MolarEntropyUnits = Parse("J/(mol*K)", "kJ/(mol*K)");
    private static readonly PhysicalUnit[] ElectricChargeUnits = Parse("C", "mC", "μC", "nC", "A*h", "mA*h", "e");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this ElectricChargeUnit unit) => ElectricChargeUnits[(int)unit];

    private static readonly PhysicalUnit[] ElectricCurrentUnits = Parse("A", "mA", "μA", "kA", "nA", "pA");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this ElectricCurrentUnit unit) => ElectricCurrentUnits[(int)unit];

    private static readonly PhysicalUnit[] ElectricPotentialUnits = Parse("V", "mV", "kV", "μV", "MV", "GV");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this ElectricPotentialUnit unit) => ElectricPotentialUnits[(int)unit];

    private static readonly PhysicalUnit[] ElectricResistanceUnits = Parse("Ω", "mΩ", "kΩ", "MΩ", "μΩ", "GΩ");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this ElectricResistanceUnit unit) => ElectricResistanceUnits[(int)unit];

    private static readonly PhysicalUnit[] EnergyUnits = Parse("J", "kJ", "MJ", "cal", "kcal", "Wh", "kWh", "eV", "BTU", "erg");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this EnergyUnit unit) => EnergyUnits[(int)unit];

    private static readonly PhysicalUnit[] ForceUnits = Parse("N", "kN", "dyn", "kgf", "lbf", "pdl", "tf");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this ForceUnit unit) => ForceUnits[(int)unit];

    private static readonly PhysicalUnit[] LengthUnits = Parse("m", "km", "cm", "mm", "ft", "in", "yd", "mi", "nmi", "µm", "nm", "au", "ly");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this LengthUnit unit) => LengthUnits[(int)unit];

    private static readonly PhysicalUnit[] MassUnits = Parse("kg", "g", "mg", "t", "lb", "oz", "st", "slug");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this MassUnit unit) => MassUnits[(int)unit];

    private static readonly PhysicalUnit[] PowerUnits = Parse("W", "mW", "kW", "MW", "GW", "μW", "hp");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this PowerUnit unit) => PowerUnits[(int)unit];

    private static readonly PhysicalUnit[] PressureUnits = Parse("Pa", "kPa", "MPa", "bar", "mbar", "atm", "Torr", "psi");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this PressureUnit unit) => PressureUnits[(int)unit];

    private static readonly PhysicalUnit[] SpeedUnits = Parse("m/s", "km/h", "mi/h", "ft/s", "cm/s", "kn");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this SpeedUnit unit) => SpeedUnits[(int)unit];

    private static readonly PhysicalUnit[] VolumeUnits = Parse("m^3", "dm^3", "cm^3", "mm^3", "L", "mL", "in^3", "ft^3", "gal", "qt", "pt");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this VolumeUnit unit) => VolumeUnits[(int)unit];

    private static readonly PhysicalUnit[] VolumetricFlowRateUnits = Parse("m^3/s", "m^3/min", "m^3/h", "L/s", "L/min", "L/h", "ft^3/s", "ft^3/min", "gal/min", "gal/h");

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this VolumetricFlowRateUnit unit) => VolumetricFlowRateUnits[(int)unit];

    private static readonly PhysicalUnit[] CapacitanceUnits = Parse("F", "mF", "μF", "nF", "pF");

    /// <summary>The catalog unit of a Capacitance unit.</summary>
    public static PhysicalUnit ToPhysicalUnit(this CapacitanceUnit unit) => CapacitanceUnits[(int)unit];

    private static readonly PhysicalUnit[] InductanceUnits = Parse("H", "mH", "μH", "nH");

    /// <summary>The catalog unit of a Inductance unit.</summary>
    public static PhysicalUnit ToPhysicalUnit(this InductanceUnit unit) => InductanceUnits[(int)unit];

    private static readonly PhysicalUnit[] FrequencyUnits = Parse("Hz", "kHz", "MHz", "GHz", "mHz", "THz");

    /// <summary>The catalog unit of a Frequency unit.</summary>
    public static PhysicalUnit ToPhysicalUnit(this FrequencyUnit unit) => FrequencyUnits[(int)unit];

    private static readonly PhysicalUnit[] AngularFrequencyUnits = Parse("rad/s", "krad/s", "Mrad/s");

    /// <summary>The catalog unit of a AngularFrequency unit.</summary>
    public static PhysicalUnit ToPhysicalUnit(this AngularFrequencyUnit unit) => AngularFrequencyUnits[(int)unit];

    private static readonly PhysicalUnit[] AngleUnits = Parse("rad", "°", "rev", "gon", "mrad", "′", "″");

    /// <summary>The catalog unit of a Angle unit.</summary>
    public static PhysicalUnit ToPhysicalUnit(this AngleUnit unit) => AngleUnits[(int)unit];

    private static PhysicalUnit[] Parse(params string[] symbols) => Array.ConvertAll(symbols, PhysicalUnit.Parse);

    /// <summary>The factor from <paramref name="unit"/> to the coherent SI unit as <typeparamref name="TNumber"/>, cached per enum value.</summary>
    internal static TNumber Factor<TNumber, TUnit>(int unit, Func<TUnit, PhysicalUnit> map)
        where TNumber : INumber<TNumber> where TUnit : struct, Enum
        => FactorCache<TNumber, TUnit>.Get(unit, map);

    private static class FactorCache<TNumber, TUnit> where TNumber : INumber<TNumber> where TUnit : struct, Enum
    {
        private static TNumber[]? factors;
        private static bool[]? representable;

        // A factor that the number type cannot hold (say 1/100 for an integer type, the astronomical unit for int) only fails for the unit that needs it,
        // so the other units of an integer-typed quantity keep working.
        public static TNumber Get(int unit, Func<TUnit, PhysicalUnit> map)
        {
            if (factors is null || representable is null)
            {
                var units = Enum.GetValues<TUnit>();
                var values = new TNumber[units.Length];
                var ok = new bool[units.Length];
                for (int i = 0; i < units.Length; i++)
                {
                    ok[i] = TryConvert(map(units[i]).Factor, out values[i]);
                }
                representable = ok;
                factors = values;
            }
            return representable[unit]
                ? factors[unit]
                : QuantityNumbers.FromRational<TNumber>(map(Enum.GetValues<TUnit>()[unit]).Factor);
        }

        private static bool TryConvert(Rational factor, out TNumber value)
        {
            try
            {
                value = QuantityNumbers.FromRational<TNumber>(factor);
                return true;
            }
            catch (Exception e) when (e is ArgumentException or OverflowException)
            {
                value = default!;
                return false;
            }
        }
    }

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this AmountOfSubstanceUnit unit) => AmountOfSubstanceUnits[(int)unit];

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this ConcentrationUnit unit) => ConcentrationUnits[(int)unit];

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this MolarMassUnit unit) => MolarMassUnits[(int)unit];

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this MolarEnergyUnit unit) => MolarEnergyUnits[(int)unit];

    /// <summary>The catalog unit of <paramref name="unit"/>.</summary>
    public static PhysicalUnit ToPhysicalUnit(this MolarEntropyUnit unit) => MolarEntropyUnits[(int)unit];
}
