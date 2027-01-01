using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Circuits;

public abstract partial class Part
{
    /// <summary>
    /// A circuit used as a part with two ports: in a chain <paramref name="a"/> is the left end and <paramref name="b"/> the
    /// right end. Its elements are placed in the outer circuit under the names <c>block_element</c>, its ground is the outer
    /// ground, and the block <c>s1[node]</c> is the point at an inner node.
    /// </summary>
    /// <exception cref="ArgumentException">A port is ground, no node of the definition, or given twice.</exception>
    /// <exception cref="InvalidOperationException">The definition has a pin that is connected nowhere.</exception>
    [CapturesName]
    public static CircuitBlock Block(Circuit definition, ConnectionPoint a, ConnectionPoint b, string? name = null) =>
        new(definition, [a, b], name);

    /// <summary>A circuit used as a part with any number of ports, wired by <c>block[node]</c>.</summary>
    [CapturesName]
    public static CircuitBlock Block(Circuit definition, ReadOnlySpan<ConnectionPoint> ports, string? name = null) =>
        new(definition, [.. ports], name);
}

/// <summary>A circuit placed as a part of another one, see <see cref="Part.Block(Circuit, ConnectionPoint, ConnectionPoint, string?)"/>.</summary>
public sealed class CircuitBlock : Part
{
    private readonly ImmutableArray<CircuitNode> _ports;
    private readonly ImmutableArray<CircuitNode> _nodes;    // the ports first, then the inner nodes; never ground

    internal CircuitBlock(Circuit definition, ImmutableArray<ConnectionPoint> ports, string? name)
        : base(name)
    {
        ArgumentNullException.ThrowIfNull(definition);
        definition.EnsureConnected();
        Definition = definition;
        var inner = definition.Elements.SelectMany(CircuitGraph.Terminals).Distinct().Where(n => n != CircuitNode.Ground).ToArray();
        _ports = [.. ports.Select(definition.NodeOf)];
        if (_ports.Length == 0 || _ports.Distinct().Count() != _ports.Length || _ports.Any(p => !inner.Contains(p)))
        {
            throw new ArgumentException(
                $"The ports of a block are different nodes of its circuit other than ground, not {string.Join(", ", _ports)}.", nameof(ports));
        }

        _nodes = [.. _ports, .. inner.Except(_ports)];
    }

    private CircuitBlock(CircuitBlock other)
        : base(other.Name) => (Definition, _ports, _nodes) = (other.Definition, other._ports, other._nodes);

    internal Circuit Definition { get; }

    /// <summary>The first port.</summary>
    public Pin A => Port(0, "A");

    /// <summary>The second port.</summary>
    public Pin B => Port(1, "B");

    /// <summary>The point at a node of the definition; its ground is the outer ground.</summary>
    /// <exception cref="ArgumentException">The definition has no such node.</exception>
    public Pin this[CircuitNode node] => Inside is var (outer, inner) ? outer[((CircuitBlock)inner)[node]] : At(Definition.NodeOf(node));

    /// <summary>The point at a pin of a part of the definition.</summary>
    /// <exception cref="ArgumentException">The definition has no such pin.</exception>
    public Pin this[Pin pin] =>
        Inside is var (outer, inner) ? outer[((CircuitBlock)inner)[pin]] : At(Definition.NodeOf((ConnectionPoint)pin));

    /// <summary>
    /// A part of the definition as it is placed here: <c>Voltage(block[r1])</c>, <c>block[r1].A</c>. It is already placed, so it
    /// is not chained as a whole.
    /// </summary>
    /// <exception cref="ArgumentException">The part is not part of the definition.</exception>
    public TwoTerminal this[TwoTerminal part] => View(part);

    /// <summary>An operational amplifier of the definition, see <see cref="this[TwoTerminal]"/>.</summary>
    public OpAmp this[OpAmp part] => View(part);

    /// <summary>A transformer of the definition, see <see cref="this[TwoTerminal]"/>.</summary>
    public Transformer this[Transformer part] => View(part);

    /// <summary>A coupling of the definition, see <see cref="this[TwoTerminal]"/>.</summary>
    public InductorCoupling this[InductorCoupling part] => View(part);

    /// <summary>A block inside the definition: <c>outer[inner][r1]</c>.</summary>
    public CircuitBlock this[CircuitBlock part] => View(part);

    internal override string Letter => "X";

    // a port may stay open: inside the block it is connected
    internal override IEnumerable<Pin> Pins => [];

    internal override IEnumerable<Wire> Wires => _nodes.Select(n => new Wire(this, n.Name));

    internal override Wire WireOf(string id) =>
        Inside is null && id == CircuitNode.Ground.Name ? Wire.Of(CircuitNode.Ground) : base.WireOf(id);

    // an inner node of the definition as a wire of the outer circuit
    internal Wire Map(CircuitNode node) => WireOf(node.Name);

    private protected override Part Copy() => new CircuitBlock(this);

    internal override ImmutableArray<Segment> Segments() => Inside is not null ? throw NotPlaceable() : _ports.Length == 2
        ? [new(A.Wire, B.Wire, [], [(this, 0)])]
        : throw new ArgumentException($"{this} has {_ports.Length} ports: only a block with two is chained as a whole.");

    internal override void Emit(Wiring wiring, string name, ImmutableArray<CircuitElement>.Builder elements)
    {
        foreach (var element in Definition.Elements)
        {
            elements.Add(Wiring.Rebuild(
                element,
                n => n == CircuitNode.Ground ? n : wiring.Node(new Wire(this, n.Name)),
                inner => $"{name}_{inner}"));
        }
    }

    private Pin Port(int i, string pin) => i < _ports.Length
        ? new Pin(this, _ports[i].Name, pin)
        : throw new ArgumentException($"{this} has {_ports.Length} port(s).");

    private Pin At(CircuitNode node) => node == CircuitNode.Ground || _nodes.Contains(node)
        ? new Pin(this, node.Name, node.Name)
        : throw new ArgumentException($"{this} has no inner node {node}.");

    private T View<T>(T part)
        where T : Part
    {
        ArgumentNullException.ThrowIfNull(part);
        if (Inside is var (outer, inner))
        {
            return outer.View(((CircuitBlock)inner).View(part));
        }

        Definition.NameOf(part);    // throws for a part of another circuit
        return part.ViewIn<T>(this);
    }
}
