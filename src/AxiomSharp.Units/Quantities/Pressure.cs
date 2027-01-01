using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Pressure - derived dimension ML⁻¹T⁻².
/// </summary>
public enum PressureUnit
{
    /// <summary>Pascal (Pa); the base unit (values are stored internally in this unit).</summary>
    Pascal,
    /// <summary>Kilopascal (kPa); 1 kPa = $10^{3}$ Pa.</summary>
    Kilopascal,
    /// <summary>Megapascal (MPa); 1 MPa = $10^{6}$ Pa.</summary>
    Megapascal,
    /// <summary>Bar (bar); 1 bar = $10^{5}$ Pa.</summary>
    Bar,
    /// <summary>Millibar (mbar); 1 mbar = $10^{2}$ Pa.</summary>
    Millibar,
    /// <summary>Atmosphere (atm); 1 atm = 101325 Pa.</summary>
    Atmosphere,
    /// <summary>Torr / millimetre of mercury (Torr); 1 Torr = 133.322387415 Pa (value used in code, this value is the conventional mmHg; the Torr is exactly $101325/760 = 133.322368\ldots$ Pa).</summary>
    TorrMillimeterHg,
    /// <summary>Pound-force per square inch (psi); 1 psi = 6894.75729 Pa (value used in code, exact: 6894.757293168).</summary>
    PoundsPerSquareInch
}

