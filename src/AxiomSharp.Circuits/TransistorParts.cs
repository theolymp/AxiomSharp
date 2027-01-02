using System.Runtime.CompilerServices;

namespace AxiomSharp.Circuits;

/// <summary>The type of a transistor: which sign its voltages and currents have.</summary>
public enum TransistorPolarity
{
    /// <summary>n-channel or npn.</summary>
    Negative = 1,

    /// <summary>p-channel or pnp: every voltage and current is reversed.</summary>
    Positive,
}

/// <summary>
/// The factor $k$ of the square law $I_D = \frac{k}{2}(V_{GS} - V_t)^2$, in A/V². The <c>default</c> value is none and refused.
/// </summary>
public readonly record struct SquareLawFactor
{
    private readonly Rational _value;

    /// <summary>A factor in A/V².</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is not positive.</exception>
    public SquareLawFactor(Rational amperesPerVoltSquared)
    {
        if (!amperesPerVoltSquared.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(amperesPerVoltSquared), $"The factor k must be positive, not {amperesPerVoltSquared}.");
        }

        _value = amperesPerVoltSquared;
    }

    /// <summary>The factor in A/V².</summary>
    public Rational Value => _value.IsZero ? throw new InvalidOperationException("No factor k was given (default value).") : _value;

    /// <summary>A factor in mA/V².</summary>
    public static SquareLawFactor MilliamperesPerVoltSquared(Rational value) => new(value / 1000);

    /// <summary>The factor from one point in saturation: $k = 2 I_D / V_{ov}^2$ with $V_{ov} = V_{GS} - V_t$.</summary>
    public static SquareLawFactor FromPoint(Si<ElectricCurrent> drainCurrent, Si<ElectricPotential> overdrive)
    {
        var i = TransistorValues.Number(drainCurrent.Value, "drain current");
        var v = TransistorValues.Number(overdrive.Value, "overdrive voltage");
        return v.IsZero ? throw new ArgumentOutOfRangeException(nameof(overdrive), "The overdrive voltage must not be zero.") : new(2 * i / (v * v));
    }

    /// <summary>A factor in A/V².</summary>
    public static implicit operator SquareLawFactor(Rational amperesPerVoltSquared) => new(amperesPerVoltSquared);

    /// <inheritdoc />
    public override string ToString() => _value.IsZero ? "no factor" : $"{_value} A/V^2";
}

internal static class TransistorValues
{
    public static Rational Number(Expression value, string what) =>
        value.Simplify() is ConstantExpression { IsApproximate: false } c ? c.Value
            : throw new ArgumentException($"The {what} must be an exact rational number, not {value}.");

    public static Rational Positive(Expression value, string what)
    {
        var number = Number(value, what);
        return number.IsPositive ? number : throw new ArgumentOutOfRangeException(nameof(value), $"The {what} must be positive, not {number}.");
    }
}

/// <summary>
/// A MOSFET in the square-law model, from <c>First</c> (drain) to <c>Second</c> (source). The gate draws no current; there is
/// no body terminal, no subthreshold current and no capacitance. Solved by <see cref="Circuit.OperatingPoint(MosfetPart)"/>.
/// </summary>
public sealed record Mosfet : CircuitElement
{
    internal Mosfet(string name, CircuitNode drain, CircuitNode source, CircuitNode gate, TransistorPolarity polarity, Rational threshold,
        SquareLawFactor factor, Rational? earlyVoltage)
        : base(name, drain, source) => (Gate, Polarity, Threshold, Factor, EarlyVoltage) = (gate, polarity, threshold, factor, earlyVoltage);

    /// <summary>The gate.</summary>
    public CircuitNode Gate { get; }

    /// <summary>n-channel or p-channel.</summary>
    public TransistorPolarity Polarity { get; }

    /// <summary>The threshold in volts, counted in the direction of the type: $V_{GS}$ (n) or $V_{SG}$ (p) must exceed it.</summary>
    public Rational Threshold { get; }

    /// <summary>The factor $k$.</summary>
    public SquareLawFactor Factor { get; }

