using System.ComponentModel;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Quantities;
namespace AxiomSharp.Circuits;

// one end of a wire: a named node (Part null) or a pin of a part
internal readonly record struct Wire(Part? Part, string Id)
{
    public static Wire Of(CircuitNode node) => new(null, node.Name);
}

// what one link contributes to a chain: the wires at its two ends, the joins inside it and the parts it leads through
internal sealed record Segment(Wire Front, Wire Back, ImmutableArray<(Wire, Wire)> Joins, ImmutableArray<(Part Part, int Unit)> Through);

/// <summary>
/// What can take part in a chain <c>a &amp; b &amp; c</c>: a node, a <see cref="Pin"/>, a part with two ends, a parallel group or a
/// <see cref="Chain"/>. The operator <c>&amp;</c> joins the right end of the left operand to the left end of the right operand: series is
/// "and", parallel is "or" (<c>|</c>), as in switching algebra. <c>*</c> means the same, and <see cref="Plug"/> is the method form.
/// </summary>
public abstract class Link
{
    private protected Link()
    {
    }

    /// <summary>Joins two links in series.</summary>
    /// <exception cref="ArgumentException">A part without two ends is chained as a whole: chain its pins.</exception>
    public static Chain operator &(Link left, Link right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new Chain([.. left.Segments(), .. right.Segments()]);
    }

    /// <summary>Joins two links in series, the same as <c>&amp;</c>.</summary>
    /// <exception cref="ArgumentException">A part without two ends is chained as a whole: chain its pins.</exception>
    public static Chain operator *(Link left, Link right) => left & right;

    /// <summary>
    /// This link and then the others in series: <c>a.Plug(r1, b, r2 | c)</c> is <c>a &amp; r1 &amp; b &amp; (r2 | c)</c>.
    /// </summary>
    /// <exception cref="ArgumentException">A part without two ends is chained as a whole: chain its pins.</exception>
    public Chain Plug(Link next, params ReadOnlySpan<Link> more)
    {
        var chain = this & next;
        foreach (var link in more)
        {
            chain &= link;
        }

        return chain;
    }

    /// <summary>The link that is one node.</summary>
    public static implicit operator Link(CircuitNode node) => new NodeLink(node);

    internal abstract ImmutableArray<Segment> Segments();

    private sealed class NodeLink(CircuitNode node) : Link
    {
        internal override ImmutableArray<Segment> Segments() => [new(Wire.Of(node), Wire.Of(node), [], [])];
    }
}

/// <summary>A terminal of a <see cref="Part"/>; in a chain it is a junction: what follows starts at the same pin.</summary>
public sealed class Pin : Link
{
    internal Pin(Part part, string id, string name) => (Part, Id, Name) = (part, id, name);

    /// <summary>The part the pin belongs to.</summary>
    public Part Part { get; }

    /// <summary>The name of the pin, such as <c>A</c> or <c>Plus</c>.</summary>
    public string Name { get; }

    internal string Id { get; }

    internal Wire Wire => Part.WireOf(Id);

    internal override ImmutableArray<Segment> Segments() => [new(Wire, Wire, [], [])];
}

/// <summary>
/// Links in series, such as <c>vin &amp; r1 &amp; vout &amp; r2 &amp; CircuitNode.Ground</c>. It is one entry of a circuit's collection expression
/// (or <c>circuit += chain</c>); it is not a list of elements of its own. A chain does not change: <c>chain &amp;= link</c> makes a longer
/// one and assigns it to the variable.
/// </summary>
public sealed class Chain : Link
{
    private readonly ImmutableArray<Segment> _segments;

    internal Chain(ImmutableArray<Segment> segments) => _segments = segments;

    /// <summary>The chain as an entry of a circuit.</summary>
    public static implicit operator CircuitElement(Chain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        return new ChainEntry(chain);
    }

    internal override ImmutableArray<Segment> Segments() => _segments;

    private const string Brackets =
        "The operator | binds weaker than & and *: put brackets around parts in parallel, as in a & (r | c) & b.";

    /// <summary>Not a circuit: parts in parallel need brackets inside a chain.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete(Brackets, error: true)]
    public static Chain operator |(Chain left, Chain right) => throw new NotSupportedException(Brackets);

    /// <summary>Not a circuit: parts in parallel need brackets inside a chain.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete(Brackets, error: true)]
    public static Chain operator |(Chain left, Link right) => throw new NotSupportedException(Brackets);

    /// <summary>Not a circuit: parts in parallel need brackets inside a chain.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete(Brackets, error: true)]
    public static Chain operator |(Link left, Chain right) => throw new NotSupportedException(Brackets);
}

