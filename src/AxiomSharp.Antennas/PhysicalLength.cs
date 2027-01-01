using AxiomSharp.Core.Expressions;
namespace AxiomSharp.Antennas;

/// <summary>
/// A length with its unit, for the sizes, spacings and positions that are otherwise counted in wavelengths. It converts from
/// the typed quantities and from a <see cref="Quantity"/>, but never from a plain number, which keeps meaning wavelengths.
/// </summary>
public readonly struct PhysicalLength : IEquatable<PhysicalLength>
{
    private readonly Expression? _metres;

    private PhysicalLength(Si<LengthKind> length) => _metres = length.Value;

    /// <summary>The length in metres.</summary>
    /// <exception cref="InvalidOperationException">No length was given.</exception>
    public Expression Metres => _metres ?? throw new InvalidOperationException("No length was given (default value).");

    /// <summary>A typed length.</summary>
    public static implicit operator PhysicalLength(Length<double> length) => new(length);

    /// <summary>A typed length.</summary>
    public static implicit operator PhysicalLength(Length<Rational> length) => new(length);

    /// <summary>A typed length.</summary>
    public static implicit operator PhysicalLength(Length<decimal> length) => new(length);

    /// <summary>A quantity of the dimension length.</summary>
    /// <exception cref="ArgumentException">The quantity is not a length.</exception>
    public static implicit operator PhysicalLength(Quantity quantity) => new(quantity);

    /// <inheritdoc/>
    public bool Equals(PhysicalLength other) => Equals(_metres, other._metres);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PhysicalLength other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _metres?.GetHashCode() ?? 0;

    /// <summary>Whether both are the same value.</summary>
    public static bool operator ==(PhysicalLength left, PhysicalLength right) => left.Equals(right);

    /// <summary>Whether the values differ.</summary>
    public static bool operator !=(PhysicalLength left, PhysicalLength right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString() => _metres is null ? "no length" : $"{ExpressionText.Factor(_metres)} m";
}
