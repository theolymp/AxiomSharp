using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory.Tests;

/// <summary>Seeded random graphs and subset enumeration for the brute-force comparisons.</summary>
internal static class RandomGraphs
{
    public static Graph<int> Next(Random random, int n, double density, bool directed = false, int minWeight = 1, int maxWeight = 1)
    {
        var g = new Graph<int>(directed);
        for (int i = 0; i < n; i++)
        {
            g.AddVertex(i);
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = directed ? 0 : i + 1; j < n; j++)
            {
                if (i != j && random.NextDouble() < density)
                {
                    g.AddEdge(i, j, random.Next(minWeight, maxWeight + 1));
                }
            }
        }

        return g;
    }

    public static IEnumerable<List<T>> Subsets<T>(IReadOnlyList<T> items) =>
        Enumerable.Range(0, 1 << items.Count).Select(mask => items.Where((_, i) => (mask >> i & 1) != 0).ToList());

    public static IEnumerable<List<T>> Permutations<T>(List<T> items) =>
        items.Count == 0 ? [[]] : items.SelectMany((x, i) => Permutations([.. items.Take(i), .. items.Skip(i + 1)]).Select(p => p.Prepend(x).ToList()));

    public static Rational Total(IEnumerable<Graph<int>.Edge<int>> edges) => edges.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight);

    public static bool Reaches(Graph<int> g, int from, int to, int without = -1)
    {
        var seen = new HashSet<int> { from };
        var stack = new Stack<int>([from]);
        while (stack.Count > 0)
        {
            foreach (var e in g.GetEdges(stack.Pop()))
            {
                if (e.Target != without && seen.Add(e.Target))
                {
                    stack.Push(e.Target);
                }
            }
        }

        return seen.Contains(to);
    }
}
