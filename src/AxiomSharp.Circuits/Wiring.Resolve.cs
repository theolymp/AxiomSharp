using System.Runtime.CompilerServices;

namespace AxiomSharp.Circuits;

// turns chains into elements: union-find over all wires of a circuit, then one node per net
internal sealed class Wiring
{
    private readonly List<Wire> _wires = [];
    private readonly Dictionary<Wire, int> _index = [];
    private readonly List<int> _parent = [];
    private readonly List<object> _entries = [];    // elements and parts, in the order of placement
    private readonly HashSet<Part> _parts = [];
    private readonly HashSet<(Part, int)> _through = [];
    private readonly Dictionary<Wire, CircuitNode> _nodes = [];

    public Dictionary<Part, string> Names { get; } = [];

    public IReadOnlyDictionary<Wire, CircuitNode> Nodes => _nodes;

    public string? Dangling { get; private set; }

    public ImmutableArray<CircuitElement> Resolve(ImmutableArray<CircuitElement> items)
    {
        foreach (var item in items)
        {
            Add(item);
        }

        NameParts();
        NameNets();
        var elements = ImmutableArray.CreateBuilder<CircuitElement>();
        foreach (var entry in _entries)
        {
            if (entry is Part part)
            {
                part.Emit(this, Names[part], elements);
            }
            else
            {
                elements.Add(Rebuild((CircuitElement)entry, n => Node(Wire.Of(n)), n => n));
            }
        }

        return elements.ToImmutable();
    }

    public CircuitNode Node(Wire wire) =>
        _nodes.TryGetValue(wire, out var node) ? node
        : wire.Part is null ? new CircuitNode(wire.Id)
        : throw new ArgumentException($"{wire.Part} is used but not wired in this circuit.");

    public string NameOf(Part part) =>
        part.Inside is var (block, original) ? $"{NameOf(block)}_{block.Definition.NameOf(original)}"
        : Names.TryGetValue(part, out var name) ? name : throw new ArgumentException($"{part} is used but not wired in this circuit.");

    private void Add(CircuitElement item)
    {
        ArgumentNullException.ThrowIfNull(item);
        switch (item)
        {
            case ChainEntry entry:
                Segment? last = null;
                foreach (var segment in entry.Chain.Segments())
                {
                    Register(segment.Front);
                    foreach (var (part, unit) in segment.Through)
                    {
                        Register(part);
                        if (!_through.Add((part, unit)))
                        {
                            throw new ArgumentException($"{part} is placed twice in the circuit.");
                        }
                    }

                    foreach (var (a, b) in segment.Joins)
                    {
                        Union(a, b);
                    }

                    Register(segment.Back);
                    if (last is not null)
                    {
                        Union(last.Back, segment.Front);
                    }

                    last = segment;
                }

                break;
            case PartEntry entry:
                Register(entry.Part);
                break;
            default:
                _entries.Add(item);
                foreach (var node in CircuitGraph.Terminals(item))
                {
                    Register(Wire.Of(node));
                }

                break;
        }
    }

    private void Register(Part part)
    {
        if (_parts.Add(part))
        {
            _entries.Add(part);
            foreach (var wire in part.Wires)
            {
                Register(wire);
            }
        }
    }

    private int Register(Wire wire)
    {
        if (wire.Part is { } part)
        {
            Register(part);
        }

        if (!_index.TryGetValue(wire, out int i))
        {
            i = _wires.Count;
            _index.Add(wire, i);
            _wires.Add(wire);
            _parent.Add(i);
        }

        return i;
    }

    private int Root(int i)
    {
        while (_parent[i] != i)
        {
            i = _parent[i] = _parent[_parent[i]];
        }

        return i;
    }

    private void Union(Wire a, Wire b)
    {
        int x = Root(Register(a)), y = Root(Register(b));
        _parent[Math.Max(x, y)] = Math.Min(x, y);
    }

