using System.Numerics;
using System.Text;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

/// <summary>
/// The Tutte polynomial $T_G(x, y) = \sum_{A \subseteq E} (x-1)^{r(E)-r(A)} (y-1)^{\lvert A\rvert-r(A)}$ with the rank
/// $r(A) = n - c(A)$, $c(A)$ the number of components of $(V, A)$. Its coefficients are non-negative integers.
/// Computed by <see cref="GraphAlgorithms.TuttePolynomial{TVertex}(Graph{TVertex})"/>.
/// </summary>
public sealed class TuttePolynomial
{
    private readonly BigInteger[,] _coefficients;

    internal TuttePolynomial(BigInteger[,] coefficients, int vertices, int edges, int components)
    {
        _coefficients = coefficients;
        (VertexCount, EdgeCount, ComponentCount) = (vertices, edges, components);
    }

    /// <summary>The number of vertices $n$ of the graph.</summary>
    public int VertexCount { get; }

    /// <summary>The number of edges $m$ of the graph.</summary>
    public int EdgeCount { get; }

    /// <summary>The number of connected components $c$ of the graph.</summary>
    public int ComponentCount { get; }

    /// <summary>The largest exponent of $x$, the rank $n - c$.</summary>
    public int DegreeX => _coefficients.GetLength(0) - 1;

    /// <summary>The largest exponent of $y$, the nullity $m - n + c$.</summary>
    public int DegreeY => _coefficients.GetLength(1) - 1;

    /// <summary>The coefficient of $x^i y^j$.</summary>
    public BigInteger Coefficient(int i, int j) =>
        i >= 0 && j >= 0 && i <= DegreeX && j <= DegreeY ? _coefficients[i, j] : BigInteger.Zero;

    /// <summary>The value $T(x, y)$ at a rational point.</summary>
    public Rational Evaluate(Rational x, Rational y)
    {
        var sum = Rational.Zero;
        for (var i = DegreeX; i >= 0; i--)
        {
            var row = Rational.Zero;
            for (var j = DegreeY; j >= 0; j--)
            {
                row = row * y + new Rational(_coefficients[i, j], BigInteger.One);
            }

            sum = sum * x + row;
        }

        return sum;
    }

    private BigInteger At(int x, int y) => Evaluate(x, y).Numerator;

    /// <summary>$T(1,1)$: the spanning forests with $c$ trees, the spanning trees of a connected graph.</summary>
    public BigInteger SpanningTreeCount => At(1, 1);

    /// <summary>$T(2,1)$: the forests, that is the sets of edges without a cycle.</summary>
    public BigInteger ForestCount => At(2, 1);

    /// <summary>$T(1,2)$: the sets of edges with $c$ components, the connected spanning subgraphs of a connected graph.</summary>
    public BigInteger SpanningSubgraphCount => At(1, 2);

    /// <summary>$T(2,0)$: the orientations without a directed cycle.</summary>
    public BigInteger AcyclicOrientationCount => At(2, 0);

    /// <summary>$T(0,2)$: the orientations in which every edge lies on a directed cycle.</summary>
    public BigInteger TotallyCyclicOrientationCount => At(0, 2);

    /// <summary>The chromatic polynomial $(-1)^{n-c} k^{c}\, T(1-k, 0)$.</summary>
    public Polynomial<Rational> ChromaticPolynomial()
    {
        var result = new Rational[VertexCount + 1];
        Array.Fill(result, Rational.Zero);
        for (var i = 0; i <= DegreeX; i++)
        {
            AddOneMinus(result, ComponentCount, i, (VertexCount - ComponentCount) % 2 == 0 ? _coefficients[i, 0] : -_coefficients[i, 0]);
        }

        return Polynomial.Of(result);
    }

    /// <summary>The flow polynomial $(-1)^{m-n+c}\, T(0, 1-k)$: the nowhere-zero flows with values in a group of order $k$.</summary>
    public Polynomial<Rational> FlowPolynomial()
    {
        var result = new Rational[DegreeY + 1];
        Array.Fill(result, Rational.Zero);
        for (var j = 0; j <= DegreeY; j++)
        {
            AddOneMinus(result, 0, j, DegreeY % 2 == 0 ? _coefficients[0, j] : -_coefficients[0, j]);
        }

        return Polynomial.Of(result);
    }