    /// <summary>The Early voltage $1/\lambda$ in volts, used for the small-signal output resistance only; <c>null</c> for none.</summary>
    public Rational? EarlyVoltage { get; }

    internal Mosfet Moved(string name, CircuitNode drain, CircuitNode source, CircuitNode gate) =>
        new(name, drain, source, gate, Polarity, Threshold, Factor, EarlyVoltage);
}

/// <summary>
/// A bipolar transistor in the model with a constant base-emitter voltage, from <c>First</c> (collector) to <c>Second</c>
/// (emitter): $I_C = \beta I_B$ when active. Solved by <see cref="Circuit.OperatingPoint(BipolarPart)"/>.
/// </summary>
public sealed record BipolarTransistor : CircuitElement
{
    internal BipolarTransistor(string name, CircuitNode collector, CircuitNode emitter, CircuitNode @base, TransistorPolarity polarity,
        Rational baseEmitterVoltage, Rational currentGain, Rational saturationVoltage, Rational? earlyVoltage)
        : base(name, collector, emitter) =>
        (Base, Polarity, BaseEmitterVoltage, CurrentGain, SaturationVoltage, EarlyVoltage) =
        (@base, polarity, baseEmitterVoltage, currentGain, saturationVoltage, earlyVoltage);

    /// <summary>The base.</summary>
    public CircuitNode Base { get; }

    /// <summary>npn or pnp.</summary>
    public TransistorPolarity Polarity { get; }

    /// <summary>The voltage of the conducting base-emitter junction in volts, counted in the direction of the type.</summary>
    public Rational BaseEmitterVoltage { get; }

    /// <summary>The current gain $\beta$.</summary>
    public Rational CurrentGain { get; }

    /// <summary>The collector-emitter voltage in saturation, in volts, counted in the direction of the type.</summary>
    public Rational SaturationVoltage { get; }

    /// <summary>The Early voltage in volts, used for the small-signal output resistance only; <c>null</c> for none.</summary>
    public Rational? EarlyVoltage { get; }

    internal BipolarTransistor Moved(string name, CircuitNode collector, CircuitNode emitter, CircuitNode @base) =>
        new(name, collector, emitter, @base, Polarity, BaseEmitterVoltage, CurrentGain, SaturationVoltage, EarlyVoltage);
}

/// <summary>A MOSFET as a part: wire it by its pins.</summary>
public sealed class MosfetPart : Part
{
    private readonly TransistorPolarity _polarity;
    private readonly Rational _threshold;
    private readonly SquareLawFactor _factor;
    private readonly Rational? _early;

    internal MosfetPart(TransistorPolarity polarity, Rational threshold, SquareLawFactor factor, Rational? early, string? name)
        : base(name)
    {
        (_polarity, _threshold, _factor, _early) = (polarity, threshold, factor, early);
        (Gate, Drain, Source) = (new Pin(this, "gate", "Gate"), new Pin(this, "drain", "Drain"), new Pin(this, "source", "Source"));
    }

    /// <summary>The gate.</summary>
    public Pin Gate { get; }

    /// <summary>The drain.</summary>
    public Pin Drain { get; }

    /// <summary>The source.</summary>
    public Pin Source { get; }

    internal override string Letter => "M";

    internal override IEnumerable<Pin> Pins => [Gate, Drain, Source];

    private protected override Part Copy() => new MosfetPart(_polarity, _threshold, _factor, _early, Name);

    internal override void Emit(Wiring wiring, string name, ImmutableArray<CircuitElement>.Builder elements) =>
        elements.Add(new Mosfet(name, wiring.Node(Drain.Wire), wiring.Node(Source.Wire), wiring.Node(Gate.Wire),
            _polarity, _threshold, _factor, _early));
}

/// <summary>A bipolar transistor as a part: wire it by its pins.</summary>
public sealed class BipolarPart : Part
{
    private readonly TransistorPolarity _polarity;
    private readonly Rational _on, _gain, _saturation;
    private readonly Rational? _early;

