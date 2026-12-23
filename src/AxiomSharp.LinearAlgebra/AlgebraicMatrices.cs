namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Dense matrices over a field $\mathbb{Q}(\sqrt d, i)$ (entries <see cref="AlgebraicNumber"/>): products, null spaces, rank,
/// inverse and solving, all exact. Used for eigenvectors, Jordan chains and spectral projectors of rational matrices.
/// </summary>
internal static class AlgebraicMatrices
{
    public static AlgebraicNumber[,] Of(Rational[,] r)
    {
        int m = r.GetLength(0), n = r.GetLength(1);
        var a = new AlgebraicNumber[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = AlgebraicNumber.Of(r[i, j]);
            }
        }

        return a;
    }

    /// <summary>$A - \lambda I$.</summary>
    public static AlgebraicNumber[,] Shift(Rational[,] r, AlgebraicNumber lambda)
    {
        var a = Of(r);
        for (int i = 0; i < r.GetLength(0); i++)
        {
            a[i, i] -= lambda;
        }

        return a;
    }

    public static AlgebraicNumber[,] Identity(int n)
    {
        var a = new AlgebraicNumber[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = i == j ? AlgebraicNumber.One : AlgebraicNumber.Zero;
            }
        }

        return a;
    }

    public static AlgebraicNumber[,] Mul(AlgebraicNumber[,] a, AlgebraicNumber[,] b)
    {
        int m = a.GetLength(0), k = a.GetLength(1), n = b.GetLength(1);
        var c = new AlgebraicNumber[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var s = AlgebraicNumber.Zero;
                for (int t = 0; t < k; t++)
                {
                    if (!a[i, t].IsZero && !b[t, j].IsZero)
                    {
                        s += a[i, t] * b[t, j];
                    }
                }

                c[i, j] = s;
            }
        }

        return c;
    }

    public static AlgebraicNumber[] Mul(AlgebraicNumber[,] a, AlgebraicNumber[] v)
    {
        int m = a.GetLength(0), n = a.GetLength(1);
        var r = new AlgebraicNumber[m];
        for (int i = 0; i < m; i++)
        {
            var s = AlgebraicNumber.Zero;
            for (int j = 0; j < n; j++)
            {
                if (!a[i, j].IsZero && !v[j].IsZero)
                {
                    s += a[i, j] * v[j];
                }
            }

            r[i] = s;
        }
        return r;
    }

    private static AlgebraicNumber[,] Copy(AlgebraicNumber[,] a) => (AlgebraicNumber[,])a.Clone();

    /// <summary>
    /// Basis of the null space $\{x : Mx = 0\}$ from the reduced row echelon form: one vector per free column $f$ with
    /// $x_f = 1$, the other free variables $0$ and $x_{p_i} = -r_{i f}$ for the pivot variables.
    /// </summary>
    public static List<AlgebraicNumber[]> NullSpace(AlgebraicNumber[,] m, string name = "matrix", bool quiet = false)
    {
        int cols = m.GetLength(1);
        var red = Copy(m);
        var (_, pivots, _, _) = LinearSystems.Eliminate(red, cols, Fields.Algebraic, true, true, -1, name, quiet);
        var basis = new List<AlgebraicNumber[]>();
        foreach (var fc in Enumerable.Range(0, cols).Where(c => !pivots.Contains(c)))
        {
            var v = new AlgebraicNumber[cols];
            Array.Fill(v, AlgebraicNumber.Zero);
            v[fc] = AlgebraicNumber.One;
            for (int i = 0; i < pivots.Count; i++)
            {
                v[pivots[i]] = -red[i, fc];
            }

            basis.Add(v);
        }
        return basis;
    }

    public static int Rank(AlgebraicNumber[,] m) => LinearSystems.Eliminate(Copy(m), m.GetLength(1), Fields.Algebraic, false, false, -1, "", true).Rank;

    /// <summary>Rank of a list of vectors (as the rows of a matrix).</summary>
    public static int Rank(IReadOnlyList<AlgebraicNumber[]> vectors)
    {
        if (vectors.Count == 0)
        {
            return 0;
        }

        int n = vectors[0].Length;
        var m = new AlgebraicNumber[vectors.Count, n];
        for (int i = 0; i < vectors.Count; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = vectors[i][j];
            }
        }

        return Rank(m);
    }

    /// <summary>Indices of a maximal linearly independent subset of the columns (the pivot columns).</summary>
    public static List<int> PivotColumns(AlgebraicNumber[,] m)
        => LinearSystems.Eliminate(Copy(m), m.GetLength(1), Fields.Algebraic, false, false, -1, "", true).Pivots;

    /// <summary>Inverse by Gauss-Jordan elimination of $(A \mid I)$, or <c>null</c> if singular.</summary>
    public static AlgebraicNumber[,]? Inverse(AlgebraicNumber[,] a, bool quiet = true)
    {
        int n = a.GetLength(0);
        var aug = new AlgebraicNumber[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                aug[i, j] = a[i, j];
                aug[i, n + j] = i == j ? AlgebraicNumber.One : AlgebraicNumber.Zero;
            }
        }

        var (rank, _, _, _) = LinearSystems.Eliminate(aug, n, Fields.Algebraic, true, true, n, "(A | I)", quiet);
        if (rank < n)
        {
            return null;
        }

        var inv = new AlgebraicNumber[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                inv[i, j] = aug[i, n + j];
            }
        }

        return inv;
    }

    /// <summary>The unique solution of $Ax = b$, or <c>null</c> if $A$ is singular.</summary>
    public static AlgebraicNumber[]? Solve(AlgebraicNumber[,] a, AlgebraicNumber[] b)
    {
        int n = b.Length;
        var aug = new AlgebraicNumber[n, n + 1];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                aug[i, j] = a[i, j];
            }

            aug[i, n] = b[i];
        }
        var (rank, _, _, _) = LinearSystems.Eliminate(aug, n, Fields.Algebraic, true, true, n, "", true);
        if (rank < n)
        {
            return null;
        }

        return [.. Enumerable.Range(0, n).Select(i => aug[i, n])];
    }

    public static AlgebraicNumber Dot(AlgebraicNumber[] u, AlgebraicNumber[] v)
    {
        var s = AlgebraicNumber.Zero;
        for (int i = 0; i < u.Length; i++)
        {
            if (!u[i].IsZero && !v[i].IsZero)
            {
                s += u[i] * v[i];
            }
        }

        return s;
    }

    public static Expression ToExpression(AlgebraicNumber z) => z.ToExpression();

    public static Vector ToVector(AlgebraicNumber[] v) => new([.. v.Select(ToExpression)]);

    public static Matrix ToMatrix(AlgebraicNumber[,] m)
    {
        var e = new Expression[m.GetLength(0), m.GetLength(1)];
        for (int i = 0; i < e.GetLength(0); i++)
        {
            for (int j = 0; j < e.GetLength(1); j++)
            {
                e[i, j] = ToExpression(m[i, j]);
            }
        }

        return new Matrix(e);
    }

    public static string VectorLatex(AlgebraicNumber[] v)
        => Exact.MatrixLatex(v.Length, 1, (i, _) => v[i].ToLatex(), -1);

    public static string MatrixLatex(AlgebraicNumber[,] m)
        => Exact.MatrixLatex(m.GetLength(0), m.GetLength(1), (i, j) => m[i, j].ToLatex(), -1);
}
