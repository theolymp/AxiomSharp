using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Force - derived dimension ML/T².
/// </summary>
public enum ForceUnit
{
    /// <summary>Newton (N); the base unit (values are stored internally in this unit).</summary>
    Newton,
    /// <summary>Kilonewton (kN); 1 kN = $10^{3}$ N.</summary>
    Kilonewton,
    /// <summary>Dyne (dyn); 1 dyn = $10^{-5}$ N.</summary>
    Dyne,
    /// <summary>Kilogram-force (kgf); 1 kgf = 9.80665 N.</summary>
    KilogramForce,
    /// <summary>Pound-force (lbf); 1 lbf = 4.448222 N (value used in code, exact: 4.4482216152605).</summary>
    PoundForce,
    /// <summary>Poundal (pdl); 1 pdl = 0.138255 N (value used in code, exact: 0.138254954376).</summary>
    Poundal,
    /// <summary>Tonne-force (tf); 1 tf = 9806.65 N.</summary>
    TonneForce
}

/// <summary>
/// Represents force quantity (Mass × Acceleration) - derived from Mass and Acceleration.
/// This follows Newton's second law: F = ma
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Force<TNumber> :
    IArithmeticQuantity<Force<TNumber>, ForceUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Force<TNumber>>,
    IFormattable,
    IEquatable<Force<TNumber>>,
    IComparable<Force<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of force (see <see cref="Dimensions.ForceDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.ForceDimension;

    /// <summary>This force as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.ForceDimension);

    /// <summary>The dimension of every force.</summary>
    public static Dimensions QuantityDimensions => Dimensions.ForceDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension force (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Force<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.ForceDimension, "force"), default(Force<TNumber>).BaseUnit);

    private readonly TNumber _newtons;
    private readonly ForceUnit _unit;

    /// <summary>Creates a force from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (N) on construction.</summary>
    public Force(TNumber value, ForceUnit unit)
    {
        _unit = unit;
        _newtons = ToBaseUnit(value, unit);
    }

    private Force(TNumber newtons)
    {
        _newtons = newtons;
        _unit = ForceUnit.Newton;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this force expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this force is expressed in (display unit; the stored value is always in the base unit).</summary>
    public ForceUnit Unit => _unit;
    /// <summary>Gets the base unit of force: <see cref="ForceUnit.Newton"/> (N).</summary>
    public ForceUnit BaseUnit => ForceUnit.Newton;

    /// <summary>Returns this force re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Force<TNumber> ToUnit(ForceUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Force<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Force<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Force<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this force expressed in <paramref name="unit"/>.</summary>
    public TNumber As(ForceUnit unit) => FromBaseUnit(_newtons, unit);
    /// <summary>Gets the numeric value in the base unit (N).</summary>
    public TNumber AsBaseUnit() => _newtons;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another force (base-unit values are added).</summary>
    public Force<TNumber> Add(Force<TNumber> other) => new(_newtons + other._newtons);
    /// <summary>Subtracts another force (base-unit values are subtracted).</summary>
    public Force<TNumber> Subtract(Force<TNumber> other) => new(_newtons - other._newtons);
    /// <summary>Multiplies the force by a scalar.</summary>
    public Force<TNumber> MultiplyBy(TNumber scalar) => new(_newtons * scalar);
    /// <summary>Divides the force by a scalar.</summary>
    public Force<TNumber> DivideBy(TNumber scalar) => new(_newtons / scalar);
    /// <summary>Returns the negated force.</summary>
    public Force<TNumber> Negate() => new(-_newtons);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a force from a value given in newton (N).</summary>
    public static Force<TNumber> FromNewtons(TNumber newtons) => new(newtons, ForceUnit.Newton);
    /// <summary>Creates a force from a value given in kilonewton (kN).</summary>
    public static Force<TNumber> FromKilonewtons(TNumber kilonewtons) => new(kilonewtons, ForceUnit.Kilonewton);
    /// <summary>Creates a force from a value given in pound-force (lbf).</summary>
    public static Force<TNumber> FromPoundsForce(TNumber poundsForce) => new(poundsForce, ForceUnit.PoundForce);

    #endregion

    #region Properties

    /// <summary>Gets the value of this force in newton (N).</summary>
    public TNumber Newtons => As(ForceUnit.Newton);
    /// <summary>Gets the value of this force in kilonewton (kN).</summary>
    public TNumber Kilonewtons => As(ForceUnit.Kilonewton);
    /// <summary>Gets the value of this force in pound-force (lbf).</summary>
    public TNumber PoundsForce => As(ForceUnit.PoundForce);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(ForceUnit unit) => TypedUnits.Factor<TNumber, ForceUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, ForceUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber newtons, ForceUnit unit) => newtons / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Physics Relationships!

    /// <summary>
    /// Get Mass from Force / Acceleration.
    /// From F = ma, we get m = F/a
    /// </summary>
    public static Mass<TNumber> operator /(Force<TNumber> force, Acceleration<TNumber> acceleration)
    {
        return Mass<TNumber>.FromKilograms(force._newtons / acceleration.MetersPerSecondSquared);
    }

    /// <summary>
    /// Get Acceleration from Force / Mass.
    /// From F = ma, we get a = F/m
    /// </summary>
    public static Acceleration<TNumber> operator /(Force<TNumber> force, Mass<TNumber> mass)
    {
        return Acceleration<TNumber>.FromMetersPerSecondSquared(force._newtons / mass.Kilograms);
    }

    /// <summary>
    /// Get Energy from Force * Length.
    /// Work = Force × Distance
    /// </summary>
    public static Energy<TNumber> operator *(Force<TNumber> force, Length<TNumber> length)
    {
        return Energy<TNumber>.FromJoules(force._newtons * length.Meters);
    }

    /// <summary>
    /// Get Energy from Length * Force.
    /// </summary>
    public static Energy<TNumber> operator *(Length<TNumber> length, Force<TNumber> force)
    {
        return force * length;
    }

    /// <summary>
    /// Get Pressure from Force / Area.
    /// P = F / A
    /// </summary>
    public static Pressure<TNumber> operator /(Force<TNumber> force, Area<TNumber> area)
    {
        return Pressure<TNumber>.FromPascals(force._newtons / area.SquareMeters);
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two force values (in the base unit).</summary>
    public static Force<TNumber> operator +(Force<TNumber> left, Force<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right force from the left one (in the base unit).</summary>
    public static Force<TNumber> operator -(Force<TNumber> left, Force<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a force by a scalar.</summary>
    public static Force<TNumber> operator *(Force<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a force.</summary>
    public static Force<TNumber> operator *(TNumber left, Force<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a force by a scalar.</summary>
    public static Force<TNumber> operator /(Force<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two force values: $q = a / b$.</summary>
    public static TNumber operator /(Force<TNumber> left, Force<TNumber> right) => left._newtons / right._newtons;
    /// <summary>Unary minus: the negated force.</summary>
    public static Force<TNumber> operator -(Force<TNumber> force) => force.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Force<TNumber> left, Force<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Force<TNumber> left, Force<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Force<TNumber> left, Force<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Force<TNumber> left, Force<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Force<TNumber> left, Force<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Force<TNumber> left, Force<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two force values have equal base-unit values.</summary>
    public bool Equals(Force<TNumber> other) => _newtons.Equals(other._newtons);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Force<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _newtons.GetHashCode();
    /// <summary>Compares two force values by their base-unit values.</summary>
    public int CompareTo(Force<TNumber> other) => _newtons.CompareTo(other._newtons);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 N</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Force>(Force<TNumber> value) => Si<Force>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(ForceUnit unit) => unit switch
    {
        ForceUnit.Newton => "N",
        ForceUnit.Kilonewton => "kN",
        ForceUnit.Dyne => "dyn",
        ForceUnit.KilogramForce => "kgf",
        ForceUnit.PoundForce => "lbf",
        ForceUnit.Poundal => "pdl",
        ForceUnit.TonneForce => "tf",
        _ => unit.ToString()
    };
}
