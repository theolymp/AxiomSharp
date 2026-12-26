using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    /// <summary>The largest number of partial colourings that <see cref="ChromaticPolynomial{TVertex}"/> keeps at a time.</summary>
    internal const int ColouringStateLimit = 200_000;

    // ------------------------------------------------------------------ Spanning trees

    /// <summary>
    /// The number of spanning trees by the matrix-tree theorem: any cofactor of the Laplacian matrix $D - A$. A disconnected graph has 0, a complete graph
    /// $n^{n-2}$. Weights and loops are ignored.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed; use <see cref="ArborescenceCount{TVertex}"/>.</exception>
    public static BigInteger SpanningTreeCount<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        return graph.VertexCount == 0 ? BigInteger.One : LaplacianMinor(graph, 0, _ => Rational.One).Numerator;
    }

    /// <summary>
    /// The sum over all spanning trees of the product of their edge weights, a cofactor of the weighted Laplacian matrix. With conductances as weights it is the
    /// denominator of all resistances of the network.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed.</exception>
    public static Rational SpanningTreeWeightSum<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        return graph.VertexCount == 0 ? Rational.One : LaplacianMinor(graph, 0, e => e.Weight);
    }

    /// <summary>The number of spanning trees of a directed graph whose arcs all point away from <paramref name="root"/> (Tutte's version of the matrix-tree theorem).</summary>
    /// <exception cref="ArgumentException">The graph is undirected or does not contain the root.</exception>
    public static BigInteger ArborescenceCount<TVertex>(Graph<TVertex> graph, TVertex root) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (!graph.IsDirected)
        {
            throw new ArgumentException("The graph must be directed.", nameof(graph));
        }

        int position = graph.Vertices.ToList().IndexOf(root);
        return position >= 0
            ? LaplacianMinor(graph, position, _ => Rational.One).Numerator
            : throw new ArgumentException("The graph does not contain the root.", nameof(root));
    }

    private static void RequireUndirected<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (graph.IsDirected)
        {
            throw new ArgumentException("The graph must be undirected.", nameof(graph));
        }
    }

    private static Dictionary<TVertex, int> IndexOf<TVertex>(IReadOnlyList<TVertex> vertices) where TVertex : IEquatable<TVertex>
    {
        var index = new Dictionary<TVertex, int>(vertices.Count);
        for (int i = 0; i < vertices.Count; i++)
        {
            index[vertices[i]] = i;
        }

        return index;
    }

    // the determinant of D - A without the row and the column of one vertex; D counts incoming arcs
    private static Rational LaplacianMinor<TVertex>(Graph<TVertex> graph, int removed, Func<Graph<TVertex>.Edge<TVertex>, Rational> weight)
        where TVertex : IEquatable<TVertex>
    {
        var index = IndexOf(graph.Vertices.ToList());
        int n = index.Count;
        var full = new Rational[n, n];
        foreach (var edge in graph.Edges)
        {
            var (u, v, w) = (index[edge.Source], index[edge.Target], weight(edge));
            if (u == v)
            {
                continue;
            }

            full[v, v] += w;
            full[u, v] -= w;
            if (!graph.IsDirected)
            {
                full[u, u] += w;
                full[v, u] -= w;
            }
        }

        var m = new Rational[n - 1][];
        for (int i = 0, r = 0; i < n; i++)
        {
            if (i != removed)
            {
                m[r++] = [.. Enumerable.Range(0, n).Where(j => j != removed).Select(j => full[i, j])];
            }
        }

        return EliminateRows(m, n - 1);
    }

    // Gauss elimination to upper triangular form over the first `size` columns; returns the determinant (0: stopped early)
    private static Rational EliminateRows(Rational[][] m, int size)
    {
        var determinant = Rational.One;
        for (int c = 0; c < size; c++)
        {
            int p = Array.FindIndex(m, c, row => !row[c].IsZero);
            if (p < 0)
            {
                return Rational.Zero;
            }

            if (p != c)
            {
                (m[c], m[p]) = (m[p], m[c]);
                determinant = -determinant;
            }

            determinant *= m[c][c];
            for (int i = c + 1; i < size; i++)
            {
                if (m[i][c].IsZero)
                {
                    continue;
                }

                var f = m[i][c] / m[c][c];
                for (int j = c; j < m[i].Length; j++)
                {
                    m[i][j] -= f * m[c][j];
                }
            }
        }

        return determinant;
    }

    // ------------------------------------------------------------------ Chromatic polynomial

    /// <summary>
    /// The chromatic polynomial $P(G, k)$: the number of proper colourings with $k$ colours. Edge directions are ignored; a graph with a loop has the
    /// polynomial 0. The chromatic number is the smallest $k \ge 0$ with $P(G, k) \neq 0$, and $\lvert P(G, -1)\rvert$ counts the acyclic orientations.
    /// </summary>
    /// <remarks>
    /// The vertices are coloured one after the other. Only the vertices that still have uncoloured neighbours matter, and only which of them share a colour, so
    /// the work grows with the width of this frontier and not with the number of edges: long thin graphs of hundreds of vertices are quick.
    /// </remarks>
    /// <exception cref="NotSupportedException">More than 200000 partial colourings would be needed.</exception>
    public static Polynomial<Rational> ChromaticPolynomial<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var neighbours = UndirectedNeighbours(graph.Vertices.ToList(), graph, out bool loop);
        if (loop)
        {
            return Polynomial.Of(Rational.Zero);
        }

        int n = neighbours.Length;
        var open = neighbours.Select(s => s.Count).ToArray();          // uncoloured neighbours
        var done = new bool[n];
        var frontier = new List<int>();
        var states = new Dictionary<string, BigInteger[]> { [""] = [BigInteger.One] };
        for (int step = 0; step < n; step++)
        {
            // the vertex that leaves the smallest frontier, preferring one next to the frontier
            int v = Enumerable.Range(0, n).Where(i => !done[i])
                .MinBy(i => ((open[i] > 0 ? 1 : 0) - neighbours[i].Count(u => done[u] && open[u] == 1), -neighbours[i].Count(u => done[u]), open[i]));
            done[v] = true;
            foreach (int u in neighbours[v])
            {
                open[u]--;
            }

            var touching = frontier.Select(neighbours[v].Contains).ToArray();
            frontier.Add(v);
            var keep = frontier.Select(u => open[u] > 0).ToArray();
            frontier.RemoveAll(u => open[u] == 0);

            var next = new Dictionary<string, BigInteger[]>();
            foreach (var (key, count) in states)
            {
                int colours = key.Length == 0 ? 0 : key.Max() + 1;
                var forbidden = new bool[colours];
                for (int i = 0; i < key.Length; i++)
                {
                    forbidden[key[i]] |= touching[i];
                }

                for (int colour = 0; colour <= colours; colour++)
                {
                    if (colour < colours && forbidden[colour])
                    {
                        continue;
                    }

                    var target = Normalise(key + (char)colour, keep);
                    var term = colour < colours ? count : TimesLinear(count, colours);
                    next[target] = next.TryGetValue(target, out var old) ? AddTerms(old, term) : term;
                }

                if (next.Count > ColouringStateLimit)
                {
                    throw new NotSupportedException("The graph is too dense and too large for its chromatic polynomial.");
                }
            }

            states = next;
        }

        return Polynomial.Of([.. states.Values.Aggregate(AddTerms).Select(c => new Rational(c, BigInteger.One))]);
    }

    // drops the positions that are no longer needed and numbers the colours by first appearance
    private static string Normalise(string key, bool[] keep)
    {
        var names = new Dictionary<char, char>();
        var result = new System.Text.StringBuilder(key.Length);
        for (int i = 0; i < key.Length; i++)
        {
            if (keep[i])
            {
                if (!names.TryGetValue(key[i], out char name))
                {
                    names[key[i]] = name = (char)names.Count;
                }

                result.Append(name);
            }
        }

        return result.ToString();
    }

    private static BigInteger[] TimesLinear(BigInteger[] p, int c)     // p(x) (x - c)
    {
        var r = new BigInteger[p.Length + 1];
        for (int i = 0; i < p.Length; i++)
        {
            r[i + 1] += p[i];
            r[i] -= p[i] * c;
        }

        return r;
    }

    private static BigInteger[] AddTerms(BigInteger[] p, BigInteger[] q)
    {
        var (longer, shorter) = p.Length >= q.Length ? (p, q) : (q, p);
        var r = (BigInteger[])longer.Clone();
        for (int i = 0; i < shorter.Length; i++)
        {
            r[i] += shorter[i];
        }

        return r;
    }

    private static HashSet<int>[] UndirectedNeighbours<TVertex>(List<TVertex> vertices, Graph<TVertex> graph, out bool loop) where TVertex : IEquatable<TVertex>
    {
        var index = IndexOf(vertices);
        var result = new HashSet<int>[vertices.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = [];
        }

        loop = false;
        foreach (var edge in graph.Edges)
        {
            int u = index[edge.Source], v = index[edge.Target];
            if (u == v)
            {
                loop = true;
                continue;
            }

            result[u].Add(v);
            result[v].Add(u);
        }

        return result;
    }
}
