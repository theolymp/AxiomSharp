using System.Collections.Immutable;
using System.Runtime.InteropServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // ------------------------------------------------------------------ assignment problem / weighted matching

    /// <summary>Result of an assignment problem.</summary>
    /// <param name="RowToColumn">The column assigned to each row, or $-1$ for a row left unassigned (more rows than columns).</param>
    /// <param name="Total">The total cost (or, when maximising, the total profit) of the assignment, exact.</param>
    public sealed partial record AssignmentResult(ImmutableArray<int> RowToColumn, Rational Total);

    /// <summary>A matching edge with its weight.</summary>
    public readonly record struct WeightedPair<TVertex>(TVertex Left, TVertex Right, Rational Weight);

    /// <summary>Result of a weighted bipartite matching.</summary>
    /// <param name="Pairs">The matching edges (left vertex, right vertex, weight).</param>
    /// <param name="TotalWeight">The sum of the weights of the matching edges.</param>
    public sealed partial record WeightedMatchingResult<TVertex>(List<WeightedPair<TVertex>> Pairs, Rational TotalWeight)
    {
        /// <summary>Number of matching edges.</summary>
        public int Size => Pairs.Count;
    }

    /// <summary>
    /// Solves the (rectangular) assignment problem exactly with the Hungarian method: every row receives a different
    /// column so that the total cost $\sum_i c_{i,\sigma(i)}$ is minimal (or maximal with <paramref name="maximize"/>).
    /// </summary>
    /// <param name="costs">An $n \times m$ cost matrix. With $n \le m$ every row is assigned; with $n &gt; m$ every column
    /// is used and $n - m$ rows stay unassigned ($-1$).</param>
    /// <param name="maximize">Maximise the total instead (costs are negated internally).</param>
    /// <remarks>
    /// The method keeps dual potentials $u_i$ (rows) and $v_j$ (columns) with $u_i + v_j \le c_{ij}$ for all cells
    /// (reduced costs $c_{ij} - u_i - v_j \ge 0$). Rows are added one at a time; a shortest augmenting path over the
    /// cells of reduced cost $0$ is grown, and when it is stuck all potentials of the visited rows rise and those of the
    /// visited columns fall by the least reduced cost $\delta$ leaving the visited set. When a free column is reached the
    /// assignment is flipped along the path. At the end every assigned cell is tight ($c_{ij} = u_i + v_j$), so by
    /// linear-programming duality the total cost equals $\sum u_i + \sum v_j$, a lower bound for every assignment:
    /// the assignment is optimal. Complexity $O(n^2 m)$ exact <see cref="Rational"/> operations.
    /// One step section per row with the potential updates and the augmenting path.
    /// </remarks>
    public static AssignmentResult Assignment(Rational[,] costs, bool maximize = false)
    {
        ArgumentNullException.ThrowIfNull(costs);
        int n = costs.GetLength(0), m = costs.GetLength(1);
        var c = new Rational?[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                c[i, j] = maximize ? -costs[i, j] : costs[i, j];
            }
        }

        var assignment = SolveAssignment(c)
            ?? throw new InvalidOperationException("No complete assignment exists"); // unreachable without forbidden cells
        Rational total = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            if (assignment[i] >= 0)
            {
                total += costs[i, assignment[i]];
            }
        }

        Steps.AddValue(maximize ? "Maximum total" : "Minimum total", @"\sum_i c_{i,\sigma(i)}", total);
        return new AssignmentResult(ImmutableCollectionsMarshal.AsImmutableArray(assignment), total);
    }

    /// <summary>
    /// Minimum-weight matching of a bipartite graph that covers every vertex of the smaller side (a minimum-weight perfect
    /// matching when both sides have the same size), or <c>null</c> if no such matching exists.
    /// </summary>
    /// <param name="graph">The graph; directed graphs are treated as undirected. Edge weights are the costs.</param>
    /// <param name="leftSide">One side of the bipartition; every edge must join the two sides.</param>
    /// <remarks>Missing edges are forbidden cells of the assignment problem; see <see cref="Assignment(Rational[,], bool)"/>.</remarks>
    public static WeightedMatchingResult<TVertex>? MinimumWeightPerfectMatching<TVertex>(Graph<TVertex> graph, IEnumerable<TVertex> leftSide)
        where TVertex : IEquatable<TVertex>
    {
        var (left, right, weights) = BipartiteWeights(graph, leftSide);
        bool transpose = left.Count > right.Count;
        var rows = transpose ? right : left;
        var cols = transpose ? left : right;
        var c = new Rational?[rows.Count, cols.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            for (int j = 0; j < cols.Count; j++)
            {
                c[i, j] = transpose ? Weight(weights, cols[j], rows[i]) : Weight(weights, rows[i], cols[j]);
            }
        }

        var assignment = SolveAssignment(c);
        if (assignment is null)
        {
            Steps.Add("No matching covers the smaller side (Hall's condition fails)", rule: "Hungarian method");
            return null;
        }
        var pairs = new List<WeightedPair<TVertex>>();
        for (int i = 0; i < rows.Count; i++)
        {
            var (l, r) = transpose ? (cols[assignment[i]], rows[i]) : (rows[i], cols[assignment[i]]);
            pairs.Add(new WeightedPair<TVertex>(l, r, weights[(l, r)]));
        }
        return Finish(pairs);
    }

    /// <summary>
    /// Maximum-weight matching of a bipartite graph (not necessarily of maximum size): a set of disjoint edges whose total
    /// weight is as large as possible.
    /// </summary>
    /// <param name="graph">The graph; directed graphs are treated as undirected.</param>
    /// <param name="leftSide">One side of the bipartition; every edge must join the two sides.</param>
    /// <remarks>
    /// Reduced to a square assignment problem with profit $w_{ij}$ for an edge of positive weight and $0$ otherwise
    /// (a row or column matched with profit $0$ means "unmatched"): every matching gives an assignment with the same
    /// profit and vice versa after dropping the zero cells, so both optima agree. Edges of weight $\le 0$ never improve a
    /// matching and are not used.
    /// </remarks>
    public static WeightedMatchingResult<TVertex> MaximumWeightBipartiteMatching<TVertex>(Graph<TVertex> graph, IEnumerable<TVertex> leftSide)
        where TVertex : IEquatable<TVertex>
    {
        var (left, right, weights) = BipartiteWeights(graph, leftSide);
        int size = Math.Max(left.Count, right.Count);
        var c = new Rational?[size, size];
        for (int i = 0; i < size; i++)
        {
            for (int j = 0; j < size; j++)
            {
                Rational profit = Rational.Zero;
                if (i < left.Count && j < right.Count && Weight(weights, left[i], right[j]) is { } w && w > Rational.Zero)
                {
                    profit = w;
                }

                c[i, j] = -profit;
            }
        }

        var assignment = SolveAssignment(c)!;
        var pairs = new List<WeightedPair<TVertex>>();
        for (int i = 0; i < left.Count; i++)
        {
            int j = assignment[i];
            if (j < right.Count && Weight(weights, left[i], right[j]) is { } w && w > Rational.Zero)
            {
                pairs.Add(new WeightedPair<TVertex>(left[i], right[j], w));
            }
        }
        return Finish(pairs);
    }

    private static WeightedMatchingResult<TVertex> Finish<TVertex>(List<WeightedPair<TVertex>> pairs)
    {
        Rational total = Rational.Zero;
        foreach (var p in pairs)
        {
            total += p.Weight;
        }

        Steps.AddValue($"Optimal matching with {pairs.Count} edges, total weight", "w(M)", total);
        return new WeightedMatchingResult<TVertex>(pairs, total);
    }

    private static Rational? Weight<TVertex>(Dictionary<(TVertex, TVertex), Rational> weights, TVertex l, TVertex r)
        where TVertex : IEquatable<TVertex> =>
        weights.TryGetValue((l, r), out var w) ? w : null;

    private static (List<TVertex> Left, List<TVertex> Right, Dictionary<(TVertex, TVertex), Rational> Weights) BipartiteWeights<TVertex>(
        Graph<TVertex> graph, IEnumerable<TVertex> leftSide) where TVertex : IEquatable<TVertex>
    {
        var leftSet = new HashSet<TVertex>(leftSide);
        var left = graph.Vertices.Where(leftSet.Contains).ToList();
        var right = graph.Vertices.Where(v => !leftSet.Contains(v)).ToList();
        var weights = new Dictionary<(TVertex, TVertex), Rational>();
        foreach (var e in graph.Edges)
        {
            bool sl = leftSet.Contains(e.Source), tl = leftSet.Contains(e.Target);
            if (sl == tl)
            {
                throw new ArgumentException($"Edge {e.Source} - {e.Target} does not join the two sides", nameof(leftSide));
            }

            var key = sl ? (e.Source, e.Target) : (e.Target, e.Source);
            if (!weights.TryGetValue(key, out var old) || e.Weight < old)
            {
                weights[key] = e.Weight;
            }
        }
        return (left, right, weights);
    }

    /// <summary>
    /// Hungarian method with potentials on an $n \times m$ matrix with forbidden cells (<c>null</c>). Returns the column of
    /// every row ($-1$ if unassigned, only when $n &gt; m$) or <c>null</c> if the rows (columns, for $n &gt; m$) cannot all be
    /// assigned to allowed cells.
    /// </summary>
    private static int[]? SolveAssignment(Rational?[,] cost)
    {
        int rows = cost.GetLength(0), cols = cost.GetLength(1);
        bool transpose = rows > cols;
        int n = transpose ? cols : rows, m = transpose ? rows : cols;
        Rational? C(int i, int j) => transpose ? cost[j, i] : cost[i, j];   // 0-based, n <= m

        // 1-based arrays; column 0 is the virtual start column.
        var u = new Rational[n + 1];
        var v = new Rational[m + 1];
        Array.Fill(u, Rational.Zero);
        Array.Fill(v, Rational.Zero);
        var p = new int[m + 1];       // p[j]: row assigned to column j (0 = free)
        var way = new int[m + 1];     // previous column on the alternating path

        for (int i = 1; i <= n; i++)
        {
            using var section = Steps.Section($"Assign row {i}");
            p[0] = i;
            int j0 = 0;
            var minv = new Rational?[m + 1];   // null = infinity
            var used = new bool[m + 1];
            do
            {
                used[j0] = true;
                int i0 = p[j0], j1 = -1;
                Rational? delta = null;
                for (int j = 1; j <= m; j++)
                {
                    if (used[j])
                    {
                        continue;
                    }

                    if (C(i0 - 1, j - 1) is { } cij)
                    {
                        var cur = cij - u[i0] - v[j];
                        if (minv[j] is not { } mj || cur < mj) { minv[j] = cur; way[j] = j0; }
                    }
                    if (minv[j] is { } candidate && (delta is not { } d || candidate < d)) { delta = candidate; j1 = j; }
                }
                if (delta is not { } dd)
                {
                    return null;   // every reachable column is forbidden: no complete assignment
                }

                for (int j = 0; j <= m; j++)
                {
                    if (used[j]) { u[p[j]] += dd; v[j] -= dd; }
                    else if (minv[j] is { } mj)
                    {
                        minv[j] = mj - dd;
                    }
                }
                if (Steps.IsRecording && !dd.IsZero)
                {
                    Steps.AddFormula("Shift the potentials of the visited rows and columns",
                        $@"\delta = {LatexFormatter.Format(dd)}", rule: "Hungarian method");
                }

                j0 = j1;
            } while (p[j0] != 0);

            // flip the alternating path ending in the free column j0
            var path = new List<string>();
            do
            {
                int j1 = way[j0];
                p[j0] = p[j1];
                if (Steps.IsRecording)
                {
                    path.Add($"({p[j0]}, {j0})");
                }

                j0 = j1;
            } while (j0 != 0);
            if (Steps.IsRecording)
            {
                Steps.Add($"Augment along the tight cells {string.Join(", ", path)}", rule: "augmenting path");
            }
        }

        var result = new int[rows];
        Array.Fill(result, -1);
        for (int j = 1; j <= m; j++)
        {
            if (p[j] == 0)
            {
                continue;
            }

            if (transpose)
            {
                result[j - 1] = p[j] - 1;
            }
            else
            {
                result[p[j] - 1] = j - 1;
            }
        }
        if (Steps.IsRecording)
        {
            Steps.AddValue("Dual bound of the minimised costs (sum of the potentials)", @"\sum u_i + \sum v_j", SumFrom1(u) + SumFrom1(v));
        }

        return result;
    }

    private static Rational SumFrom1(Rational[] values)
    {
        Rational s = Rational.Zero;
        for (int k = 1; k < values.Length; k++)
        {
            s += values[k];
        }

        return s;
    }
}