// stands for a chain until the circuit resolves it
internal sealed record ChainEntry(Chain Chain) : CircuitElement(string.Empty, CircuitNode.Ground, CircuitNode.Ground);

/// <summary>A node or a pin: a place to measure or to connect, where both are allowed.</summary>
public readonly record struct ConnectionPoint
{
    private readonly Pin? _pin;
    private readonly CircuitNode _node;

    private ConnectionPoint(Pin? pin, CircuitNode node) => (_pin, _node) = (pin, node);

    internal Wire Wire => _pin?.Wire ?? Wire.Of(_node);

    /// <summary>The point at a node.</summary>
    public static implicit operator ConnectionPoint(CircuitNode node) => new(null, node);

    /// <summary>The point at a pin.</summary>
    public static implicit operator ConnectionPoint(Pin pin)
    {
        ArgumentNullException.ThrowIfNull(pin);
        return new(pin, default);
    }

    /// <inheritdoc />
    public override string ToString() => _pin is null ? _node.Name : $"pin {_pin.Name} of {_pin.Part}";
}

/// <summary>
/// An element of a circuit as an object, to be wired in chains: the object is its identity, its name is the name of the element.
/// The factories are <c>Part.Resistor</c>, <c>Part.Capacitor</c> and so on. A part may be used in several circuits, but
/// placed only once in each.
/// </summary>
public abstract partial class Part : Link
{
    private protected Part(string? name)
    {
        if (name is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
        }

        Name = name;
    }

    /// <summary>
    /// The name of the element: given, or taken from the C# variable by the source generator. <c>null</c> leaves it to each
    /// circuit, which numbers such parts in the order of placement (R1, R2, C1, ...).
    /// </summary>
    public string? Name { get; }

    // set for a part of a block's definition, seen from outside: block[part]
    internal (CircuitBlock Block, Part Original)? Inside { get; private set; }

    internal virtual Wire WireOf(string id) =>
        Inside is var (block, original) ? block.Map(block.Definition.NodeOf(original.WireOf(id))) : new Wire(this, id);

    // the same kind of part with the same data
    private protected abstract Part Copy();

    internal T ViewIn<T>(CircuitBlock block)
        where T : Part
    {
        var view = (T)Copy();
        view.Inside = (block, this);
        return view;
    }

    internal InvalidOperationException NotPlaceable() =>
        new($"{this} is a part of a block: it is already placed; connect to its pins.");

    internal abstract string Letter { get; }

    // the pins that must be connected
    internal abstract IEnumerable<Pin> Pins { get; }

    // the wires the part brings into a circuit, its pins first
    internal virtual IEnumerable<Wire> Wires => Pins.Select(p => p.Wire);

    // appends the elements the part stands for
    internal abstract void Emit(Wiring wiring, string name, ImmutableArray<CircuitElement>.Builder elements);

    internal override ImmutableArray<Segment> Segments() =>
        throw new ArgumentException($"{this} has no two ends to chain: chain its pins.");

    /// <inheritdoc />
    public override string ToString() => Inside is var (block, original) ? $"{original} inside {block}" : Name ?? $"an unnamed part ({Letter})";

    /// <summary>A resistor, see <see cref="Circuits.Resistor"/>.</summary>
    [CapturesName]
    public static TwoTerminal Resistor(Si<ElectricResistance> resistance, string? name = null)
    {
        var ohms = resistance.Value;
        return new("R", name, (w, n, a, b) => new Circuits.Resistor(n, a, b, ohms));
    }

    /// <summary>A capacitor, see <see cref="Circuits.Capacitor"/>.</summary>
    [CapturesName]
    public static TwoTerminal Capacitor(Si<Capacitance> capacitance, string? name = null)
    {
        var farads = capacitance.Value;
        return new("C", name, (w, n, a, b) => new Circuits.Capacitor(n, a, b, farads));
    }

    /// <summary>An independent voltage source, see <see cref="Circuits.VoltageSource"/>; the plus pole is the left end, <c>A</c>.</summary>
    [CapturesName]
    public static TwoTerminal VoltageSource(Si<ElectricPotential> voltage, string? name = null)
    {
        var volts = voltage.Value;
        return new("V", name, (w, n, a, b) => new Circuits.VoltageSource(n, a, b, volts));
    }

    /// <summary>An ideal operational amplifier, see <see cref="IdealOpAmp"/>; wire it by its pins.</summary>
    [CapturesName]
    public static OpAmp IdealOpAmp(string? name = null) => new(name);
}

