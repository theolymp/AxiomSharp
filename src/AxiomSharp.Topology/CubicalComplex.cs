using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Topology;

/// <summary>
/// A cubical complex in $\mathbb{R}^d$: a finite set of elementary cubes $I_1 \times \dots \times I_d$, each $I_i$ a point $[a, a]$ or a unit interval
/// $[a, a + 1]$ with integer $a$, closed under taking faces. Pixel and voxel images are cubical complexes without a triangulation.
/// </summary>
/// <remarks>
/// <para>The boundary of a cube whose intervals sit in the coordinates $i_1 \lt \dots \lt i_k$ is
/// $\partial Q = \sum_{j=1}^{k} (-1)^{j-1}\left(Q_j^{+} - Q_j^{-}\right)$, where $Q_j^{\pm}$ replaces $[a, a+1]$ in coordinate $i_j$ by the end $a + 1$ or $a$.
/// Each face of codimension 2 appears twice with opposite signs, so $\partial\partial = 0$, and the homology is computed as for simplicial complexes:
/// Smith normal forms of the boundary matrices give the free ranks and the torsion. It agrees with the homology of the union of the cubes as a subset
/// of $\mathbb{R}^d$.</para>
/// </remarks>
public sealed class CubicalComplex
{
    // a cube is coded per coordinate: 2a for the point [a, a], 2a + 1 for the interval [a, a + 1]
    private readonly ImmutableDictionary<int, ImmutableArray<int[]>> _byDim;

    private CubicalComplex(int ambient, IEnumerable<int[]> cubes)
    {
        Ambient = ambient;
        var all = new HashSet<int[]>(Comparer.Instance);
        var stack = new Stack<int[]>(cubes);
        while (stack.Count > 0)
        {
            var q = stack.Pop();
            if (!all.Add(q))
            {
                continue;
            }

            foreach (var (face, _) in Faces(q))
            {
                stack.Push(face);
            }
        }
        _byDim = all.GroupBy(Dim).ToImmutableDictionary(g => g.Key, g => g.Order(Comparer.Instance).ToImmutableArray());
    }

    /// <summary>The dimension $d$ of the surrounding space.</summary>
    public int Ambient { get; }

    /// <summary>The complex of the elementary cubes given by their intervals $(a_i, b_i)$ with $b_i - a_i \in \{0, 1\}$, and all their faces.</summary>
    /// <exception cref="ArgumentException">The cubes lie in spaces of different dimensions, or an interval is longer than 1.</exception>
    public static CubicalComplex FromCubes(params (int Low, int High)[][] cubes)
    {
        ArgumentNullException.ThrowIfNull(cubes);
        if (cubes.Length == 0)
        {
            return new CubicalComplex(0, []);
        }

        int d = cubes[0].Length;
        return new CubicalComplex(d, cubes.Select(c =>
        {
            if (c.Length != d)
            {
                throw new ArgumentException("All cubes must lie in the same space.", nameof(cubes));
            }

            return c.Select(iv => (iv.High - iv.Low) switch { 0 => 2 * iv.Low, 1 => 2 * iv.Low + 1, _ => throw new ArgumentException("An interval of an elementary cube has length 0 or 1.", nameof(cubes)) }).ToArray();
        }));
    }

    /// <summary>The union of the unit squares $[i, i+1] \times [j, j+1]$ of all pixels with <c>image[i, j]</c> set.</summary>
    public static CubicalComplex FromImage(bool[,] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var cubes = new List<int[]>();
        for (int i = 0; i < image.GetLength(0); i++)
        {
            for (int j = 0; j < image.GetLength(1); j++)
            {
                if (image[i, j])
                {
                    cubes.Add([2 * i + 1, 2 * j + 1]);
                }
            }
        }

        return new CubicalComplex(2, cubes);
    }

    /// <summary>The union of the unit cubes of all voxels with <c>image[i, j, k]</c> set.</summary>
    public static CubicalComplex FromImage(bool[,,] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var cubes = new List<int[]>();
        for (int i = 0; i < image.GetLength(0); i++)
        {
            for (int j = 0; j < image.GetLength(1); j++)
            {
                for (int k = 0; k < image.GetLength(2); k++)
                {
                    if (image[i, j, k])
                    {
                        cubes.Add([2 * i + 1, 2 * j + 1, 2 * k + 1]);
                    }
                }
            }
        }

        return new CubicalComplex(3, cubes);
    }

