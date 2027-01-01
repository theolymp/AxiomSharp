using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Quantities;
namespace AxiomSharp.Circuits;

public abstract partial class Part
{
    /// <summary>A capacitor (farads) with its voltage $v_A - v_B$ at $0^-$ (volts).</summary>
    [CapturesName]
    public static TwoTerminal Capacitor(Si<Capacitance> capacitance, Si<ElectricPotential>? initialVoltage, string? name = null)
    {
        var (farads, initial) = (capacitance.Value, initialVoltage.GetValueOrDefault());
        return new("C", name, (w, n, a, b) => new Circuits.Capacitor(n, a, b, farads) { InitialVoltage = initial });
    }

    /// <summary>An inductor (henries), see <see cref="Circuits.Inductor"/>, with its current from A to B at $0^-$ (amperes).</summary>
    [CapturesName]
    public static TwoTerminal Inductor(Si<Inductance> inductance, Si<ElectricCurrent>? initialCurrent = null, string? name = null)
    {
        var (henries, initial) = (inductance.Value, initialCurrent.GetValueOrDefault());
        return new("L", name, (w, n, a, b) => new Circuits.Inductor(n, a, b, henries) { InitialCurrent = initial });
    }

    /// <summary>
    /// A voltage source (volts) with phase (radians) and angular frequency (radians per second; <c>50.Hertz()</c> is $100\pi$) for the
    /// AC analysis, see <see cref="Circuits.VoltageSource"/>; the plus pole is <c>A</c>.
    /// </summary>
    [CapturesName]
    public static TwoTerminal VoltageSource(Si<ElectricPotential> voltage, Si<Angle>? phase, Si<AngularFrequency>? angularFrequency = null,
        string? name = null)
    {
        var (volts, angle, rate) = (voltage.Value, phase.GetValueOrDefault(), angularFrequency.GetValueOrDefault());
        return new("V", name, (w, n, a, b) => new Circuits.VoltageSource(n, a, b, volts) { Phase = angle, AngularFrequency = rate });
    }

    /// <summary>An independent current source that drives its current (amperes) from A through itself to B, see <see cref="Circuits.CurrentSource"/>.</summary>
    [CapturesName]
    public static TwoTerminal CurrentSource(Si<ElectricCurrent> current, string? name = null) => CurrentSource(current, null, null, name);

    /// <summary>A current source (amperes) with phase (radians) and angular frequency (radians per second) for the AC analysis.</summary>
    [CapturesName]
    public static TwoTerminal CurrentSource(Si<ElectricCurrent> current, Si<Angle>? phase, Si<AngularFrequency>? angularFrequency = null,
        string? name = null)
    {
        var (amperes, angle, rate) = (current.Value, phase.GetValueOrDefault(), angularFrequency.GetValueOrDefault());
        return new("I", name, (w, n, a, b) => new Circuits.CurrentSource(n, a, b, amperes) { Phase = angle, AngularFrequency = rate });
    }

    /// <summary>A source of $\mu$ times the voltage across <paramref name="control"/>, $v_A - v_B$ of that part.</summary>
    [CapturesName]
    public static TwoTerminal VoltageControlledVoltageSource(Expression gain, TwoTerminal control, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        return VoltageControlledVoltageSource(gain, control.A, control.B, name);
    }

    /// <summary>A source of $\mu$ times the voltage between two points, see <see cref="Circuits.VoltageControlledVoltageSource"/>.</summary>
    [CapturesName]
    public static TwoTerminal VoltageControlledVoltageSource(
        Expression gain, ConnectionPoint controlPositive, ConnectionPoint controlNegative, string? name = null) =>
        new("E", name, (w, n, a, b) =>
            new Circuits.VoltageControlledVoltageSource(n, a, b, w.Node(controlPositive.Wire), w.Node(controlNegative.Wire), gain));

    /// <summary>A current source of $g$ times the voltage across <paramref name="control"/>.</summary>
    [CapturesName]
    public static TwoTerminal VoltageControlledCurrentSource(Si<ElectricConductance> transconductance, TwoTerminal control, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        return VoltageControlledCurrentSource(transconductance, control.A, control.B, name);
    }

    /// <summary>A current source of $g$ times the voltage between two points, see <see cref="Circuits.VoltageControlledCurrentSource"/>.</summary>
    [CapturesName]
    public static TwoTerminal VoltageControlledCurrentSource(
        Si<ElectricConductance> transconductance, ConnectionPoint controlPositive, ConnectionPoint controlNegative, string? name = null)
    {
        var siemens = transconductance.Value;
        return new("G", name, (w, n, a, b) => new Circuits.VoltageControlledCurrentSource(
            n, a, b, w.Node(controlPositive.Wire), w.Node(controlNegative.Wire), siemens));
    }

