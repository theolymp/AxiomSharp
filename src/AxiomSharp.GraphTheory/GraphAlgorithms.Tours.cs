using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // the shortest tour as an order of the vertices, or null if there is none; weight[i, j] = null marks a missing arc
    private static int[]? TourByBranchAndBound(Rational?[,] weight, bool isDirected, CancellationToken cancellationToken)
    {
        int n = weight.GetLength(0);
        var denominator = BigInteger.One;
        foreach (var w in weight)
        {
            if (w is { } value)
            {
                denominator = denominator / BigInteger.GreatestCommonDivisor(denominator, value.Denominator) * value.Denominator;
            }
        }

        // whole numbers, enlarged by a factor so that whole multipliers are fine enough
        var whole = new BigInteger?[n, n];
        var largest = BigInteger.One;
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (i != j && weight[i, j] is { } value)
                {
                    var scaled = value.Numerator * (denominator / value.Denominator);
                    whole[i, j] = scaled;
                    largest = BigInteger.Max(largest, BigInteger.Abs(scaled));
                }
            }
        }

        var unit = BigInteger.Max(1, (1 << 20) / largest);
        return largest * unit * n * n < BigInteger.One << 50
            ? new TourSearch<long>(whole, unit, isDirected, cancellationToken).Run()
            : new TourSearch<BigInteger>(whole, unit, isDirected, cancellationToken).Run();
    }

    // Branch and bound with the 1-tree bound: a tour is a spanning tree without vertex 0 plus two edges at vertex 0, with degree 2 everywhere. Adding a multiplier p[v]
    // to all edges at v changes every tour by 2 p[v], so (cheapest 1-tree) - 2 sum p is a lower bound for all whole p; all arithmetic is exact.
    // A directed problem becomes an undirected one with an entry i and an exit n + i per vertex, joined by an edge that must be used.
    private sealed class TourSearch<T> where T : struct, IBinaryInteger<T>
    {
        private const sbyte Free = 0, Forced = 1, Forbidden = -1;

        private readonly int _n, _size;
        private readonly bool _isDirected;
        private readonly T _unit, _penalty;
        private readonly T[,] _arcs, _edges;
        private readonly CancellationToken _cancellationToken;

        // the current 1-tree: the neighbour through which a vertex was joined, the order of joining, and the two neighbours of vertex 0
        private readonly int[] _parent, _order, _degree;
        private readonly T[] _key;
        private readonly bool[] _done;
        private int _first, _second;

        // a tour must be shorter than this to be of interest
        private T _limit;
        private int[]? _best;

        public TourSearch(BigInteger?[,] whole, BigInteger unit, bool isDirected, CancellationToken cancellationToken)
        {
            _n = whole.GetLength(0);
            _size = isDirected ? 2 * _n : _n;
            _isDirected = isDirected;
            _unit = T.CreateChecked(unit);
            _cancellationToken = cancellationToken;
            _arcs = new T[_n, _n];
            _edges = new T[_size, _size];
            (_parent, _order, _degree, _key, _done) = (new int[_size], new int[_size], new int[_size], new T[_size], new bool[_size]);

            var largest = BigInteger.One;
            foreach (var w in whole)
            {
                largest = BigInteger.Max(largest, BigInteger.Abs(w ?? 0));
            }

            // no tour is longer than n times the largest weight
            _limit = T.CreateChecked((largest * _n + 1) * unit);
            _penalty = T.CreateChecked((largest * _n + 1) * unit * 2);
            Root = new sbyte[_size * _size];
            Array.Fill(Root, Forbidden);
            for (int i = 0; i < _n; i++)
            {
                for (int j = 0; j < _n; j++)
                {
                    _arcs[i, j] = whole[i, j] is { } w ? T.CreateChecked(w * unit) : _penalty;
                    if (whole[i, j] is not null)
                    {
                        int from = isDirected ? _n + i : i;
                        _edges[from, j] = _edges[j, from] = _arcs[i, j];
                        Set(Root, from, j, Free);
                    }
                }

                if (isDirected)
                {
                    Set(Root, i, _n + i, Forced);
                }
            }
        }

        private sbyte[] Root { get; }

        public int[]? Run()
        {
            if (!Propagate(Root))
            {
                return null;
            }

            Improve();
            var open = new Stack<(sbyte[] State, T[] Multipliers)>();
            open.Push((Root, new T[_size]));
            while (open.TryPop(out var node))
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var (state, p) = node;
                if (!Bound(state, p, state == Root ? 60 * _size : 40) || !Eliminate(state, p) || !Propagate(state))
                {
                    continue;
                }

                // the 1-tree of the best multipliers: it is a tour (found in Bound), or some vertex has degree 3 or more
                var (a, b) = Branch(state);
                if (a < 0)
                {
                    // the edge was fixed meanwhile: bound the smaller problem again
                    open.Push((state, p));
                    continue;
                }

                foreach (var decision in (ReadOnlySpan<sbyte>)[Forbidden, Forced])
                {
                    var child = (sbyte[])state.Clone();
                    Set(child, a, b, decision);
                    if (Propagate(child))
                    {
                        open.Push((child, (T[])p.Clone()));
                    }
                }
            }

            return _best;
        }

        private void Set(sbyte[] state, int i, int j, sbyte value) => state[i * _size + j] = state[j * _size + i] = value;

        // raises the lower bound by the subgradient method and leaves the best multipliers in p; false if no shorter tour is possible
        private bool Bound(sbyte[] state, T[] p, int steps)
        {
            var current = (T[])p.Clone();
            T? best = null;
            int factor = state == Root ? 128 : 32, stalled = 0, patience = Math.Max(5, steps / 12);
            for (int step = 0; step < steps && factor > 0; step++)
            {
                if (OneTree(state, current) is not { } value)
                {
                    return false;
                }

                if (value > _limit - _unit)
                {
                    return false;
                }

                int norm = 0;
                for (int v = 0; v < _size; v++)
                {
                    norm += (_degree[v] - 2) * (_degree[v] - 2);
                }

                if (norm == 0)
                {
                    // the cheapest 1-tree is a tour, hence the shortest one here
                    (_limit, _best) = (value, ReadTour());
                    return false;
                }

                if (best is not { } old || value > old)
                {
                    best = value;
                    current.CopyTo(p, 0);
                    stalled = 0;
                }
                else if (++stalled >= patience)
                {
                    (factor, stalled) = (factor / 2, 0);
                }

                var length = T.Max(T.One, T.CreateChecked(factor) * (_limit - value) / T.CreateChecked(64 * norm));
                for (int v = 0; v < _size; v++)
                {
                    current[v] += length * T.CreateChecked(_degree[v] - 2);
                }
            }

            return true;
        }

        // the cheapest 1-tree with all forced and no forbidden edges, minus twice the sum of the multipliers; null if there is none
        private T? OneTree(sbyte[] state, T[] p)
        {
            Array.Clear(_degree);
            Array.Clear(_done);
            Array.Fill(_parent, -1);
            var total = T.Zero;
            int next = 1;
            for (int count = 0; count < _size - 1; count++)
            {
                int v = next;
                _done[v] = true;
                _order[count] = v;
                if (count > 0)
                {
                    int u = _parent[v];
                    total += Cost(u, v);
                    _degree[u]++;
                    _degree[v]++;
                }

                next = -1;
                bool nextForced = false;
                for (int w = 1; w < _size; w++)
                {
                    if (_done[w])
                    {
                        continue;
                    }

                    // forced edges come before all others
                    var kind = state[v * _size + w];
                    bool forced = _parent[w] >= 0 && state[_parent[w] * _size + w] == Forced;
                    if (kind == Forced || (kind == Free && !forced))
                    {
                        var cost = Cost(v, w);
                        if (_parent[w] < 0 || kind == Forced || cost < _key[w])
                        {
                            (_parent[w], _key[w], forced) = (v, cost, kind == Forced);
                        }
                    }

                    if (_parent[w] >= 0 && (next < 0 || (forced && !nextForced) || (forced == nextForced && _key[w] < _key[next])))
                    {
                        (next, nextForced) = (w, forced);
                    }
                }

                if (next < 0 && count < _size - 2)
                {
                    return null;
                }
            }

            (_first, _second) = (-1, -1);
            for (int w = 1; w < _size; w++)
            {
                if (state[w] == Forbidden)
                {
                    continue;
                }

                if (_first < 0 || Before(w, _first))
                {
                    (_first, _second) = (w, _first);
                }
                else if (_second < 0 || Before(w, _second))
                {
                    _second = w;
                }
            }

            if (_second < 0)
            {
                return null;
            }

            total += Cost(0, _first) + Cost(0, _second);
            _degree[0] = 2;
            _degree[_first]++;
            _degree[_second]++;
            foreach (var value in p)
            {
                total -= value + value;
            }

            return total;

            T Cost(int i, int j) => _edges[i, j] + p[i] + p[j];

            bool Before(int i, int j) => state[i] != state[j] ? state[i] == Forced : Cost(0, i) < Cost(0, j);
        }

        // forbids every edge whose use would raise the bound to the limit; leaves the 1-tree of p
        private bool Eliminate(sbyte[] state, T[] p)
        {
            if (OneTree(state, p) is not { } value)
            {
                return false;
            }

            var room = _limit - _unit - value;
            if (room < T.Zero)
            {
                return false;
            }

            // dearest[u, v]: the dearest edge that is not forced on the path between u and v in the tree
            var dearest = new T?[_size, _size];
            for (int k = 1; k < _size - 1; k++)
            {
                int v = _order[k], u = _parent[v];
                T? edge = state[u * _size + v] == Forced ? null : _edges[u, v] + p[u] + p[v];
                for (int l = 0; l < k; l++)
                {
                    int w = _order[l];
                    var other = w == u ? null : dearest[u, w];
                    var larger = edge is { } x && other is { } y ? T.Max(x, y) : edge ?? other;
                    dearest[v, w] = dearest[w, v] = larger;
                    if (w != u && state[v * _size + w] == Free && (larger is not { } removed || _edges[v, w] + p[v] + p[w] - removed > room))
                    {
                        Set(state, v, w, Forbidden);
                    }
                }
            }

            int leaving = state[_second] == Forced ? -1 : _second;
            for (int w = 1; w < _size; w++)
            {
                if (w != _first && w != _second && state[w] == Free
                    && (leaving < 0 || _edges[0, w] + p[w] - _edges[0, leaving] - p[leaving] > room))
                {
                    Set(state, 0, w, Forbidden);
                }
            }

            return true;
        }

        // a free edge of the 1-tree at a vertex of too high degree, preferably where one edge is already forced
        private (int, int) Branch(sbyte[] state)
        {
            var (a, b, best) = (-1, -1, -1);
            for (int w = 1; w < _size; w++)
            {
                if (_parent[w] >= 0)
                {
                    Consider(_parent[w], w);
                }
            }

            Consider(0, _first);
            Consider(0, _second);
            return (a, b);

            void Consider(int u, int v)
            {
                if (state[u * _size + v] != Free || (_degree[u] < 3 && _degree[v] < 3))
                {
                    return;
                }

                int score = Score(u) + Score(v);
                if (score > best)
                {
                    (a, b, best) = (u, v, score);
                }
            }

            int Score(int v) => _degree[v] < 3 ? 0 : _degree[v] + (state.AsSpan(v * _size, _size).Contains(Forced) ? _size : 0);
        }

        // the consequences of the decisions: two edges at every vertex and no shorter cycle; false if they contradict each other
        private bool Propagate(sbyte[] state)
        {
            var forced = new int[_size];
            var ends = new int[_size, 2];
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int v = 0; v < _size; v++)
                {
                    int available = 0;
                    forced[v] = 0;
                    for (int w = 0; w < _size; w++)
                    {
                        var kind = state[v * _size + w];
                        available += kind == Forbidden ? 0 : 1;
                        if (kind == Forced)
                        {
                            if (forced[v] == 2)
                            {
                                return false;
                            }

                            ends[v, forced[v]++] = w;
                        }
                    }

                    if (available < 2)
                    {
                        return false;
                    }

                    if ((forced[v] == 2) != (available == 2))
                    {
                        for (int w = 0; w < _size; w++)
                        {
                            if (state[v * _size + w] == Free)
                            {
                                Set(state, v, w, forced[v] == 2 ? Forbidden : Forced);
                            }
                        }

                        changed = true;
                    }
                }

                if (changed)
                {
                    continue;
                }

                // the forced edges form paths; the edge between the ends of a path would close a cycle
                int seen = 0;
                for (int start = 0; start < _size; start++)
                {
                    if (forced[start] == 0)
                    {
                        seen++;
                    }

                    if (forced[start] != 1)
                    {
                        continue;
                    }

                    var (previous, v, count) = (start, ends[start, 0], 2);
                    while (forced[v] == 2)
                    {
                        (previous, v, count) = (v, ends[v, 0] == previous ? ends[v, 1] : ends[v, 0], count + 1);
                    }

                    // every path is found from both ends
                    seen += start < v ? count : 0;
                    if (count > 2 && count < _size && state[start * _size + v] == Free)
                    {
                        Set(state, start, v, Forbidden);
                        changed = true;
                    }
                }

                // the vertices on no path lie on cycles: only one cycle through all vertices is allowed
                if (seen < _size && (seen > 0 || CycleLength() < _size))
                {
                    return false;
                }
            }

            return true;

            int CycleLength()
            {
                var (previous, v, count) = (0, ends[0, 0], 1);
                while (v != 0)
                {
                    (previous, v, count) = (v, ends[v, 0] == previous ? ends[v, 1] : ends[v, 0], count + 1);
                }

                return count;
            }
        }

        // the tour that the current 1-tree is
        private int[] ReadTour()
        {
            var next = new List<int>[_size];
            for (int v = 0; v < _size; v++)
            {
                next[v] = [];
            }

            for (int w = 1; w < _size; w++)
            {
                if (_parent[w] >= 0)
                {
                    next[w].Add(_parent[w]);
                    next[_parent[w]].Add(w);
                }
            }

            foreach (int w in (ReadOnlySpan<int>)[_first, _second])
            {
                next[0].Add(w);
                next[w].Add(0);
            }

            // a directed tour starts at the entry of vertex 0 and leaves through its exit
            int previous = 0, at = _isDirected ? _n : next[0][0];
            var tour = new List<int> { 0 };
            while (at != 0)
            {
                if (at < _n)
                {
                    tour.Add(at);
                }

                (previous, at) = (at, next[at][0] == previous ? next[at][1] : next[at][0]);
            }

            return [.. tour];
        }

        // a good tour to start with: reversing and moving parts of a tour as long as it gets shorter, from repeatedly disturbed tours (deterministic)
        private void Improve()
        {
            var random = new Random(1);
            var tour = Nearest();
            var length = Descend(tour);
            for (int round = 0; round < 10 * _n; round++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                int[] cut = [random.Next(1, _n), random.Next(1, _n), random.Next(1, _n)];
                Array.Sort(cut);
                int[] other = [.. tour[..cut[0]], .. tour[cut[1]..cut[2]], .. tour[cut[0]..cut[1]], .. tour[cut[2]..]];
                var changed = Descend(other);
                if (changed <= length)
                {
                    (tour, length) = (other, changed);
                }
            }

            if (length < _limit && !Enumerable.Range(0, _n).Any(i => _arcs[tour[i], tour[(i + 1) % _n]] == _penalty))
            {
                (_limit, _best) = (length, tour);
            }
        }

        private int[] Nearest()
        {
            var tour = new int[_n];
            var left = Enumerable.Range(1, _n - 1).ToList();
            for (int k = 1; k < _n; k++)
            {
                int next = left.MinBy(v => _arcs[tour[k - 1], v]);
                tour[k] = next;
                left.Remove(next);
            }

            return tour;
        }

        // applies the best move until none makes the tour shorter; returns its length
        private T Descend(int[] tour)
        {
            // the lengths from position 0 to k along the tour and against it
            var along = new T[_n];
            var against = new T[_n];
            while (true)
            {
                for (int k = 1; k < _n; k++)
                {
                    along[k] = along[k - 1] + _arcs[tour[k - 1], tour[k]];
                    against[k] = against[k - 1] + _arcs[tour[k], tour[k - 1]];
                }

                var gain = T.Zero;
                var (from, to, target, turned) = (0, 0, -1, false);
                for (int i = 1; i < _n; i++)
                {
                    int before = tour[i - 1];
                    for (int j = i; j < _n; j++)
                    {
                        // the part i .. j between its neighbours, reversed in place
                        int after = tour[(j + 1) % _n];
                        var (inner, reversed) = (along[j] - along[i], against[j] - against[i]);
                        var removed = _arcs[before, tour[i]] + _arcs[tour[j], after];
                        Try(removed + inner - reversed - _arcs[before, tour[j]] - _arcs[tour[i], after], i, j, -1, true);
                        if (j - i > 2)
                        {
                            continue;
                        }

                        // a short part moved between the positions k and k + 1
                        removed -= _arcs[before, after];
                        for (int k = 0; k < _n; k++)
                        {
                            if (k >= i - 1 && k <= j)
                            {
                                continue;
                            }

                            int left = tour[k], right = tour[(k + 1) % _n];
                            var opened = removed + _arcs[left, right];
                            Try(opened - _arcs[left, tour[i]] - _arcs[tour[j], right], i, j, k, false);
                            Try(opened + inner - reversed - _arcs[left, tour[j]] - _arcs[tour[i], right], i, j, k, true);
                        }
                    }
                }

                if (gain == T.Zero)
                {
                    return along[_n - 1] + _arcs[tour[_n - 1], tour[0]];
                }

                if (turned)
                {
                    Array.Reverse(tour, from, to - from + 1);
                }

                if (target >= 0)
                {
                    var part = tour[from..(to + 1)];
                    int[] moved = target < from
                        ? [.. tour[..(target + 1)], .. part, .. tour[(target + 1)..from], .. tour[(to + 1)..]]
                        : [.. tour[..from], .. tour[(to + 1)..(target + 1)], .. part, .. tour[(target + 1)..]];
                    moved.CopyTo(tour, 0);
                }

                void Try(T value, int i, int j, int k, bool reverse)
                {
                    if (value > gain)
                    {
                        (gain, from, to, target, turned) = (value, i, j, k, reverse);
                    }
                }
            }
        }
    }
}
