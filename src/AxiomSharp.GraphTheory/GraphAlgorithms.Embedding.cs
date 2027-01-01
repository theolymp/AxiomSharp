using AxiomSharp.Core.Expressions;

namespace AxiomSharp.GraphTheory;

/// <summary>The kind of a Kuratowski subgraph.</summary>
public enum KuratowskiType
{
    /// <summary>A subdivision of the complete graph on five vertices.</summary>
    K5,

    /// <summary>A subdivision of the complete bipartite graph on three and three vertices.</summary>
    K33,
}

/// <summary>A planarity decision with its certificate: a combinatorial embedding, or a subdivision of $K_5$ or $K_{3,3}$.</summary>
/// <param name="Rotation">For a planar graph: for every vertex its neighbours in their cyclic order around it; otherwise <c>null</c>.</param>
/// <param name="Faces">For a planar graph: the boundary walks of the faces, traced from the rotation, each component on its own (so $V - E + F = 2$ holds per
/// component; an isolated vertex has the one face made of itself); otherwise <c>null</c>.</param>
/// <param name="KuratowskiSubgraph">For a non-planar graph: the edges of a subdivision of $K_5$ or $K_{3,3}$; otherwise <c>null</c>.</param>
/// <param name="Type">Which of the two it is.</param>
public sealed partial record PlanarityResult<TVertex>(
    Dictionary<TVertex, List<TVertex>>? Rotation,
    List<List<TVertex>>? Faces,
    List<Graph<TVertex>.Edge<TVertex>>? KuratowskiSubgraph,
    KuratowskiType? Type) where TVertex : IEquatable<TVertex>
{
    /// <summary>Whether the graph is planar.</summary>
    public bool IsPlanar => Rotation is not null;
}

public static partial class GraphAlgorithms
{
    /// <summary>
    /// Planarity with a certificate (directions and loops are ignored, as in <see cref="IsPlanar{TVertex}"/>). The embedding comes from the path addition method, block
    /// by block; the Kuratowski subgraph is what remains after deleting every edge whose removal keeps the graph non-planar. Polynomial: $O(n^3)$ for an embedding,
    /// $O(m)$ planarity tests for a subdivision.
    /// </summary>
    public static PlanarityResult<TVertex> Planarity<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertices = graph.Vertices.ToList();
        if (!IsPlanar(graph))
        {
            return Kuratowski(graph);
        }

        var adjacent = UndirectedNeighbours(vertices, graph, out _);
        var rotation = vertices.Select(_ => new List<int>()).ToArray();
        foreach (var block in Blocks([.. adjacent.Select(a => a.ToArray())]))
        {
            var members = block.SelectMany(e => new[] { e.U, e.V }).Distinct().ToList();
            if (members.Count == 2)
            {
                rotation[members[0]].Add(members[1]);
                rotation[members[1]].Add(members[0]);
                continue;
            }

            var local = IndexOf(members);
            var inside = members.Select(_ => new List<int>()).ToArray();
            foreach (var (u, v) in block)
            {
                inside[local[u]].Add(local[v]);
                inside[local[v]].Add(local[u]);
            }

            var faces = new List<List<int>>();
            if (!PlanarBiconnected(inside, block.Count, faces))
            {
                throw new InvalidOperationException("A planar graph has planar blocks.");
            }

            var around = members.Select(_ => new Dictionary<int, int>()).ToArray();
            foreach (var face in faces)
            {
                for (int i = 0; i < face.Count; i++)
                {
                    around[face[(i + 1) % face.Count]][face[i]] = face[(i + 2) % face.Count];
                }
            }

            // the rotations of the blocks at a cut vertex are placed one after another
            for (int v = 0; v < members.Count; v++)
            {
                int first = inside[v][0];
                for (int u = first; ;)
                {
                    rotation[members[v]].Add(members[u]);
                    u = around[v][u];
                    if (u == first)
                    {
                        break;
                    }
                }
            }
        }

        var walks = new List<List<TVertex>>();
        var used = new HashSet<(int, int)>();
        for (int s = 0; s < vertices.Count; s++)
        {
            if (rotation[s].Count == 0)
            {
                walks.Add([vertices[s]]);
            }

            foreach (int t in rotation[s])
            {
                if (used.Contains((s, t)))
                {
                    continue;
                }

                var walk = new List<TVertex>();
                for (var (u, v) = (s, t); used.Add((u, v));)
                {
                    walk.Add(vertices[u]);
                    (u, v) = (v, rotation[v][(rotation[v].IndexOf(u) + 1) % rotation[v].Count]);
                }

                walks.Add(walk);
            }
        }

        return new PlanarityResult<TVertex>(
            Enumerable.Range(0, vertices.Count).ToDictionary(i => vertices[i], i => rotation[i].Select(j => vertices[j]).ToList()), walks, null, null);
    }

    private static PlanarityResult<TVertex> Kuratowski<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var rest = new Graph<TVertex>();
        foreach (var e in graph.Edges.Where(e => !e.Source.Equals(e.Target)))
        {
            rest.AddEdge(e.Source, e.Target, e.Weight);
        }

        var kept = rest.Edges.ToList();
        // the deletion trials answer other questions than the one asked, so they record no steps
        using (Steps.Suppress())
        {
            foreach (var edge in kept)
            {
                rest.RemoveEdge(edge.Source, edge.Target);
                if (IsPlanar(rest))
                {
                    rest.AddEdge(edge.Source, edge.Target, edge.Weight);
                }
            }
        }

        var result = rest.Edges.Select(e => graph.GetEdge(e.Source, e.Target) ?? graph.GetEdge(e.Target, e.Source)!).ToList();
        var type = rest.Vertices.Any(v => rest.GetDegree(v) == 4) ? KuratowskiType.K5 : KuratowskiType.K33;
        Steps.Add(
            $"Not planar: the edges {string.Join(", ", result.Select(e => $"{e.Source}-{e.Target}"))} form a subdivision of {(type == KuratowskiType.K5 ? "K5" : "K3,3")}",
            rule: "Kuratowski");
        return new PlanarityResult<TVertex>(null, null, result, type);
    }
}