    private void NameParts()
    {
        var taken = _entries.Select(e => e is Part p ? p.Name : ((CircuitElement)e).Name).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var part in _entries.OfType<Part>())
        {
            var name = part.Name;
            if (name is null)
            {
                int n = counts.GetValueOrDefault(part.Letter);
                do
                {
                    name = $"{part.Letter}{++n}";
                }
                while (!taken.Add(name));
                counts[part.Letter] = n;
            }

            Names[part] = name;
        }
    }

    // ground, else the first named node of the net, else a name made from its first pin
    private void NameNets()
    {
        var nets = new Dictionary<int, List<Wire>>();
        for (int i = 0; i < _wires.Count; i++)
        {
            int root = Root(i);
            if (!nets.TryGetValue(root, out var net))
            {
                nets.Add(root, net = []);
            }

            net.Add(_wires[i]);
        }

        var taken = _wires.Where(w => w.Part is null).Select(w => w.Id).ToHashSet(StringComparer.Ordinal);
        var ground = Wire.Of(CircuitNode.Ground);
        foreach (var net in nets.OrderBy(n => n.Key).Select(n => n.Value))
        {
            CircuitNode node;
            if (net.Contains(ground))
            {
                node = CircuitNode.Ground;
            }
            else if (net.FirstOrDefault(w => w.Part is null) is { Id: not null } named)
            {
                node = new CircuitNode(named.Id);
            }
            else
            {
                var stem = $"{Names[net[0].Part!]}_{net[0].Id}";
                var name = stem;
                for (int k = 2; !taken.Add(name); k++)
                {
                    name = $"{stem}_{k}";
                }

                node = new CircuitNode(name);
            }

            foreach (var wire in net)
            {
                _nodes[wire] = node;
            }

            if (net is [{ Part: { } alone } only] && alone.Pins.FirstOrDefault(p => p.Id == only.Id) is { } pin)
            {
                Dangling ??= $"Pin {pin.Name} of {Names[alone]} is connected nowhere.";
            }
        }
    }

    // by the constructors: a copy would keep the old First of an op-amp
    public static CircuitElement Rebuild(CircuitElement element, Func<CircuitNode, CircuitNode> node, Func<string, string> name)
    {
        var nodes = CircuitGraph.Terminals(element).ToArray();
        var mapped = nodes.Select(node).ToArray();
        var id = name(element.Name);
        if (id == element.Name && nodes.SequenceEqual(mapped) && element is not (CurrentControlledVoltageSource or CurrentControlledCurrentSource or MutualInductance))
        {
            return element;
        }

        return element switch
        {
            Resistor r => new Resistor(id, mapped[0], mapped[1], r.Resistance),
            Capacitor c => new Capacitor(id, mapped[0], mapped[1], c.Capacitance) { InitialVoltage = c.InitialVoltage },
            Inductor l => new Inductor(id, mapped[0], mapped[1], l.Inductance) { InitialCurrent = l.InitialCurrent },
            VoltageSource v => new VoltageSource(id, mapped[0], mapped[1], v.Voltage) { Phase = v.Phase, AngularFrequency = v.AngularFrequency },
            CurrentSource i => new CurrentSource(id, mapped[0], mapped[1], i.Current) { Phase = i.Phase, AngularFrequency = i.AngularFrequency },
            VoltageControlledVoltageSource e => new VoltageControlledVoltageSource(id, mapped[0], mapped[1], mapped[2], mapped[3], e.Gain),
            VoltageControlledCurrentSource g => new VoltageControlledCurrentSource(id, mapped[0], mapped[1], mapped[2], mapped[3], g.Transconductance),
            CurrentControlledVoltageSource h => new CurrentControlledVoltageSource(id, mapped[0], mapped[1], name(h.Control), h.Transresistance),
            CurrentControlledCurrentSource f => new CurrentControlledCurrentSource(id, mapped[0], mapped[1], name(f.Control), f.Gain),
            IdealOpAmp => new IdealOpAmp(id, mapped[0], mapped[1], mapped[2]),
            IdealTransformer t => new IdealTransformer(id, mapped[0], mapped[1], mapped[2], mapped[3], t.Ratio),
            Mosfet t => t.Moved(id, mapped[0], mapped[1], mapped[2]),
            BipolarTransistor t => t.Moved(id, mapped[0], mapped[1], mapped[2]),
            MutualInductance m => new MutualInductance(id, name(m.FirstInductor), name(m.SecondInductor), m.Mutual),
            _ => throw new NotSupportedException($"Unknown element {element.GetType().Name}."),
        };
    }
}

