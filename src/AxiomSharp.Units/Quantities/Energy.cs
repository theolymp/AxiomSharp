using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Energy - derived dimension ML²/T².
/// </summary>
public enum EnergyUnit
{
    /// <summary>Joule (J); the base unit (values are stored internally in this unit).</summary>
    Joule,
    /// <summary>Kilojoule (kJ); 1 kJ = $10^{3}$ J.</summary>
    Kilojoule,
    /// <summary>Megajoule (MJ); 1 MJ = $10^{6}$ J.</summary>
    Megajoule,
    /// <summary>Calorie (cal); 1 cal = 4.184 J.</summary>
    Calorie,
    /// <summary>Kilocalorie (kcal); 1 kcal = 4184 J.</summary>
    Kilocalorie,
    /// <summary>Watt-hour (Wh); 1 Wh = 3600 J.</summary>
    WattHour,
    /// <summary>Kilowatt-hour (kWh); 1 kWh = 3600000 J.</summary>
    KilowattHour,
    /// <summary>Electron volt (eV); 1 eV = $1.602176634\times10^{-19}$ J.</summary>
    ElectronVolt,
    /// <summary>British thermal unit (BTU); 1 BTU = 1055.06 J (value used in code, IT definition: 1055.05585262).</summary>
    BritishThermalUnit,
    /// <summary>Erg (erg); 1 erg = $10^{-7}$ J.</summary>
    Erg
}

