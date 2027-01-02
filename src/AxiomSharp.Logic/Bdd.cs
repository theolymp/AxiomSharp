using System.Globalization;

namespace AxiomSharp.Logic;

/// <summary>
/// The shared nodes of reduced ordered binary decision diagrams over a fixed variable order. Functions of one space can be
/// combined, and equal functions are the same node, so equality costs nothing.
/// </summary>
/// <remarks>
/// A node tests one variable and points to the diagrams for 0 (low) and 1 (high). Nodes with equal children are skipped and
/// equal nodes are shared, which makes the diagram of a function unique for the order. A space holds at most $10^6$ nodes.
/// </remarks>
public sealed class BddSpace
{
    private const int MaxNodes = 1_000_000;
    private readonly List<(int Level, int Low, int High)> _nodes = [];
    private readonly Dictionary<(int, int, int), int> _unique = [];
    private readonly Dictionary<(int Operation, int, int), int> _cache = [];
    private readonly Dictionary<string, int> _levels = new(StringComparer.Ordinal);
    internal readonly Lock Gate = new();

    /// <summary>A space with the variables in the given order, the first one at the top: <c>new BddSpace(a, b, c)</c>.</summary>
    /// <exception cref="ArgumentException">An argument is not a variable or is given twice.</exception>
    public BddSpace(params IReadOnlyList<BooleanExpression> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        Order = [.. order.Select(v => BooleanExpression.AsVariable(v))];
        for (int i = 0; i < Order.Length; i++)
        {
            if (!_levels.TryAdd(Order[i].Name, i))
            {
                throw new ArgumentException($"{Order[i].Name} is listed twice.", nameof(order));
            }
        }

        // the terminals 0 and 1 lie below every variable
        _nodes.Add((Order.Length, 0, 0));
        _nodes.Add((Order.Length, 1, 1));
    }

    /// <summary>The variables from the top of the diagrams to the bottom.</summary>
    public ImmutableArray<BooleanVariable> Order { get; }

    /// <summary>The constant false.</summary>
    public Bdd False => new(this, 0);

    /// <summary>The constant true.</summary>
    public Bdd True => new(this, 1);

    /// <summary>The diagram of a propositional formula over variables of the order.</summary>
    /// <exception cref="ArgumentException">A variable of the formula is not in the order.</exception>
    /// <exception cref="NotSupportedException">The formula is not propositional, or more than $10^6$ nodes are needed.</exception>
    public Bdd Of(BooleanExpression formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        lock (Gate)
        {
            return new(this, Build(formula, new(ReferenceEqualityComparer.Instance)));
        }
    }

    internal (int Level, int Low, int High) Node(int id) => _nodes[id];

    internal int LevelOf(BooleanExpression variable)
    {
        var name = BooleanExpression.AsVariable(variable).Name;
        return _levels.TryGetValue(name, out int level) ? level
            : throw new ArgumentException($"{name} is not in the variable order of this space.", nameof(variable));
    }

    internal int Make(int level, int low, int high)
    {
        if (low == high)
        {
            return low;
        }

        if (_unique.TryGetValue((level, low, high), out int id))
        {
            return id;
        }

        if (_nodes.Count >= MaxNodes)
        {
            throw new NotSupportedException($"The diagram needs more than {MaxNodes} nodes; try another variable order.");
        }

        _unique[(level, low, high)] = id = _nodes.Count;
        _nodes.Add((level, low, high));
        return id;
    }

    // 0 and, 1 or, 2 exclusive or
    internal int Apply(int operation, int a, int b)
    {
        switch (operation)
        {
            case 0 when a == 0 || b == 0: return 0;
            case 0 when a == 1 || a == b: return b;
            case 0 when b == 1: return a;
            case 1 when a == 1 || b == 1: return 1;
            case 1 when a == 0 || a == b: return b;
            case 1 when b == 0: return a;
            case 2 when a == b: return 0;
            case 2 when a == 0: return b;
            case 2 when b == 0: return a;
        }

        var key = a < b ? (operation, a, b) : (operation, b, a);
        if (_cache.TryGetValue(key, out int result))
        {
            return result;
        }

        var x = _nodes[a];
        var y = _nodes[b];
        int level = Math.Min(x.Level, y.Level);
        result = Make(level,
            Apply(operation, x.Level == level ? x.Low : a, y.Level == level ? y.Low : b),
            Apply(operation, x.Level == level ? x.High : a, y.Level == level ? y.High : b));
        _cache[key] = result;
        return result;
    }

