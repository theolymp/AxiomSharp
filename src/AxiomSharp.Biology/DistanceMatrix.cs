using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Biology;

/// <summary>Symmetric, non-negative distances between taxa, exact.</summary>
public sealed class DistanceMatrix
{
    private const int MaxTaxa = 200;
    private readonly Rational[,] _d;

    /// <summary>The matrix of a distance function, asked once for every pair.</summary>
    public DistanceMatrix(IEnumerable<Taxon> taxa, Func<Taxon, Taxon, Rational> distance)
    {
        ArgumentNullException.ThrowIfNull(taxa);
        ArgumentNullException.ThrowIfNull(distance);
        Taxa = [.. taxa];
        if (Taxa.Length is < 2 or > MaxTaxa)
        {
            throw new ArgumentException($"A distance matrix has 2 to {MaxTaxa} taxa.", nameof(taxa));
        }

        if (Taxa.Any(t => t is null) || Taxa.Distinct().Count() != Taxa.Length)
        {
            throw new ArgumentException("The taxa are distinct objects, none of them null.", nameof(taxa));
        }

        _d = new Rational[Taxa.Length, Taxa.Length];
        for (var i = 0; i < Taxa.Length; i++)
        {
            for (var j = i + 1; j < Taxa.Length; j++)
            {
                var d = distance(Taxa[i], Taxa[j]);
                _d[i, j] = _d[j, i] = d < Rational.Zero
                    ? throw new ArgumentException($"The distance of {Taxa[i]} and {Taxa[j]} is negative.", nameof(distance))
                    : d;
            }
        }
    }

    /// <summary>The matrix from one entry for every pair of the taxa that occur.</summary>
    public DistanceMatrix(params ReadOnlySpan<(Taxon First, Taxon Second, Rational Distance)> pairs)
        : this(Order(pairs, out var table), (a, b) => table.TryGetValue((a, b), out var d) || table.TryGetValue((b, a), out d)
            ? d
            : throw new ArgumentException($"The distance of {a} and {b} is missing.", nameof(pairs)))
    {
    }

    /// <summary>The taxa.</summary>
    public ImmutableArray<Taxon> Taxa { get; }

    /// <summary>The distance of two taxa.</summary>
    public Rational this[Taxon a, Taxon b] => _d[Index(a), Index(b)];

    /// <summary>Whether a tree with non-negative branch lengths gives exactly these distances: the four-point condition.</summary>
    public bool IsAdditive => NonAdditive().IsEmpty;

    /// <summary>Whether a rooted tree with all leaves equally far from the root gives these distances.</summary>
    public bool IsUltrametric => NonUltrametric().IsEmpty;

    /// <summary>
    /// Four taxa, not necessarily different, for which $d_{ij} + d_{kl} \le \max(d_{ik} + d_{jl}, d_{il} + d_{jk})$ fails; empty
    /// for an additive matrix.
    /// </summary>
    public ImmutableArray<Taxon> NonAdditive()
    {
        var n = Taxa.Length;
        if (n > 16 && NeighbourJoining() is { ReproducesDistances: true, HasNegativeLengths: false })
        {
            // a tree with these distances is a proof, and much cheaper than all quadruples
            return [];
        }

        for (var i = 0; i < n; i++)
        {
            for (var j = i; j < n; j++)
            {
                for (var k = 0; k < n; k++)
                {
                    for (var l = k; l < n; l++)
                    {
                        var left = _d[i, j] + _d[k, l];
                        if (left > _d[i, k] + _d[j, l] && left > _d[i, l] + _d[j, k])
                        {
                            return [Taxa[i], Taxa[j], Taxa[k], Taxa[l]];
                        }
                    }
                }
            }
        }

        return [];
    }

    /// <summary>Three taxa with $d_{ij} > \max(d_{ik}, d_{jk})$; empty for an ultrametric matrix.</summary>
    public ImmutableArray<Taxon> NonUltrametric()
    {
        var n = Taxa.Length;
        for (var i = 0; i < n; i++)
        {
            for (var j = i + 1; j < n; j++)
            {
                for (var k = 0; k < n; k++)
                {
                    if (k != i && k != j && _d[i, j] > _d[i, k] && _d[i, j] > _d[j, k])
                    {
                        return [Taxa[i], Taxa[j], Taxa[k]];
                    }
                }
            }
        }

        return [];
    }

