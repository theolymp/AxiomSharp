using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra;

public static partial class Decompositions
{
    /// <summary>The Jordan chains of one distinct eigenvalue (longest first; each chain starts with an eigenvector).</summary>
    private sealed record SpaceData(List<List<Expression[]>> Chains, int Multiplicity);

    /// <summary>The distinct values (exact zero test) and the positions of each in <paramref name="values"/>.</summary>
    private static (List<Expression> Distinct, List<List<int>> Indices) Distinct(IReadOnlyList<Expression> values, Func<Expression, bool> isLarge)
    {
        var distinct = new List<Expression>();
        var indices = new List<List<int>>();
        for (int k = 0; k < values.Count; k++)
        {
            var v = values[k];
            int d = distinct.FindIndex(x => x.Equals(v) || (!isLarge(x) && !isLarge(v) && IsZeroDeep(x - v)));
            if (d < 0)
            {
                distinct.Add(v);
                indices.Add([k]);
            }
            else
            {
                indices[d].Add(k);
            }
        }

        return (distinct, indices);
    }

    /// <summary>
    /// Replaces the columns of multiple eigenvalues of a $2\times 2$ or $3\times 3$ matrix by Jordan chains and records the structure.
    /// Where the chains cannot be computed the columns are kept and the decomposition is not complete.
    /// </summary>
    private static EigenDecomposition Complete(Matrix<Expression> a, IReadOnlyList<Expression> values, Matrix vectors, List<IrreducibleGroup> groups)
    {
        var (distinct, indices) = Distinct(values, _ => false);
        var spaces = new List<SpaceData>();
        var conditions = new List<Expression>();
        bool failed = false;
        for (int d = 0; d < distinct.Count; d++)
        {
            var columns = indices[d].Select(k => Enumerable.Range(0, a.Rows).Select(i => vectors[i, k]).ToArray()).ToList();
            var space = indices[d].Count == 1 ? null : Chains(a, distinct[d], indices[d].Count, groups.FirstOrDefault(), conditions);
            if (space is null)
            {
                failed |= indices[d].Count > 1;
                space = new SpaceData([.. columns.Select(c => new List<Expression[]> { c })], indices[d].Count);
            }

            spaces.Add(space);
        }

        var result = Assemble(values, distinct, indices, spaces, conditions, _ => false);
        return failed ? result with { IsComplete = false, Eigenspaces = [], Conditions = [] } : result;
    }

    private static EigenDecomposition Assemble(IReadOnlyList<Expression> values, List<Expression> distinct, List<List<int>> indices,
        List<SpaceData> spaces, List<Expression> conditions, Func<Expression, bool> isLarge)
    {
        int n = values.Count;
        var vectors = new Expression[n, n];
        var eigenspaces = new List<Eigenspace>();
        bool complete = true;
        for (int d = 0; d < distinct.Count; d++)
        {
            var columns = spaces[d].Chains.SelectMany(c => c).ToList();
            for (int k = 0; k < columns.Count; k++)
            {
                for (int i = 0; i < n; i++)
                {
                    vectors[i, indices[d][k]] = columns[k][i];
                }
            }

            ImmutableArray<ImmutableArray<Vector>> chains = [.. spaces[d].Chains.Select(c => c.Select(v => new Vector(v)).ToImmutableArray())];
            var space = new Eigenspace(distinct[d], spaces[d].Multiplicity, chains.Length, [.. chains.Select(c => c[0])], chains);
            complete &= !space.IsDefective;
            eigenspaces.Add(space);
        }

        // distinct eigenvalues must stay distinct
        for (int d = 0; d < distinct.Count; d++)
        {
            for (int e = d + 1; e < distinct.Count; e++)
            {
                if (!isLarge(distinct[d]) && !isLarge(distinct[e]))
                {
                    AddCondition(conditions, Norm(distinct[d] - distinct[e]));
                }
            }
        }

        if (!complete)
        {
            Steps.Add("A defective eigenvalue: the missing columns are generalised eigenvectors (Jordan chains)");
        }

        return new EigenDecomposition(new Vector([.. values]), new Matrix(vectors))
        {
            IsComplete = complete,
            Eigenspaces = [.. eigenspaces],
            Conditions = [.. conditions],
        };
    }

    /// <summary>Records $e \ne 0$ unless it is a constant or follows from a recorded one up to sign and powers.</summary>
    private static void AddCondition(List<Expression> conditions, Expression e)
    {
        if (e is ConstantExpression)
        {
            return;
        }

        // x is +-y^k for a small k, so x != 0 and y != 0 say the same
        static bool IsPower(Expression x, Expression y)
        {
            var power = y;
            for (int k = 1; k <= 4; k++, power = Norm(power * y))
            {
                if (IsZeroDeep(x - power) || IsZeroDeep(x + power))
                {
                    return true;
                }
            }

            return false;
        }

        if (conditions.Any(c => IsPower(e, c)))
        {
            return;
        }

        conditions.RemoveAll(c => IsPower(c, e));
        conditions.Add(e);
    }

