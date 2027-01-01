using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Power - derived dimension ML²T⁻³.
/// </summary>
public enum PowerUnit
{
    /// <summary>Watt (W); the base unit (values are stored internally in this unit).</summary>
    Watt,
    /// <summary>Milliwatt (mW); 1 mW = $10^{-3}$ W.</summary>
    Milliwatt,
    /// <summary>Kilowatt (kW); 1 kW = $10^{3}$ W.</summary>
    Kilowatt,
    /// <summary>Megawatt (MW); 1 MW = $10^{6}$ W.</summary>
    Megawatt,
    /// <summary>Gigawatt (GW); 1 GW = $10^{9}$ W.</summary>
    Gigawatt,
    /// <summary>Microwatt (μW); 1 μW = $10^{-6}$ W.</summary>
    Microwatt,
    /// <summary>Horsepower (hp); 1 hp = 745.69987158227022 W.</summary>
    Horsepower
}

/// <summary>
/// Represents power quantity - derived quantity.
/// P = V × I (Electrical power)
/// P = E / t (Energy per unit time)
/// P = F × v (Force times velocity)
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Power<TNumber> :
    IArithmeticQuantity<Power<TNumber>, PowerUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Power<TNumber>>,
    IFormattable,
    IEquatable<Power<TNumber>>,
    IComparable<Power<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of power (see <see cref="Dimensions.PowerDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.PowerDimension;

    /// <summary>This power as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.PowerDimension);

    /// <summary>The dimension of every power.</summary>
    public static Dimensions QuantityDimensions => Dimensions.PowerDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension power (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Power<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.PowerDimension, "power"), default(Power<TNumber>).BaseUnit);

    private readonly TNumber _watts;
    private readonly PowerUnit _unit;

    /// <summary>Creates a power from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (W) on construction.</summary>
    public Power(TNumber value, PowerUnit unit)
    {
        _unit = unit;
        _watts = ToBaseUnit(value, unit);
    }

    private Power(TNumber watts)
    {
        _watts = watts;
        _unit = PowerUnit.Watt;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this power expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this power is expressed in (display unit; the stored value is always in the base unit).</summary>
    public PowerUnit Unit => _unit;
    /// <summary>Gets the base unit of power: <see cref="PowerUnit.Watt"/> (W).</summary>
    public PowerUnit BaseUnit => PowerUnit.Watt;

    /// <summary>Returns this power re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Power<TNumber> ToUnit(PowerUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Power<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Power<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Power<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this power expressed in <paramref name="unit"/>.</summary>
    public TNumber As(PowerUnit unit) => FromBaseUnit(_watts, unit);
    /// <summary>Gets the numeric value in the base unit (W).</summary>
    public TNumber AsBaseUnit() => _watts;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another power (base-unit values are added).</summary>
    public Power<TNumber> Add(Power<TNumber> other) => new(_watts + other._watts);
    /// <summary>Subtracts another power (base-unit values are subtracted).</summary>
    public Power<TNumber> Subtract(Power<TNumber> other) => new(_watts - other._watts);
    /// <summary>Multiplies the power by a scalar.</summary>
    public Power<TNumber> MultiplyBy(TNumber scalar) => new(_watts * scalar);
    /// <summary>Divides the power by a scalar.</summary>
    public Power<TNumber> DivideBy(TNumber scalar) => new(_watts / scalar);
    /// <summary>Returns the negated power.</summary>
    public Power<TNumber> Negate() => new(-_watts);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a power from a value given in watt (W).</summary>
    public static Power<TNumber> FromWatts(TNumber watts) => new(watts, PowerUnit.Watt);
    /// <summary>Creates a power from a value given in kilowatt (kW).</summary>
    public static Power<TNumber> FromKilowatts(TNumber kilowatts) => new(kilowatts, PowerUnit.Kilowatt);
    /// <summary>Creates a power from a value given in horsepower (hp).</summary>
    public static Power<TNumber> FromHorsepower(TNumber horsepower) => new(horsepower, PowerUnit.Horsepower);

    #endregion

    #region Properties

    /// <summary>Gets the value of this power in watt (W).</summary>
    public TNumber Watts => As(PowerUnit.Watt);
    /// <summary>Gets the value of this power in kilowatt (kW).</summary>
    public TNumber Kilowatts => As(PowerUnit.Kilowatt);
    /// <summary>Gets the value of this power in horsepower (hp).</summary>
    public TNumber Horsepower => As(PowerUnit.Horsepower);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(PowerUnit unit) => TypedUnits.Factor<TNumber, PowerUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, PowerUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber watts, PowerUnit unit) => watts / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Physics!

    /// <summary>
    /// Get Energy from Power * Duration.
    /// E = P × t
    /// </summary>
    public static Energy<TNumber> operator *(Power<TNumber> power, Duration<TNumber> time)
    {
        return Energy<TNumber>.FromJoules(power._watts * time.Seconds);
    }

    /// <summary>
    /// Get Energy from Duration * Power.
    /// </summary>
    public static Energy<TNumber> operator *(Duration<TNumber> time, Power<TNumber> power)
    {
        return power * time;
    }

    /// <summary>
    /// Get ElectricCurrent from Power / ElectricPotential.
    /// From P = V×I, we get I = P/V
    /// </summary>
    public static ElectricCurrent<TNumber> operator /(Power<TNumber> power, ElectricPotential<TNumber> voltage)
    {
        return ElectricCurrent<TNumber>.FromAmperes(power._watts / voltage.Volts);
    }

    /// <summary>
    /// Get ElectricPotential from Power / ElectricCurrent.
    /// From P = V×I, we get V = P/I
    /// </summary>
    public static ElectricPotential<TNumber> operator /(Power<TNumber> power, ElectricCurrent<TNumber> current)
    {
        return ElectricPotential<TNumber>.FromVolts(power._watts / current.Amperes);
    }

    /// <summary>
    /// Get Duration from Energy / Power.
    /// From E = P×t, we get t = E/P
    /// </summary>
    public static Duration<TNumber> operator /(Energy<TNumber> energy, Power<TNumber> power)
    {
        return Duration<TNumber>.FromSeconds(energy.Joules / power._watts);
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two power values (in the base unit).</summary>
    public static Power<TNumber> operator +(Power<TNumber> left, Power<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right power from the left one (in the base unit).</summary>
    public static Power<TNumber> operator -(Power<TNumber> left, Power<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a power by a scalar.</summary>
    public static Power<TNumber> operator *(Power<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a power.</summary>
    public static Power<TNumber> operator *(TNumber left, Power<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a power by a scalar.</summary>
    public static Power<TNumber> operator /(Power<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two power values: $q = a / b$.</summary>
    public static TNumber operator /(Power<TNumber> left, Power<TNumber> right) => left._watts / right._watts;
    /// <summary>Unary minus: the negated power.</summary>
    public static Power<TNumber> operator -(Power<TNumber> power) => power.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Power<TNumber> left, Power<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Power<TNumber> left, Power<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Power<TNumber> left, Power<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Power<TNumber> left, Power<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Power<TNumber> left, Power<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Power<TNumber> left, Power<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two power values have equal base-unit values.</summary>
    public bool Equals(Power<TNumber> other) => _watts.Equals(other._watts);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Power<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _watts.GetHashCode();
    /// <summary>Compares two power values by their base-unit values.</summary>
    public int CompareTo(Power<TNumber> other) => _watts.CompareTo(other._watts);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 W</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Power>(Power<TNumber> value) => Si<Power>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(PowerUnit unit) => unit switch
    {
        PowerUnit.Watt => "W",
        PowerUnit.Milliwatt => "mW",
        PowerUnit.Kilowatt => "kW",
        PowerUnit.Megawatt => "MW",
        PowerUnit.Gigawatt => "GW",
        PowerUnit.Microwatt => "μW",
        PowerUnit.Horsepower => "hp",
        _ => unit.ToString()
    };
}