    /// <summary>
    /// UPGMA: the two closest clusters are joined at half their distance, and the distance of the new cluster is the average over
    /// its taxa. The tree is rooted with all leaves equally deep; it reproduces the matrix exactly if that is ultrametric.
    /// </summary>
    public TreeReconstruction Upgma()
    {
        var clusters = Taxa.Select(t => (Tree: DescentTree.Leaf(t), Size: 1, Height: Rational.Zero)).ToList();
        var d = Rows();
        var joins = ImmutableArray.CreateBuilder<TreeJoin>();
        var ties = false;
        while (clusters.Count > 1)
        {
            var (a, b, tie) = Closest(clusters.Count, (i, j) => d[i][j]);
            ties |= tie;
            var (x, y) = (clusters[a], clusters[b]);
            var height = d[a][b] / 2;
            var tree = DescentTree.Node(new(x.Tree, height - x.Height), new(y.Tree, height - y.Height));
            joins.Add(new(x.Tree, y.Tree, d[a][b]));
            Record(x.Tree, y.Tree, height, "UPGMA: join the closest clusters at half their distance");
            var row = Enumerable.Range(0, clusters.Count).Select(k => (x.Size * d[a][k] + y.Size * d[b][k]) / (x.Size + y.Size)).ToList();
            Replace(clusters, d, a, b, (tree, x.Size + y.Size, height), row);
        }

        return Finish(clusters[0].Tree, joins.ToImmutable(), ties);
    }

    /// <summary>
    /// Neighbour joining: the pair with the smallest $(n-2)d_{ij} - \sum_k d_{ik} - \sum_k d_{jk}$ is joined, until three
    /// branches meet. The tree has no root of its own (the last node has three branches) and reproduces an additive matrix
    /// exactly; otherwise lengths can be negative.
    /// </summary>
    public TreeReconstruction NeighbourJoining()
    {
        var nodes = Taxa.Select(DescentTree.Leaf).ToList();
        var d = Rows();
        var joins = ImmutableArray.CreateBuilder<TreeJoin>();
        var ties = false;
        while (nodes.Count > 3)
        {
            var n = nodes.Count;
            var sums = d.Select(row => row.Aggregate(Rational.Zero, (s, v) => s + v)).ToList();
            var (a, b, tie) = Closest(n, (i, j) => (n - 2) * d[i][j] - sums[i] - sums[j]);
            ties |= tie;
            var first = d[a][b] / 2 + (sums[a] - sums[b]) / (2 * (n - 2));
            var tree = DescentTree.Node(new(nodes[a], first), new(nodes[b], d[a][b] - first));
            joins.Add(new(nodes[a], nodes[b], d[a][b]));
            Record(nodes[a], nodes[b], first, "neighbour joining: join the pair with the smallest Q");
            var row = Enumerable.Range(0, n).Select(k => (d[a][k] + d[b][k] - d[a][b]) / 2).ToList();
            Replace(nodes, d, a, b, tree, row);
        }

        DescentTree root;
        if (nodes.Count == 2)
        {
            root = DescentTree.Node(new(nodes[0], d[0][1] / 2), new(nodes[1], d[0][1] / 2));
        }
        else
        {
            Rational End(int i, int j, int k) => (d[i][j] + d[i][k] - d[j][k]) / 2;
            root = DescentTree.Node(new(nodes[0], End(0, 1, 2)), new(nodes[1], End(1, 0, 2)), new(nodes[2], End(2, 0, 1)));
        }

        return Finish(root, joins.ToImmutable(), ties);
    }

    private static Taxon[] Order(ReadOnlySpan<(Taxon First, Taxon Second, Rational Distance)> pairs, out Dictionary<(Taxon, Taxon), Rational> table)
    {
        var taxa = new List<Taxon>();
        table = [];
        foreach (var (a, b, d) in pairs)
        {
            ArgumentNullException.ThrowIfNull(a, nameof(pairs));
            ArgumentNullException.ThrowIfNull(b, nameof(pairs));
            if (ReferenceEquals(a, b))
            {
                throw new ArgumentException($"{a} has distance 0 to itself: leave the pair out.", nameof(pairs));
            }

            if (table.ContainsKey((b, a)) || !table.TryAdd((a, b), d))
            {
                throw new ArgumentException($"The distance of {a} and {b} is given twice.", nameof(pairs));
            }

            taxa.AddRange(new[] { a, b }.Where(t => !taxa.Contains(t)));
        }

        return [.. taxa];
    }