    /// <summary>
    /// The Jordan chains of an eigenvalue $\lambda$ of algebraic multiplicity <paramref name="multiplicity"/>: the kernels of
    /// $N^k$, $N = A - LI$, over $\mathbb{Q}(\text{parameters})[L]/(g)$ by division-free elimination, with $g = L - \lambda$ and, if the exact
    /// zero test cannot decide with $\lambda$ substituted (radicals), with the factor $g$ of the characteristic polynomial that $\lambda$ is a root of.
    /// Returns null if neither succeeds. The pivots of a successful run are added to <paramref name="conditions"/>.
    /// </summary>
    private static SpaceData? Chains(Matrix<Expression> a, Expression lambda, int multiplicity, IrreducibleGroup? group, List<Expression> conditions)
    {
        var pivots = new List<Expression[]>();
        var found = group is { IsLarge: true }
            ? null
            : ChainsModulo(a, [Norm(-lambda), Expression.Constant(Rational.One)], multiplicity, pivots);
        bool large = false;
        if (found is null && group is not null && group.Coefficients.Count > 2)
        {
            pivots.Clear();
            found = ChainsModulo(a, group.Coefficients, multiplicity, pivots);
            large = group.IsLarge;
        }

        if (found is null)
        {
            return null;
        }

        foreach (var p in pivots)
        {
            var value = AtRoot(p, lambda, large);
            AddCondition(conditions, value);
        }

        Steps.Add($"Jordan chains of lambda = {lambda.ToLatex()}: {string.Join(", ", found.Select(c => c.Count))}", rule: "Jordan chain");
        return new SpaceData([.. found.Select(c => c.Select(v => v.Select(p => AtRoot(p, lambda, large)).ToArray()).ToList())], multiplicity);
    }

    /// <summary>Jordan chains with entries that are polynomials in $L$ reduced modulo $g$, or null if a zero test or pivot cannot be decided.</summary>
    private static List<List<Expression[][]>>? ChainsModulo(Matrix<Expression> a, IReadOnlyList<Expression> g, int multiplicity, List<Expression[]> pivots)
    {
        int n = a.Rows;
        var zero = Expression.Constant(Rational.Zero);
        var nm = new Expression[n][][];
        for (int i = 0; i < n; i++)
        {
            nm[i] = new Expression[n][];
            for (int j = 0; j < n; j++)
            {
                nm[i][j] = PolyRem(i == j ? [a[i, j], Expression.Constant(-Rational.One)] : [a[i, j]], g);
            }
        }

        Expression[] Dot(Expression[][] row, Expression[][] column)
        {
            var sum = new Expression[2 * g.Count];
            Array.Fill(sum, zero);
            for (int k = 0; k < n; k++)
            {
                var term = PolyMul(row[k], column[k]);
                for (int i = 0; i < term.Length; i++)
                {
                    sum[i] = sum[i] + term[i];
                }
            }

            return PolyRem([.. sum.Select(Norm)], g);
        }

        Expression[][] Apply(Expression[][] v) => [.. nm.Select(row => Dot(row, v))];
        bool IsZeroVector(Expression[][] v) => v.All(p => p.All(IsZeroDeep));

        var kernels = new List<List<Expression[][]>> { new() };
        var power = nm;
        while (kernels[^1].Count < multiplicity)
        {
            if (kernels.Count > 1)
            {
                var previous = power;
                power = [.. previous.Select(row => Enumerable.Range(0, n).Select(j => Dot(row, [.. nm.Select(r => r[j])])).ToArray())];
            }

            var kernel = NullSpaceModulo(power, n, g, pivots);
            // exact verification: the basis is annihilated, the dimension grows and does not exceed the multiplicity
            if (kernel is null || kernel.Count <= kernels[^1].Count || kernel.Count > multiplicity
                || kernel.Any(v => !IsZeroVector([.. power.Select(row => Dot(row, v))])))
            {
                return null;
            }

            kernels.Add(kernel);
        }

        int longest = kernels.Count - 1;
        var tops = new List<(Expression[][] V, int Length)>();
        for (int k = longest; k >= 1; k--)
        {
            var w = new List<Expression[][]>(kernels[k - 1]);
            foreach (var (v, len) in tops)
            {
                var x = v;
                for (int t = 0; t < len - k; t++)
                {
                    x = Apply(x);
                }

                w.Add(x);
            }

            int rank = w.Count;   // a basis of ker N^(k-1) and the level-k vectors of longer chains are independent
            foreach (var b in kernels[k])
            {
                if (rank == kernels[k].Count)
                {
                    break;
                }

                var own = new List<Expression[]>();
                int? next = RankModulo([.. w, b], n, g, own);
                if (next is null)
                {
                    return null;
                }

                if (next > rank)
                {
                    rank = next.Value;
                    w.Add(b);
                    tops.Add((b, k));
                    pivots.AddRange(own);
                }
            }
        }

        var chains = new List<List<Expression[][]>>();
        foreach (var (v, len) in tops.OrderByDescending(t => t.Length))
        {
            var chain = new List<Expression[][]> { v };
            for (int t = 1; t < len; t++)
            {
                chain.Insert(0, Apply(chain[0]));
            }

            chains.Add(chain);
        }

        return chains.Sum(c => c.Count) == multiplicity ? chains : null;
    }