/// <summary>
/// Represents energy quantity (Force × Length or Power × Duration) - derived quantity.
/// Work = Force × Distance, Energy = Power × Time
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Energy<TNumber> :
    IArithmeticQuantity<Energy<TNumber>, EnergyUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Energy<TNumber>>,
    IFormattable,
    IEquatable<Energy<TNumber>>,
    IComparable<Energy<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of energy (see <see cref="Dimensions.EnergyDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.EnergyDimension;

    /// <summary>This energy as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.EnergyDimension);

    /// <summary>The dimension of every energy.</summary>
    public static Dimensions QuantityDimensions => Dimensions.EnergyDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension energy (in any unit) to this type, expressed in the SI unit.</summary>
    /// <remarks>
    /// Energy and torque have the same dimension $M L^2 T^{-2}$ and are not told apart here: a computed work $F\cdot s$
    /// carries the unit N·m just like a torque, so rejecting that unit would reject correct energies. Parameters of type
    /// <c>Si&lt;Energy&gt;</c> and <c>Si&lt;Torque&gt;</c> are stricter and judge a quantity by its unit.
    /// </remarks>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Energy<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.EnergyDimension, "energy"), default(Energy<TNumber>).BaseUnit);

    private readonly TNumber _joules;
    private readonly EnergyUnit _unit;

    /// <summary>Creates a energy from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (J) on construction.</summary>
    public Energy(TNumber value, EnergyUnit unit)
    {
        _unit = unit;
        _joules = ToBaseUnit(value, unit);
    }

    private Energy(TNumber joules)
    {
        _joules = joules;
        _unit = EnergyUnit.Joule;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this energy expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this energy is expressed in (display unit; the stored value is always in the base unit).</summary>
    public EnergyUnit Unit => _unit;
    /// <summary>Gets the base unit of energy: <see cref="EnergyUnit.Joule"/> (J).</summary>
    public EnergyUnit BaseUnit => EnergyUnit.Joule;

    /// <summary>Returns this energy re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Energy<TNumber> ToUnit(EnergyUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Energy<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Energy<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Energy<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this energy expressed in <paramref name="unit"/>.</summary>
    public TNumber As(EnergyUnit unit) => FromBaseUnit(_joules, unit);
    /// <summary>Gets the numeric value in the base unit (J).</summary>
    public TNumber AsBaseUnit() => _joules;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another energy (base-unit values are added).</summary>
    public Energy<TNumber> Add(Energy<TNumber> other) => new(_joules + other._joules);
    /// <summary>Subtracts another energy (base-unit values are subtracted).</summary>
    public Energy<TNumber> Subtract(Energy<TNumber> other) => new(_joules - other._joules);
    /// <summary>Multiplies the energy by a scalar.</summary>
    public Energy<TNumber> MultiplyBy(TNumber scalar) => new(_joules * scalar);
    /// <summary>Divides the energy by a scalar.</summary>
    public Energy<TNumber> DivideBy(TNumber scalar) => new(_joules / scalar);
    /// <summary>Returns the negated energy.</summary>
    public Energy<TNumber> Negate() => new(-_joules);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a energy from a value given in joule (J).</summary>
    public static Energy<TNumber> FromJoules(TNumber joules) => new(joules, EnergyUnit.Joule);
    /// <summary>Creates a energy from a value given in kilojoule (kJ).</summary>
    public static Energy<TNumber> FromKilojoules(TNumber kilojoules) => new(kilojoules, EnergyUnit.Kilojoule);
    /// <summary>Creates a energy from a value given in kilowatt-hour (kWh).</summary>
    public static Energy<TNumber> FromKilowattHours(TNumber kilowattHours) => new(kilowattHours, EnergyUnit.KilowattHour);

    #endregion

    #region Properties

    /// <summary>Gets the value of this energy in joule (J).</summary>
    public TNumber Joules => As(EnergyUnit.Joule);
    /// <summary>Gets the value of this energy in kilojoule (kJ).</summary>
    public TNumber Kilojoules => As(EnergyUnit.Kilojoule);
    /// <summary>Gets the value of this energy in kilowatt-hour (kWh).</summary>
    public TNumber KilowattHours => As(EnergyUnit.KilowattHour);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(EnergyUnit unit) => TypedUnits.Factor<TNumber, EnergyUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, EnergyUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber joules, EnergyUnit unit) => joules / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Physics Relationships!

    /// <summary>
    /// Get Force from Energy / Length.
    /// From Work = Force × Distance, we get Force = Work/Distance
    /// </summary>
    public static Force<TNumber> operator /(Energy<TNumber> energy, Length<TNumber> length)
    {
        return Force<TNumber>.FromNewtons(energy._joules / length.Meters);
    }

    /// <summary>
    /// Get Length from Energy / Force.
    /// From Work = Force × Distance, we get Distance = Work/Force
    /// </summary>
    public static Length<TNumber> operator /(Energy<TNumber> energy, Force<TNumber> force)
    {
        return Length<TNumber>.FromMeters(energy._joules / force.Newtons);
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two energy values (in the base unit).</summary>
    public static Energy<TNumber> operator +(Energy<TNumber> left, Energy<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right energy from the left one (in the base unit).</summary>
    public static Energy<TNumber> operator -(Energy<TNumber> left, Energy<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a energy by a scalar.</summary>
    public static Energy<TNumber> operator *(Energy<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a energy.</summary>
    public static Energy<TNumber> operator *(TNumber left, Energy<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a energy by a scalar.</summary>
    public static Energy<TNumber> operator /(Energy<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two energy values: $q = a / b$.</summary>
    public static TNumber operator /(Energy<TNumber> left, Energy<TNumber> right) => left._joules / right._joules;
    /// <summary>Unary minus: the negated energy.</summary>
    public static Energy<TNumber> operator -(Energy<TNumber> energy) => energy.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Energy<TNumber> left, Energy<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Energy<TNumber> left, Energy<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Energy<TNumber> left, Energy<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Energy<TNumber> left, Energy<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Energy<TNumber> left, Energy<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Energy<TNumber> left, Energy<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two energy values have equal base-unit values.</summary>
    public bool Equals(Energy<TNumber> other) => _joules.Equals(other._joules);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Energy<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _joules.GetHashCode();
    /// <summary>Compares two energy values by their base-unit values.</summary>
    public int CompareTo(Energy<TNumber> other) => _joules.CompareTo(other._joules);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 J</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Energy>(Energy<TNumber> value) => Si<Energy>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(EnergyUnit unit) => unit switch
    {
        EnergyUnit.Joule => "J",
        EnergyUnit.Kilojoule => "kJ",
        EnergyUnit.Megajoule => "MJ",
        EnergyUnit.Calorie => "cal",
        EnergyUnit.Kilocalorie => "kcal",
        EnergyUnit.WattHour => "Wh",
        EnergyUnit.KilowattHour => "kWh",
        EnergyUnit.ElectronVolt => "eV",
        EnergyUnit.BritishThermalUnit => "BTU",
        EnergyUnit.Erg => "erg",
        _ => unit.ToString()
    };
}