    private int Build(BooleanExpression e, Dictionary<BooleanExpression, int> done)
    {
        if (done.TryGetValue(e, out int id))
        {
            return id;
        }

        int Of(BooleanExpression child) => Build(child, done);
        id = e switch
        {
            BooleanConstant c => c.Value ? 1 : 0,
            BooleanVariable v => Make(LevelOf(v), 0, 1),
            NotExpression n => Apply(2, Of(n.Operand), 1),
            AndExpression a => Apply(0, Of(a.Left), Of(a.Right)),
            OrExpression o => Apply(1, Of(o.Left), Of(o.Right)),
            XorExpression x => Apply(2, Of(x.Left), Of(x.Right)),
            ImpliesExpression i => Apply(1, Apply(2, Of(i.Antecedent), 1), Of(i.Consequent)),
            IffExpression i => Apply(2, Apply(2, Of(i.Left), Of(i.Right)), 1),
            _ => throw new NotSupportedException($"Not a propositional formula: {e}"),
        };
        done[e] = id;
        return id;
    }
}

/// <summary>
/// A Boolean function as a reduced ordered binary decision diagram. <c>&amp;</c>, <c>|</c>, <c>^</c> and <c>!</c> combine
/// diagrams of one <see cref="BddSpace"/>; equality is equality of the functions, also across spaces.
/// </summary>
public sealed class Bdd : IEquatable<Bdd>
{
    internal Bdd(BddSpace space, int node) => (Space, Root) = (space, node);

    /// <summary>The space of the diagram.</summary>
    public BddSpace Space { get; }

    private int Root { get; }

    /// <summary>The diagram of a formula, with the variables ordered as they first appear from left to right.</summary>
    public static Bdd Of(BooleanExpression formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var order = new List<BooleanExpression>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<BooleanExpression>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<BooleanExpression>([formula]);
        while (stack.TryPop(out var e))
        {
            if (!seen.Add(e))
            {
                continue;
            }

            if (e is BooleanVariable v && names.Add(v.Name))
            {
                order.Add(v);
            }

            var (left, right) = e switch
            {
                NotExpression n => (n.Operand, null),
                AndExpression a => (a.Left, a.Right),
                OrExpression o => (o.Left, o.Right),
                XorExpression x => (x.Left, x.Right),
                ImpliesExpression i => (i.Antecedent, i.Consequent),
                IffExpression i => (i.Left, i.Right),
                _ => ((BooleanExpression?)null, (BooleanExpression?)null),
            };
            if (right is not null)
            {
                stack.Push(right);
            }

            if (left is not null)
            {
                stack.Push(left);
            }
        }

        return new BddSpace(order).Of(formula);
    }

    /// <summary>True for the constant true, that is for a tautology.</summary>
    public bool IsTrue => Root == 1;

    /// <summary>True for the constant false, that is for an unsatisfiable formula.</summary>
    public bool IsFalse => Root == 0;

    /// <summary>The number of nodes of the diagram, the terminals included.</summary>
    public int NodeCount => Reachable().Count;

    /// <summary>The variables the function depends on, from the top.</summary>
    public ImmutableArray<BooleanVariable> Support
    {
        get
        {
            var levels = Reachable().Where(n => n > 1).Select(n => Space.Node(n).Level).Distinct().Order();
            return [.. levels.Select(l => Space.Order[l])];
        }
    }

    /// <summary>Conjunction.</summary>
    public static Bdd operator &(Bdd a, Bdd b) => Combine(0, a, b);

    /// <summary>Disjunction.</summary>
    public static Bdd operator |(Bdd a, Bdd b) => Combine(1, a, b);

