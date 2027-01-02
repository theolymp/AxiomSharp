namespace AxiomSharp.Circuits;

/// <summary>Whether base values belong to a single-phase or a three-phase system.</summary>
public enum PhaseSystem
{
    /// <summary>Not chosen (the default value).</summary>
    Undetermined,

    /// <summary>Power and voltage of one phase.</summary>
    SinglePhase,

    /// <summary>Total power and line voltage.</summary>
    ThreePhase,
}

/// <summary>
/// The base of a per-unit system: apparent power $S_b$ and voltage $U_b$. The base impedance is $U_b^2/S_b$ in both systems,
/// the base current $S_b/U_b$ (single-phase) or $S_b/(\sqrt 3 U_b)$ (three-phase).
/// </summary>
public sealed record PerUnitBase
{
    private PerUnitBase(PhaseSystem system, Rational power, Rational voltage) => (System, S, U) = (system, power, voltage);

    /// <summary>Single-phase or three-phase.</summary>
    public PhaseSystem System { get; }

    internal Rational S { get; }

    internal Rational U { get; }

    /// <summary>Three-phase base; volt amperes and volts between two lines.</summary>
    public static PerUnitBase ThreePhase(Si<Power> apparentPower, Si<ElectricPotential> lineVoltage) =>
        new(PhaseSystem.ThreePhase, PowerNumbers.Positive(apparentPower, "base power"), PowerNumbers.Positive(lineVoltage, "base voltage"));

    /// <summary>Single-phase base.</summary>
    public static PerUnitBase SinglePhase(Si<Power> apparentPower, Si<ElectricPotential> voltage) =>
        new(PhaseSystem.SinglePhase, PowerNumbers.Positive(apparentPower, "base power"), PowerNumbers.Positive(voltage, "base voltage"));

    /// <summary>The base apparent power.</summary>
    public SiResult<Power> Power => new(PowerNumbers.E(S));

    /// <summary>The base voltage.</summary>
    public SiResult<ElectricPotential> Voltage => new(PowerNumbers.E(U));

    /// <summary>The base impedance.</summary>
    public SiResult<ElectricResistance> BaseImpedance => new(PowerNumbers.E(U * U / S));

    /// <summary>The base current.</summary>
    public SiResult<ElectricCurrent> BaseCurrent => new(System == PhaseSystem.ThreePhase
        ? (PowerNumbers.E(S / (3 * U)) * PowerNumbers.Sqrt(3)).Simplify()
        : PowerNumbers.E(S / U));

    /// <summary>An impedance in ohms as a per-unit value on this base.</summary>
    public PerUnitImpedance Impedance(ComplexImpedance ohms)
    {
        if (ohms.IsOpen)
        {
            throw new ArgumentException("An open impedance has no per-unit value.", nameof(ohms));
        }

        var factor = PowerNumbers.E(S / (U * U));
        return new(PerUnitMath.Scale(ohms.Value, factor), this);
    }

    /// <summary>A complex power $P + jQ$ in watts and var on this base.</summary>
    public PerUnitPower Apparent(Si<Power> active, Si<Power> reactive = default)
    {
        var p = PowerNumbers.Number(active, "active power");
        var q = reactive.ValueOrNull is null ? Rational.Zero : PowerNumbers.Number(reactive, "reactive power");
        return new(new(PowerNumbers.E(p / S), PowerNumbers.E(q / S)), this);
    }

    /// <summary>A current in amperes (magnitude) on this base.</summary>
    public PerUnitCurrent Current(Si<ElectricCurrent> amperes) =>
        new((PowerNumbers.E(PowerNumbers.Number(amperes, "current")) / BaseCurrent.Value).Simplify(), this);

    /// <summary>A voltage in volts (magnitude) on this base.</summary>
    public PerUnitVoltage Potential(Si<ElectricPotential> volts) => new(PowerNumbers.E(PowerNumbers.Number(volts, "voltage") / U), this);

