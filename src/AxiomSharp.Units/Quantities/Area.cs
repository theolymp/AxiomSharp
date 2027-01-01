using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Area - derived dimension L².
/// </summary>
public enum AreaUnit
{
    /// <summary>Square Meter (m²); the base unit (values are stored internally in this unit).</summary>
    SquareMeter,
    /// <summary>Square Kilometer (km²); 1 km² = $10^{6}$ m².</summary>
    SquareKilometer,
    /// <summary>Square Centimeter (cm²); 1 cm² = $10^{-4}$ m².</summary>
    SquareCentimeter,
    /// <summary>Square Millimeter (mm²); 1 mm² = $10^{-6}$ m².</summary>
    SquareMillimeter,
    /// <summary>Square Foot (ft²); 1 ft² = 0.092903 m² (value used in code, exact: $0.3048^2 = 0.09290304$).</summary>
    SquareFoot,
    /// <summary>Square Inch (in²); 1 in² = 0.00064516 m².</summary>
    SquareInch,
    /// <summary>Hectare (ha); 1 ha = $10^{4}$ m².</summary>
    Hectare,
    /// <summary>Acre (ac); 1 ac = 4046.86 m² (value used in code, exact: 4046.8564224).</summary>
    Acre
}

/// <summary>
/// Represents area quantity (Length²) - derived from Length × Length.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Area<TNumber> :
    IArithmeticQuantity<Area<TNumber>, AreaUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Area<TNumber>>,
    IFormattable,
    IEquatable<Area<TNumber>>,
    IComparable<Area<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    private readonly TNumber _squareMeters;
    private readonly AreaUnit _unit;

    /// <summary>Creates a area from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (m²) on construction.</summary>
    public Area(TNumber value, AreaUnit unit)
    {
        _unit = unit;
        _squareMeters = ToBaseUnit(value, unit);
    }

    private Area(TNumber squareMeters)
    {
        _squareMeters = squareMeters;
        _unit = AreaUnit.SquareMeter;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this area expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this area is expressed in (display unit; the stored value is always in the base unit).</summary>
    public AreaUnit Unit => _unit;
    /// <summary>Gets the base unit of area: <see cref="AreaUnit.SquareMeter"/> (m²).</summary>
    public AreaUnit BaseUnit => AreaUnit.SquareMeter;

    /// <summary>Returns this area re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Area<TNumber> ToUnit(AreaUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Area<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Area<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Area<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this area expressed in <paramref name="unit"/>.</summary>
    public TNumber As(AreaUnit unit) => FromBaseUnit(_squareMeters, unit);
    /// <summary>Gets the numeric value in the base unit (m²).</summary>
    public TNumber AsBaseUnit() => _squareMeters;


    #endregion

    #region IDimensional Implementation

    /// <summary>Gets the SI dimension exponents of area.</summary>
    public Dimensions GetDimensions() => Dimensions.AreaDimension;

    /// <summary>This area as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.AreaDimension);

    /// <summary>The dimension of every area.</summary>
    public static Dimensions QuantityDimensions => Dimensions.AreaDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension area (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Area<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.AreaDimension, "area"), default(Area<TNumber>).BaseUnit);


    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another area (base-unit values are added).</summary>
    public Area<TNumber> Add(Area<TNumber> other) => new(_squareMeters + other._squareMeters);
    /// <summary>Subtracts another area (base-unit values are subtracted).</summary>
    public Area<TNumber> Subtract(Area<TNumber> other) => new(_squareMeters - other._squareMeters);
    /// <summary>Multiplies the area by a scalar.</summary>
    public Area<TNumber> MultiplyBy(TNumber scalar) => new(_squareMeters * scalar);
    /// <summary>Divides the area by a scalar.</summary>
    public Area<TNumber> DivideBy(TNumber scalar) => new(_squareMeters / scalar);
    /// <summary>Returns the negated area.</summary>
    public Area<TNumber> Negate() => new(-_squareMeters);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a area from a value given in square meter (m²).</summary>
    public static Area<TNumber> FromSquareMeters(TNumber squareMeters) => new(squareMeters, AreaUnit.SquareMeter);
    /// <summary>Creates a area from a value given in square foot (ft²).</summary>
    public static Area<TNumber> FromSquareFeet(TNumber squareFeet) => new(squareFeet, AreaUnit.SquareFoot);
    /// <summary>Creates a area from a value given in hectare (ha).</summary>
    public static Area<TNumber> FromHectares(TNumber hectares) => new(hectares, AreaUnit.Hectare);

    #endregion

    #region Properties

    /// <summary>Gets the value of this area in square meter (m²).</summary>
    public TNumber SquareMeters => As(AreaUnit.SquareMeter);
    /// <summary>Gets the value of this area in square foot (ft²).</summary>
    public TNumber SquareFeet => As(AreaUnit.SquareFoot);
    /// <summary>Gets the value of this area in hectare (ha).</summary>
    public TNumber Hectares => As(AreaUnit.Hectare);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(AreaUnit unit) => TypedUnits.Factor<TNumber, AreaUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, AreaUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber squareMeters, AreaUnit unit) => squareMeters / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Geometry!

    /// <summary>
    /// Get Volume from Area * Length.
    /// V = A × h (Volume = Area × Height)
    /// </summary>
    public static Volume<TNumber> operator *(Area<TNumber> area, Length<TNumber> length)
    {
        return Volume<TNumber>.FromCubicMeters(area._squareMeters * length.Meters);
    }

    /// <summary>
    /// Get Volume from Length * Area.
    /// </summary>
    public static Volume<TNumber> operator *(Length<TNumber> length, Area<TNumber> area)
    {
        return area * length;
    }

    #endregion

    #region Operators

    /// <summary>Adds two area values (in the base unit).</summary>
    public static Area<TNumber> operator +(Area<TNumber> left, Area<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right area from the left one (in the base unit).</summary>
    public static Area<TNumber> operator -(Area<TNumber> left, Area<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a area by a scalar.</summary>
    public static Area<TNumber> operator *(Area<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a area.</summary>
    public static Area<TNumber> operator *(TNumber left, Area<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a area by a scalar.</summary>
    public static Area<TNumber> operator /(Area<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two area values: $q = a / b$.</summary>
    public static TNumber operator /(Area<TNumber> left, Area<TNumber> right) => left._squareMeters / right._squareMeters;
    /// <summary>Unary minus: the negated area.</summary>
    public static Area<TNumber> operator -(Area<TNumber> area) => area.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Area<TNumber> left, Area<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Area<TNumber> left, Area<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Area<TNumber> left, Area<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Area<TNumber> left, Area<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Area<TNumber> left, Area<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Area<TNumber> left, Area<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two area values have equal base-unit values.</summary>
    public bool Equals(Area<TNumber> other) => _squareMeters.Equals(other._squareMeters);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Area<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _squareMeters.GetHashCode();
    /// <summary>Compares two area values by their base-unit values.</summary>
    public int CompareTo(Area<TNumber> other) => _squareMeters.CompareTo(other._squareMeters);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 m²</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Area>(Area<TNumber> value) => Si<Area>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(AreaUnit unit) => unit switch
    {
        AreaUnit.SquareMeter => "m²",
        AreaUnit.SquareKilometer => "km²",
        AreaUnit.SquareCentimeter => "cm²",
        AreaUnit.SquareMillimeter => "mm²",
        AreaUnit.SquareFoot => "ft²",
        AreaUnit.SquareInch => "in²",
        AreaUnit.Hectare => "ha",
        AreaUnit.Acre => "ac",
        _ => unit.ToString()
    };
}