    internal BipolarPart(TransistorPolarity polarity, Rational on, Rational gain, Rational saturation, Rational? early, string? name)
        : base(name)
    {
        (_polarity, _on, _gain, _saturation, _early) = (polarity, on, gain, saturation, early);
        (Base, Collector, Emitter) = (new Pin(this, "base", "Base"), new Pin(this, "collector", "Collector"), new Pin(this, "emitter", "Emitter"));
    }

    /// <summary>The base.</summary>
    public Pin Base { get; }

    /// <summary>The collector.</summary>
    public Pin Collector { get; }

    /// <summary>The emitter.</summary>
    public Pin Emitter { get; }

    internal override string Letter => "Q";

    internal override IEnumerable<Pin> Pins => [Base, Collector, Emitter];

    private protected override Part Copy() => new BipolarPart(_polarity, _on, _gain, _saturation, _early, Name);

    internal override void Emit(Wiring wiring, string name, ImmutableArray<CircuitElement>.Builder elements) =>
        elements.Add(new BipolarTransistor(name, wiring.Node(Collector.Wire), wiring.Node(Emitter.Wire), wiring.Node(Base.Wire),
            _polarity, _on, _gain, _saturation, _early));
}

public abstract partial class Part
{
    private static Rational? Early(Si<ElectricPotential> voltage) =>
        voltage.ValueOrNull is { } value ? TransistorValues.Positive(value, "Early voltage") : null;

    private static MosfetPart Channel(TransistorPolarity polarity, Si<ElectricPotential> threshold, SquareLawFactor factor,
        Si<ElectricPotential> earlyVoltage, string? name)
    {
        _ = factor.Value;
        return new(polarity, TransistorValues.Number(threshold.Value, "threshold voltage"), factor, Early(earlyVoltage), name);
    }

    /// <summary>An n-channel MOSFET, see <see cref="Mosfet"/>; a negative threshold is a depletion device.</summary>
    [CapturesName]
    public static MosfetPart NMosfet(Si<ElectricPotential> threshold, SquareLawFactor factor, Si<ElectricPotential> earlyVoltage = default,
        string? name = null) => Channel(TransistorPolarity.Negative, threshold, factor, earlyVoltage, name);

    /// <summary>A p-channel MOSFET, see <see cref="Mosfet"/>: the threshold is the source-gate voltage at which it turns on.</summary>
    [CapturesName]
    public static MosfetPart PMosfet(Si<ElectricPotential> threshold, SquareLawFactor factor, Si<ElectricPotential> earlyVoltage = default,
        string? name = null) => Channel(TransistorPolarity.Positive, threshold, factor, earlyVoltage, name);

    private static BipolarPart Junction(TransistorPolarity polarity, Si<ElectricPotential> on, Rational gain, Si<ElectricPotential> saturation,
        Si<ElectricPotential> earlyVoltage, string? name)
    {
        if (!gain.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(gain), $"The current gain must be positive, not {gain}.");
        }

        return new(polarity, TransistorValues.Positive(on.Value, "base-emitter voltage"), gain,
            TransistorValues.Positive(saturation.Value, "saturation voltage"), Early(earlyVoltage), name);
    }

    /// <summary>An npn transistor, see <see cref="BipolarTransistor"/>.</summary>
    [CapturesName]
    public static BipolarPart Npn(Si<ElectricPotential> baseEmitterVoltage, Rational currentGain, Si<ElectricPotential> saturationVoltage,
        Si<ElectricPotential> earlyVoltage = default, string? name = null) =>
        Junction(TransistorPolarity.Negative, baseEmitterVoltage, currentGain, saturationVoltage, earlyVoltage, name);

    /// <summary>A pnp transistor: the voltages are given as magnitudes ($V_{EB}$, $V_{EC,sat}$).</summary>
    [CapturesName]
    public static BipolarPart Pnp(Si<ElectricPotential> baseEmitterVoltage, Rational currentGain, Si<ElectricPotential> saturationVoltage,
        Si<ElectricPotential> earlyVoltage = default, string? name = null) =>
        Junction(TransistorPolarity.Positive, baseEmitterVoltage, currentGain, saturationVoltage, earlyVoltage, name);
}
