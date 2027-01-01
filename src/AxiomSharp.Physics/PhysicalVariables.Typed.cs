using AxiomSharp.Core.Expressions;
namespace AxiomSharp.Physics;

/// <summary>
/// A variable of a formula that says what it measures. Known values are given with <see cref="Is"/>, which takes only a quantity of
/// this kind; solving for the variable returns an <see cref="SiResult{TKind}"/> in the coherent SI unit.
/// </summary>
/// <typeparam name="TKind">What the variable measures.</typeparam>
public sealed record PhysicalVariable<TKind> : PhysicalVariable
    where TKind : ISiKind
{
    /// <summary>A variable of the kind in its coherent SI unit, which the kind determines.</summary>
    public PhysicalVariable(string name, string symbol, string quantity, Rational? defaultValue = null)
        : this(name, symbol, quantity, PhysicalUnit.SI(TKind.Dimensions), defaultValue) { }

    /// <summary>A variable of the kind with its unit object, which must be the coherent SI unit of the kind.</summary>
    /// <exception cref="ArgumentException">The unit has another dimension or is not the coherent SI unit.</exception>
    public PhysicalVariable(string name, string symbol, string quantity, PhysicalUnit unit, Rational? defaultValue = null)
        : base(name, symbol, quantity, unit, defaultValue)
    {
        if (unit.Dimensions != TKind.Dimensions || unit.Factor != Rational.One || unit.PiPower != 0 || unit.IsAffine)
        {
            throw new ArgumentException($"The variable '{name}' measures a {TKind.Name}: '{unit}' is not its coherent SI unit.", nameof(unit));
        }
    }

    /// <summary>A variable of the kind; <paramref name="unit"/> is the coherent SI unit of the kind, written as text.</summary>
    /// <exception cref="ArgumentException">The unit has another dimension or is not the coherent SI unit.</exception>
    public PhysicalVariable(string name, string symbol, string quantity, string unit, Rational? defaultValue = null)
        : this(name, symbol, quantity, PhysicalUnit.Parse(unit), defaultValue) { }

    /// <summary>
    /// The known value of this variable, <c>u.Is(12.Volts())</c>. A plain number or an expression, which may contain letters,
    /// is in <see cref="PhysicalVariable.UnitSymbol"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">No value is given.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A mass is certainly negative; an expression with letters is taken.</exception>
    public KnownValue Is(Si<TKind> value)
    {
        var given = value.ValueOrNull ?? throw new ArgumentNullException(nameof(value), $"No value is given for the {Quantity} '{Name}'.");
        return typeof(TKind) == typeof(AxiomSharp.Units.Quantities.Mass) && CollisionValues.Number(given) is { IsNegative: true }
            ? throw new ArgumentOutOfRangeException(nameof(value), $"A mass cannot be negative: '{Name}' = {ExpressionText.Factor(given)} {UnitSymbol}.")
            : new(this, given);
    }
}

/// <summary>A variable without a unit, such as a friction coefficient or a refractive index.</summary>
public sealed record DimensionlessVariable : PhysicalVariable
{
    /// <summary>A variable without a unit.</summary>
    public DimensionlessVariable(string name, string symbol, string quantity, Rational? defaultValue = null)
        : base(name, symbol, quantity, PhysicalUnit.One, defaultValue) { }

    /// <summary>The known value of this variable, a number or an expression.</summary>
    /// <exception cref="ArgumentNullException">No value is given.</exception>
    public KnownValue Is(Expression value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value), $"No value is given for the {Quantity} '{Name}'.");
        }

        return new(this, value);
    }

    /// <summary>A result with a unit is not a plain number: this does not compile.</summary>
    [Obsolete("A result with a unit is not a value for a variable without one.", error: true)]
    public KnownValue Is<TKind>(SiResult<TKind> value)
        where TKind : ISiKind
        => throw new NotSupportedException();
}

/// <summary>A variable of a formula together with its value in the coherent SI unit; made with <c>variable.Is(value)</c>.</summary>
public readonly struct KnownValue
{
    private readonly PhysicalVariable? _variable;
    private readonly Expression? _value;

    internal KnownValue(PhysicalVariable variable, Expression value) => (_variable, _value) = (variable, value);

    /// <summary>The variable.</summary>
    public PhysicalVariable Variable => _variable ?? throw new InvalidOperationException("No known value was given (default value).");

    /// <summary>Its value in the coherent SI unit of the variable.</summary>
    public Expression Value => _value ?? throw new InvalidOperationException("No known value was given (default value).");

    /// <inheritdoc/>
    public override string ToString() => _variable is null ? "no value" : $"{_variable.Name} = {ExpressionText.Factor(_value)} {_variable.UnitSymbol}";
}
