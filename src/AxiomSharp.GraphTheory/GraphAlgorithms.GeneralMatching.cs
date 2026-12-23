using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // ------------------------------------------------------------------ weighted matching in general graphs (blossoms)

    /// <summary>
    /// Maximum-weight matching of an arbitrary (not necessarily bipartite) graph: a set of disjoint edges whose total weight
    /// is as large as possible; with <paramref name="maximumCardinality"/> the heaviest among the matchings of maximum size.
    /// </summary>
    /// <param name="graph">The graph; directed graphs are treated as undirected (of two opposite arcs the heavier counts),
    /// loops are ignored. Edge weights may be any rationals.</param>
    /// <param name="maximumCardinality">Only matchings of maximum size are admitted.</param>
    /// <remarks>
    /// <para>Edmonds' blossom algorithm in the primal-dual form with $O(n^3)$ steps. The linear program
    /// $\max \sum_e w_e x_e$ over the matching polytope (degree constraints $\sum_{e \ni v} x_e \le 1$ and, for every odd vertex
    /// set $B$, $\sum_{e \subseteq B} x_e \le \frac{|B|-1}{2}$) has the dual with variables $u_v \ge 0$ and $z_B \ge 0$ and the
    /// constraints $u_i + u_j + \sum_{B \ni i,j} z_B \ge w_{ij}$. The algorithm keeps a matching and a feasible dual and grows
    /// alternating trees from the free vertices over <i>tight</i> edges (slack $u_i + u_j + \sum z_B - w_{ij} = 0$):</para>
    /// <list type="bullet">
    /// <item>an edge to a free vertex outside the trees is an augmenting path, and the matching grows along it;</item>
    /// <item>an edge between two outer vertices of the same tree closes an odd cycle, which is shrunk to a <i>blossom</i> $B$ (one
    /// pseudo-vertex with its own dual $z_B$);</item>
    /// <item>when no tight edge helps, the duals change by the largest $\delta$ that keeps them feasible: $u_v$ falls by
    /// $\delta$ on outer and rises on inner vertices, $z_B$ rises by $2\delta$ on outer and falls on inner blossoms. $\delta$ is
    /// limited by a $u_v$ reaching $0$ (then the matching is optimal), an edge becoming tight, or an inner blossom's $z_B$
    /// reaching $0$ (the blossom is expanded again).</item>
    /// </list>
    /// <para>At the end complementary slackness holds (matched edges are tight, free vertices have $u_v = 0$, blossoms with
    /// $z_B \gt 0$ are full), so the matching is optimal by duality. All duals are exact <see cref="Rational"/>s (starting with
    /// $u_v = \max_e w_e$), so the result is exact for every rational weight. For bipartite graphs the result agrees with
    /// <see cref="MaximumWeightBipartiteMatching{TVertex}(Graph{TVertex}, IEnumerable{TVertex})"/>.</para>
    /// </remarks>
    public static WeightedMatchingResult<TVertex> MaximumWeightMatching<TVertex>(Graph<TVertex> graph, bool maximumCardinality = false)
        where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var result = SolveMatching(graph, w => w, maximumCardinality, out _);
        Steps.Add($"Blossom algorithm: {result.Pairs.Count} matching edges" + (maximumCardinality ? " (maximum cardinality)" : ""), rule: "Edmonds' blossom algorithm");
        return result;
    }

    /// <summary>
    /// Maximum matching (largest number of disjoint edges) of an arbitrary graph, by the blossom algorithm with unit weights
    /// (see <see cref="MaximumWeightMatching{TVertex}(Graph{TVertex}, bool)"/>). For bipartite graphs it has the size of
    /// <see cref="MaximumBipartiteMatching{TVertex}(Graph{TVertex})"/>; the reported weights are the edge weights of the graph.
    /// </summary>
    public static WeightedMatchingResult<TVertex> MaximumCardinalityMatching<TVertex>(Graph<TVertex> graph)
        where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        return SolveMatching(graph, _ => Rational.One, maximumCardinality: true, out _);
    }

    /// <summary>
    /// Minimum-weight perfect matching of an arbitrary graph (every vertex matched), or <c>null</c> if the graph has no perfect
    /// matching. Solved as the maximum-weight matching among those of maximum size for the weights $-w_e$: all perfect
    /// matchings have the maximum size, so the heaviest of them for $-w$ is the lightest for $w$.
    /// </summary>
    public static WeightedMatchingResult<TVertex>? MinimumWeightPerfectMatching<TVertex>(Graph<TVertex> graph)
        where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var result = SolveMatching(graph, w => -w, maximumCardinality: true, out int vertexCount);
        if (2 * result.Pairs.Count != vertexCount)
        {
            Steps.Add("No perfect matching exists", rule: "Edmonds' blossom algorithm");
            return null;
        }
        return result;
    }

    /// <summary>Runs the blossom algorithm for the transformed weights and reports the original weights.</summary>
    private static WeightedMatchingResult<TVertex> SolveMatching<TVertex>(Graph<TVertex> graph, Func<Rational, Rational> transform,
        bool maximumCardinality, out int vertexCount)
        where TVertex : IEquatable<TVertex>
    {
        var vertices = graph.Vertices.ToList();
        vertexCount = vertices.Count;
        var index = new Dictionary<TVertex, int>();
        for (int i = 0; i < vertices.Count; i++)
        {
            index[vertices[i]] = i;
        }
        // of two opposite arcs of a directed graph the one with the larger transformed weight is used
        var best = new Dictionary<(int, int), (Rational W, Rational Original)>();
        foreach (var e in graph.Edges)
        {
            int i = index[e.Source], j = index[e.Target];
            if (i == j)
            {
                continue;
            }

            var key = i < j ? (i, j) : (j, i);
            var w = transform(e.Weight);
            if (!best.TryGetValue(key, out var old) || w > old.W)
            {
                best[key] = (w, e.Weight);
            }
        }
        var edges = best.Select(kv => (kv.Key.Item1, kv.Key.Item2, kv.Value.W)).ToList();
        var mate = new Blossom(vertices.Count, edges, maximumCardinality).Solve();
        var pairs = new List<WeightedPair<TVertex>>();
        for (int v = 0; v < vertices.Count; v++)
        {
            if (mate[v] > v)
            {
                pairs.Add(new WeightedPair<TVertex>(vertices[v], vertices[mate[v]], best[(v, mate[v])].Original));
            }
        }

        return Finish(pairs);
    }

    /// <summary>
    /// The primal-dual blossom algorithm on vertices $0..n-1$ (edge endpoints $p$: edge $p/2$, side $p \bmod 2$). Blossoms are
    /// numbered $n..2n-1$. Returns the mate of every vertex or $-1$.
    /// </summary>
    private sealed class Blossom
    {
        private readonly int _n;
        private readonly List<(int I, int J, Rational W)> _edges;
        private readonly bool _maxCardinality;
        private readonly int[] _endpoint;
        private readonly List<int>[] _neighbend;
        private readonly int[] _mate, _label, _labelEnd, _inBlossom, _blossomParent, _blossomBase, _bestEdge;
        private readonly List<int>?[] _blossomChilds, _blossomEndps, _blossomBestEdges;
        private readonly Stack<int> _unused = new();
        private readonly Rational[] _dual;
        private readonly bool[] _allowEdge;
        private readonly List<int> _queue = [];

        public Blossom(int n, List<(int I, int J, Rational W)> edges, bool maximumCardinality)
        {
            _n = n;
            _edges = edges;
            _maxCardinality = maximumCardinality;
            int m = edges.Count;
            _endpoint = new int[2 * m];
            _neighbend = new List<int>[n];
            for (int v = 0; v < n; v++)
            {
                _neighbend[v] = [];
            }

            for (int k = 0; k < m; k++)
            {
                var (i, j, _) = edges[k];
                _endpoint[2 * k] = i;
                _endpoint[2 * k + 1] = j;
                _neighbend[i].Add(2 * k + 1);
                _neighbend[j].Add(2 * k);
            }
            var maxWeight = Rational.Zero;
            foreach (var e in edges)
            {
                if (e.W > maxWeight)
                {
                    maxWeight = e.W;
                }
            }

            _mate = Filled(n, -1);
            _label = new int[2 * n];
            _labelEnd = Filled(2 * n, -1);
            _inBlossom = new int[n];
            for (int v = 0; v < n; v++)
            {
                _inBlossom[v] = v;
            }

            _blossomParent = Filled(2 * n, -1);
            _blossomChilds = new List<int>?[2 * n];
            _blossomBase = Filled(2 * n, -1);
            for (int v = 0; v < n; v++)
            {
                _blossomBase[v] = v;
            }

            _blossomEndps = new List<int>?[2 * n];
            _bestEdge = Filled(2 * n, -1);
            _blossomBestEdges = new List<int>?[2 * n];
            for (int b = 2 * n - 1; b >= n; b--)
            {
                _unused.Push(b);
            }

            _dual = new Rational[2 * n];
            for (int v = 0; v < 2 * n; v++)
            {
                _dual[v] = v < n ? maxWeight : Rational.Zero;
            }

            _allowEdge = new bool[m];
        }

        private static int[] Filled(int length, int value)
        {
            var a = new int[length];
            Array.Fill(a, value);
            return a;
        }

        private static int At(List<int> list, int index) => list[((index % list.Count) + list.Count) % list.Count];

        private Rational Slack(int k) => _dual[_edges[k].I] + _dual[_edges[k].J] - 2 * _edges[k].W;

        private IEnumerable<int> Leaves(int b)
        {
            if (b < _n) { yield return b; yield break; }
            foreach (var t in _blossomChilds[b]!)
            {
                if (t < _n)
                {
                    yield return t;
                }
                else
                {
                    foreach (var v in Leaves(t))
                    {
                        yield return v;
                    }
                }
            }
        }

        private void AssignLabel(int w, int t, int p)
        {
            int b = _inBlossom[w];
            _label[w] = _label[b] = t;
            _labelEnd[w] = _labelEnd[b] = p;
            _bestEdge[w] = _bestEdge[b] = -1;
            if (t == 1)
            {
                _queue.AddRange(Leaves(b));
            }
            else
            {
                int baseVertex = _blossomBase[b];
                AssignLabel(_endpoint[_mate[baseVertex]], 1, _mate[baseVertex] ^ 1);
            }
        }

        /// <summary>Traces back from v and w; returns the base of a new blossom or -1 for an augmenting path.</summary>
        private int ScanBlossom(int v, int w)
        {
            var path = new List<int>();
            int baseVertex = -1;
            while (v != -1 || w != -1)
            {
                int b = _inBlossom[v];
                if ((_label[b] & 4) != 0) { baseVertex = _blossomBase[b]; break; }
                path.Add(b);
                _label[b] = 5;
                if (_labelEnd[b] == -1)
                {
                    v = -1;
                }
                else
                {
                    v = _endpoint[_labelEnd[b]];
                    b = _inBlossom[v];
                    v = _endpoint[_labelEnd[b]];
                }
                if (w != -1)
                {
                    (v, w) = (w, v);
                }
            }
            foreach (var b in path)
            {
                _label[b] = 1;
            }

            return baseVertex;
        }

        private void AddBlossom(int baseVertex, int k)
        {
            var (v, w, _) = _edges[k];
            int bb = _inBlossom[baseVertex], bv = _inBlossom[v], bw = _inBlossom[w];
            int b = _unused.Pop();
            _blossomBase[b] = baseVertex;
            _blossomParent[b] = -1;
            _blossomParent[bb] = b;
            var path = new List<int>();
            var endps = new List<int>();
            while (bv != bb)
            {
                _blossomParent[bv] = b;
                path.Add(bv);
                endps.Add(_labelEnd[bv]);
                v = _endpoint[_labelEnd[bv]];
                bv = _inBlossom[v];
            }
            path.Add(bb);
            path.Reverse();
            endps.Reverse();
            endps.Add(2 * k);
            while (bw != bb)
            {
                _blossomParent[bw] = b;
                path.Add(bw);
                endps.Add(_labelEnd[bw] ^ 1);
                w = _endpoint[_labelEnd[bw]];
                bw = _inBlossom[w];
            }
            _blossomChilds[b] = path;
            _blossomEndps[b] = endps;
            _label[b] = 1;
            _labelEnd[b] = _labelEnd[bb];
            _dual[b] = Rational.Zero;
            foreach (var leaf in Leaves(b).ToList())
            {
                if (_label[_inBlossom[leaf]] == 2)
                {
                    _queue.Add(leaf);
                }

                _inBlossom[leaf] = b;
            }

            var bestEdgeTo = Filled(2 * _n, -1);
            foreach (var child in path)
            {
                IEnumerable<IEnumerable<int>> lists = _blossomBestEdges[child] is { } own
                    ? [own]
                    : Leaves(child).Select(leaf => _neighbend[leaf].Select(p => p / 2)).ToList();
                foreach (var list in lists)
                {
                    foreach (var e in list)
                    {
                        var (i, j, _) = _edges[e];
                        if (_inBlossom[j] == b)
                        {
                            (i, j) = (j, i);
                        }

                        int bj = _inBlossom[j];
                        if (bj != b && _label[bj] == 1 && (bestEdgeTo[bj] == -1 || Slack(e) < Slack(bestEdgeTo[bj])))
                        {
                            bestEdgeTo[bj] = e;
                        }
                    }
                }

                _blossomBestEdges[child] = null;
                _bestEdge[child] = -1;
            }
            _blossomBestEdges[b] = bestEdgeTo.Where(e => e != -1).ToList();
            _bestEdge[b] = -1;
            foreach (var e in _blossomBestEdges[b]!)
            {
                if (_bestEdge[b] == -1 || Slack(e) < Slack(_bestEdge[b]))
                {
                    _bestEdge[b] = e;
                }
            }
        }

        private void ExpandBlossom(int b, bool endStage)
        {
            var childs = _blossomChilds[b]!;
            foreach (var s in childs)
            {
                _blossomParent[s] = -1;
                if (s < _n)
                {
                    _inBlossom[s] = s;
                }
                else if (endStage && _dual[s].IsZero)
                {
                    ExpandBlossom(s, endStage);
                }
                else
                {
                    foreach (var v in Leaves(s))
                    {
                        _inBlossom[v] = s;
                    }
                }
            }
            if (!endStage && _label[b] == 2)
            {
                var endps = _blossomEndps[b]!;
                int entryChild = _inBlossom[_endpoint[_labelEnd[b] ^ 1]];
                int j = childs.IndexOf(entryChild), jstep, endptrick;
                if ((j & 1) != 0) { j -= childs.Count; jstep = 1; endptrick = 0; }
                else { jstep = -1; endptrick = 1; }
                int p = _labelEnd[b];
                while (j != 0)
                {
                    _label[_endpoint[p ^ 1]] = 0;
                    _label[_endpoint[At(endps, j - endptrick) ^ endptrick ^ 1]] = 0;
                    AssignLabel(_endpoint[p ^ 1], 2, p);
                    _allowEdge[At(endps, j - endptrick) / 2] = true;
                    j += jstep;
                    p = At(endps, j - endptrick) ^ endptrick;
                    _allowEdge[p / 2] = true;
                    j += jstep;
                }
                int bv = At(childs, j);
                _label[_endpoint[p ^ 1]] = _label[bv] = 2;
                _labelEnd[_endpoint[p ^ 1]] = _labelEnd[bv] = p;
                _bestEdge[bv] = -1;
                j += jstep;
                while (At(childs, j) != entryChild)
                {
                    bv = At(childs, j);
                    if (_label[bv] == 1) { j += jstep; continue; }
                    int found = -1;
                    foreach (var v in Leaves(bv))
                    {
                        if (_label[v] != 0) { found = v; break; }
                    }

                    if (found >= 0)
                    {
                        _label[found] = 0;
                        _label[_endpoint[_mate[_blossomBase[bv]]]] = 0;
                        AssignLabel(found, 2, _labelEnd[found]);
                    }
                    j += jstep;
                }
            }
            _label[b] = _labelEnd[b] = -1;
            _blossomChilds[b] = _blossomEndps[b] = null;
            _blossomBase[b] = -1;
            _blossomBestEdges[b] = null;
            _bestEdge[b] = -1;
            _unused.Push(b);
        }

        private void AugmentBlossom(int b, int v)
        {
            int t = v;
            while (_blossomParent[t] != b)
            {
                t = _blossomParent[t];
            }

            if (t >= _n)
            {
                AugmentBlossom(t, v);
            }

            var childs = _blossomChilds[b]!;
            var endps = _blossomEndps[b]!;
            int i = childs.IndexOf(t), j = i, jstep, endptrick;
            if ((i & 1) != 0) { j -= childs.Count; jstep = 1; endptrick = 0; }
            else { jstep = -1; endptrick = 1; }
            while (j != 0)
            {
                j += jstep;
                t = At(childs, j);
                int p = At(endps, j - endptrick) ^ endptrick;
                if (t >= _n)
                {
                    AugmentBlossom(t, _endpoint[p]);
                }

                j += jstep;
                t = At(childs, j);
                if (t >= _n)
                {
                    AugmentBlossom(t, _endpoint[p ^ 1]);
                }

                _mate[_endpoint[p]] = p ^ 1;
                _mate[_endpoint[p ^ 1]] = p;
            }
            _blossomChilds[b] = [.. childs.Skip(i), .. childs.Take(i)];
            _blossomEndps[b] = [.. endps.Skip(i), .. endps.Take(i)];
            _blossomBase[b] = _blossomBase[_blossomChilds[b]![0]];
        }

        private void AugmentMatching(int k)
        {
            var (v, w, _) = _edges[k];
            foreach (var (start, startP) in new[] { (v, 2 * k + 1), (w, 2 * k) })
            {
                int s = start, p = startP;
                while (true)
                {
                    int bs = _inBlossom[s];
                    if (bs >= _n)
                    {
                        AugmentBlossom(bs, s);
                    }

                    _mate[s] = p;
                    if (_labelEnd[bs] == -1)
                    {
                        break;
                    }

                    int t = _endpoint[_labelEnd[bs]];
                    int bt = _inBlossom[t];
                    s = _endpoint[_labelEnd[bt]];
                    int j = _endpoint[_labelEnd[bt] ^ 1];
                    if (bt >= _n)
                    {
                        AugmentBlossom(bt, j);
                    }

                    _mate[j] = _labelEnd[bt];
                    p = _labelEnd[bt] ^ 1;
                }
            }
        }

        public int[] Solve()
        {
            int n = _n;
            for (int stage = 0; stage < n; stage++)
            {
                Array.Fill(_label, 0);
                Array.Fill(_bestEdge, -1);
                for (int b = n; b < 2 * n; b++)
                {
                    _blossomBestEdges[b] = null;
                }

                Array.Fill(_allowEdge, false);
                _queue.Clear();
                for (int v = 0; v < n; v++)
                {
                    if (_mate[v] == -1 && _label[_inBlossom[v]] == 0)
                    {
                        AssignLabel(v, 1, -1);
                    }
                }

                bool augmented = false;
                while (true)
                {
                    while (_queue.Count > 0 && !augmented)
                    {
                        int v = _queue[^1];
                        _queue.RemoveAt(_queue.Count - 1);
                        foreach (var p in _neighbend[v])
                        {
                            int k = p / 2, w = _endpoint[p];
                            if (_inBlossom[v] == _inBlossom[w])
                            {
                                continue;
                            }

                            Rational kslack = Rational.Zero;
                            if (!_allowEdge[k])
                            {
                                kslack = Slack(k);
                                if (kslack <= 0)
                                {
                                    _allowEdge[k] = true;
                                }
                            }
                            if (_allowEdge[k])
                            {
                                if (_label[_inBlossom[w]] == 0)
                                {
                                    AssignLabel(w, 2, p ^ 1);
                                }
                                else if (_label[_inBlossom[w]] == 1)
                                {
                                    int baseVertex = ScanBlossom(v, w);
                                    if (baseVertex >= 0)
                                    {
                                        AddBlossom(baseVertex, k);
                                    }
                                    else { AugmentMatching(k); augmented = true; break; }
                                }
                                else if (_label[w] == 0)
                                {
                                    _label[w] = 2;
                                    _labelEnd[w] = p ^ 1;
                                }
                            }
                            else if (_label[_inBlossom[w]] == 1)
                            {
                                int b = _inBlossom[v];
                                if (_bestEdge[b] == -1 || kslack < Slack(_bestEdge[b]))
                                {
                                    _bestEdge[b] = k;
                                }
                            }
                            else if (_label[w] == 0)
                            {
                                if (_bestEdge[w] == -1 || kslack < Slack(_bestEdge[w]))
                                {
                                    _bestEdge[w] = k;
                                }
                            }
                        }
                    }
                    if (augmented)
                    {
                        break;
                    }

                    // dual change
                    int deltaType = -1, deltaEdge = -1, deltaBlossom = -1;
                    Rational delta = Rational.Zero;
                    if (!_maxCardinality)
                    {
                        deltaType = 1;
                        delta = _dual[0];
                        for (int v = 1; v < n; v++)
                        {
                            if (_dual[v] < delta)
                            {
                                delta = _dual[v];
                            }
                        }
                    }
                    for (int v = 0; v < n; v++)
                    {
                        if (_label[_inBlossom[v]] == 0 && _bestEdge[v] != -1)
                        {
                            var d = Slack(_bestEdge[v]);
                            if (deltaType == -1 || d < delta) { delta = d; deltaType = 2; deltaEdge = _bestEdge[v]; }
                        }
                    }

                    for (int b = 0; b < 2 * n; b++)
                    {
                        if (_blossomParent[b] == -1 && _label[b] == 1 && _bestEdge[b] != -1)
                        {
                            var d = Slack(_bestEdge[b]) / 2;
                            if (deltaType == -1 || d < delta) { delta = d; deltaType = 3; deltaEdge = _bestEdge[b]; }
                        }
                    }

                    for (int b = n; b < 2 * n; b++)
                    {
                        if (_blossomBase[b] >= 0 && _blossomParent[b] == -1 && _label[b] == 2 && (deltaType == -1 || _dual[b] < delta))
                        {
                            delta = _dual[b]; deltaType = 4; deltaBlossom = b;
                        }
                    }

                    if (deltaType == -1)
                    {
                        // maximum cardinality: no further augmentation possible; a last dual change for optimality
                        deltaType = 1;
                        delta = _dual[0];
                        for (int v = 1; v < n; v++)
                        {
                            if (_dual[v] < delta)
                            {
                                delta = _dual[v];
                            }
                        }

                        if (delta < 0)
                        {
                            delta = Rational.Zero;
                        }
                    }

                    for (int v = 0; v < n; v++)
                    {
                        int l = _label[_inBlossom[v]];
                        if (l == 1)
                        {
                            _dual[v] -= delta;
                        }
                        else if (l == 2)
                        {
                            _dual[v] += delta;
                        }
                    }
                    for (int b = n; b < 2 * n; b++)
                    {
                        if (_blossomBase[b] >= 0 && _blossomParent[b] == -1)
                        {
                            if (_label[b] == 1)
                            {
                                _dual[b] += delta;
                            }
                            else if (_label[b] == 2)
                            {
                                _dual[b] -= delta;
                            }
                        }
                    }

                    if (deltaType == 1)
                    {
                        break;
                    }

                    if (deltaType == 2)
                    {
                        _allowEdge[deltaEdge] = true;
                        var (i, j, _) = _edges[deltaEdge];
                        if (_label[_inBlossom[i]] == 0)
                        {
                            (i, j) = (j, i);
                        }

                        _queue.Add(i);
                    }
                    else if (deltaType == 3)
                    {
                        _allowEdge[deltaEdge] = true;
                        _queue.Add(_edges[deltaEdge].I);
                    }
                    else
                    {
                        ExpandBlossom(deltaBlossom, false);
                    }
                }
                if (!augmented)
                {
                    break;
                }

                for (int b = n; b < 2 * n; b++)
                {
                    if (_blossomParent[b] == -1 && _blossomBase[b] >= 0 && _label[b] == 1 && _dual[b].IsZero)
                    {
                        ExpandBlossom(b, true);
                    }
                }
            }
            var result = new int[n];
            for (int v = 0; v < n; v++)
            {
                result[v] = _mate[v] >= 0 ? _endpoint[_mate[v]] : -1;
            }

            return result;
        }
    }
}