/// <summary>
/// Represents pressure quantity - derived quantity.
/// P = F / A (Force per unit area)
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Pressure<TNumber> :
    IArithmeticQuantity<Pressure<TNumber>, PressureUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Pressure<TNumber>>,
    IFormattable,
    IEquatable<Pressure<TNumber>>,
    IComparable<Pressure<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of pressure (see <see cref="Dimensions.PressureDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.PressureDimension;

    /// <summary>This pressure as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.PressureDimension);

    /// <summary>The dimension of every pressure.</summary>
    public static Dimensions QuantityDimensions => Dimensions.PressureDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension pressure (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Pressure<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.PressureDimension, "pressure"), default(Pressure<TNumber>).BaseUnit);

    private readonly TNumber _pascals;
    private readonly PressureUnit _unit;

    /// <summary>Creates a pressure from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (Pa) on construction.</summary>
    public Pressure(TNumber value, PressureUnit unit)
    {
        _unit = unit;
        _pascals = ToBaseUnit(value, unit);
    }

    private Pressure(TNumber pascals)
    {
        _pascals = pascals;
        _unit = PressureUnit.Pascal;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this pressure expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this pressure is expressed in (display unit; the stored value is always in the base unit).</summary>
    public PressureUnit Unit => _unit;
    /// <summary>Gets the base unit of pressure: <see cref="PressureUnit.Pascal"/> (Pa).</summary>
    public PressureUnit BaseUnit => PressureUnit.Pascal;

    /// <summary>Returns this pressure re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Pressure<TNumber> ToUnit(PressureUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Pressure<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Pressure<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Pressure<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this pressure expressed in <paramref name="unit"/>.</summary>
    public TNumber As(PressureUnit unit) => FromBaseUnit(_pascals, unit);
    /// <summary>Gets the numeric value in the base unit (Pa).</summary>
    public TNumber AsBaseUnit() => _pascals;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another pressure (base-unit values are added).</summary>
    public Pressure<TNumber> Add(Pressure<TNumber> other) => new(_pascals + other._pascals);
    /// <summary>Subtracts another pressure (base-unit values are subtracted).</summary>
    public Pressure<TNumber> Subtract(Pressure<TNumber> other) => new(_pascals - other._pascals);
    /// <summary>Multiplies the pressure by a scalar.</summary>
    public Pressure<TNumber> MultiplyBy(TNumber scalar) => new(_pascals * scalar);
    /// <summary>Divides the pressure by a scalar.</summary>
    public Pressure<TNumber> DivideBy(TNumber scalar) => new(_pascals / scalar);
    /// <summary>Returns the negated pressure.</summary>
    public Pressure<TNumber> Negate() => new(-_pascals);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a pressure from a value given in pascal (Pa).</summary>
    public static Pressure<TNumber> FromPascals(TNumber pascals) => new(pascals, PressureUnit.Pascal);
    /// <summary>Creates a pressure from a value given in kilopascal (kPa).</summary>
    public static Pressure<TNumber> FromKilopascals(TNumber kilopascals) => new(kilopascals, PressureUnit.Kilopascal);
    /// <summary>Creates a pressure from a value given in bar (bar).</summary>
    public static Pressure<TNumber> FromBars(TNumber bars) => new(bars, PressureUnit.Bar);
    /// <summary>Creates a pressure from a value given in atmosphere (atm).</summary>
    public static Pressure<TNumber> FromAtmospheres(TNumber atmospheres) => new(atmospheres, PressureUnit.Atmosphere);

    #endregion

    #region Properties

    /// <summary>Gets the value of this pressure in pascal (Pa).</summary>
    public TNumber Pascals => As(PressureUnit.Pascal);
    /// <summary>Gets the value of this pressure in kilopascal (kPa).</summary>
    public TNumber Kilopascals => As(PressureUnit.Kilopascal);
    /// <summary>Gets the value of this pressure in bar (bar).</summary>
    public TNumber Bars => As(PressureUnit.Bar);
    /// <summary>Gets the value of this pressure in atmosphere (atm).</summary>
    public TNumber Atmospheres => As(PressureUnit.Atmosphere);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(PressureUnit unit) => TypedUnits.Factor<TNumber, PressureUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, PressureUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber pascals, PressureUnit unit) => pascals / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Thermodynamics & Mechanics!

    /// <summary>
    /// Get Force from Pressure * Area.
    /// F = P × A
    /// </summary>
    public static Force<TNumber> operator *(Pressure<TNumber> pressure, Area<TNumber> area)
    {
        return Force<TNumber>.FromNewtons(pressure._pascals * area.SquareMeters);
    }

    /// <summary>
    /// Get Force from Area * Pressure.
    /// </summary>
    public static Force<TNumber> operator *(Area<TNumber> area, Pressure<TNumber> pressure)
    {
        return pressure * area;
    }

    /// <summary>
    /// Work (energy) $W = p\,V$ done by a constant pressure on a volume change: pascal times cubic meter is joule.
    /// </summary>
    public static Energy<TNumber> operator *(Pressure<TNumber> pressure, Volume<TNumber> volume)
    {
        return Energy<TNumber>.FromJoules(pressure._pascals * volume.CubicMeters);
    }

    /// <summary>Work (energy) $W = V\,p$; commutative counterpart of the pressure-times-volume operator.</summary>
    public static Energy<TNumber> operator *(Volume<TNumber> volume, Pressure<TNumber> pressure) => pressure * volume;

    #endregion

    #region Standard Operators

    /// <summary>Adds two pressure values (in the base unit).</summary>
    public static Pressure<TNumber> operator +(Pressure<TNumber> left, Pressure<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right pressure from the left one (in the base unit).</summary>
    public static Pressure<TNumber> operator -(Pressure<TNumber> left, Pressure<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a pressure by a scalar.</summary>
    public static Pressure<TNumber> operator *(Pressure<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a pressure.</summary>
    public static Pressure<TNumber> operator *(TNumber left, Pressure<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a pressure by a scalar.</summary>
    public static Pressure<TNumber> operator /(Pressure<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two pressure values: $q = a / b$.</summary>
    public static TNumber operator /(Pressure<TNumber> left, Pressure<TNumber> right) => left._pascals / right._pascals;
    /// <summary>Unary minus: the negated pressure.</summary>
    public static Pressure<TNumber> operator -(Pressure<TNumber> pressure) => pressure.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Pressure<TNumber> left, Pressure<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Pressure<TNumber> left, Pressure<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Pressure<TNumber> left, Pressure<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Pressure<TNumber> left, Pressure<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Pressure<TNumber> left, Pressure<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Pressure<TNumber> left, Pressure<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two pressure values have equal base-unit values.</summary>
    public bool Equals(Pressure<TNumber> other) => _pascals.Equals(other._pascals);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Pressure<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _pascals.GetHashCode();
    /// <summary>Compares two pressure values by their base-unit values.</summary>
    public int CompareTo(Pressure<TNumber> other) => _pascals.CompareTo(other._pascals);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 Pa</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Pressure>(Pressure<TNumber> value) => Si<Pressure>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(PressureUnit unit) => unit switch
    {
        PressureUnit.Pascal => "Pa",
        PressureUnit.Kilopascal => "kPa",
        PressureUnit.Megapascal => "MPa",
        PressureUnit.Bar => "bar",
        PressureUnit.Millibar => "mbar",
        PressureUnit.Atmosphere => "atm",
        PressureUnit.TorrMillimeterHg => "Torr",
        PressureUnit.PoundsPerSquareInch => "psi",
        _ => unit.ToString()
    };
}