    /// <summary>
    /// Division-free row echelon form over $\mathbb{Q}(\text{parameters})[L]/(g)$. A constant pivot is preferred; any other pivot must be
    /// invertible (for $\deg g \gt 1$ tested by <see cref="CoprimeAtSamples"/>) and is recorded. Returns the pivot columns, or null if a
    /// column has nonzero entries but none that is invertible.
    /// </summary>
    private static List<int>? Echelon(Expression[][][] m, int columns, IReadOnlyList<Expression> g, List<Expression[]> pivots)
    {
        static bool IsNull(Expression[] p) => p.All(IsZeroDeep);
        static bool IsConstant(Expression[] p) => p[0] is ConstantExpression && p.Skip(1).All(IsZeroDeep);
        bool Invertible(Expression[] p) => g.Count == 2 || IsConstant(p) || CoprimeAtSamples(g, [p]);
        var pivotCols = new List<int>();
        int r = 0;
        for (int col = 0; col < columns && r < m.Length; col++)
        {
            var candidates = Enumerable.Range(r, m.Length - r).Where(i => !IsNull(m[i][col])).ToList();
            if (candidates.Count == 0)
            {
                continue;
            }

            int p = candidates.FindIndex(i => IsConstant(m[i][col]));
            p = p >= 0 ? candidates[p] : candidates.Cast<int?>().FirstOrDefault(i => Invertible(m[i!.Value][col])) ?? -1;
            if (p < 0)
            {
                return null;
            }

            (m[r], m[p]) = (m[p], m[r]);
            var pivot = m[r][col];
            if (!IsConstant(pivot))
            {
                pivots.Add(pivot);
            }

            for (int i = r + 1; i < m.Length; i++)
            {
                var f = m[i][col];
                if (IsNull(f))
                {
                    continue;
                }

                var row = (Expression[][])m[i].Clone();
                for (int j = col; j < columns; j++)
                {
                    var x = PolyMul(pivot, m[i][j]);
                    var y = PolyMul(f, m[r][j]);
                    row[j] = PolyRem([.. Enumerable.Range(0, Math.Max(x.Length, y.Length))
                        .Select(k => Norm((k < x.Length ? x[k] : Expression.Constant(Rational.Zero)) - (k < y.Length ? y[k] : Expression.Constant(Rational.Zero))))], g);
                }

                m[i] = row;
            }

            pivotCols.Add(col);
            r++;
        }

        return pivotCols;
    }

    /// <summary>A basis of the null space of a square matrix over $\mathbb{Q}(\text{parameters})[L]/(g)$, or null (see <see cref="Echelon"/>).</summary>
    private static List<Expression[][]>? NullSpaceModulo(Expression[][][] matrix, int n, IReadOnlyList<Expression> g, List<Expression[]> pivots)
    {
        var m = (Expression[][][])matrix.Clone();
        var pivotCols = Echelon(m, n, g, pivots);
        if (pivotCols is null)
        {
            return null;
        }

        Expression[] zero = PolyRem([Expression.Constant(Rational.Zero)], g);
        var basis = new List<Expression[][]>();
        for (int free = 0; free < n; free++)
        {
            if (pivotCols.Contains(free))
            {
                continue;
            }

            var x = new Expression[n][];
            Array.Fill(x, zero);
            x[free] = PolyRem([Expression.Constant(Rational.One)], g);
            for (int k = pivotCols.Count - 1; k >= 0; k--)
            {
                int c = pivotCols[k];
                var sum = zero;
                for (int j = c + 1; j < n; j++)
                {
                    var term = PolyMul(m[k][j], x[j]);
                    sum = PolyRem([.. Enumerable.Range(0, Math.Max(term.Length, sum.Length))
                        .Select(i => Norm((i < sum.Length ? sum[i] : Expression.Constant(Rational.Zero)) + (i < term.Length ? term[i] : Expression.Constant(Rational.Zero))))], g);
                }

                if (sum.All(IsZeroDeep))
                {
                    continue;
                }

                var pivot = m[k][c];
                if (pivot[0] is ConstantExpression pc && pivot.Skip(1).All(IsZeroDeep))
                {
                    x[c] = PolyRem([.. sum.Select(t => Norm(-t / pc))], g);
                }
                else
                {
                    for (int j = 0; j < n; j++)
                    {
                        x[j] = PolyRem(PolyMul(x[j], pivot), g);
                    }

                    x[c] = PolyRem([.. sum.Select(t => -t)], g);
                }
            }

            basis.Add(x);
        }

        return basis;
    }

    /// <summary>The rank of a list of vectors over $\mathbb{Q}(\text{parameters})[L]/(g)$, or null (see <see cref="Echelon"/>).</summary>
    private static int? RankModulo(Expression[][][] vectors, int n, IReadOnlyList<Expression> g, List<Expression[]> pivots)
        => Echelon((Expression[][][])vectors.Clone(), n, g, pivots)?.Count;
}
