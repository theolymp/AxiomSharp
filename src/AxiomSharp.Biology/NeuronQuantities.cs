using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology;

/// <summary>The kind of <see cref="Si{TKind}"/> for a current per membrane area, in A/m².</summary>
public sealed class CurrentDensity : ISiKind
{
    private CurrentDensity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.ElectricCurrentDimension / Dimensions.AreaDimension;
    static string ISiKind.Name => "current density";
    static string ISiKind.Symbol => "A/m^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a conductance per membrane area, in S/m².</summary>
public sealed class ConductancePerArea : ISiKind
{
    private ConductancePerArea() { }
    static Dimensions ISiKind.Dimensions => Dimensions.Dimensionless / Dimensions.ElectricResistanceDimension / Dimensions.AreaDimension;
    static string ISiKind.Name => "conductance per area";
    static string ISiKind.Symbol => "S/m^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for a capacitance per membrane area, in F/m².</summary>
public sealed class CapacitancePerArea : ISiKind
{
    private CapacitancePerArea() { }
    static Dimensions ISiKind.Dimensions => Dimensions.CapacitanceDimension / Dimensions.AreaDimension;
    static string ISiKind.Name => "capacitance per area";
    static string ISiKind.Symbol => "F/m^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for the resistance of a membrane times its area, in Ω·m².</summary>
public sealed class MembraneResistance : ISiKind
{
    private MembraneResistance() { }
    static Dimensions ISiKind.Dimensions => Dimensions.ElectricResistanceDimension * Dimensions.AreaDimension;
    static string ISiKind.Name => "specific membrane resistance";
    static string ISiKind.Symbol => "Ω·m^2";
}

/// <summary>The kind of <see cref="Si{TKind}"/> for the resistivity of the inside of a cell, in Ω·m.</summary>
public sealed class Resistivity : ISiKind
{
    private Resistivity() { }
    static Dimensions ISiKind.Dimensions => Dimensions.ElectricResistanceDimension * Dimensions.LengthDimension;
    static string ISiKind.Name => "resistivity";
    static string ISiKind.Symbol => "Ω·m";
}

/// <summary>
/// The units of membranes: <c>10.MicroamperesPerSquareCentimeter()</c>, <c>120.MillisiemensPerSquareCentimeter()</c>,
/// <c>1.MicrofaradsPerSquareCentimeter()</c>, <c>20000.OhmSquareCentimeters()</c>, <c>100.OhmCentimeters()</c>.
/// </summary>
public static class MembraneShortForms
{
    extension(int value)
    {
        /// <summary>A current density in µA/cm².</summary>
        public Quantity MicroamperesPerSquareCentimeter() => new(value, "uA/cm^2");

        /// <summary>A conductance per area in mS/cm².</summary>
        public Quantity MillisiemensPerSquareCentimeter() => new(value, "mS/cm^2");

        /// <summary>A capacitance per area in µF/cm².</summary>
        public Quantity MicrofaradsPerSquareCentimeter() => new(value, "uF/cm^2");

        /// <summary>A specific membrane resistance in Ω·cm².</summary>
        public Quantity OhmSquareCentimeters() => new(value, "ohm*cm^2");

        /// <summary>A resistivity in Ω·cm.</summary>
        public Quantity OhmCentimeters() => new(value, "ohm*cm");
    }

    extension(decimal value)
    {
        /// <summary>A current density in µA/cm².</summary>
        public Quantity MicroamperesPerSquareCentimeter() => new((Rational)value, "uA/cm^2");

        /// <summary>A conductance per area in mS/cm².</summary>
        public Quantity MillisiemensPerSquareCentimeter() => new((Rational)value, "mS/cm^2");

        /// <summary>A capacitance per area in µF/cm².</summary>
        public Quantity MicrofaradsPerSquareCentimeter() => new((Rational)value, "uF/cm^2");

        /// <summary>A specific membrane resistance in Ω·cm².</summary>
        public Quantity OhmSquareCentimeters() => new((Rational)value, "ohm*cm^2");

        /// <summary>A resistivity in Ω·cm.</summary>
        public Quantity OhmCentimeters() => new((Rational)value, "ohm*cm");
    }

    extension(Rational value)
    {
        /// <summary>A current density in µA/cm².</summary>
        public Quantity MicroamperesPerSquareCentimeter() => new(value, "uA/cm^2");

        /// <summary>A conductance per area in mS/cm².</summary>
        public Quantity MillisiemensPerSquareCentimeter() => new(value, "mS/cm^2");

        /// <summary>A capacitance per area in µF/cm².</summary>
        public Quantity MicrofaradsPerSquareCentimeter() => new(value, "uF/cm^2");

        /// <summary>A specific membrane resistance in Ω·cm².</summary>
        public Quantity OhmSquareCentimeters() => new(value, "ohm*cm^2");

        /// <summary>A resistivity in Ω·cm.</summary>
        public Quantity OhmCentimeters() => new(value, "ohm*cm");
    }
}