    /// <summary>Exclusive or.</summary>
    public static Bdd operator ^(Bdd a, Bdd b) => Combine(2, a, b);

    /// <summary>Negation.</summary>
    public static Bdd operator !(Bdd a)
    {
        ArgumentNullException.ThrowIfNull(a);
        return Combine(2, a, a.Space.True);
    }

    /// <summary>$a \Rightarrow b$.</summary>
    public Bdd Implies(Bdd other) => !this | other;

    /// <summary>$a \Leftrightarrow b$.</summary>
    public Bdd Iff(Bdd other) => !(this ^ other);

    /// <summary>The number of assignments of all variables of the space that make the function true.</summary>
    public BigInteger CountModels()
    {
        var counts = new Dictionary<int, BigInteger> { [0] = 0, [1] = 1 };
        lock (Space.Gate)
        {
            // assignments of the variables from the level of the node downwards
            BigInteger Count(int id)
            {
                if (!counts.TryGetValue(id, out var c))
                {
                    var (level, low, high) = Space.Node(id);
                    counts[id] = c = (Count(low) << (Space.Node(low).Level - level - 1))
                        + (Count(high) << (Space.Node(high).Level - level - 1));
                }

                return c;
            }

            return Count(Root) << Space.Node(Root).Level;
        }
    }

    /// <summary>The value for an assignment: <c>f.Evaluate(a.Is(true), b.Is(false))</c>.</summary>
    /// <exception cref="ArgumentException">A variable the value depends on is not given, or it is given twice with both values.</exception>
    public bool Evaluate(params IReadOnlyList<BooleanBinding> values)
    {
        var given = Levels(values);
        lock (Space.Gate)
        {
            int id = Root;
            while (id > 1)
            {
                var (level, low, high) = Space.Node(id);
                id = given.TryGetValue(level, out bool v) ? (v ? high : low)
                    : throw new ArgumentException($"No value for {Space.Order[level].Name}.", nameof(values));
            }

            return id == 1;
        }
    }

    /// <summary>The value for an assignment by variable name, as <see cref="BooleanExpression.Evaluate(IReadOnlyDictionary{string, bool})"/> takes it.</summary>
    /// <exception cref="ArgumentException">A variable the value depends on is not given.</exception>
    public bool Evaluate(IReadOnlyDictionary<string, bool> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        lock (Space.Gate)
        {
            int id = Root;
            while (id > 1)
            {
                var (level, low, high) = Space.Node(id);
                id = values.TryGetValue(Space.Order[level].Name, out bool v) ? (v ? high : low)
                    : throw new ArgumentException($"No value for {Space.Order[level].Name}.", nameof(values));
            }

            return id == 1;
        }
    }

    /// <summary>An assignment of all variables of the space that makes the function true, or <c>null</c> if there is none.</summary>
    public ImmutableArray<BooleanBinding>? AnyModel()
    {
        if (Root == 0)
        {
            return null;
        }

        var values = new bool[Space.Order.Length];
        lock (Space.Gate)
        {
            for (int id = Root; id > 1;)
            {
                var (level, low, high) = Space.Node(id);
                values[level] = low == 0;
                id = low == 0 ? high : low;
            }
        }

        return [.. Space.Order.Select((v, i) => new BooleanBinding(v, values[i]))];
    }

    /// <summary>An assignment for which the two functions differ, or <c>null</c> if they are equal.</summary>
    public ImmutableArray<BooleanBinding>? Difference(Bdd other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return (this ^ other).AnyModel();
    }

    /// <summary>The function with some variables fixed: <c>f.Restrict(a.Is(true))</c>.</summary>
    public Bdd Restrict(params IReadOnlyList<BooleanBinding> values)
    {
        var given = Levels(values);
        lock (Space.Gate)
        {
            var done = new Dictionary<int, int>();
            int Walk(int id)
            {
                if (id <= 1)
                {
                    return id;
                }

                if (!done.TryGetValue(id, out int result))
                {
                    var (level, low, high) = Space.Node(id);
                    done[id] = result = given.TryGetValue(level, out bool v)
                        ? Walk(v ? high : low) : Space.Make(level, Walk(low), Walk(high));
                }

                return result;
            }

            return new(Space, Walk(Root));
        }
    }