// a part listed on its own: it has no pins to chain
internal sealed record PartEntry(Part Part) : CircuitElement(string.Empty, CircuitNode.Ground, CircuitNode.Ground);

public sealed partial record Circuit
{
    /// <summary>
    /// Declares nodes named after their C# variables: <c>Circuit.Nodes(out var vin, out var vout);</c>.
    /// </summary>
    public static void Nodes(out CircuitNode node1, [CallerArgumentExpression(nameof(node1))] string? declaration1 = null) =>
        node1 = Declared(declaration1);

    /// <summary>Declares 2 nodes, see <see cref="Nodes(out CircuitNode, string?)"/>.</summary>
    public static void Nodes(
        out CircuitNode node1, out CircuitNode node2,
        [CallerArgumentExpression(nameof(node1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(node2))] string? declaration2 = null)
    {
        node1 = Declared(declaration1);
        node2 = Declared(declaration2);
    }

    /// <summary>Declares 3 nodes, see <see cref="Nodes(out CircuitNode, string?)"/>.</summary>
    public static void Nodes(
        out CircuitNode node1, out CircuitNode node2, out CircuitNode node3,
        [CallerArgumentExpression(nameof(node1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(node2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(node3))] string? declaration3 = null)
    {
        node1 = Declared(declaration1);
        node2 = Declared(declaration2);
        node3 = Declared(declaration3);
    }

    /// <summary>Declares 4 nodes, see <see cref="Nodes(out CircuitNode, string?)"/>.</summary>
    public static void Nodes(
        out CircuitNode node1, out CircuitNode node2, out CircuitNode node3, out CircuitNode node4,
        [CallerArgumentExpression(nameof(node1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(node2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(node3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(node4))] string? declaration4 = null)
    {
        node1 = Declared(declaration1);
        node2 = Declared(declaration2);
        node3 = Declared(declaration3);
        node4 = Declared(declaration4);
    }

    /// <summary>Declares 5 nodes, see <see cref="Nodes(out CircuitNode, string?)"/>.</summary>
    public static void Nodes(
        out CircuitNode node1, out CircuitNode node2, out CircuitNode node3, out CircuitNode node4, out CircuitNode node5,
        [CallerArgumentExpression(nameof(node1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(node2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(node3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(node4))] string? declaration4 = null,
        [CallerArgumentExpression(nameof(node5))] string? declaration5 = null)
    {
        node1 = Declared(declaration1);
        node2 = Declared(declaration2);
        node3 = Declared(declaration3);
        node4 = Declared(declaration4);
        node5 = Declared(declaration5);
    }

    /// <summary>Declares 6 nodes, see <see cref="Nodes(out CircuitNode, string?)"/>.</summary>
    public static void Nodes(
        out CircuitNode node1, out CircuitNode node2, out CircuitNode node3, out CircuitNode node4, out CircuitNode node5, out CircuitNode node6,
        [CallerArgumentExpression(nameof(node1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(node2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(node3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(node4))] string? declaration4 = null,
        [CallerArgumentExpression(nameof(node5))] string? declaration5 = null,
        [CallerArgumentExpression(nameof(node6))] string? declaration6 = null)
    {
        node1 = Declared(declaration1);
        node2 = Declared(declaration2);
        node3 = Declared(declaration3);
        node4 = Declared(declaration4);
        node5 = Declared(declaration5);
        node6 = Declared(declaration6);
    }

    /// <summary>Declares 7 nodes, see <see cref="Nodes(out CircuitNode, string?)"/>.</summary>
    public static void Nodes(
        out CircuitNode node1, out CircuitNode node2, out CircuitNode node3, out CircuitNode node4, out CircuitNode node5, out CircuitNode node6, out CircuitNode node7,
        [CallerArgumentExpression(nameof(node1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(node2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(node3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(node4))] string? declaration4 = null,
        [CallerArgumentExpression(nameof(node5))] string? declaration5 = null,
        [CallerArgumentExpression(nameof(node6))] string? declaration6 = null,
        [CallerArgumentExpression(nameof(node7))] string? declaration7 = null)
    {
        node1 = Declared(declaration1);
        node2 = Declared(declaration2);
        node3 = Declared(declaration3);
        node4 = Declared(declaration4);
        node5 = Declared(declaration5);
        node6 = Declared(declaration6);
        node7 = Declared(declaration7);
    }

    /// <summary>Declares 8 nodes, see <see cref="Nodes(out CircuitNode, string?)"/>.</summary>
    public static void Nodes(
        out CircuitNode node1, out CircuitNode node2, out CircuitNode node3, out CircuitNode node4, out CircuitNode node5, out CircuitNode node6, out CircuitNode node7, out CircuitNode node8,
        [CallerArgumentExpression(nameof(node1))] string? declaration1 = null,
        [CallerArgumentExpression(nameof(node2))] string? declaration2 = null,
        [CallerArgumentExpression(nameof(node3))] string? declaration3 = null,
        [CallerArgumentExpression(nameof(node4))] string? declaration4 = null,
        [CallerArgumentExpression(nameof(node5))] string? declaration5 = null,
        [CallerArgumentExpression(nameof(node6))] string? declaration6 = null,
        [CallerArgumentExpression(nameof(node7))] string? declaration7 = null,
        [CallerArgumentExpression(nameof(node8))] string? declaration8 = null)
    {
        node1 = Declared(declaration1);
        node2 = Declared(declaration2);
        node3 = Declared(declaration3);
        node4 = Declared(declaration4);
        node5 = Declared(declaration5);
        node6 = Declared(declaration6);
        node7 = Declared(declaration7);
        node8 = Declared(declaration8);
    }

    private static CircuitNode Declared(string? declaration)
    {
        var name = declaration?.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1];
        return name is { Length: > 0 } && name != "_" && name.All(c => char.IsLetterOrDigit(c) || c is '_' or '@')
            ? new CircuitNode(name.TrimStart('@'))
            : throw new ArgumentException($"Declare the node as a variable (out var x), not as {declaration}.");
    }

    // the node a public query means: a joined name stands for its net
    internal CircuitNode NodeOf(CircuitNode node) => _wiring?.Nodes.GetValueOrDefault(Wire.Of(node), node) ?? node;

    internal CircuitNode NodeOf(ConnectionPoint point) => Find(point.Wire)
        ?? throw new ArgumentException($"The circuit has no {point}.", nameof(point));

    internal CircuitNode NodeOf(Wire wire) => Find(wire)
        ?? throw new ArgumentException($"The circuit has no pin {wire.Id} of {wire.Part}.");

    private CircuitNode? Find(Wire wire) => wire.Part is null ? NodeOf(new CircuitNode(wire.Id))
        : _wiring is not null && _wiring.Nodes.TryGetValue(wire, out var node) ? node : default(CircuitNode?);

    internal string NameOf(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (part.Inside is var (block, original))
        {
            return $"{NameOf(block)}_{block.Definition.NameOf(original)}";
        }

        return _wiring is not null && _wiring.Names.TryGetValue(part, out var name) ? name
            : throw new ArgumentException($"{part} is not part of this circuit.", nameof(part));
    }

    internal void EnsureConnected()
    {
        if (_wiring?.Dangling is { } message)
        {
            throw new InvalidOperationException(message);
        }
    }
}
