using AxiomSharp.Core.Expressions;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/graph-theory.md (graph theory goes beyond the classical formula canon).</summary>
public class GraphTheoryExamples
{
    private static Graph<string> WeightedGraph() =>
        Graph<string>.Undirected(("A", "B", 4), ("A", "C", 1), ("C", "B", 2), ("B", "D", 1), ("C", "D", 5));

    [Fact]
    public void BuildingAGraph()
    {
        #region BuildingAGraph
        // Short form: a list of edges (from, to, weight); (from, to) alone has weight 1
        var g = Graph<string>.Undirected(("A", "B", 4), ("A", "C", 1), ("C", "B", 2), ("B", "D", 1), ("C", "D", 5));

        // Explicit form: the same graph edge by edge (vertices need only implement IEquatable<T>)
        var explicitGraph = new Graph<string>(isDirected: false);
        explicitGraph.AddEdge("A", "B", 4);           // weight defaults to 1 when omitted
        explicitGraph.AddEdge("A", "C", 1);
        explicitGraph.AddEdge("C", "B", 2);
        explicitGraph.AddEdge("B", "D", 1);
        explicitGraph.AddEdge("C", "D", 5);

        int vertices = g.VertexCount;        // 4
        int edges = g.EdgeCount;             // 5 (each undirected edge counted once)
        int degreeOfC = g.GetDegree("C");    // 3: handshake lemma Σ deg(v) = 2|E| = 10
        bool connected = g.IsConnected();    // true
        Rational[,] adjacency = g.GetAdjacencyMatrix();   // entry (i,j) = weight of the edge i -> j, else 0
        #endregion

        Assert.Equal(g.GetAdjacencyMatrix().Cast<Rational>(), explicitGraph.GetAdjacencyMatrix().Cast<Rational>());
        Assert.Equal(4, vertices);
        Assert.Equal(5, edges);
        Assert.Equal(3, degreeOfC);
        Assert.Equal(10, g.Vertices.Sum(v => g.GetDegree(v)));
        Assert.True(connected);
        Assert.Equal(4, adjacency.GetLength(0));
        Assert.True(g.HasEdge("B", "A"));
    }

    [Fact]
    public void ShortestPaths()
    {
        #region ShortestPaths
        var g = WeightedGraph();

        // Dijkstra: single source, non-negative weights, O((V + E) log V) with a priority queue
        var result = GraphAlgorithms.Dijkstra(g, "A");
        Rational toD = result.Distances["D"];          // A -> C -> B -> D = 1 + 2 + 1 = 4
        string previous = result.Predecessors["D"]!;   // "B"

        // Bellman–Ford also accepts negative weights (O(V·E)) and reports negative cycles
        var directed = new Graph<string>(isDirected: true);
        directed.AddEdge("s", "t", 4);
        directed.AddEdge("s", "u", 5);
        directed.AddEdge("u", "t", -3);
        var bf = GraphAlgorithms.BellmanFord(directed, "s");
        Rational viaU = bf.Distances["t"];             // 5 - 3 = 2
        #endregion

        Assert.Equal(new Rational(4), toD);
        Assert.Equal("B", previous);
        Assert.Equal(new Rational(1), result.Distances["C"]);
        Assert.Equal(new Rational(2), viaU);
        Assert.False(bf.HasNegativeCycle);
    }

