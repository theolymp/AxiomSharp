namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Gaussian elimination over an arbitrary field $F$ (given as an <see cref="IField{T}"/>): reduced row echelon form, rank,
/// null space and inverse of matrices whose entries are field elements. All operations use only the field operations, so
/// they are exact for $\mathbb{Q}$ (<see cref="RationalField"/>) and for finite fields.
/// </summary>
/// <remarks>
/// Elimination uses the row operations $R_i \leftrightarrow R_k$, $R_k \leftarrow a_{kk}^{-1} R_k$ and
/// $R_i \leftarrow R_i - a_{ik} R_k$, which do not change the row space. The number of pivots of the reduced form is the
/// rank; the free columns parametrise the null space. Every pivot is reported through <see cref="Steps"/>.
/// </remarks>
public static partial class FieldLinearAlgebra
{
    /// <summary>The result of <see cref="RowReduce{F}"/>: the reduced row echelon form and the pivot columns.</summary>
    /// <param name="Matrix">The reduced row echelon form (rows of field elements).</param>
    /// <param name="PivotColumns">The column of the leading 1 of each non-zero row, in increasing order.</param>
    public sealed partial record Reduction<F>(F[][] Matrix, IReadOnlyList<int> PivotColumns)
    {
        /// <summary>The rank: the number of pivots.</summary>
        public int Rank => PivotColumns.Count;
    }

    /// <summary>
    /// The reduced row echelon form of the $m \times n$ matrix <paramref name="rows"/> over <paramref name="field"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The rows have different lengths.</exception>
    public static Reduction<F> RowReduce<F>(IField<F> field, IReadOnlyList<IReadOnlyList<F>> rows) where F : IEquatable<F>
    {
        int m = rows.Count, n = m == 0 ? 0 : rows[0].Count;
        var a = new F[m][];
        for (int i = 0; i < m; i++)
        {
            if (rows[i].Count != n)
            {
                throw new ArgumentException("All rows must have the same length.", nameof(rows));
            }

            a[i] = [.. rows[i]];
        }
        var pivots = new List<int>();
        int r = 0;
        for (int c = 0; c < n && r < m; c++)
        {
            int p = -1;
            for (int i = r; i < m; i++)
            {
                if (!a[i][c].Equals(field.Zero)) { p = i; break; }
            }

            if (p < 0)
            {
                continue;
            }

            (a[r], a[p]) = (a[p], a[r]);
            var inv = field.MultiplicativeInverse(a[r][c])!;
            for (int j = 0; j < n; j++)
            {
                a[r][j] = field.Multiply(inv, a[r][j]);
            }

            for (int i = 0; i < m; i++)
            {
                if (i == r || a[i][c].Equals(field.Zero))
                {
                    continue;
                }

                var factor = a[i][c];
                for (int j = 0; j < n; j++)
                {
                    a[i][j] = field.Add(a[i][j], field.AdditiveInverse(field.Multiply(factor, a[r][j])));
                }
            }
            if (Steps.IsRecording)
            {
                Steps.Add($"Pivot in row {r + 1}, column {c + 1}: scale the row to a leading 1 and clear the column", rule: "Gaussian elimination");
            }

            pivots.Add(c);
            r++;
        }
        if (Steps.IsRecording)
        {
            Steps.Add($"Reduced row echelon form has {pivots.Count} pivot(s): rank {pivots.Count}", rule: "rank");
        }

        return new Reduction<F>(a, pivots);
    }

    /// <summary>The rank of the matrix (the dimension of its row space and of its column space).</summary>
    public static int Rank<F>(IField<F> field, IReadOnlyList<IReadOnlyList<F>> rows) where F : IEquatable<F>
        => RowReduce(field, rows).Rank;

    /// <summary>
    /// A basis of the null space $\{x \in F^n : Ax = 0\}$ of the $m \times n$ matrix $A$ = <paramref name="rows"/>: one vector per
    /// free column $j$, with $x_j = 1$, the other free entries $0$ and $x_{p_k} = -a_{kj}$ for the pivot columns $p_k$ of the
    /// reduced form. Its length is $n - \operatorname{rank} A$.
    /// </summary>
    /// <param name="field">The field of the entries.</param>
    /// <param name="rows">The rows of $A$.</param>
    /// <param name="columns">The number of columns $n$ (needed when $A$ has no rows).</param>
    public static IReadOnlyList<F[]> NullSpace<F>(IField<F> field, IReadOnlyList<IReadOnlyList<F>> rows, int columns) where F : IEquatable<F>
    {
        var red = RowReduce(field, rows);
        var pivotSet = red.PivotColumns.ToHashSet();
        var basis = new List<F[]>();
        for (int j = 0; j < columns; j++)
        {
            if (pivotSet.Contains(j))
            {
                continue;
            }

            var x = Enumerable.Repeat(field.Zero, columns).ToArray();
            x[j] = field.One!;
            for (int k = 0; k < red.PivotColumns.Count; k++)
            {
                x[red.PivotColumns[k]] = field.AdditiveInverse(red.Matrix[k][j]);
            }

            basis.Add(x);
        }
        return basis;
    }

    /// <summary>
    /// The inverse of the square matrix $A$ by reducing $(A \mid I)$ to $(I \mid A^{-1})$.
    /// </summary>
    /// <exception cref="ArgumentException">$A$ is not square or is singular (rank below $n$).</exception>
    public static F[][] Inverse<F>(IField<F> field, IReadOnlyList<IReadOnlyList<F>> rows) where F : IEquatable<F>
    {
        int n = rows.Count;
        var augmented = new List<IReadOnlyList<F>>();
        for (int i = 0; i < n; i++)
        {
            if (rows[i].Count != n)
            {
                throw new ArgumentException("The matrix must be square.", nameof(rows));
            }

            var row = new F[2 * n];
            for (int j = 0; j < n; j++)
            {
                row[j] = rows[i][j];
            }

            for (int j = 0; j < n; j++)
            {
                row[n + j] = i == j ? field.One! : field.Zero;
            }

            augmented.Add(row);
        }
        var red = RowReduce(field, augmented);
        if (red.Rank < n || red.PivotColumns[n - 1] != n - 1)
        {
            throw new ArgumentException("The matrix is singular.", nameof(rows));
        }

        return [.. red.Matrix.Select(row => row[n..])];
    }
}