    private int Index(Taxon taxon)
    {
        ArgumentNullException.ThrowIfNull(taxon);
        var i = Taxa.IndexOf(taxon);
        return i < 0 ? throw new ArgumentException($"{taxon} is not in the matrix.", nameof(taxon)) : i;
    }

    private List<List<Rational>> Rows()
        => [.. Enumerable.Range(0, Taxa.Length).Select(i => Enumerable.Range(0, Taxa.Length).Select(j => _d[i, j]).ToList())];

    // the pair with the smallest value; ties are reported and broken by the order
    private static (int, int, bool) Closest(int n, Func<int, int, Rational> value)
    {
        var (a, b, tie) = (0, 1, false);
        var best = value(0, 1);
        for (var i = 0; i < n; i++)
        {
            for (var j = i + 1; j < n; j++)
            {
                if (i == 0 && j == 1)
                {
                    continue;
                }

                var v = value(i, j);
                if (v < best)
                {
                    (a, b, tie, best) = (i, j, false, v);
                }
                else if (v == best)
                {
                    // a tie only matters if the pairs share a cluster
                    tie |= i == a || i == b || j == a || j == b;
                }
            }
        }

        return (a, b, tie);
    }

    // cluster a becomes the joined one, cluster b goes
    private static void Replace<T>(List<T> clusters, List<List<Rational>> d, int a, int b, T joined, List<Rational> row)
    {
        clusters[a] = joined;
        for (var k = 0; k < clusters.Count; k++)
        {
            d[a][k] = d[k][a] = k == a ? Rational.Zero : row[k];
        }

        clusters.RemoveAt(b);
        d.RemoveAt(b);
        d.ForEach(r => r.RemoveAt(b));
    }

    private static void Record(DescentTree a, DescentTree b, Rational length, string rule)
        => Steps.Add($"join {{{string.Join(", ", a.Taxa)}}} and {{{string.Join(", ", b.Taxa)}}}", Expression.Constant(length), rule);

    private TreeReconstruction Finish(DescentTree tree, ImmutableArray<TreeJoin> joins, bool ties)
    {
        var exact = true;
        for (var i = 0; i < Taxa.Length; i++)
        {
            for (var j = i + 1; j < Taxa.Length; j++)
            {
                exact &= tree.Distance(Taxa[i], Taxa[j]) == _d[i, j];
            }
        }

        return new(tree, joins, ties, exact);
    }
}

/// <summary>One joining of two clusters.</summary>
/// <param name="First">One cluster.</param>
/// <param name="Second">The other.</param>
/// <param name="Distance">Their distance at that moment.</param>
public sealed record TreeJoin(DescentTree First, DescentTree Second, Rational Distance);

/// <summary>A tree built from distances.</summary>
public sealed class TreeReconstruction
{
    internal TreeReconstruction(DescentTree tree, ImmutableArray<TreeJoin> joins, bool ties, bool exact)
        => (Tree, Joins, HasTies, ReproducesDistances) = (tree, joins, ties, exact);

    /// <summary>The tree.</summary>
    public DescentTree Tree { get; }

    /// <summary>The joinings in order.</summary>
    public ImmutableArray<TreeJoin> Joins { get; }

    /// <summary>Whether two overlapping pairs were equally good: another tree is then as justified.</summary>
    public bool HasTies { get; }

    /// <summary>Whether the distances along the tree are exactly the given ones.</summary>
    public bool ReproducesDistances { get; }

    /// <summary>Whether a branch has a negative length, a sign that the distances fit no tree.</summary>
    public bool HasNegativeLengths => Negative(Tree);

    private static bool Negative(DescentTree node) => node.Children.Any(c => c.Length < Rational.Zero || Negative(c.Child));
}
