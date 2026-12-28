using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class PlanarityCertificateTests
{
    private static void Check(Graph<int> g)
    {
        var result = GraphAlgorithms.Planarity(g);
        Assert.Equal(g.IsPlanar(), result.IsPlanar);
        var edges = g.Edges.Where(e => e.Source != e.Target).ToList();
        if (result.IsPlanar)
        {
            var rotation = result.Rotation!;
            foreach (var v in g.Vertices)
            {
                var neighbours = g.Vertices.Where(w => w != v && (g.HasEdge(v, w) || g.HasEdge(w, v))).Order();
                Assert.Equal(neighbours, rotation[v].Order());
            }

            // trace the faces again: every dart once, and Euler's formula in every component
            var component = g.Vertices.ToDictionary(v => v, v => v);
            int Find(int x) => component[x] == x ? x : Find(component[x]);
            edges.ForEach(e => component[Find(e.Source)] = Find(e.Target));
            var darts = rotation.SelectMany(p => p.Value.Select(w => (p.Key, w))).ToHashSet();
            var faces = new Dictionary<int, int>();
            while (darts.Count > 0)
            {
                var (u, v) = darts.First();
                faces[Find(u)] = faces.GetValueOrDefault(Find(u)) + 1;
                while (darts.Remove((u, v)))
                {
                    (u, v) = (v, rotation[v][(rotation[v].IndexOf(u) + 1) % rotation[v].Count]);
                }
            }

            foreach (var part in g.Vertices.GroupBy(Find))
            {
                int m = part.Sum(v => rotation[v].Count) / 2;
                Assert.Equal(2, part.Count() - m + faces.GetValueOrDefault(part.Key, 1));
            }

            Assert.Equal(faces.Values.Sum() + g.Vertices.Count(v => rotation[v].Count == 0), result.Faces!.Count);
            return;
        }

        var sub = new Graph<int>();
        foreach (var e in result.KuratowskiSubgraph!)
        {
            Assert.True(g.HasEdge(e.Source, e.Target));
            sub.AddEdge(e.Source, e.Target);
        }

        // suppress the vertices of degree 2
        while (sub.Vertices.Where(v => sub.GetDegree(v) == 2).Select(v => (int?)v).FirstOrDefault() is { } mid)
        {
            var ends = sub.GetNeighbors(mid).ToList();
            Assert.False(sub.HasEdge(ends[0], ends[1]));
            sub.RemoveVertex(mid);
            sub.AddEdge(ends[0], ends[1]);
        }

        if (result.Type == KuratowskiType.K5)
        {
            Assert.True(sub.VertexCount == 5 && sub.IsComplete());
        }
        else
        {
            Assert.True(sub.VertexCount == 6 && sub.EdgeCount == 9 && sub.IsBipartite(out _, out _) && sub.Vertices.All(v => sub.GetDegree(v) == 3));
        }
    }

    [Fact]
    public void CertificatesOfRandomGraphs()
    {
        var random = new Random(12);
        for (int round = 0; round < 600; round++)
        {
            Check(RandomGraphs.Next(random, round % 11, 0.15 + 0.1 * (round % 5), directed: round % 7 == 0));
        }
    }

    [Fact]
    public void NamedGraphs()
    {
        var k5 = Graph<int>.Undirected([.. Enumerable.Range(0, 5).SelectMany(i => Enumerable.Range(i + 1, 4 - i).Select(j => (i, j)))]);
        Assert.Equal(KuratowskiType.K5, GraphAlgorithms.Planarity(k5).Type);
        Check(k5);
        var loop = Graph<int>.Undirected((1, 1), (1, 2));
        Assert.True(GraphAlgorithms.Planarity(loop).IsPlanar);
        Assert.Empty(GraphAlgorithms.Planarity(new Graph<int>()).Faces!);
    }
}
