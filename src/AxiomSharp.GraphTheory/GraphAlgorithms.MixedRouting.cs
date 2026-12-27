using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // an edge (both directions allowed) or an arc (From to To only) that the walk has to use
    private readonly record struct Street(int From, int To, Rational Weight, bool OneWay);

    // strong branching looks at this many uncovered edges
    private const int BranchCandidates = 8;

    /// <summary>
    /// A shortest closed walk in a mixed graph that uses every two-way edge and every one-way arc at least once (mixed route inspection), or <c>null</c> if there is
    /// none: the streets, with edges usable both ways, do not connect every vertex that has a street with every other one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// With $x_{uv}, x_{vu} \ge 0$ traversals of an edge and $x_a \ge 1$ of an arc, every vertex must be left as often as it is entered, $x_{uv} + x_{vu} \ge 1$, and
    /// $\sum w x$ is minimal. The problem is NP-hard. It is solved by branch and bound: the linear relaxation is a minimum-cost flow, and an edge that it does not cover
    /// is fixed to one direction or the other. If every vertex has an even number of streets, no branching is needed and the time is polynomial.
    /// </para>
    /// <para>
    /// The two graphs share their vertices. A vertex pair may carry an edge and arcs at the same time; each is a street of its own. A step of the walk between such a
    /// pair can then stand for any of them, and <c>Length</c> counts the streets as the walk was built. Vertices without streets are not visited.
    /// </para>
    /// </remarks>
    /// <param name="undirected">The streets usable in both directions.</param>
    /// <param name="directed">The one-way streets.</param>
    /// <param name="cancellationToken">Stops a search that takes too long.</param>
    /// <exception cref="ArgumentException">A graph has the wrong kind of direction or a negative weight.</exception>
    public static TourResult<TVertex>? RouteInspection<TVertex>(Graph<TVertex> undirected, Graph<TVertex> directed, CancellationToken cancellationToken = default)
        where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(undirected);
        ArgumentNullException.ThrowIfNull(directed);
        if (undirected.IsDirected)
        {
            throw new ArgumentException("The first graph must be undirected.", nameof(undirected));
        }

        if (!directed.IsDirected)
        {
            throw new ArgumentException("The second graph must be directed.", nameof(directed));
        }

        if (undirected.Edges.Any(e => e.Weight.IsNegative))
        {
            throw new ArgumentException("Weights must not be negative.", nameof(undirected));
        }

        if (directed.Edges.Any(e => e.Weight.IsNegative))
        {
            throw new ArgumentException("Weights must not be negative.", nameof(directed));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var vertices = undirected.Vertices.Concat(directed.Vertices).Distinct().ToList();
        var index = IndexOf(vertices);
        var all = undirected.Edges.Select(e => new Street(index[e.Source], index[e.Target], e.Weight, false))
            .Concat(directed.Edges.Select(e => new Street(index[e.Source], index[e.Target], e.Weight, true)))
            .ToList();
        if (all.Count == 0)
        {
            return new([.. vertices.Take(1)], Rational.Zero);
        }

        if (!StronglyConnected(all, vertices.Count))
        {
            return null;
        }

        // a loop is used exactly once and does not change any balance
        var streets = all.Where(s => s.From != s.To).ToList();
        (int Forward, int Backward)[] uses;
        using (Steps.Suppress())
        {
            uses = ShortestMixedUses(streets, vertices.Count, cancellationToken);
        }

        var multigraph = new Multigraph<TVertex>(isDirected: true);
        foreach (var loop in all.Where(s => s.From == s.To))
        {
            multigraph.AddEdge(vertices[loop.From], vertices[loop.To], loop.Weight);
        }

        for (int i = 0; i < streets.Count; i++)
        {
            multigraph.AddEdges(vertices[streets[i].From], vertices[streets[i].To], uses[i].Forward, streets[i].Weight);
            multigraph.AddEdges(vertices[streets[i].To], vertices[streets[i].From], uses[i].Backward, streets[i].Weight);
        }

        var circuit = FindEulerianCircuit(multigraph)!;
        var length = circuit.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight);
        Steps.Add($"Shortest closed walk over all streets of the mixed graph: {circuit.Count} steps, length {length}");
        return new([circuit[0].Source, .. circuit.Select(e => e.Target)], length);
    }

    // every vertex with a street reaches every other one and is reached by it; edges count in both directions
    private static bool StronglyConnected(List<Street> streets, int n)
    {
        return Reaches(false) && Reaches(true);

        bool Reaches(bool backwards)
        {
            var next = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
            foreach (var street in streets)
            {
                var (from, to) = backwards ? (street.To, street.From) : (street.From, street.To);
                next[from].Add(to);
                if (!street.OneWay)
                {
                    next[to].Add(from);
                }
            }

            var seen = new HashSet<int> { streets[0].From };
            var open = new Stack<int>(seen);
            while (open.TryPop(out int v))
            {
                foreach (int w in next[v].Where(seen.Add))
                {
                    open.Push(w);
                }
            }

            return streets.TrueForAll(s => seen.Contains(s.From) && seen.Contains(s.To));
        }
    }

    // Branch and bound over the directions of the edges. A node fixes some edges (+1: at least once From to To, -1: at least once back).
    // In the net number y = x_uv - x_vu of traversals the least cost of a street is convex: w y (y >= 1) for an arc, w max(1, |y|) for a free
    // edge, since this is all that x_uv + x_vu >= 1 with fractions asks, and w (1 + |y - 1|) for an edge fixed to +1. So the relaxation of a
    // node is a minimum-cost circulation with whole y; it is a lower bound for every whole solution of the node.
    // Leaf: if every free edge has y != 0, then x = |y| in one direction is a whole solution that attains the bound.
    // Branching: an edge with y = 0 is used at least once in some direction, so the two children together hold all solutions of the node.
    // Each child has one free edge less, so the search ends. Using each uncovered edge once in both directions gives a solution at every node.
    private static (int Forward, int Backward)[] ShortestMixedUses(List<Street> streets, int n, CancellationToken cancellationToken)
    {
        var (best, bestCost) = EvenAugmentation(streets, n, cancellationToken);
        var root = new Circulation(streets, n, halved: false);
        var open = new Stack<Circulation>();
        Visit(root);
        while (open.TryPop(out var node))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (node.Cost >= bestCost)
            {
                continue;
            }

            // strong branching: the edge whose cheaper child has the largest bound
            (Circulation Low, Circulation High)? chosen = null;
            var candidates = Enumerable.Range(0, streets.Count).Where(node.IsUncovered).Where(i => !streets[i].Weight.IsZero)
                .OrderByDescending(i => streets[i].Weight).Take(BranchCandidates);
            foreach (int i in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (low, high) = (node.Fix(i, 1), node.Fix(i, -1));
                if (high.Cost < low.Cost)
                {
                    (low, high) = (high, low);
                }

                if (chosen is not { } known || low.Cost > known.Low.Cost || (low.Cost == known.Low.Cost && high.Cost > known.High.Cost))
                {
                    chosen = (low, high);
                }

                if (low.Cost >= bestCost)
                {
                    break;
                }
            }

            if (chosen is var (cheaper, dearer))
            {
                // the cheaper child is visited first
                Visit(dearer);
                Visit(cheaper);
            }
        }

        return best;

        // keeps the solution that a node gives and puts the node aside if it can still hold a better one
        void Visit(Circulation node)
        {
            if (node.Cost >= bestCost)
            {
                return;
            }

            node.OrientCycles();
            var cost = node.Cost;
            bool undecided = false;
            for (int i = 0; i < streets.Count; i++)
            {
                if (node.IsUncovered(i))
                {
                    cost += streets[i].Weight;
                    undecided |= !streets[i].Weight.IsZero;
                }
            }

            if (cost < bestCost)
            {
                (best, bestCost) = (node.Uses(), cost);
            }

            if (undecided && node.Cost < bestCost)
            {
                open.Push(node);
            }
        }
    }

    // A minimum-cost circulation in the net numbers of traversals, by successive shortest paths with vertex potentials. A child differs from
    // its parent in one edge, so it needs one more shortest path only.
    // halved: all balances are even and y moves in steps of two; then every free edge keeps an odd y and none is uncovered.
    private sealed class Circulation
    {
        private readonly List<Street> _streets;
        private readonly List<int>[] _incident;
        private readonly int _step;
        private readonly sbyte[] _fixedTo;
        private readonly int[] _net;
        private readonly Rational[] _potential;

        public Circulation(List<Street> streets, int n, bool halved)
        {
            _streets = streets;
            _incident = [.. Enumerable.Range(0, n).Select(_ => new List<int>())];
            _step = halved ? 2 : 1;
            _fixedTo = new sbyte[streets.Count];
            _net = new int[streets.Count];
            _potential = new Rational[n];
            var excess = new int[n];
            for (int i = 0; i < streets.Count; i++)
            {
                var (from, to, _, oneWay) = streets[i];
                _incident[from].Add(i);
                _incident[to].Add(i);
                _net[i] = oneWay ? 1 : halved ? -1 : 0;
                excess[to] += _net[i];
                excess[from] -= _net[i];
                Cost += streets[i].Weight;
            }

            Balance(excess);
        }

        private Circulation(Circulation parent)
        {
            (_streets, _incident, _step, Cost) = (parent._streets, parent._incident, parent._step, parent.Cost);
            _fixedTo = [.. parent._fixedTo];
            _net = [.. parent._net];
            _potential = [.. parent._potential];
        }

        public Rational Cost { get; private set; }

        public bool IsUncovered(int i) => !_streets[i].OneWay && _fixedTo[i] == 0 && _net[i] == 0;

        // the node in which the uncovered edge i is used at least once in the given direction
        public Circulation Fix(int i, sbyte direction)
        {
            var child = new Circulation(this);
            var (from, to, _, _) = _streets[i];
            child._fixedTo[i] = direction;
            child._net[i] = direction;
            var excess = new int[_potential.Length];
            excess[to] += direction;
            excess[from] -= direction;
            child.Balance(excess);
            return child;
        }

        // uncovered edges that form a cycle are used once around it: the balances and the cost stay the same
        public void OrientCycles()
        {
            for (bool found = true; found;)
            {
                found = false;
                var forest = Enumerable.Range(0, _potential.Length).Select(_ => new List<(int To, int Street)>()).ToArray();
                for (int i = 0; i < _streets.Count && !found; i++)
                {
                    if (!IsUncovered(i))
                    {
                        continue;
                    }

                    var (from, to) = (_streets[i].From, _streets[i].To);
                    if (Path(to, from, -1) is { } path)
                    {
                        _net[i] = 1;
                        foreach (var (at, street) in path)
                        {
                            _net[street] = _streets[street].From == at ? 1 : -1;
                        }

                        found = true;
                    }
                    else
                    {
                        forest[from].Add((to, i));
                        forest[to].Add((from, i));
                    }
                }

                // the steps of the forest path from one vertex to another, each with the vertex it starts at
                List<(int At, int Street)>? Path(int at, int goal, int came)
                {
                    if (at == goal)
                    {
                        return [];
                    }

                    foreach (var (next, street) in forest[at])
                    {
                        if (street != came && Path(next, goal, street) is { } rest)
                        {
                            rest.Add((at, street));
                            return rest;
                        }
                    }

                    return null;
                }
            }
        }

        // the traversals in both directions; an uncovered edge is used once each way
        public (int Forward, int Backward)[] Uses() => [.. _streets.Select((street, i) =>
        {
            int y = _net[i];
            if (IsUncovered(i))
            {
                return (1, 1);
            }

            // a fixed edge whose net number points the other way is used once in its direction and |y| + 1 times against it
            return _fixedTo[i] switch
            {
                > 0 when y <= 0 => (1, 1 - y),
                < 0 when y >= 0 => (1 + y, 1),
                _ => (Math.Max(y, 0), Math.Max(-y, 0)),
            };
        })];

        // the least cost of street i with the net number y, or null if y is not allowed
        private Rational? Price(int i, int y)
        {
            var (_, _, weight, oneWay) = _streets[i];
            if (oneWay)
            {
                return y >= 1 ? weight * y : null;
            }

            int uses = _fixedTo[i] == 0 ? Math.Max(1, Math.Abs(y)) : 1 + Math.Abs(y - _fixedTo[i]);
            return weight * uses;
        }

        // sends the excess to the deficits along cheapest paths; the potentials keep every reduced step cost at least 0
        private void Balance(int[] excess)
        {
            int n = excess.Length;
            var distance = new Rational?[n];
            var last = new (int Street, int Sign)[n];
            var queue = new PriorityQueue<int, Rational>();
            while (Array.Exists(excess, x => x > 0))
            {
                Array.Clear(distance);
                queue.Clear();
                for (int v = 0; v < n; v++)
                {
                    if (excess[v] > 0)
                    {
                        distance[v] = Rational.Zero;
                        queue.Enqueue(v, Rational.Zero);
                    }
                }

                int end = -1;
                while (end < 0 && queue.TryDequeue(out int v, out var reached))
                {
                    if (reached > distance[v]!.Value)
                    {
                        continue;
                    }

                    if (excess[v] < 0)
                    {
                        end = v;
                        break;
                    }

                    foreach (int i in _incident[v])
                    {
                        int sign = _streets[i].From == v ? 1 : -1;
                        int w = sign > 0 ? _streets[i].To : _streets[i].From;
                        if (Price(i, _net[i] + (sign * _step)) is not { } price)
                        {
                            continue;
                        }

                        var next = reached + price - Price(i, _net[i])!.Value + _potential[v] - _potential[w];
                        if (distance[w] is not { } old || next < old)
                        {
                            distance[w] = next;
                            last[w] = (i, sign);
                            queue.Enqueue(w, next);
                        }
                    }
                }

                // strong connectivity gives a path to a deficit
                var length = distance[end]!.Value;
                for (int v = 0; v < n; v++)
                {
                    _potential[v] += distance[v] is { } d && d < length ? d : length;
                }

                excess[end] += _step;
                int at = end;
                while (excess[at] <= 0 || at == end)
                {
                    var (i, sign) = last[at];
                    Cost += Price(i, _net[i] + (sign * _step))!.Value - Price(i, _net[i])!.Value;
                    _net[i] += sign * _step;
                    at = sign > 0 ? _streets[i].From : _streets[i].To;
                }

                excess[at] -= _step;
            }
        }
    }

    // A first solution: repeat shortest paths (ignoring directions) between the vertices with an odd number of streets until every number is
    // even, then every balance is even and the flow in units of two covers all edges. Without odd vertices this is optimal.
    private static ((int Forward, int Backward)[] Uses, Rational Cost) EvenAugmentation(List<Street> streets, int n, CancellationToken cancellationToken)
    {
        var degree = new int[n];
        var plain = new Graph<int>();
        var cheapest = new Dictionary<(int, int), int>();
        for (int i = 0; i < streets.Count; i++)
        {
            var (from, to, weight, _) = streets[i];
            degree[from]++;
            degree[to]++;
            var pair = (Math.Min(from, to), Math.Max(from, to));
            if (!cheapest.TryGetValue(pair, out int known) || weight < streets[known].Weight)
            {
                cheapest[pair] = i;
                plain.AddEdge(from, to, weight);
            }
        }

        var augmented = new List<Street>(streets);
        var copyOf = Enumerable.Range(0, streets.Count).ToList();
        var odd = Enumerable.Range(0, n).Where(v => degree[v] % 2 != 0).ToList();
        if (odd.Count > 0)
        {
            var paths = odd.ToDictionary(v => v, v => Dijkstra(plain, v));
            var pairs = new Graph<int>();
            for (int i = 0; i < odd.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (int j = 0; j < i; j++)
                {
                    if (paths[odd[i]].DistanceTo(odd[j]) is { } distance)
                    {
                        pairs.AddEdge(odd[i], odd[j], distance);
                    }
                }
            }

            foreach (var pair in MinimumWeightPerfectMatching(pairs)!.Pairs)
            {
                var path = paths[pair.Left].PathTo(pair.Right)!;
                for (int k = 1; k < path.Count; k++)
                {
                    int i = cheapest[(Math.Min(path[k - 1], path[k]), Math.Max(path[k - 1], path[k]))];
                    augmented.Add(streets[i]);
                    copyOf.Add(i);
                }
            }
        }

        var even = new Circulation(augmented, n, halved: true);
        var uses = even.Uses();
        var merged = new (int Forward, int Backward)[streets.Count];
        for (int i = 0; i < augmented.Count; i++)
        {
            merged[copyOf[i]].Forward += uses[i].Forward;
            merged[copyOf[i]].Backward += uses[i].Backward;
        }

        return (merged, even.Cost);
    }
}
