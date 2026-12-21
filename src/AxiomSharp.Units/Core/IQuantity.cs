using System.Numerics;

namespace AxiomSharp.Units.Core;

/// <summary>
/// Base interface for all quantities.
/// Supports generic numeric types (double, Rational, Complex, etc.)
/// </summary>
/// <typeparam name="TSelf">The implementing quantity type</typeparam>
/// <typeparam name="TUnit">The unit enumeration type</typeparam>
/// <typeparam name="TNumber">The numeric type (double, Rational, etc.)</typeparam>
public interface IQuantity<TSelf, TUnit, TNumber>
    where TSelf : IQuantity<TSelf, TUnit, TNumber>
    where TUnit : Enum
    where TNumber : INumber<TNumber>
{
    /// <summary>
    /// The numeric value of this quantity in its current unit.
    /// </summary>
    TNumber Value { get; }

    /// <summary>
    /// The unit this quantity is expressed in.
    /// </summary>
    TUnit Unit { get; }

    /// <summary>
    /// The base unit for this quantity type.
    /// </summary>
    TUnit BaseUnit { get; }

    /// <summary>
    /// Converts this quantity to the specified unit.
    /// </summary>
    TSelf ToUnit(TUnit unit);

    /// <summary>
    /// Gets the value of this quantity in the specified unit.
    /// </summary>
    TNumber As(TUnit unit);

    /// <summary>
    /// Gets the value in the base unit.
    /// </summary>
    TNumber AsBaseUnit();
}

/// <summary>
/// Interface for quantities that support arithmetic operations.
/// </summary>
/// <typeparam name="TSelf">The implementing quantity type</typeparam>
/// <typeparam name="TUnit">The unit enumeration type</typeparam>
/// <typeparam name="TNumber">The numeric type</typeparam>
public interface IArithmeticQuantity<TSelf, TUnit, TNumber> : IQuantity<TSelf, TUnit, TNumber>
    where TSelf : IArithmeticQuantity<TSelf, TUnit, TNumber>
    where TUnit : Enum
    where TNumber : INumber<TNumber>
{
    /// <summary>
    /// Adds two quantities of the same type.
    /// </summary>
    TSelf Add(TSelf other);

    /// <summary>
    /// Subtracts one quantity from another.
    /// </summary>
    TSelf Subtract(TSelf other);

    /// <summary>
    /// Multiplies the quantity by a scalar.
    /// </summary>
    TSelf MultiplyBy(TNumber scalar);

    /// <summary>
    /// Divides the quantity by a scalar.
    /// </summary>
    TSelf DivideBy(TNumber scalar);

    /// <summary>
    /// Returns the negated quantity.
    /// </summary>
    TSelf Negate();
}