    /// <summary>The largest dimension of a cube, or $-1$ for the empty complex.</summary>
    public int Dimension => _byDim.Count == 0 ? -1 : _byDim.Keys.Max();

    /// <summary>The cubes of dimension $k$ as intervals $(a_i, b_i)$ per coordinate.</summary>
    public IReadOnlyList<(int Low, int High)[]> Cubes(int k) =>
        _byDim.TryGetValue(k, out var s) ? [.. s.Select(q => q.Select(c => (c >> 1, (c >> 1) + (c & 1))).ToArray())] : [];

    /// <summary>The numbers of cubes per dimension.</summary>
    public int[] FVector() => [.. Enumerable.Range(0, Dimension + 1).Select(k => _byDim.TryGetValue(k, out var s) ? s.Length : 0)];

    /// <summary>$\chi = \sum_k (-1)^k f_k$.</summary>
    public int EulerCharacteristic() => FVector().Select((f, k) => k % 2 == 0 ? f : -f).Sum();

    /// <summary>The matrix of $\partial_k$: rows are the $(k-1)$-cubes, columns the $k$-cubes, both in the order of <see cref="Cubes"/>.</summary>
    public int[,] BoundaryMatrix(int k)
    {
        if (k < 1 || k > Dimension)
        {
            return new int[0, 0];
        }

        var rows = _byDim.TryGetValue(k - 1, out var r) ? r : [];
        var cols = _byDim[k];
        var index = new Dictionary<int[], int>(Comparer.Instance);
        for (int i = 0; i < rows.Length; i++)
        {
            index[rows[i]] = i;
        }

        var m = new int[rows.Length, cols.Length];
        for (int j = 0; j < cols.Length; j++)
        {
            foreach (var (face, sign) in Faces(cols[j]))
            {
                m[index[face], j] += sign;
            }
        }

        return m;
    }

    /// <summary>Integral homology $H_k \cong \mathbb{Z}^{\beta_k} \oplus$ torsion for $k = 0, \ldots, \dim$, by Smith normal forms of the boundary matrices.</summary>
    public IReadOnlyList<HomologyGroup> IntegerHomology()
    {
        var f = FVector();
        var factors = new List<BigInteger>[f.Length + 1];
        for (int k = 1; k <= f.Length; k++)
        {
            factors[k] = k <= Dimension ? SimplicialComplex.InvariantFactors(BoundaryMatrix(k)) : [];
        }

        var result = new List<HomologyGroup>();
        for (int k = 0; k < f.Length; k++)
        {
            int rankK = k == 0 ? 0 : factors[k].Count, rankNext = factors[k + 1].Count;
            var group = new HomologyGroup(f[k] - rankK - rankNext, [.. factors[k + 1].Where(d => d > BigInteger.One)]);
            Steps.Add($"H_{k} = {group}: {f[k]} cubes of dimension {k}, rank d_{k} = {rankK}, rank d_{k + 1} = {rankNext}", rule: "Smith normal form");
            result.Add(group);
        }
        return result;
    }

    /// <summary>The Betti numbers $\beta_0, \ldots, \beta_{\dim}$.</summary>
    public int[] BettiNumbers() => [.. IntegerHomology().Select(h => h.Rank)];

    /// <inheritdoc/>
    public override string ToString() => $"CubicalComplex(d = {Ambient}, f = ({string.Join(", ", FVector())}))";

    private static int Dim(int[] q) => q.Count(c => (c & 1) == 1);

    private static IEnumerable<(int[] Face, int Sign)> Faces(int[] q)
    {
        int j = 0;
        for (int i = 0; i < q.Length; i++)
        {
            if ((q[i] & 1) == 0)
            {
                continue;
            }

            int sign = j++ % 2 == 0 ? 1 : -1;
            var upper = (int[])q.Clone();
            upper[i]++;
            var lower = (int[])q.Clone();
            lower[i]--;
            yield return (upper, sign);
            yield return (lower, -sign);
        }
    }

    private sealed class Comparer : IEqualityComparer<int[]>, IComparer<int[]>
    {
        public static readonly Comparer Instance = new();
        public bool Equals(int[]? a, int[]? b) => a.AsSpan().SequenceEqual(b);
        public int GetHashCode(int[] a)
        {
            var h = new HashCode();
            foreach (var c in a)
            {
                h.Add(c);
            }

            return h.ToHashCode();
        }
        public int Compare(int[]? a, int[]? b) => a.AsSpan().SequenceCompareTo(b);
    }
}
