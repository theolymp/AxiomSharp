namespace AxiomSharp.Circuits;

/// <summary>The answer to a yes-or-no question that is decided exactly or not at all.</summary>
public enum PropertyVerdict
{
    /// <summary>It could not be decided: letters whose sign matters, or a part that is not algebraic.</summary>
    Undecided,

    /// <summary>The property holds (identically, when the values carry letters).</summary>
    Yes,

    /// <summary>The property does not hold (not identically, when the values carry letters).</summary>
    No,
}

/// <summary>
/// An impedance $Z = R + jX$ in ohms at one frequency, or an open circuit ($Y = 0$). A resistance converts on its own:
/// <c>ComplexImpedance z = 100.Ohms();</c> plain numbers mean ohms.
/// </summary>
public readonly record struct ComplexImpedance
{
    private readonly ComplexExpression? _value;
    private readonly bool _open;

    private ComplexImpedance(ComplexExpression? value, bool open) => (_value, _open) = (value, open);

    private ComplexImpedance(Si<ElectricResistance> resistance) : this(ComplexExpression.FromReal(resistance.Value), false) { }

    /// <summary>The open circuit: no current whatever the voltage.</summary>
    public static ComplexImpedance Open => new(null, true);

    /// <summary>A resistance and a reactance, $R + jX$.</summary>
    public static ComplexImpedance Of(Si<ElectricResistance> resistance, Si<ElectricResistance> reactance) =>
        new(new ComplexExpression(resistance.Value, reactance.Value), false);

    /// <summary>Whether this is the open circuit.</summary>
    public bool IsOpen => _open;

    /// <summary>$R + jX$ in ohms.</summary>
    /// <exception cref="InvalidOperationException">The impedance is open or was never given.</exception>
    public ComplexExpression Value =>
        _value ?? throw new InvalidOperationException(_open ? "An open circuit has no finite impedance." : "No impedance was given (default value).");

    /// <summary>A resistance in ohms.</summary>
    public static implicit operator ComplexImpedance(int ohms) => new((Si<ElectricResistance>)ohms);

    /// <summary>A resistance in ohms.</summary>
    public static implicit operator ComplexImpedance(Rational ohms) => new((Si<ElectricResistance>)ohms);

    /// <summary>A resistance in ohms.</summary>
    public static implicit operator ComplexImpedance(Expression ohms) => new((Si<ElectricResistance>)ohms);

    /// <summary>A resistance given as a quantity.</summary>
    public static implicit operator ComplexImpedance(Quantity resistance) => new((Si<ElectricResistance>)resistance);

    /// <summary>A resistance.</summary>
    public static implicit operator ComplexImpedance(ElectricResistance<double> resistance) => new((Si<ElectricResistance>)resistance);

    /// <summary>A resistance.</summary>
    public static implicit operator ComplexImpedance(ElectricResistance<Rational> resistance) => new((Si<ElectricResistance>)resistance);

    /// <summary>A resistance.</summary>
    public static implicit operator ComplexImpedance(ElectricResistance<decimal> resistance) => new((Si<ElectricResistance>)resistance);

    /// <summary>$R + jX$ in ohms.</summary>
    public static implicit operator ComplexImpedance(ComplexExpression ohms)
    {
        ArgumentNullException.ThrowIfNull(ohms);
        return new(ohms, false);
    }

    /// <inheritdoc/>
    public override string ToString() => _open ? "open" : _value is null ? "not given" : $"{_value} Ω";
}