/// <summary>A part with the ends <see cref="A"/> and <see cref="B"/>: in a chain the left end is A, the element's first terminal.</summary>
public sealed class TwoTerminal : Part
{
    private readonly string _letter;
    private readonly Func<Wiring, string, CircuitNode, CircuitNode, CircuitElement> _element;

    internal TwoTerminal(string letter, string? name, Func<Wiring, string, CircuitNode, CircuitNode, CircuitElement> element)
        : base(name)
    {
        (_letter, _element) = (letter, element);
        (A, B) = (new Pin(this, "a", "A"), new Pin(this, "b", "B"));
    }

    /// <summary>The first terminal: the left end in a chain, the plus pole of a source.</summary>
    public Pin A { get; }

    /// <summary>The second terminal.</summary>
    public Pin B { get; }

    internal override string Letter => _letter;

    internal override IEnumerable<Pin> Pins => [A, B];

    private protected override Part Copy() => new TwoTerminal(_letter, Name, _element);

    internal override ImmutableArray<Segment> Segments() =>
        Inside is null ? [new(A.Wire, B.Wire, [], [(this, 0)])] : throw NotPlaceable();

    internal override void Emit(Wiring wiring, string name, ImmutableArray<CircuitElement>.Builder elements) =>
        elements.Add(_element(wiring, name, wiring.Node(A.Wire), wiring.Node(B.Wire)));

    /// <summary>The two parts in parallel, A to A and B to B.</summary>
    public static ParallelGroup operator |(TwoTerminal left, TwoTerminal right) => ParallelGroup.Of([left, right]);

    /// <summary>The part in parallel to a group.</summary>
    public static ParallelGroup operator |(TwoTerminal left, ParallelGroup right) =>
        ParallelGroup.Of([left, .. right?.Parts ?? throw new ArgumentNullException(nameof(right))]);

    /// <summary>The part in parallel to a group.</summary>
    public static ParallelGroup operator |(ParallelGroup left, TwoTerminal right) =>
        ParallelGroup.Of([.. left?.Parts ?? throw new ArgumentNullException(nameof(left)), right]);
}

/// <summary>
/// Parts in parallel, <c>r | c</c>, which takes part in a chain like one part. The operator <c>|</c> binds weaker than <c>&amp;</c> and <c>*</c>, so
/// a group inside a chain needs brackets: <c>a &amp; (r | c) &amp; b</c>.
/// </summary>
public sealed class ParallelGroup : Link
{
    private ParallelGroup(ImmutableArray<TwoTerminal> parts) => Parts = parts;

    /// <summary>The parts from left to right.</summary>
    public ImmutableArray<TwoTerminal> Parts { get; }

    internal static ParallelGroup Of(ImmutableArray<TwoTerminal> parts)
    {
        foreach (var part in parts)
        {
            ArgumentNullException.ThrowIfNull(part);
        }

        return new(parts);
    }

    /// <summary>Two groups in parallel.</summary>
    public static ParallelGroup operator |(ParallelGroup left, ParallelGroup right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new([.. left.Parts, .. right.Parts]);
    }

    internal override ImmutableArray<Segment> Segments()
    {
        var first = Parts[0];
        if (Parts.FirstOrDefault(p => p.Inside is not null) is { } view)
        {
            throw view.NotPlaceable();
        }

        return
        [
            new(first.A.Wire, first.B.Wire,
                [.. Parts.Skip(1).SelectMany(p => new[] { (first.A.Wire, p.A.Wire), (first.B.Wire, p.B.Wire) })],
                [.. Parts.Select(p => ((Part)p, 0))]),
        ];
    }
}

/// <summary>An ideal operational amplifier as a part, see <see cref="IdealOpAmp"/>.</summary>
public sealed class OpAmp : Part
{
    internal OpAmp(string? name)
        : base(name) =>
        (Plus, Minus, Out) = (new Pin(this, "plus", "Plus"), new Pin(this, "minus", "Minus"), new Pin(this, "out", "Out"));

    /// <summary>The non-inverting input.</summary>
    public Pin Plus { get; }

    /// <summary>The inverting input.</summary>
    public Pin Minus { get; }

    /// <summary>The output.</summary>
    public Pin Out { get; }

    internal override string Letter => "A";

    internal override IEnumerable<Pin> Pins => [Plus, Minus, Out];

    private protected override Part Copy() => new OpAmp(Name);

    internal override void Emit(Wiring wiring, string name, ImmutableArray<CircuitElement>.Builder elements) =>
        elements.Add(new IdealOpAmp(name, wiring.Node(Plus.Wire), wiring.Node(Minus.Wire), wiring.Node(Out.Wire)));
}