    /// <summary>True for an assignment if some values of the listed variables make the function true ($\exists$).</summary>
    public Bdd Exists(params IReadOnlyList<BooleanExpression> variables) => Quantify(variables, 1);

    /// <summary>True for an assignment if all values of the listed variables make the function true ($\forall$).</summary>
    public Bdd ForAll(params IReadOnlyList<BooleanExpression> variables) => Quantify(variables, 0);

    /// <summary>The function as a formula, read off the diagram.</summary>
    public BooleanExpression ToExpression()
    {
        var done = new Dictionary<int, BooleanExpression> { [0] = BooleanExpression.False, [1] = BooleanExpression.True };
        lock (Space.Gate)
        {
            BooleanExpression Walk(int id)
            {
                if (done.TryGetValue(id, out var e))
                {
                    return e;
                }

                var (level, low, high) = Space.Node(id);
                BooleanExpression v = Space.Order[level];
                return done[id] = (low, high) switch
                {
                    (0, 1) => v,
                    (1, 0) => !v,
                    (0, _) => v & Walk(high),
                    (_, 0) => !v & Walk(low),
                    (1, _) => !v | Walk(high),
                    (_, 1) => v | Walk(low),
                    _ => (v & Walk(high)) | (!v & Walk(low)),
                };
            }

            return Walk(Root);
        }
    }

    /// <summary>The same function in a new space with another variable order.</summary>
    /// <exception cref="ArgumentException">The order misses a variable the function depends on.</exception>
    public Bdd InOrder(params IReadOnlyList<BooleanExpression> order) => TransferTo(new BddSpace(order));

    /// <summary>
    /// The same function in a variable order found by sifting: every variable in turn is moved to the position that gives the
    /// fewest nodes. A heuristic; the result need not be the best order.
    /// </summary>
    public Bdd Sifted()
    {
        var best = this;
        int size = NodeCount;
        foreach (var variable in Space.Order)
        {
            var others = best.Space.Order.Where(v => v != variable).Cast<BooleanExpression>().ToList();
            for (int position = 0; position <= others.Count; position++)
            {
                var order = new List<BooleanExpression>(others);
                order.Insert(position, variable);
                try
                {
                    var candidate = best.InOrder(order);
                    int nodes = candidate.NodeCount;
                    if (nodes < size)
                    {
                        (best, size) = (candidate, nodes);
                    }
                }
                catch (NotSupportedException)
                {
                    // too many nodes for this order
                }
            }
        }

        return best;
    }