    // adds factor * k^shift * (1 - k)^power
    private static void AddOneMinus(Rational[] target, int shift, int power, BigInteger factor)
    {
        var term = factor;
        for (var s = 0; s <= power && !factor.IsZero; s++)
        {
            target[shift + s] += new Rational(term, BigInteger.One);
            term = -term * (power - s) / (s + 1);
        }
    }

    /// <summary>The terms by falling degree, for example <c>x^2 + x + y</c>.</summary>
    public override string ToString()
    {
        var text = new StringBuilder();
        foreach (var (i, j) in from i in Enumerable.Range(0, DegreeX + 1)
                               from j in Enumerable.Range(0, DegreeY + 1)
                               where !_coefficients[i, j].IsZero
                               orderby i + j descending, i descending
                               select (i, j))
        {
            var factors = new List<string>();
            if (!_coefficients[i, j].IsOne || (i == 0 && j == 0))
            {
                factors.Add(_coefficients[i, j].ToString());
            }

            if (i > 0)
            {
                factors.Add(i == 1 ? "x" : $"x^{i}");
            }

            if (j > 0)
            {
                factors.Add(j == 1 ? "y" : $"y^{j}");
            }

            text.Append(text.Length == 0 ? "" : " + ").AppendJoin('*', factors);
        }

        return text.ToString();
    }
}

public static partial class GraphAlgorithms
{
    private const int TutteEdgeLimit = 200;
    private const int TutteStateLimit = 25_000;