    internal void Same(PerUnitBase other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (System != other.System)
        {
            throw new ArgumentException("A single-phase and a three-phase base cannot be converted into each other.");
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"{S} VA at {U} V ({System})";
}

internal static class PerUnitMath
{
    public static ComplexExpression Scale(ComplexExpression value, Expression factor) =>
        new((value.Real * factor).Simplify(), (value.Imaginary * factor).Simplify());

    public static void Together(PerUnitBase first, PerUnitBase second)
    {
        if (first != second)
        {
            throw new ArgumentException($"The values have different bases ({first} and {second}): convert one with On(base).");
        }
    }
}

/// <summary>A per-unit impedance with its base.</summary>
public sealed record PerUnitImpedance(ComplexExpression Value, PerUnitBase Base)
{
    /// <summary>The impedance in ohms.</summary>
    public ComplexImpedance Ohms
    {
        get
        {
            var ohms = PerUnitMath.Scale(Value, PowerNumbers.E(Base.U * Base.U / Base.S));
            return ComplexImpedance.Of(ohms.Real, ohms.Imaginary);
        }
    }

    /// <summary>The same impedance on another base: $z' = z (U_b/U_b')^2 (S_b'/S_b)$.</summary>
    public PerUnitImpedance On(PerUnitBase other)
    {
        Base.Same(other);
        var ratio = Base.U / other.U;
        return new(PerUnitMath.Scale(Value, PowerNumbers.E(ratio * ratio * other.S / Base.S)), other);
    }

    /// <summary>Series connection; both on the same base.</summary>
    public static PerUnitImpedance operator +(PerUnitImpedance left, PerUnitImpedance right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        PerUnitMath.Together(left.Base, right.Base);
        return new(new((left.Value.Real + right.Value.Real).Simplify(), (left.Value.Imaginary + right.Value.Imaginary).Simplify()), left.Base);
    }
}

/// <summary>A per-unit complex power with its base.</summary>
public sealed record PerUnitPower(ComplexExpression Value, PerUnitBase Base)
{
    /// <summary>Active power in watts.</summary>
    public SiResult<Power> Active => new((Value.Real * PowerNumbers.E(Base.S)).Simplify());

    /// <summary>Reactive power in var.</summary>
    public SiResult<Power> Reactive => new((Value.Imaginary * PowerNumbers.E(Base.S)).Simplify());

    /// <summary>The same power on another base.</summary>
    public PerUnitPower On(PerUnitBase other)
    {
        Base.Same(other);
        return new(PerUnitMath.Scale(Value, PowerNumbers.E(Base.S / other.S)), other);
    }

    /// <summary>Sum of powers on the same base.</summary>
    public static PerUnitPower operator +(PerUnitPower left, PerUnitPower right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        PerUnitMath.Together(left.Base, right.Base);
        return new(new((left.Value.Real + right.Value.Real).Simplify(), (left.Value.Imaginary + right.Value.Imaginary).Simplify()), left.Base);
    }
}

/// <summary>A per-unit current magnitude with its base.</summary>
public sealed record PerUnitCurrent(Expression Value, PerUnitBase Base)
{
    /// <summary>The current in amperes.</summary>
    public SiResult<ElectricCurrent> Amperes => new((Value * Base.BaseCurrent.Value).Simplify());

    /// <summary>The same current on another base.</summary>
    public PerUnitCurrent On(PerUnitBase other)
    {
        Base.Same(other);
        return new((Value * PowerNumbers.E(Base.S * other.U / (Base.U * other.S))).Simplify(), other);
    }
}

/// <summary>A per-unit voltage magnitude with its base.</summary>
public sealed record PerUnitVoltage(Expression Value, PerUnitBase Base)
{
    /// <summary>The voltage in volts.</summary>
    public SiResult<ElectricPotential> Volts => new((Value * PowerNumbers.E(Base.U)).Simplify());

    /// <summary>The same voltage on another base.</summary>
    public PerUnitVoltage On(PerUnitBase other)
    {
        Base.Same(other);
        return new((Value * PowerNumbers.E(Base.U / other.U)).Simplify(), other);
    }
}

/// <summary>A transformer between two per-unit bases, seen from the primary base.</summary>
/// <param name="Impedance">The series impedance on the primary base.</param>
/// <param name="SecondaryImpedance">The same impedance on the secondary base.</param>
/// <param name="Ratio">Off-nominal ratio $(U_1/U_2) / (U_{b1}/U_{b2})$ of the ideal transformer that remains; 1 when the bases match.</param>
public sealed record TransformerPerUnit(PerUnitImpedance Impedance, PerUnitImpedance SecondaryImpedance, Rational Ratio);

/// <summary>
/// A transformer as ideal ratio and series impedance in per unit on its own rating; no magnetising branch.
/// </summary>
public sealed class PerUnitTransformer
{
    private readonly PerUnitBase _primary, _secondary;
    private readonly ComplexExpression _z;

    private PerUnitTransformer(PerUnitBase primary, PerUnitBase secondary, ComplexExpression z) => (_primary, _secondary, _z) = (primary, secondary, z);

    /// <summary>A three-phase transformer with its rating, rated line voltages and per-unit series impedance $r + jx$ on that rating.</summary>
    public static PerUnitTransformer ThreePhase(Si<Power> rating, Si<ElectricPotential> primary, Si<ElectricPotential> secondary, Rational resistance, Rational reactance) =>
        Of(PerUnitBase.ThreePhase(rating, primary), PerUnitBase.ThreePhase(rating, secondary), resistance, reactance);

    /// <summary>A single-phase transformer.</summary>
    public static PerUnitTransformer SinglePhase(Si<Power> rating, Si<ElectricPotential> primary, Si<ElectricPotential> secondary, Rational resistance, Rational reactance) =>
        Of(PerUnitBase.SinglePhase(rating, primary), PerUnitBase.SinglePhase(rating, secondary), resistance, reactance);

    private static PerUnitTransformer Of(PerUnitBase primary, PerUnitBase secondary, Rational r, Rational x) =>
        r.IsNegative || x.IsNegative
            ? throw new ArgumentOutOfRangeException(nameof(r), "The impedance of a transformer is not negative.")
            : new(primary, secondary, new(PowerNumbers.E(r), PowerNumbers.E(x)));

    /// <summary>The transformer between the bases of the two grids it joins.</summary>
    public TransformerPerUnit Between(PerUnitBase primary, PerUnitBase secondary)
    {
        _primary.Same(primary);
        _primary.Same(secondary);
        if (primary.S != secondary.S)
        {
            throw new ArgumentException("Both sides of a transformer have the same base power.");
        }

        return new(new PerUnitImpedance(_z, _primary).On(primary), new PerUnitImpedance(_z, _secondary).On(secondary),
            _primary.U / _secondary.U / (primary.U / secondary.U));
    }
}
