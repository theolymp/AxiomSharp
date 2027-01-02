namespace AxiomSharp.Circuits;

// the singular structures that the graph alone shows; everything else is decided by the determinant
internal static class CircuitGraph
{
    public static IEnumerable<CircuitNode> Terminals(CircuitElement element) => element switch
    {
        VoltageControlledVoltageSource e => [e.First, e.Second, e.ControlPositive, e.ControlNegative],
        VoltageControlledCurrentSource g => [g.First, g.Second, g.ControlPositive, g.ControlNegative],
        IdealOpAmp o => [o.NonInverting, o.Inverting, o.Output],
        IdealTransformer t => [t.First, t.Second, t.SecondaryFirst, t.SecondarySecond],
        Mosfet m => [m.First, m.Second, m.Gate],
        BipolarTransistor q => [q.First, q.Second, q.Base],
        MutualInductance => [],
        _ => [element.First, element.Second],
    };

    public static void Check(Circuit circuit, bool dc)
    {
        if (circuit.Elements.FirstOrDefault(e => e is Mosfet or BipolarTransistor) is { } transistor)
        {
            throw new InvalidOperationException(
                $"{transistor.Name} is not linear: use OperatingPoint, then SmallSignal of the result for the linear circuit around it.");
        }

        var nodes = circuit.Elements.SelectMany(Terminals).Distinct().ToArray();
        if (!nodes.Any(n => n.IsGround) && !circuit.Elements.Any(e => e is IdealOpAmp))
        {
            throw new InvalidOperationException("No element is connected to ground (node \"0\").");
        }

        var connected = Reachable(circuit.Elements);
        var floating = nodes.Where(n => !n.IsGround && !connected.Contains(n)).ToArray();
        if (floating.Length > 0)
        {
            var touching = circuit.Elements.Where(e => Terminals(e).Any(floating.Contains)).Select(e => e.Name);
            var secondaries = circuit.Elements.OfType<IdealTransformer>()
                .Where(t => floating.Contains(t.SecondaryFirst) || floating.Contains(t.SecondarySecond)).Select(t => t.Name).ToArray();
            var hint = secondaries.Length == 0 ? string.Empty
                : $" The secondary of {string.Join(", ", secondaries)} has no reference: connect one of its terminals to ground.";
            throw new InvalidOperationException(
                $"Floating node {Join(floating)}: no path through elements leads to ground (elements {string.Join(", ", touching)}).{hint}");
        }

        CheckLoops(circuit, dc);

        bool Open(CircuitElement e) => e is CurrentSource || (dc && e is Capacitor);
        var closed = Reachable(circuit.Elements.Where(e => !Open(e)));
        var cut = nodes.Where(n => !n.IsGround && !closed.Contains(n)).ToHashSet();
        if (cut.Count > 0)
        {
            var across = circuit.Elements.Where(e => Open(e) && cut.Contains(e.First) != cut.Contains(e.Second)).Select(e => e.Name);
            throw new InvalidOperationException(
                $"Cut set of {(dc ? "current sources and capacitors" : "current sources")} ({string.Join(", ", across)}): the potential of node {Join(cut)} is not determined.");
        }
    }

    private static string Join(IEnumerable<CircuitNode> nodes) => string.Join(", ", nodes.Select(n => n.Name));

    private static HashSet<CircuitNode> Reachable(IEnumerable<CircuitElement> elements)
    {
        var neighbours = elements.SelectMany(e => e is IdealTransformer t
                ? [(e.First, e.Second), (e.Second, e.First), (t.SecondaryFirst, t.SecondarySecond), (t.SecondarySecond, t.SecondaryFirst)]
                : new[] { (e.First, e.Second), (e.Second, e.First) }).ToLookup(p => p.Item1, p => p.Item2);
        var seen = new HashSet<CircuitNode> { CircuitNode.Ground };
        var open = new Stack<CircuitNode>(seen);
        while (open.TryPop(out var node))
        {
            foreach (var next in neighbours[node])
            {
                if (seen.Add(next))
                {
                    open.Push(next);
                }
            }
        }

        return seen;
    }

    // voltage sources (and at DC inductors) must form a forest
    private static void CheckLoops(Circuit circuit, bool dc)
    {
        var forest = new Dictionary<CircuitNode, List<(CircuitNode Next, string Name)>>();
        foreach (var element in circuit.Elements.Where(e => e is VoltageSource || (dc && e is Inductor)))
        {
            if (Path(forest, element.First, element.Second) is { } path)
            {
                throw new InvalidOperationException(
                    $"Loop of {(dc ? "voltage sources and inductors" : "voltage sources")} ({string.Join(", ", path.Append(element.Name))}): their currents are not determined.");
            }

            Edges(forest, element.First).Add((element.Second, element.Name));
            Edges(forest, element.Second).Add((element.First, element.Name));
        }
    }

    private static List<(CircuitNode Next, string Name)> Edges(Dictionary<CircuitNode, List<(CircuitNode, string)>> forest, CircuitNode node) =>
        forest.TryGetValue(node, out var list) ? list : forest[node] = [];

    private static List<string>? Path(Dictionary<CircuitNode, List<(CircuitNode Next, string Name)>> forest, CircuitNode from, CircuitNode to)
    {
        var seen = new HashSet<CircuitNode> { from };
        var open = new Stack<(CircuitNode Node, List<string> Names)>([(from, [])]);
        while (open.TryPop(out var current))
        {
            if (current.Node == to)
            {
                return current.Names;
            }

            foreach (var (next, name) in forest.GetValueOrDefault(current.Node) ?? [])
            {
                if (seen.Add(next))
                {
                    open.Push((next, [.. current.Names, name]));
                }
            }
        }

        return null;
    }
}