    /// <summary>The Tutte polynomial of an undirected graph, loops included.</summary>
    /// <remarks>
    /// The edges are decided one after the other (deleted or kept). Only the partition of the vertices that still have
    /// undecided edges into connected components matters, so equal partitions are merged: the work grows with the width
    /// of this frontier. Ladders, wheels, grids up to 8 by 8 and all simple graphs with up to 9 vertices are within the limits.
    /// </remarks>
    /// <exception cref="ArgumentException">The graph is directed.</exception>
    /// <exception cref="NotSupportedException">More than 200 edges or 25000 partial partitions.</exception>
    public static TuttePolynomial TuttePolynomial<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        var index = IndexOf(graph.Vertices.ToList());
        return Tutte(index.Count, [.. graph.Edges.Select(e => (index[e.Source], index[e.Target]))]);
    }

    /// <summary>The Tutte polynomial of an undirected multigraph; parallel edges and loops count.</summary>
    /// <inheritdoc cref="TuttePolynomial{TVertex}(Graph{TVertex})"/>
    public static TuttePolynomial TuttePolynomial<TVertex>(Multigraph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (graph.IsDirected)
        {
            throw new ArgumentException("The Tutte polynomial is defined for undirected graphs.", nameof(graph));
        }

        var index = IndexOf(graph.Vertices.ToList());
        return Tutte(index.Count, [.. graph.Edges.Select(e => (index[e.Source], index[e.Target]))]);
    }

    private static TuttePolynomial Tutte(int n, (int U, int V)[] edges)
    {
        if (edges.Length > TutteEdgeLimit)
        {
            throw new NotSupportedException($"The Tutte polynomial is computed for at most {TutteEdgeLimit} edges.");
        }

        // vertex order with a small frontier: take next the vertex with most neighbours already taken
        var neighbours = Enumerable.Range(0, n).Select(_ => new HashSet<int>()).ToArray();
        foreach (var (u, v) in edges)
        {
            neighbours[u].Add(v);
            neighbours[v].Add(u);
        }

        var position = Enumerable.Repeat(int.MaxValue, n).ToArray();
        for (var step = 0; step < n; step++)
        {
            var next = Enumerable.Range(0, n).Where(i => position[i] == int.MaxValue)
                .MinBy(i => (-neighbours[i].Count(u => position[u] < step), neighbours[i].Count));
            position[next] = step;
        }

        var order = edges.OrderBy(e => Math.Max(position[e.U], position[e.V])).ThenBy(e => Math.Min(position[e.U], position[e.V])).ToArray();
        var open = new int[n];
        foreach (var (u, v) in order)
        {
            open[u]++;
            open[v]++;
        }

        // state: component label of every frontier vertex; value: sum of q^{closed components} v^{kept edges}
        var frontier = new List<int>();
        var states = new Dictionary<string, Dictionary<(int Q, int V), BigInteger>> { [""] = new() { [(0, 0)] = BigInteger.One } };
        var root = Enumerable.Range(0, n).ToArray();
        int Find(int i) => root[i] == i ? i : root[i] = Find(root[i]);
        foreach (var (u, v) in order)
        {
            root[Find(u)] = Find(v);
            foreach (var w in u == v ? [u] : new[] { u, v })
            {
                if (!frontier.Contains(w))
                {
                    frontier.Add(w);
                    states = states.ToDictionary(s => s.Key + (char)(s.Key.Length == 0 ? 0 : s.Key.Max() + 1), s => s.Value);
                }
            }

            int a = frontier.IndexOf(u), b = frontier.IndexOf(v);
            open[u]--;
            open[v]--;
            var keep = frontier.Select(w => open[w] > 0).ToArray();
            var next = new Dictionary<string, Dictionary<(int Q, int V), BigInteger>>();
            foreach (var (key, value) in states)
            {
                Add(next, key, keep, value, 0);
                Add(next, key.Replace(key[a], key[b]), keep, value, 1);
            }

            frontier.RemoveAll(w => open[w] == 0);
            states = next;
        }

        var components = Enumerable.Range(0, n).Count(i => Find(i) == i);
        var isolated = n - edges.SelectMany(e => new[] { e.U, e.V }).Distinct().Count();

        // Z(q, v) = sum q^{c(A)} v^{|A|}, then T = sum (x-1)^{c(A)-c} (y-1)^{c(A)+|A|-n}
        var coefficients = new BigInteger[n - components + 1, edges.Length - n + components + 1];
        foreach (var ((q, kept), count) in states[""])
        {
            var c = q + isolated;
            int i = c - components, j = c + kept - n;
            var first = (i % 2 == 0) ? BigInteger.One : BigInteger.MinusOne;    // (-1)^i
            for (var s = 0; s <= i; s++)
            {
                var second = (j % 2 == 0) ? BigInteger.One : BigInteger.MinusOne;
                for (var t = 0; t <= j; t++)
                {
                    coefficients[s, t] += count * first * second;
                    second = -second * (j - t) / (t + 1);
                }

                first = -first * (i - s) / (s + 1);
            }
        }

        return new TuttePolynomial(coefficients, n, edges.Length, components);
    }

    // drops the vertices that leave the frontier (a component left without one is closed) and renumbers the labels
    private static void Add(Dictionary<string, Dictionary<(int Q, int V), BigInteger>> states, string key, bool[] keep,
        Dictionary<(int Q, int V), BigInteger> value, int kept)
    {
        var names = new Dictionary<char, char>();
        var target = new StringBuilder(key.Length);
        for (var i = 0; i < key.Length; i++)
        {
            if (keep[i])
            {
                if (!names.TryGetValue(key[i], out var name))
                {
                    names[key[i]] = name = (char)names.Count;
                }

                target.Append(name);
            }
        }

        var closed = key.Distinct().Count() - names.Count;
        var text = target.ToString();
        if (!states.TryGetValue(text, out var sum))
        {
            if (states.Count == TutteStateLimit)
            {
                throw new NotSupportedException("The graph is too dense and too large for its Tutte polynomial.");
            }

            states[text] = sum = [];
        }

        foreach (var ((q, v), count) in value)
        {
            var term = (q + closed, v + kept);
            sum[term] = sum.TryGetValue(term, out var old) ? old + count : count;
        }
    }
}
