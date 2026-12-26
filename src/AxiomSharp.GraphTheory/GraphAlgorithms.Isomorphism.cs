using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // ------------------------------------------------------------------ Isomorphism

    /// <summary>
    /// An isomorphism: a one-to-one map of the vertices of <paramref name="first"/> to those of <paramref name="second"/> that preserves edges (with directions and
    /// loops) in both ways, or <c>null</c> if the graphs differ.
    /// </summary>
    /// <remarks>
    /// Colour refinement splits the vertices by the colours of their neighbours until nothing changes. Where it leaves several candidates one vertex is
    /// fixed and all its possible images are tried. The answer is exact in both directions; the search is exponential only for very regular graphs.
    /// </remarks>
    /// <param name="first">The graph whose vertices are mapped.</param>
    /// <param name="second">The graph with the images.</param>
    /// <param name="compareWeights">Whether the edge weights must agree too.</param>
    public static Dictionary<TFirst, TSecond>? FindIsomorphism<TFirst, TSecond>(Graph<TFirst> first, Graph<TSecond> second, bool compareWeights = false)
        where TFirst : IEquatable<TFirst>
        where TSecond : IEquatable<TSecond>
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (first.IsDirected != second.IsDirected || first.VertexCount != second.VertexCount || first.EdgeCount != second.EdgeCount)
        {
            return null;
        }

        var labels = new Dictionary<Rational, int>();
        var (g, h) = (Structure.Of(first, compareWeights, labels), Structure.Of(second, compareWeights, labels));
        if (Structure.Match(g, h, new int[g.Size], new int[h.Size]) is not { } map)
        {
            return null;
        }

        var (from, to) = (first.Vertices.ToList(), second.Vertices.ToList());
        var result = new Dictionary<TFirst, TSecond>();
        for (int i = 0; i < map.Length; i++)
        {
            result[from[i]] = to[map[i]];
        }

        return result;
    }

    /// <summary>Whether the two graphs differ only in the names of their vertices; see <see cref="FindIsomorphism{TFirst, TSecond}"/>.</summary>
    public static bool AreIsomorphic<TFirst, TSecond>(Graph<TFirst> first, Graph<TSecond> second, bool compareWeights = false)
        where TFirst : IEquatable<TFirst>
        where TSecond : IEquatable<TSecond> => FindIsomorphism(first, second, compareWeights) is not null;

    /// <summary>
    /// The number of automorphisms (isomorphisms of the graph to itself), as the product of the orbit sizes along a chain of stabilisers: the possible images of a
    /// first vertex, times those of a second vertex while the first stays fixed, and so on. The $n!$ symmetries of a complete graph need no enumeration.
    /// </summary>
    public static BigInteger AutomorphismCount<TVertex>(Graph<TVertex> graph, bool compareWeights = false) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var g = Structure.Of(graph, compareWeights, []);
        var colours = Structure.Refine(g, g, new int[g.Size], new int[g.Size])!.Value.First;
        var count = BigInteger.One;
        while (Structure.SplitClass(colours) is { } members)
        {
            var pinned = Structure.Pin(colours, members[0]);
            count *= members.Count(w => Structure.Match(g, g, pinned, Structure.Pin(colours, w)) is not null);
            colours = Structure.Refine(g, g, pinned, pinned)!.Value.First;
        }

        return count;
    }

    // arcs by vertex number, each with a label for the weight and the direction
    private sealed class Structure
    {
        private readonly List<(int Target, int Label)>[] _arcs;

        private Structure(int size)
        {
            _arcs = new List<(int, int)>[size];
            for (int i = 0; i < size; i++)
            {
                _arcs[i] = [];
            }
        }

        internal int Size => _arcs.Length;

        internal static Structure Of<TVertex>(Graph<TVertex> graph, bool weights, Dictionary<Rational, int> labels) where TVertex : IEquatable<TVertex>
        {
            var index = IndexOf(graph.Vertices.ToList());
            var result = new Structure(index.Count);
            foreach (var edge in graph.Edges)
            {
                int label = 0;
                if (weights && !labels.TryGetValue(edge.Weight, out label))
                {
                    labels[edge.Weight] = label = labels.Count;
                }

                int u = index[edge.Source], v = index[edge.Target];
                result._arcs[u].Add((v, 2 * label));
                result._arcs[v].Add((u, (2 * label) + (graph.IsDirected ? 1 : 0)));
            }

            return result;
        }

        // refines both colourings with common names; null if the graphs are told apart
        internal static (int[] First, int[] Second)? Refine(Structure g, Structure h, int[] first, int[] second)
        {
            for (int known = first.Distinct().Count(); ;)
            {
                var names = new Dictionary<string, int>();
                var a = g.Round(first, names);
                int count = names.Count;
                var b = h.Round(second, names);
                if (names.Count != count || !a.CountBy(c => c).ToHashSet().SetEquals(b.CountBy(c => c)))
                {
                    return null;
                }

                (first, second) = (a, b);
                if (count == known)
                {
                    return (first, second);
                }

                known = count;
            }
        }

        private int[] Round(int[] colours, Dictionary<string, int> names)
        {
            var result = new int[Size];
            for (int v = 0; v < Size; v++)
            {
                var key = $"{colours[v]}|{string.Join(' ', _arcs[v].Select(a => (colours[a.Target], a.Label)).Order())}";
                if (!names.TryGetValue(key, out int name))
                {
                    names[key] = name = names.Count;
                }

                result[v] = name;
            }

            return result;
        }

        // the smallest colour class with more than one vertex
        internal static List<int>? SplitClass(int[] colours) => colours.Select((c, i) => (Colour: c, Vertex: i)).GroupBy(p => p.Colour, p => p.Vertex)
            .Where(c => c.Count() > 1).MinBy(c => c.Count())?.ToList();

        internal static int[] Pin(int[] colours, int vertex)
        {
            var result = (int[])colours.Clone();
            result[vertex] = -1;
            return result;
        }

        internal static int[]? Match(Structure g, Structure h, int[] first, int[] second)
        {
            if (Refine(g, h, first, second) is not var (a, b))
            {
                return null;
            }

            if (SplitClass(a) is { } members)
            {
                var pinned = Pin(a, members[0]);
                for (int w = 0; w < b.Length; w++)
                {
                    if (b[w] == a[members[0]] && Match(g, h, pinned, Pin(b, w)) is { } found)
                    {
                        return found;
                    }
                }

                return null;
            }

            // all colours differ: the stable refinement already compared every arc
            var position = new int[b.Length];
            for (int w = 0; w < b.Length; w++)
            {
                position[b[w]] = w;
            }

            return [.. a.Select(c => position[c])];
        }
    }
}