    /// <summary>A voltage source of $r$ times the current of the part <paramref name="control"/>.</summary>
    [CapturesName]
    public static TwoTerminal CurrentControlledVoltageSource(Si<ElectricResistance> transresistance, Part control, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        var ohms = transresistance.Value;
        return new("H", name, (w, n, a, b) => new Circuits.CurrentControlledVoltageSource(n, a, b, w.NameOf(control), ohms));
    }

    /// <summary>A current source of $\beta$ times the current of the part <paramref name="control"/>.</summary>
    [CapturesName]
    public static TwoTerminal CurrentControlledCurrentSource(Expression gain, Part control, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(control);
        return new("F", name, (w, n, a, b) => new Circuits.CurrentControlledCurrentSource(n, a, b, w.NameOf(control), gain));
    }

    /// <summary>An ideal transformer with $n = N_1/N_2$, wired by its two windings, see <see cref="Circuits.IdealTransformer"/>.</summary>
    [CapturesName]
    public static Transformer IdealTransformer(Expression ratio, string? name = null) => new(ratio, name);

    /// <summary>
    /// The mutual inductance $M$ of two inductors, listed as an entry of the circuit of its own. The dots are at the <c>A</c> ends.
    /// </summary>
    [CapturesName]
    public static InductorCoupling Coupling(TwoTerminal first, TwoTerminal second, Si<Inductance> mutual, string? name = null) =>
        new(first, second, mutual.Value, name);
}

/// <summary>One winding of a <see cref="Transformer"/>: in a chain the left end is the dotted terminal <see cref="A"/>.</summary>
public sealed class Winding : Link
{
    internal Winding(Transformer transformer, int number)
    {
        (Transformer, _number) = (transformer, number);
        (A, B) = (new Pin(transformer, $"p{(2 * number) + 1}", $"{(number == 0 ? "Primary" : "Secondary")}.A"),
            new Pin(transformer, $"p{(2 * number) + 2}", $"{(number == 0 ? "Primary" : "Secondary")}.B"));
    }

    private readonly int _number;

    /// <summary>The transformer the winding belongs to.</summary>
    public Transformer Transformer { get; }

    /// <summary>The dotted terminal.</summary>
    public Pin A { get; }

    /// <summary>The other terminal.</summary>
    public Pin B { get; }

    internal override ImmutableArray<Segment> Segments() =>
        Transformer.Inside is null ? [new(A.Wire, B.Wire, [], [(Transformer, _number)])] : throw Transformer.NotPlaceable();
}

/// <summary>An ideal transformer as a part. The element's voltage and current are those of the primary.</summary>
public sealed class Transformer : Part
{
    private readonly Expression _ratio;

    internal Transformer(Expression ratio, string? name)
        : base(name)
    {
        _ratio = ratio;
        Primary = new Winding(this, 0);
        Secondary = new Winding(this, 1);
    }

    /// <summary>The primary winding.</summary>
    public Winding Primary { get; }

    /// <summary>The secondary winding.</summary>
    public Winding Secondary { get; }

    internal override string Letter => "T";

    internal override IEnumerable<Pin> Pins => [Primary.A, Primary.B, Secondary.A, Secondary.B];

    private protected override Part Copy() => new Transformer(_ratio, Name);

    internal override void Emit(Wiring wiring, string name, ImmutableArray<CircuitElement>.Builder elements) =>
        elements.Add(new Circuits.IdealTransformer(name, wiring.Node(Primary.A.Wire), wiring.Node(Primary.B.Wire),
            wiring.Node(Secondary.A.Wire), wiring.Node(Secondary.B.Wire), _ratio));
}

/// <summary>The magnetic coupling of two inductors, see <see cref="MutualInductance"/>; an entry of a circuit of its own.</summary>
public sealed class InductorCoupling : Part
{
    private readonly TwoTerminal _first;
    private readonly TwoTerminal _second;
    private readonly Expression _mutual;

    internal InductorCoupling(TwoTerminal first, TwoTerminal second, Expression mutual, string? name)
        : base(name)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        (_first, _second, _mutual) = (first, second, mutual);
    }

    internal override string Letter => "K";

    internal override IEnumerable<Pin> Pins => [];

    /// <summary>The coupling as an entry of a circuit.</summary>
    public static implicit operator CircuitElement(InductorCoupling coupling)
    {
        ArgumentNullException.ThrowIfNull(coupling);
        return coupling.Inside is null ? new PartEntry(coupling) : throw coupling.NotPlaceable();
    }

    private protected override Part Copy() => new InductorCoupling(_first, _second, _mutual, Name);

    internal override void Emit(Wiring wiring, string name, ImmutableArray<CircuitElement>.Builder elements) =>
        elements.Add(new MutualInductance(name, wiring.NameOf(_first), wiring.NameOf(_second), _mutual));
}
