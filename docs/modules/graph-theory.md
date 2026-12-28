# Graph theory

`AxiomSharp.GraphTheory` represents finite graphs with exact edge weights and implements the classical
algorithms on them: shortest paths, spanning trees, traversal, topological order, strongly connected
components, cut vertices and bridges, maximum flows, Euler tours and Hamilton paths, colourings, bipartite matchings,
an exact planarity test, and multigraphs (parallel edges, loops) with Euler tours over edge ids.
The notation below is the standard one of graph theory textbooks.

## Namespaces

```csharp
using AxiomSharp.GraphTheory;           // Graph<TVertex>, Multigraph<TVertex>, GraphAlgorithms
using AxiomSharp.Core.NumberSystems;    // Rational: edge weights and distances
```

| Type | Content |
|---|---|
| <xref:AxiomSharp.GraphTheory.Graph`1> | adjacency-list graph, directed or undirected, with `Rational` weights |
| <xref:AxiomSharp.GraphTheory.Multigraph`1> | multigraph with parallel edges and loops, every edge with an id (`MultiEdge`) |
| <xref:AxiomSharp.GraphTheory.Graph`1.Edge`1> | an edge `(Source, Target, Weight)`; `Reverse()` |
| <xref:AxiomSharp.GraphTheory.GraphAlgorithms> | static algorithms; <xref:AxiomSharp.GraphTheory.GraphAlgorithms.PathResult`1> holds distances and predecessors |

Vertices can be any type that implements `IEquatable<TVertex>` (strings, integers, records, ...).

## Graphs

A graph $G = (V, E)$ consists of a vertex set $V$ and an edge set $E$; a weight function
$w: E \to \mathbb{Q}$ assigns an exact `Rational` to every edge. `Graph<T>.Undirected((u, v, w), …)` and `Graph<T>.Directed((u, v), …)` build a graph from an edge list (`(u, v)` has weight
$1$), `new Graph<T>(isDirected)` creates an empty
graph; `AddEdge(u, v, w)` adds missing vertices automatically and uses the weight $1$ if none is given. Graphs are
*simple*: adding an edge between the same endpoints again replaces its weight instead of creating a parallel edge
(directed graphs may have both arcs $u \to v$ and $v \to u$). Parallel edges are modelled by `Multigraph<TVertex>` (see [Multigraphs](#multigraphs)). For undirected graphs the edge is stored in both
adjacency lists, `EdgeCount` counts it once. A loop $\{v, v\}$ is one edge and contributes $2$ to $\deg(v)$.

* The *degree* $\deg(v)$ is the number of incident edges. The handshake lemma
  $\sum_{v \in V} \deg(v) = 2\,\lvert E \rvert$ holds for undirected graphs; for directed graphs
  $\sum_v \deg^{+}(v) = \sum_v \deg^{-}(v) = \lvert E \rvert$ (`GetOutDegree`, `GetInDegree`; `GetDegree` returns
  the sum of both).
* The *adjacency matrix* $A \in \mathbb{Q}^{n \times n}$ has $A_{ij} = w(v_i, v_j)$ for an edge $v_i \to v_j$ and $0$
  otherwise; the *incidence matrix* has one column per edge (entries $\pm 1$ for directed, $1$ for undirected graphs).
  Rows and columns follow the enumeration order of `Vertices`.
* `IsConnected()` tests (strong) connectivity, `HasCycle()` detects cycles and `IsTree()` checks that an
  undirected graph is connected and acyclic, equivalently connected with $\lvert E \rvert = \lvert V \rvert - 1$.
* `IsBipartite(out p1, out p2)` 2-colours the graph by BFS: it is bipartite iff it has no odd cycle.
  `IsComplete()` tests $\lvert E \rvert = \binom{n}{2}$ (undirected) or $n(n-1)$ (directed).
* `IsPlanar()` decides planarity exactly (see [Planarity](#planarity)). `GetChromaticNumber()` returns the exact
  chromatic number $\chi(G)$ (see [Colouring](#colouring)); `GetGreedyColoringNumber()` is the quick upper bound.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#BuildingAGraph)]

## Shortest paths

All three algorithms are based on *relaxation*: if $d(u) + w(u,v) < d(v)$, then $d(v)$ is lowered to
$d(u) + w(u,v)$ and $u$ becomes the predecessor of $v$.

| Algorithm | Method | Complexity | Restrictions |
|---|---|---|---|
| Dijkstra | `Dijkstra(g, s)` | $O\bigl((V + E)\log V\bigr)$ | all weights $\ge 0$ (a negative weight throws `InvalidOperationException`) |
| Bellman–Ford | `BellmanFord(g, s)` | $O(V \cdot E)$ | negative weights allowed; reports negative cycles |
| Floyd–Warshall | `FloydWarshall(g)` | $O(V^3)$ | all pairs; returns the distance matrix |

Floyd–Warshall computes, for $k = 1,\dots,n$, $d_{ij} \leftarrow \min\bigl(d_{ij},\ d_{ik} + d_{kj}\bigr)$;
a negative diagonal entry $d_{ii} < 0$ afterwards means that $v_i$ lies on a negative cycle.
Reachability is tracked separately from the distances: `DistanceTo(v)` returns the exact distance or `null` for an
unreachable vertex, `IsReachable(v)` uses the set of vertices actually reached, and `PathTo(v)` recovers a shortest
path by following `Predecessors` (or returns `null`). `AllPairsShortestPaths(g)` is Floyd–Warshall with `null` for
pairs without a path. For compatibility the dictionary `Distances` and the matrix of `FloydWarshall(g)` still hold the
sentinel `GraphAlgorithms.Infinity` ($2^{31} - 1$) for unreachable vertices; a genuine distance of that size is
computed correctly but can only be told apart through `DistanceTo` or `AllPairsShortestPaths`. `TransitiveClosure(g)` is the Boolean reachability matrix
$R_{ij} = 1$ iff $v_j$ is reachable from $v_i$ (one breadth-first search per vertex, $O(V(V + E))$).

Undirected edges are relaxed in both directions by all three algorithms (so a negative undirected edge is a
negative cycle). Every algorithm reports its relaxations through `Steps`: one section per settled vertex
(Dijkstra), per pass (Bellman–Ford) or per intermediate vertex (Floyd–Warshall).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#ShortestPaths)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#ShortestPathSteps)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphStructureExamples.cs#Reachability)]

## Minimum spanning trees

A spanning tree of a connected graph has $\lvert V \rvert - 1$ edges; the minimum spanning tree minimizes the
total weight. Both algorithms rely on the *cut property*: the lightest edge across any cut belongs to some
minimum spanning tree.

* **Kruskal** (`KruskalMST`) sorts the edges by weight and adds an edge unless it closes a cycle (union-find
  with path compression and union by rank): $O(E \log E)$.
* **Prim** (`PrimMST(g, start)`) grows a tree from `start`, always adding the lightest edge leaving it, with a
  priority queue: $O(E \log V)$. For a disconnected graph it spans only the component of `start`, Kruskal
  returns a spanning forest.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#SpanningTrees)]

## Traversal and ordering

* `BreadthFirstSearch` and `DepthFirstSearch` return the vertices reachable from a start vertex in visiting
  order, both in $O(V + E)$. The order among neighbours is the enumeration order of the adjacency set and is
  not specified.
* `TopologicalSort` (Kahn's algorithm, $O(V + E)$) orders the vertices of a directed acyclic graph so that
  every edge $u \to v$ has $u$ before $v$; it returns `null` if the graph has a cycle.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#TraversalAndOrdering)]

## Connectivity

* `StronglyConnectedComponents` (Kosaraju: a DFS for the finishing order, then a DFS on the reversed graph)
  returns the maximal sets of mutually reachable vertices of a directed graph, $O(V + E)$.
* `FindArticulationPoints` and `FindBridges` use the lowpoint function of a depth-first search with discovery
  times $\mathrm{disc}(v)$:

$$
\mathrm{low}(v) = \min\Bigl(\mathrm{disc}(v),\ \min_{(v,w)\ \text{back edge}} \mathrm{disc}(w),\ \min_{c\ \text{child of}\ v} \mathrm{low}(c)\Bigr).
$$

  The tree edge $(u,v)$ is a bridge iff $\mathrm{low}(v) > \mathrm{disc}(u)$; a non-root vertex $u$ is a cut
  vertex iff some child $v$ has $\mathrm{low}(v) \ge \mathrm{disc}(u)$, and the root is a cut vertex iff it has
  at least two children.
* `HasEulerianCircuit` / `HasEulerianPath` apply Euler's theorem (isolated vertices are ignored): a graph whose
  edges lie in one component has an Eulerian circuit iff all degrees are even, and an Eulerian path iff at most
  two vertices have odd degree. For directed graphs the criterion is $\deg^+(v) = \deg^-(v)$ for every vertex,
  and for a path at most one start vertex ($\deg^+ = \deg^- + 1$) and one end vertex ($\deg^- = \deg^+ + 1$).
  `FindEulerianCircuit` / `FindEulerianPath` construct the tour with Hierholzer's algorithm ($O(V + E)$): follow
  unused edges until stuck (this can only happen at the start vertex of a circuit, or at the second odd vertex of a
  trail), then splice in closed walks from tour vertices that still have unused edges.
* A *Hamiltonian path* (cycle) visits every vertex exactly once (and returns to the start). Deciding whether one
  exists is NP-complete; `FindHamiltonianPath` and `FindHamiltonianCycle` search by backtracking (extend the path
  by an unvisited neighbour, undo the last vertex when it is stuck), worst case $O(n!)$. Necessary conditions are
  checked first (every vertex of a Hamiltonian cycle has degree $\ge 2$); a bipartite graph with sides of sizes $a$
  and $b$ can only have a Hamiltonian cycle if $a = b$ and a Hamiltonian path if $\lvert a - b \rvert \le 1$.
  `HasHamiltonianPath` / `HasHamiltonianCycle` return whether the search succeeded.

All depth-first searches (`DepthFirstSearch`, `IsConnected`, `HasCycle`, strongly connected components, cut
vertices, bridges, blocks) are iterative with an explicit stack, so graphs with hundreds of thousands of vertices
in a path do not overflow the call stack.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#Connectivity)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#StructuralProperties)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphStructureExamples.cs#EulerAndHamilton)]

## Colouring

A proper vertex colouring $c: V \to \{0, \dots, k - 1\}$ gives adjacent vertices different colours; the least such
$k$ is the chromatic number $\chi(G)$. For directed graphs the underlying undirected graph is coloured, loops are
ignored. Bounds: $\omega(G) \le \chi(G) \le \Delta(G) + 1$, where $\omega$ is the size of a largest clique and
$\Delta$ the maximum degree; $\chi(G) \le 2$ iff $G$ is bipartite, odd cycles need $3$ colours and $\chi(K_n) = n$.

* `GreedyColoring(g, order)` colours the vertices in the given order, each with the smallest colour not used by
  an already coloured neighbour; it uses at most $\Delta(G) + 1$ colours, but the result depends strongly on the order.
* `WelshPowellColoring(g)` is the greedy colouring in order of non-increasing degree
  $d_1 \ge d_2 \ge \dots \ge d_n$; it uses at most $\max_i \min(d_i + 1,\ i)$ colours.
* `OptimalColoring(g)` starts from the Welsh–Powell colouring with $k$ colours and decides by backtracking whether
  $k - 1$ colours suffice (a new colour is always the next unused one, which removes the $k!$ symmetric relabellings),
  until no colouring with fewer colours exists. The colouring problem is NP-hard, so this is exponential in the worst
  case and meant for graphs with a few dozen vertices (as are the Hamilton searches above).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphStructureExamples.cs#Colouring)]

## Bipartite matching

A *matching* $M \subseteq E$ is a set of edges without common endpoints; $\nu(G)$ denotes the maximum size. In a
bipartite graph with sides $L$ and $R$, Hall's theorem states that $L$ can be matched completely iff
$\lvert N(S) \rvert \ge \lvert S \rvert$ for every $S \subseteq L$, where $N(S)$ is the set of neighbours.

`MaximumBipartiteMatching(g)` (sides from the 2-colouring) or `MaximumBipartiteMatching(g, left)` uses augmenting
paths: a path that starts at a free left vertex, alternates between non-matching and matching edges and ends at a
free right vertex. Exchanging the matching and non-matching edges along it enlarges $M$ by one, and by Berge's theorem
$M$ is maximum iff no augmenting path exists. A breadth-first search per left vertex finds one, $O(V \cdot E)$ in total.

The result also contains a minimum *vertex cover* $C$ (every edge has an endpoint in $C$). By König's theorem
$\lvert C \rvert = \nu(G)$ in bipartite graphs: with $Z$ the vertices reachable from free left vertices by alternating
paths, $C = (L \setminus Z) \cup (R \cap Z)$.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphStructureExamples.cs#Matching)]

## Assignment problem and weighted matching

The *assignment problem* asks for a bijection $\sigma$ between $n$ rows (workers) and $n$ columns (jobs) that minimises
$\sum_i c_{i\sigma(i)}$. Its linear-programming dual maximises $\sum_i u_i + \sum_j v_j$ subject to
$u_i + v_j \le c_{ij}$, and every feasible dual is a lower bound for every assignment:

$$
\sum_i c_{i\sigma(i)} \ \ge\ \sum_i \bigl(u_i + v_{\sigma(i)}\bigr) \ =\ \sum_i u_i + \sum_j v_j .
$$

The **Hungarian method** (`GraphAlgorithms.Assignment(costs)`) keeps such potentials and adds the rows one at a time.
For a new row it grows a tree of alternating paths over the *tight* cells ($c_{ij} = u_i + v_j$); when the tree is stuck,
the potentials of its rows rise and those of its columns fall by the least reduced cost
$\delta = \min\,(c_{ij} - u_i - v_j)$ that leaves the tree, which makes a new cell tight without violating the
constraints. When a free column is reached, the assignment is exchanged along the path. In the end all assigned cells
are tight, so the total cost equals the dual bound and is optimal. All operations are exact with `Rational` costs;
the complexity is $O(n^2 m)$ for $n \le m$. A rectangular matrix assigns every row ($n \le m$) or uses every column
($n > m$, unassigned rows get $-1$); `maximize: true` maximises the total.

For graphs, `MinimumWeightPerfectMatching(g, left)` matches every vertex of the smaller side at minimum total weight
(missing edges are forbidden; `null` if Hall's condition fails), and `MaximumWeightBipartiteMatching(g, left)` finds a
matching of maximum total weight of any size: edges of weight $\le 0$ are never useful, and with profit $0$ for
"unmatched" the problem becomes a square assignment problem.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAssignmentExamples.cs#Assignment)]

### Matchings in general graphs (blossoms)

In a non-bipartite graph an alternating search can run around an odd cycle, so augmenting paths are not found by the
bipartite method. Edmonds' **blossom algorithm** (`MaximumWeightMatching(g)`) works with the linear program over the matching
polytope, $\max\sum_e w_e x_e$ subject to $\sum_{e \ni v} x_e \le 1$ for every vertex and
$\sum_{e \subseteq B} x_e \le \frac{\lvert B\rvert - 1}{2}$ for every odd vertex set $B$, and its dual

$$
\min \sum_v u_v + \sum_B \frac{\lvert B\rvert - 1}{2}\, z_B
\quad\text{subject to}\quad u_i + u_j + \sum_{B \ni i, j} z_B \ge w_{ij}, \qquad u, z \ge 0 .
$$

Starting from $u_v = \max_e w_e$, alternating trees are grown from the free vertices over tight edges (dual constraint with
equality). An edge to an unlabelled free vertex completes an augmenting path; an edge between two outer vertices of one tree
closes an odd cycle, which is shrunk to a single pseudo-vertex (a *blossom*, with its own dual $z_B$). When no tight edge
helps, the duals change by the largest $\delta$ that keeps them feasible ($u$ falls by $\delta$ on outer and rises on inner
vertices, $z_B$ rises by $2\delta$ on outer and falls on inner blossoms); $\delta$ ends when a vertex dual reaches $0$ (the
matching is then optimal), an edge becomes tight, or an inner blossom's $z_B$ reaches $0$ (it is expanded). At the end
complementary slackness holds, so primal and dual objective agree and the matching is optimal. The algorithm needs
$O(n^3)$ steps; all duals are exact `Rational`s.

`MaximumWeightMatching(g, maximumCardinality: true)` admits only matchings of maximum size, `MaximumCardinalityMatching(g)`
maximises the number of edges (unit weights) and `MinimumWeightPerfectMatching(g)` returns the lightest perfect matching (the
heaviest maximum-size matching for $-w$), or `null` if the graph has none. Directed graphs are treated as undirected.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAssignmentExamples.cs#GeneralMatching)]

## Planarity

A graph is *planar* if it can be drawn in the plane without crossing edges. For a connected planar drawing with $n$
vertices, $m$ edges and $f$ faces Euler's formula $n - m + f = 2$ holds. Every face is bounded by at least $3$ edges
and every edge borders at most $2$ faces, so $3f \le 2m$ and hence $m \le 3n - 6$ for $n \ge 3$; without triangles
(e.g. bipartite graphs) every face has at least $4$ edges and $m \le 2n - 4$. Kuratowski's theorem characterises
planarity completely: $G$ is planar iff it contains no subdivision of $K_5$ or $K_{3,3}$.

`IsPlanar()` (or `GraphAlgorithms.IsPlanar(g)`) decides it exactly for the underlying simple undirected graph:

1. Graphs with $n \le 4$ are planar; the two Euler bounds reject dense graphs at once.
2. The graph is split into its *blocks* (maximal biconnected subgraphs, found with the lowpoint function and an edge
   stack). Blocks share at most cut vertices, so $G$ is planar iff every block is.
3. Each block is embedded by *path addition*. Start with a cycle $H$, which divides the plane into two faces. A
   *fragment* relative to $H$ is either an edge not in $H$ that joins two vertices of $H$, or a connected component of
   the remaining vertices together with its edges to $H$; its *attachments* are its vertices in $H$. A fragment can only
   be drawn into a face whose boundary contains all of its attachments (an *admissible* face).
   * If some fragment has no admissible face, the block is not planar.
   * Otherwise choose a fragment with only one admissible face if there is one (else any fragment), draw a path
     through it between two of its attachments into that face and split the face in two along the path.
   * Repeat until all edges are drawn: the block is planar.

   Because forced fragments are placed first, a free choice never blocks a later fragment, which makes the
   procedure exact for biconnected graphs. It runs in polynomial time ($O(n^2 m)$ here).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphStructureExamples.cs#Planarity)]

## Maximum flow

`MaxFlow(g, source, sink)` treats the edge weights as capacities $c(u,v) \ge 0$ and finds a flow $f$ with
$0 \le f(u,v) \le c(u,v)$, conservation $\sum_u f(u,v) = \sum_w f(v,w)$ at every inner vertex and maximal value
$\lvert f \rvert = \sum_w f(s,w)$. It uses the Edmonds–Karp method: repeatedly augment along a shortest
(fewest arcs) path of the residual graph, where the residual capacity is $c(u,v) - f(u,v)$ and the reverse arc
carries $f(u,v)$; the bottleneck of the path is added to the flow. At most $O(VE)$ augmentations are needed. When no
augmenting path is left, the vertices reachable from the source form the source side of a minimum cut, and by the
max-flow min-cut theorem its capacity equals $\lvert f \rvert$. Capacities are exact rationals.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#MaxFlow)]

## Minimum-cost flow, tours and cuts

* `MinimumCostFlow(arcs, source, sink, amount)` takes arcs `(from, to, capacity, cost)` and sends the amount (without it: as much as
  possible) at the least total cost $\sum_a f(a)\,c(a)$. Every augmentation follows a cheapest path of the residual network, so the flow is
  a cheapest one of its amount at any time. Costs may be negative; a cycle of negative cost is an error. The result is `null` if the network
  cannot carry the amount.
* `TravellingSalesman(g)` finds a shortest tour through all vertices and proves that it is one. Up to 12 vertices, with $L(S, v)$ the length of a shortest path from the start through
  exactly the vertices of $S$ that ends in $v$, $L(S, v) = \min_{u \in S \setminus \{v\}} \bigl( L(S \setminus \{v\}, u) + w(u, v) \bigr)$.
  Larger graphs use branch and bound: a tour is a spanning tree on all vertices but one, plus two edges at that vertex, with degree 2 everywhere. Adding
  a multiplier $\pi_v$ to every edge at $v$ makes each tour longer by $2\pi_v$, so for every choice of $\pi$ the shortest such tree with its two edges, minus
  $2\sum_v\pi_v$, is a lower bound. The multipliers are raised where the degree is too high; edges that cannot be part of a shorter tour are dropped. The
  bounds are exact whole numbers. A `CancellationToken` stops a search that takes too long.
* `RouteInspection(g)` finds a shortest closed walk over all *edges*. Edges must be repeated so that every degree becomes even: the vertices
  of odd degree are paired by a perfect matching of least total distance, and the graph with the doubled paths has an Eulerian circuit.
  In a directed graph every vertex must be left as often as it is entered; the cheapest arcs to repeat are a minimum-cost flow.
* `RouteInspection(streets, oneWay)` does the same for a mixed graph: an undirected graph of two-way streets and a directed graph of one-way
  streets. With $x_{uv}, x_{vu} \ge 0$ traversals of an edge and $x_a \ge 1$ of an arc it minimises $\sum w x$ such that $x_{uv} + x_{vu} \ge 1$ and every
  vertex is left as often as it is entered. A walk exists exactly if the streets connect every vertex that has one with every other one, following the arcs.
  The problem is NP-hard and solved by branch and bound. Without the demand that $x$ is whole, an edge costs $w \max(1, |x_{uv} - x_{vu}|)$, which is a
  minimum-cost flow and a lower bound. An edge with $x_{uv} = x_{vu}$ in the flow is not covered; the two branches demand $x_{uv} \ge 1$ and
  $x_{vu} \ge 1$. If every vertex has an even number of streets, the first solution is already optimal and the time is polynomial.
  A vertex pair may carry an edge and arcs at once, and each has to be used; a step of the walk between the two vertices can then stand for any of them.
* `GlobalMinimumCut(g)` finds the cheapest edges that separate the graph into two parts, without naming a source and a sink. In an order that
  always takes the vertex most strongly tied to those already taken, the edges at the last vertex are a minimum cut between the last two
  vertices; merging these two and repeating covers every cut.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphInvariantExamples.cs#Routing)]

Streets and one-way streets together:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphInvariantExamples.cs#MixedRouting)]

## Counting trees and colourings, cliques, isomorphism

* *Spanning trees.* With the degree matrix $D$ and the adjacency matrix $A$, every cofactor of $D - A$ is the number of spanning trees:
  `SpanningTreeCount`. `SpanningTreeWeightSum` uses the weights and adds up the products of the tree weights, `ArborescenceCount(g, root)`
  counts the trees of a directed graph that lead away from a root.
* *Chromatic polynomial.* `ChromaticPolynomial(g)` is the polynomial $P(k)$ that counts the proper colourings with $k$ colours. The vertices are
  coloured one by one; a vertex may take one of the $b$ colours in use near it or one of the $k - b$ others. Only the vertices with uncoloured
  neighbours have to be remembered, so long thin graphs are quick whatever their size.
* *Tutte polynomial.* `TuttePolynomial(g)` is
  $T(x,y) = \sum_{A \subseteq E} (x-1)^{r(E)-r(A)} (y-1)^{\lvert A\rvert - r(A)}$ with the rank $r(A) = n - c(A)$, $c(A)$ the number of
  components of $(V,A)$, for graphs and multigraphs with loops. It gives the maximal spanning forests $T(1,1)$, the forests $T(2,1)$,
  the spanning subgraphs with as few components as $G$, $T(1,2)$, the acyclic orientations $T(2,0)$, the totally cyclic ones
  $T(0,2)$, the chromatic polynomial $(-1)^{n-c} k^c\, T(1-k, 0)$ and the flow polynomial $(-1)^{m-n+c}\, T(0, 1-k)$. The edges
  are deleted or kept one after the other, and partial solutions with the same partition of the unfinished vertices are merged.
* *Cliques.* `MaximalCliques` lists the cliques that cannot be extended, `MaximumClique` finds a largest one. `MaximumIndependentSet` is a
  largest clique of the complement, `MinimumVertexCover` the rest of the vertices.
* *Isomorphism.* `FindIsomorphism(g, h)` returns a map between the vertices that preserves all edges, or `null` if there is none;
  `compareWeights: true` compares the weights too. `AutomorphismCount` counts the symmetries as a product of orbit sizes, without listing them.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphInvariantExamples.cs#Invariants)]

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphTheoryExamples.cs#Tutte)]

## Centrality

`BetweennessCentrality` adds up, over all pairs of other vertices, the share of their shortest paths that pass through a vertex;
`ClosenessCentrality` is the inverse mean distance to the reachable vertices, times the share of vertices that are reachable. Both count edges, or use
the weights with `weighted: true`. `PageRank` is the stationary distribution of a random walk that follows an arc with probability $d$ (by default
$\frac{17}{20}$) and jumps to a random vertex otherwise; it is solved as a linear system. All three return exact fractions.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphInvariantExamples.cs#Centrality)]

## Cut trees

`GomoryHuTree(g)` builds a weighted tree on the vertices of an undirected graph with non-negative weights such that for
all $u \ne v$ the lightest edge on the tree path has the weight of a minimum $u$-$v$ cut, and removing it splits the
vertices into the two sides (`tree.MinimumCut(u, v)`). Gusfield's method needs $n - 1$ maximum flows. The single
cheapest cut of the whole graph is `GlobalMinimumCut`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#CutTree)]

## Dominators

In a directed graph with entry vertex $r$, $a$ *dominates* $b$ if every path from $r$ to $b$ passes through $a$.
`Dominators(g, r)` returns the immediate dominators, the test `Dominates(a, b)` and the dominance frontiers
$DF(x) = \{y : x \text{ dominates a predecessor of } y \text{ but not strictly } y\}$, by the iterative method of Cooper,
Harvey and Kennedy. Vertices that $r$ does not reach take no part; undirected graphs are rejected.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#Dominators)]

## Transitive reduction

`TransitiveReduction(g)` returns a directed graph with the same reachability relation and as few arcs as possible. For an
acyclic graph it is the unique subgraph without shortcut arcs. Otherwise each strongly connected component becomes one
cycle through its vertices (arcs of weight $1$ that need not occur in $g$) and each arc of the reduced condensation is
represented by one arc of $g$; loops are dropped. The opposite operation is `TransitiveClosure`.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#TransitiveReduction)]

## Tree decompositions

A *tree decomposition* is a tree of vertex sets (bags) that covers every vertex and edge, such that the bags containing a
vertex are connected; its width is the largest bag size minus $1$, and the treewidth is the least width.
`TreeDecomposition(g)` is optimal up to $20$ vertices (dynamic programming over subsets, $O(2^n n^2)$). Beyond that the
width of the min-fill heuristic is an upper bound and the minor-min-width value a proven lower bound;
`IsOptimal` says whether they meet. `Treewidth(g)` only returns a proven value, and `IsValidFor(g)` checks a
decomposition.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#Treewidth)]

## Chordal graphs

A graph is *chordal* if every cycle of length at least $4$ has a chord. `Chordality(g)` returns a perfect elimination
ordering (maximum cardinality search) or a chordless cycle as certificate. For chordal graphs the result also gives the
maximal cliques, an optimal colouring, a maximum independent set and a clique tree, all in polynomial time.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#Chordal)]

## Cycles and ears

* `Girth(g)` is the number of edges of a shortest (directed) cycle, `null` without cycles.
* `MinimumCycleBasis(g)` returns $m - n + c$ cycles of least total weight that generate the cycle space over
  $\mathrm{GF}(2)$ (method of de Pina), for non-negative weights.
* `EarDecomposition(g)` exists exactly for 2-edge-connected graphs: a cycle followed by paths or cycles attached at
  their ends (Schmidt's chains); loops come last as ears of their own and do not count for `IsOpen`. Otherwise `Ears` is `null` and `Bridges` or `IsConnected` say why. All ears after the
  first are open paths exactly when no vertex separates the graph (for at least three vertices).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#Cycles)]

## Stable matching

`StableMatching(proposers, acceptors, capacities)` is the deferred acceptance method of Gale and Shapley. Lists may be
incomplete (only mutually listed pairs can be matched), and acceptors may have several places. The result is the best
stable matching for every proposer. `BlockingPairs` lists the pairs that would rather be together; a matching is stable
exactly when there is none.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#StableMatching)]

## Degree sequences, tree codes and line graphs

* `IsGraphicalDegreeSequence(d)` applies the Erdős–Gallai inequalities, `HavelHakimi(d)` constructs a simple graph with
  these degrees or returns `null`.
* `PruferCode(tree)` and `TreeFromPruferCode(code)` are the bijection between labelled trees on $n \ge 2$ vertices and
  words of length $n - 2$, which proves Cayley's formula $n^{n-2}$.
* `LineGraph(g)` has the edges of $g$ as vertices; they are adjacent when they share an end (directed: head to tail).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#DegreeSequences)]

## Steiner trees, domination and feedback vertex sets

These problems are NP-hard; the algorithms are exact and refuse large instances with `NotSupportedException`.

* `SteinerTree(g, terminals)`: a cheapest tree connecting the terminals (Dreyfus–Wagner, at most $13$ terminals and
  $3^k n \le 5 \cdot 10^7$), `null` if they are not connected.
* `MinimumDominatingSet(g)`: every vertex is in the set or next to it (at most $50$ vertices, each component solved on its own).
* `MinimumFeedbackVertexSet(g)`: meets every cycle, directed cycles in directed graphs (at most $30$ vertices).

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#SteinerAndCovering)]

## Planarity certificates

`Planarity(g)` justifies the answer of `IsPlanar`. For a planar graph it returns a combinatorial embedding: the cyclic order
of the neighbours of every vertex and the boundary walks of the faces, which satisfy Euler's formula $V - E + F = 2$ in
every component. For a non-planar graph it returns the edges of a subdivision of $K_5$ or $K_{3,3}$ (Kuratowski), found
by deleting every edge whose removal keeps the graph non-planar.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/GraphAlgorithmExamples.cs#PlanarityCertificate)]

## Multigraphs

A *multigraph* allows several edges between the same pair of vertices and several loops; an edge is no longer
determined by its endpoints, so `Multigraph<TVertex>` gives every edge an id. `AddEdge(u, v, w)` always creates a
new edge and returns its id (ids $0, 1, 2, \dots$ in insertion order, not reused after `RemoveEdge`), `AddEdges(u, v, k)`
adds $k$ parallel edges, and every `MultiEdge(Id, Source, Target, Weight)` carries its own exact weight. The
*multiplicity* $\mu(u, v)$ (`Multiplicity`) is the number of edges from $u$ to $v$, `CheapestEdge(u, v)` the one of
smallest weight.

* *Degrees.* In an undirected multigraph $\deg(v)$ counts the incident edges, a loop twice, so the handshake lemma
  $\sum_{v} \deg(v) = 2\,\lvert E \rvert$ still holds; in a directed one a loop adds $1$ to $\deg^+(v)$ and to
  $\deg^-(v)$ and $\sum_v \deg^+(v) = \sum_v \deg^-(v) = \lvert E \rvert$. `SatisfiesHandshakeLemma()` checks the sums
  and records them as a step. As a consequence the number of vertices of odd degree is even.
* *Adjacency matrix with multiplicities.* $A_{ij} = \mu(v_i, v_j)$, a loop adds $1$ to $A_{ii}$. By induction on $k$,
  $(A^k)_{ij} = \sum_{l} (A^{k-1})_{il} A_{lj}$ is the number of walks of length $k$ from $v_i$ to $v_j$, where a walk is
  a sequence of $k$ edges and parallel edges give different walks. `CountWalks(s, t, k)` computes this exactly with
  `BigInteger` as $e_s^{\mathsf T} A^k$ by $k$ vector-matrix products. Unlike for simple graphs,
  $(A^2)_{ii} = \sum_j \mu(v_i, v_j)^2$ is not the degree.
* *Euler tours.* Euler's criterion is the same as for simple graphs, with degrees counted with multiplicity: an
  undirected multigraph whose edges lie in one component has an Eulerian circuit iff every degree is even, and an
  Eulerian path iff $0$ or $2$ degrees are odd (directed: $\deg^+ = \deg^-$ everywhere, or one start and one end vertex
  as above). `FindEulerianCircuit` / `FindEulerianPath` run Hierholzer's algorithm over the edge ids and return the
  *edge* sequence, each edge oriented in the direction of travel, so a tour that crosses a pair of parallel edges says
  which one it uses. The seven bridges of Königsberg form a multigraph with degrees $5, 3, 3, 3$: four odd vertices,
  so no walk crosses every bridge exactly once (the collapsed simple graph, degrees $3, 2, 2, 3$, would wrongly admit one).
* *Shortest paths.* A shortest path never uses a loop with non-negative weight and between two consecutive vertices
  only the cheapest parallel edge, so
  $d(s, v) = \min_{u} \bigl( d(s, u) + \min_{e: u \to v} w(e) \bigr)$; `Dijkstra` and `BellmanFord` run on the graph
  collapsed with the minimum and `ShortestPathEdges` recovers the edge ids. A negative loop is a negative cycle.
* *Flows.* Parallel arcs $e_1, \dots, e_k$ from $u$ to $v$ act like one arc with capacity $\sum_i c(e_i)$, because any
  flow $0 \le f \le \sum_i c(e_i)$ on the combined arc can be split as $f(e_i) \le c(e_i)$. `MaxFlow` computes the flow
  on the summed capacities, splits it over the parallel edges (filling them in id order) and returns the flow per edge
  id together with the edges of a minimum cut, whose capacities sum to $\lvert f \rvert$.
* *Connectivity and bridges.* Parallel edges and loops do not change which vertices are connected, so `IsConnected`
  tests the collapsed graph. An edge with a parallel copy is never a bridge; `FindBridges` returns the bridges of the
  collapsed graph of multiplicity $1$.
* *Adapters.* `ToGraph(combine)` collapses parallel edges into a simple `Graph<TVertex>`, folding their weights with
  the combiner (`MinWeight` by default, `MaxWeight`, `SumWeights` or any function), so every algorithm of the simple
  graph applies whenever the question only depends on the combined weight (minimum spanning trees use the minimum,
  for example). `Multigraph<TVertex>.FromGraph(g)` turns a simple graph into a multigraph.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/MultigraphExamples.cs#Multigraph)]

## Exact vs. approximate

Weights and distances are exact `Rational` values; there is no floating-point arithmetic. "No path" is `null` in
`DistanceTo` and `AllPairsShortestPaths`; only the compatibility views `Distances` and `FloydWarshall` use the finite
sentinel `GraphAlgorithms.Infinity` $= 2^{31} - 1$.

## Limitations and known issues

* `SteinerTree` (13 terminals and $3^k n \le 5 \cdot 10^7$), `MinimumDominatingSet` (50 vertices) and `MinimumFeedbackVertexSet` (30 vertices) are exponential and throw `NotSupportedException` beyond these limits. Within them the time depends on the structure: about half a minute was measured for the dominating set of a chain of 5-cycles with 50 vertices and 10 s for the feedback vertex set of random graphs with 30; unfavourable graphs can take longer.
* `Treewidth` is exact for every graph only up to 20 vertices; beyond that it throws `NotSupportedException` unless the heuristic bounds meet.
* `TravellingSalesman` takes seconds for 60 points in the plane or 40 vertices with random directed weights, but the problem is NP-hard: the time depends on the
  weights and can grow exponentially.
* `ChromaticPolynomial` throws `NotSupportedException` when more than 200000 partial colourings have to be kept at a time, which happens for large dense graphs.
* `TuttePolynomial` takes at most 200 edges and 25000 partial partitions of the unfinished vertices, otherwise it throws
  `NotSupportedException`: ladders, wheels, grids up to 8 by 8 and simple graphs with up to 9 vertices fit, `K10` does not.
* `RouteInspection` for mixed graphs is practical for small networks only. In measurements with random weights from 1 to 10, five graphs with
  25 two-way and 25 one-way streets on 15 vertices took up to 1.3 seconds each, while 60 two-way and 50 one-way streets on 30 vertices did not finish
  within 30 seconds; with all weights 1 the search is slower still (20 vertices and 40 two-way streets: 11 seconds or more). Graphs in which every
  vertex has an even number of streets are solved in polynomial time. A `CancellationToken` stops a search that takes too long.

Graphs with parallel edges are handled by `Multigraph<TVertex>` (see [Multigraphs](#multigraphs)).

## See also

* API reference: <xref:AxiomSharp.GraphTheory.Graph`1>, <xref:AxiomSharp.GraphTheory.GraphAlgorithms>
* [Combinatorics](combinatorics.md): counting trees, paths and colourings; [Number theory](number-theory.md).
