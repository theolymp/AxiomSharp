using System.Numerics;

namespace AxiomSharp.Chemistry;

/// <summary>
/// How much of a substance is there: an amount of substance (<c>2.Moles()</c>) or a mass (<c>4.Grams()</c>), turned into mol
/// with the molar mass of the substance. A plain number or an expression means mol. Other quantities do not convert.
/// </summary>
public readonly struct ReactantAmount
{
    private readonly Expression? _moles;
    private readonly Expression? _kilograms;

    private ReactantAmount(Expression? moles, Expression? kilograms) => (_moles, _kilograms) = (moles, kilograms);

    private static ReactantAmount Amount(Si<AmountOfSubstance> n) => new(n.Value, null);

    private static ReactantAmount OfMass(Si<Mass> m) => new(null, m.Value);

    internal Expression Moles(ChemicalFormula species, (Element Element, Si<MolarMass> Weight)[] weights) =>
        _moles ?? (_kilograms is { } m
            ? (m / species.MolarMass(weights).Value).Tidy()
            : throw new ArgumentException($"No amount of {species} was given (default value)."));

    /// <summary>An amount in mol, possibly with letters.</summary>
    public static implicit operator ReactantAmount(Expression moles) => Amount(moles);

    /// <summary>A quantity of dimension mass or amount of substance.</summary>
    /// <exception cref="ArgumentException">Another dimension.</exception>
    public static implicit operator ReactantAmount(Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        return quantity.Unit.Dimensions == Dimensions.MassDimension ? OfMass(quantity)
            : quantity.Unit.Dimensions == Dimensions.AmountOfSubstanceDimension ? Amount(quantity)
            : throw new ArgumentException($"{quantity} is neither a mass nor an amount of substance.", nameof(quantity));
    }

    /// <summary>An amount of substance computed before.</summary>
    public static implicit operator ReactantAmount(SiResult<AmountOfSubstance> amount) => Amount(amount);

    /// <summary>A mass computed before.</summary>
    public static implicit operator ReactantAmount(SiResult<Mass> mass) => OfMass(mass);

    /// <summary>A number of mol.</summary>
    public static implicit operator ReactantAmount(int moles) => Amount(moles);

    /// <summary>A number of mol.</summary>
    public static implicit operator ReactantAmount(long moles) => Amount(moles);

    /// <summary>A number of mol.</summary>
    public static implicit operator ReactantAmount(BigInteger moles) => Amount(moles);

    /// <summary>A number of mol.</summary>
    public static implicit operator ReactantAmount(Rational moles) => Amount(moles);

    /// <summary>A number of mol.</summary>
    public static implicit operator ReactantAmount(decimal moles) => Amount(moles);

    /// <summary>A number of mol.</summary>
    public static implicit operator ReactantAmount(double moles) => Amount(moles);

    /// <summary>A number of mol.</summary>
    public static implicit operator ReactantAmount(float moles) => Amount(moles);

    /// <summary>An amount of substance.</summary>
    public static implicit operator ReactantAmount(AmountOfSubstance<double> value) => Amount(value);

    /// <summary>An amount of substance.</summary>
    public static implicit operator ReactantAmount(AmountOfSubstance<decimal> value) => Amount(value);

    /// <summary>An amount of substance.</summary>
    public static implicit operator ReactantAmount(AmountOfSubstance<Rational> value) => Amount(value);

    /// <summary>A mass.</summary>
    public static implicit operator ReactantAmount(Mass<double> value) => OfMass(value);

    /// <summary>A mass.</summary>
    public static implicit operator ReactantAmount(Mass<decimal> value) => OfMass(value);

    /// <summary>A mass.</summary>
    public static implicit operator ReactantAmount(Mass<Rational> value) => OfMass(value);
}