    [Fact]
    public void SpanningTrees()
    {
        #region SpanningTrees
        var g = WeightedGraph();

        // Kruskal (sort edges + union-find, O(E log E)) and Prim (priority queue, O(E log V))
        var kruskal = GraphAlgorithms.KruskalMST(g);
        var prim = GraphAlgorithms.PrimMST(g, "A");

        Rational kruskalWeight = kruskal.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight); // 1 + 1 + 2 = 4
        Rational primWeight = prim.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight);
        #endregion

        Assert.Equal(3, kruskal.Count);   // |V| - 1 edges
        Assert.Equal(3, prim.Count);
        Assert.Equal(new Rational(4), kruskalWeight);
        Assert.Equal(kruskalWeight, primWeight);
    }

    [Fact]
    public void TraversalAndOrdering()
    {
        #region TraversalAndOrdering
        // Directed acyclic graph: "u -> v" means u must come before v
        var dag = Graph<string>.Directed(("shirt", "tie"), ("tie", "jacket"), ("pants", "shoes"), ("pants", "belt"), ("belt", "jacket"));

        List<string>? order = GraphAlgorithms.TopologicalSort(dag);   // Kahn's algorithm, O(V + E)

        dag.AddEdge("jacket", "shirt");                                // closes a cycle
        List<string>? cyclic = GraphAlgorithms.TopologicalSort(dag);   // null

        var bfs = GraphAlgorithms.BreadthFirstSearch(dag, "pants");    // visits every vertex reachable from "pants"
        #endregion

        Assert.NotNull(order);
        Assert.Equal(6, order!.Count);
        Assert.True(order.IndexOf("shirt") < order.IndexOf("tie"));
        Assert.True(order.IndexOf("tie") < order.IndexOf("jacket"));
        Assert.True(order.IndexOf("belt") < order.IndexOf("jacket"));
        Assert.Null(cyclic);
        Assert.Equal("pants", bfs[0]);
        Assert.Equal(new[] { "belt", "jacket", "pants", "shirt", "shoes", "tie" }, bfs.Order().ToArray());
    }

    [Fact]
    public void Connectivity()
    {
        #region Connectivity
        // Strongly connected components of a directed graph (Kosaraju)
        var digraph = Graph<string>.Directed(("a", "b"), ("b", "c"), ("c", "a"), ("c", "d"));
        var components = GraphAlgorithms.StronglyConnectedComponents(digraph)
            .Select(c => string.Concat(c.Order())).Order().ToList();     // "abc", "d"

        // Cut vertices and bridges of an undirected graph (lowpoint / Tarjan)
        var g = new Graph<string>(isDirected: false);
        g.AddEdge("a", "b"); g.AddEdge("b", "c"); g.AddEdge("c", "a");   // a triangle ...
        g.AddEdge("c", "d"); g.AddEdge("d", "e");                        // ... with a tail
        var cutVertices = GraphAlgorithms.FindArticulationPoints(g).Order().ToList();  // c, d
        int bridges = GraphAlgorithms.FindBridges(g).Count;                            // c-d and d-e
        #endregion

        Assert.Equal(new[] { "abc", "d" }, components);
        Assert.Equal(new[] { "c", "d" }, cutVertices);
        Assert.Equal(2, bridges);
    }

    [Fact]
    public void StructuralProperties()
    {
        #region StructuralProperties
        var k33 = new Graph<int>(isDirected: false);   // complete bipartite graph K_{3,3}
        foreach (int u in new[] { 1, 2, 3 })
        {
            foreach (int v in new[] { 4, 5, 6 })
            {
                k33.AddEdge(u, v);
            }
        }

        bool bipartite = k33.IsBipartite(out var left, out var right);  // true, parts of size 3 and 3
        bool planar = k33.IsPlanar();                // false: |E| = 9 > 2|V| - 4 = 8 for bipartite planar graphs
        int colors = k33.GetChromaticNumber();       // 2 (exact; GetGreedyColoringNumber() is an upper bound)
        bool isTree = k33.IsTree();                  // false: |E| != |V| - 1

        // Euler: a connected graph has an Eulerian circuit iff every degree is even
        bool circuit = GraphAlgorithms.HasEulerianCircuit(k33);   // false, all degrees are 3
        #endregion

        Assert.True(bipartite);
        Assert.Equal(3, left!.Count);
        Assert.Equal(3, right!.Count);
        Assert.False(planar);
        Assert.Equal(2, colors);
        Assert.False(isTree);
        Assert.False(circuit);
    }

    [Fact]
    public void ShortestPathSteps()
    {
        #region ShortestPathSteps
        // Undirected path a - b - c: Bellman–Ford from c relaxes both directions of every edge
        var path = new Graph<string>(isDirected: false);
        path.AddEdge("a", "b", 2);
        path.AddEdge("b", "c", 3);

        Solution<GraphAlgorithms.PathResult<string>> run = Steps.Capture(() => GraphAlgorithms.BellmanFord(path, "c"));
        Rational toA = run.Value.Distances["a"];   // 5
        // run.Steps: "Pass 1" with "Relax c to b" (d(b) = 3) and "Relax b to a" (d(a) = 5), then "Pass 2" without change
        #endregion

        Assert.Equal(new Rational(5), toA);
        Assert.Contains(run.Steps, st => st.Description == "Relax c to b");
        Assert.Contains(run.Steps, st => st.Description == "Relax b to a");
    }

    [Fact]
    public void MaxFlow()
    {
        #region MaxFlow
        var network = new Graph<string>(isDirected: true);   // weights are capacities
        network.AddEdge("s", "a", 10); network.AddEdge("s", "b", 10);
        network.AddEdge("a", "b", 2); network.AddEdge("a", "c", 4);
        network.AddEdge("a", "d", 8); network.AddEdge("b", "d", 9);
        network.AddEdge("c", "t", 10); network.AddEdge("d", "c", 6);
        network.AddEdge("d", "t", 10);

        var flow = GraphAlgorithms.MaxFlow(network, "s", "t");
        Rational value = flow.Value;                          // 19
        bool sourceSide = flow.MinCut.Contains("s");          // the minimum cut separates s from t
        #endregion

        Assert.Equal(new Rational(19), value);
        Assert.True(sourceSide);
        Assert.DoesNotContain("t", flow.MinCut);
    }

    [Fact]
    public void TuttePolynomialExample()
    {
        #region Tutte
        var k4 = Graph<int>.Undirected((0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3));
        var t = GraphAlgorithms.TuttePolynomial(k4);      // x^3 + y^3 + 3*x^2 + 4*x*y + 3*y^2 + 2*x + 2*y
        var trees = t.SpanningTreeCount;                   // 16
        var forests = t.ForestCount;                       // 38
        var acyclic = t.AcyclicOrientationCount;           // 24
        var value = t.Evaluate(3, 3);                      // any rational point
        var flows = t.FlowPolynomial();                    // (k - 1)(k - 2)(k - 3)
        #endregion

        Assert.Equal("x^3 + y^3 + 3*x^2 + 4*x*y + 3*y^2 + 2*x + 2*y", t.ToString());
        Assert.Equal(16, (int)trees);
        Assert.Equal(38, (int)forests);
        Assert.Equal(24, (int)acyclic);
        Assert.Equal(t.Evaluate(3, 3), value);
        Assert.Equal(6, (int)flows.Evaluate(4).Numerator);
    }
}