    /// <summary>
    /// The diagram as SVG: one row per variable, dashed arrows for the value 0, solid arrows for the value 1, the terminals at
    /// the bottom.
    /// </summary>
    /// <exception cref="NotSupportedException">The diagram has more than 300 nodes.</exception>
    public string ToSvg()
    {
        var ids = Reachable();
        if (ids.Count > 300)
        {
            throw new NotSupportedException($"A drawing of {ids.Count} nodes is not readable; at most 300 are drawn.");
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        static string Esc(string t) => System.Security.SecurityElement.Escape(t);
        var rows = ids.GroupBy(id => Space.Node(id).Level).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
        var rowOf = new Dictionary<int, int>();
        for (int row = 0; row < rows.Count; row++)
        {
            rows[row].ForEach(id => rowOf[id] = row);
        }

        // an arrow over several rows gets a slot of its own in every row between, so that it passes beside the nodes there
        const double dx = 74, passing = 34, dy = 82, r = 17, left = 20, clear = r + 4;
        var slots = rows.Select(row => row.Select(id => new BddSlot(id, 0, 0)).ToList()).ToList();
        var chains = new Dictionary<(int From, int Side), List<BddSlot>>();
        var parents = new Dictionary<BddSlot, List<BddSlot>>();
        for (int row = 0; row < rows.Count; row++)
        {
            foreach (int id in rows[row].Where(n => n > 1))
            {
                var node = Space.Node(id);
                foreach (var (child, side) in new[] { (node.Low, -1), (node.High, 1) })
                {
                    var chain = new List<BddSlot> { new(id, 0, 0) };
                    for (int between = row + 1; between < rowOf[child]; between++)
                    {
                        var slot = new BddSlot(id, side, between);
                        slots[between].Add(slot);
                        chain.Add(slot);
                    }

                    chain.Add(new BddSlot(child, 0, 0));
                    for (int i = 1; i < chain.Count; i++)
                    {
                        if (!parents.TryGetValue(chain[i], out var list))
                        {
                            parents[chain[i]] = list = [];
                        }

                        list.Add(chain[i - 1]);
                    }

                    chains[(id, side)] = chain;
                }
            }
        }

        double Wide(List<BddSlot> row) => row.Sum(s => s.Side == 0 ? dx : passing);
        double width = left + slots.Max(Wide) + 20, height = (rows.Count * dy) + 10;
        var at = new Dictionary<BddSlot, (double X, double Y)>();
        for (int row = 0; row < slots.Count; row++)
        {
            // order a row by the mean position of the parents
            var ordered = slots[row].OrderBy(s => parents.TryGetValue(s, out var p) ? p.Average(q => at[q].X) : 0)
                .ThenBy(s => s.Id).ThenBy(s => s.Side).ToList();
            double x = (width - Wide(ordered)) / 2;
            foreach (var slot in ordered)
            {
                double w = slot.Side == 0 ? dx : passing;
                at[slot] = (x + (w / 2), 30 + (row * dy));
                x += w;
            }
        }

        var svg = new System.Text.StringBuilder();
        svg.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {F(width)} {F(height)}\" width=\"{F(width)}\" height=\"{F(height)}\" "
            + "font-family=\"sans-serif\" font-size=\"14\" fill=\"currentColor\">");
        svg.AppendLine("<defs><marker id=\"tip\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto\">"
            + "<path d=\"M0 0L10 5L0 10z\" fill=\"currentColor\"/></marker></defs>");
        foreach (var ((id, side), chain) in chains)
        {
            // curves run between the rows only; through a row an arrow goes straight down
            var from = at[chain[0]];
            var path = new System.Text.StringBuilder($"M{F(from.X + (side * r * 0.65))} {F(from.Y + (r * 0.75))}");
            var previous = (X: from.X + (side * r * 0.65), Y: from.Y + (r * 0.75));
            for (int i = 1; i < chain.Count; i++)
            {
                var slot = at[chain[i]];
                bool last = i == chain.Count - 1;
                var next = last
                    ? (X: slot.X + (Math.Sign(previous.X - slot.X) * 8), Y: slot.Y - (chain[i].Id > 1 ? 15 : r))
                    : (X: slot.X, Y: slot.Y - clear);
                double middle = (previous.Y + next.Y) / 2;
                path.Append($"C{F(previous.X)} {F(middle)} {F(next.X)} {F(middle)} {F(next.X)} {F(next.Y)}");
                if (!last)
                {
                    previous = (next.X, slot.Y + clear);
                    path.Append($"L{F(previous.X)} {F(previous.Y)}");
                }
            }

            var child = chain[^1].Id;
            svg.AppendLine($"<path d=\"{path}\" data-from=\"{id}\" data-to=\"{child}\" fill=\"none\" stroke=\"currentColor\""
                + $"{(side < 0 ? " stroke-dasharray=\"5 4\"" : "")} marker-end=\"url(#tip)\"/>");
        }

        foreach (int id in ids)
        {
            var (x, y) = at[new BddSlot(id, 0, 0)];
            var text = id > 1 ? Space.Order[Space.Node(id).Level].Name : id == 1 ? "1" : "0";
            svg.AppendLine(id > 1
                ? $"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{F(r)}\" data-node=\"{id}\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.5\"/>"
                : $"<rect x=\"{F(x - r)}\" y=\"{F(y - r)}\" width=\"{F(2 * r)}\" height=\"{F(2 * r)}\" data-node=\"{id}\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.5\"/>");
            svg.AppendLine($"<text x=\"{F(x)}\" y=\"{F(y)}\" text-anchor=\"middle\" dominant-baseline=\"central\">{Esc(text)}</text>");
        }

        svg.AppendLine("</svg>");
        return svg.ToString();
    }

    /// <summary>Whether both are the same function, whatever their orders are.</summary>
    public bool Equals(Bdd? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(Space, other.Space))
        {
            return Root == other.Root;
        }

        var names = Space.Order.Select(v => v.Name).ToHashSet(StringComparer.Ordinal);
        return other.Support.All(v => names.Contains(v.Name)) && other.TransferTo(Space).Root == Root;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as Bdd);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        // the values at 32 assignments that depend on the variable names only, so the hash does not depend on the order
        int hash = 0;
        lock (Space.Gate)
        {
            for (int sample = 0; sample < 32; sample++)
            {
                int id = Root;
                while (id > 1)
                {
                    var (level, low, high) = Space.Node(id);
                    id = (HashCode.Combine(Space.Order[level].Name, sample) & 1) != 0 ? high : low;
                }

                hash |= id << sample;
            }
        }

        return hash;
    }

    /// <summary>Equal functions.</summary>
    public static bool operator ==(Bdd? left, Bdd? right) => left is null ? right is null : left.Equals(right);

    /// <summary>Different functions.</summary>
    public static bool operator !=(Bdd? left, Bdd? right) => !(left == right);

    /// <inheritdoc/>
    public override string ToString() => ToExpression().ToString()!;

    private static Bdd Combine(int operation, Bdd a, Bdd b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (!ReferenceEquals(a.Space, b.Space))
        {
            throw new InvalidOperationException("The diagrams belong to different spaces: build both with one BddSpace (space.Of(...)).");
        }

        lock (a.Space.Gate)
        {
            return new(a.Space, a.Space.Apply(operation, a.Root, b.Root));
        }
    }

    private Bdd Quantify(IReadOnlyList<BooleanExpression> variables, int operation)
    {
        ArgumentNullException.ThrowIfNull(variables);
        var result = this;
        foreach (var variable in variables)
        {
            var v = BooleanExpression.AsVariable(variable);
            result = Combine(operation, result.Restrict(new BooleanBinding(v, false)), result.Restrict(new BooleanBinding(v, true)));
        }

        return result;
    }

    private Dictionary<int, bool> Levels(IReadOnlyList<BooleanBinding> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var given = new Dictionary<int, bool>();
        foreach (var binding in values)
        {
            ArgumentNullException.ThrowIfNull(binding, nameof(values));
            int level = Space.LevelOf(binding.Variable);
            if (!given.TryAdd(level, binding.Value) && given[level] != binding.Value)
            {
                throw new ArgumentException($"{binding.Variable.Name} gets both values.", nameof(values));
            }
        }

        return given;
    }

    private Bdd TransferTo(BddSpace target)
    {
        var done = new Dictionary<int, int> { [0] = 0, [1] = 1 };
        lock (Space.Gate)
        {
            lock (target.Gate)
            {
                int Walk(int id)
                {
                    if (done.TryGetValue(id, out int result))
                    {
                        return result;
                    }

                    var (level, low, high) = Space.Node(id);
                    int v = target.Make(target.LevelOf(Space.Order[level]), 0, 1);
                    int l = Walk(low), h = Walk(high);
                    return done[id] = target.Apply(1, target.Apply(0, v, h), target.Apply(0, target.Apply(2, v, 1), l));
                }

                return new(target, Walk(Root));
            }
        }
    }

    // the nodes of this diagram, parents before children
    private List<int> Reachable()
    {
        var seen = new HashSet<int> { Root };
        var list = new List<int> { Root };
        lock (Space.Gate)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] > 1)
                {
                    var (_, low, high) = Space.Node(list[i]);
                    foreach (int child in new[] { low, high })
                    {
                        if (seen.Add(child))
                        {
                            list.Add(child);
                        }
                    }
                }
            }
        }

        return list;
    }
}

// a place in a drawing: a node (side 0) or a passage of the arrow of a node through a row
internal readonly record struct BddSlot(int Id, int Side, int Row);
