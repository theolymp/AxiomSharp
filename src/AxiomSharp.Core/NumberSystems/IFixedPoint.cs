#nullable enable

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Common interface for fixed-point number implementations.
/// </summary>
public interface IFixedPoint<TSelf> :
    IComparable<TSelf>,
    IEquatable<TSelf>,
    IFormattable
    where TSelf : IFixedPoint<TSelf>
{
    /// <summary>
    /// Gets the number of decimal places.
    /// </summary>
    byte DecimalPlaces { get; }

    /// <summary>
    /// Converts to decimal representation.
    /// </summary>
    decimal ToDecimal();

    /// <summary>
    /// Converts to double representation.
    /// </summary>
    double ToDouble();

    /// <summary>
    /// Creates from a decimal value.
    /// </summary>
    static abstract TSelf FromDecimal(decimal value, byte decimalPlaces);

    /// <summary>
    /// Creates from a double value.
    /// </summary>
    static abstract TSelf FromDouble(double value, byte decimalPlaces);

    /// <summary>
    /// Returns zero with specified decimal places.
    /// </summary>
    static abstract TSelf Zero(byte decimalPlaces);

    /// <summary>
    /// Returns one with specified decimal places.
    /// </summary>
    static abstract TSelf One(byte decimalPlaces);
}
