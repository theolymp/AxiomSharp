namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Dense matrices over an arbitrary exact field (described by a <see cref="Field{T}"/>): products, null spaces, rank and the
/// Jordan chains of an eigenvalue. Used with $\mathbb{Q}(\sqrt d, i)$ and with number fields $\mathbb{Q}(\theta)$.
/// </summary>
internal static class FieldMatrices
{
    /// <summary>$A - \lambda I$ for a rational $A$.</summary>
    public static T[,] Shift<T>(Rational[,] r, T lambda, Func<Rational, T> embed, Field<T> f)
    {
        int n = r.GetLength(0);
        var a = new T[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = i == j ? f.Sub(embed(r[i, j]), lambda) : embed(r[i, j]);
            }
        }

        return a;
    }

    public static T[,] Identity<T>(int n, Field<T> f)
    {
        var a = new T[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = i == j ? f.One : f.Zero;
            }
        }

        return a;
    }

    public static T[,] Mul<T>(T[,] a, T[,] b, Field<T> f)
    {
        int m = a.GetLength(0), k = a.GetLength(1), n = b.GetLength(1);
        var c = new T[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var s = f.Zero;
                for (int t = 0; t < k; t++)
                {
                    if (!f.IsZero(a[i, t]) && !f.IsZero(b[t, j]))
                    {
                        s = f.Add(s, f.Mul(a[i, t], b[t, j]));
                    }
                }

                c[i, j] = s;
            }
        }

        return c;
    }

    public static T[] Mul<T>(T[,] a, T[] v, Field<T> f)
    {
        int m = a.GetLength(0), n = a.GetLength(1);
        var r = new T[m];
        for (int i = 0; i < m; i++)
        {
            var s = f.Zero;
            for (int j = 0; j < n; j++)
            {
                if (!f.IsZero(a[i, j]) && !f.IsZero(v[j]))
                {
                    s = f.Add(s, f.Mul(a[i, j], v[j]));
                }
            }

            r[i] = s;
        }
        return r;
    }

    /// <summary>Null-space basis from the reduced row echelon form (one vector per free column).</summary>
    public static List<T[]> NullSpace<T>(T[,] m, Field<T> f, string name = "matrix", bool quiet = false)
    {
        int cols = m.GetLength(1);
        var red = (T[,])m.Clone();
        var (_, pivots, _, _) = LinearSystems.Eliminate(red, cols, f, true, true, -1, name, quiet);
        var basis = new List<T[]>();
        foreach (var fc in Enumerable.Range(0, cols).Where(c => !pivots.Contains(c)))
        {
            var v = new T[cols];
            Array.Fill(v, f.Zero);
            v[fc] = f.One;
            for (int i = 0; i < pivots.Count; i++)
            {
                v[pivots[i]] = f.Sub(f.Zero, red[i, fc]);
            }

            basis.Add(v);
        }
        return basis;
    }

    /// <summary>Rank of a list of vectors (as the rows of a matrix).</summary>
    public static int Rank<T>(IReadOnlyList<T[]> vectors, Field<T> f)
    {
        if (vectors.Count == 0)
        {
            return 0;
        }

        int n = vectors[0].Length;
        var m = new T[vectors.Count, n];
        for (int i = 0; i < vectors.Count; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = vectors[i][j];
            }
        }

        return LinearSystems.Eliminate(m, n, f, false, false, -1, "", true).Rank;
    }

    /// <summary>Inverse by Gauss-Jordan elimination of $(A \mid I)$, or <c>null</c> if singular.</summary>
    public static T[,]? Inverse<T>(T[,] a, Field<T> f)
    {
        int n = a.GetLength(0);
        var aug = new T[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                aug[i, j] = a[i, j];
                aug[i, n + j] = i == j ? f.One : f.Zero;
            }
        }

        var (rank, _, _, _) = LinearSystems.Eliminate(aug, n, f, true, true, n, "", true);
        if (rank < n)
        {
            return null;
        }

        var inv = new T[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                inv[i, j] = aug[i, n + j];
            }
        }

        return inv;
    }

    /// <summary>
    /// Spectral projection $\Pi = K\,(T^{-1})_{1..m}$ onto $\ker N^m$ along $\operatorname{im} N^m$, with $T = (K \mid R)$, $K$ a basis of
    /// $\ker N^m$ and $R$ a basis of $\operatorname{im} N^m$ ($m$ at least the index of the eigenvalue).
    /// </summary>
    public static T[,] Projector<T>(T[,] nm, int m, Field<T> f)
    {
        int n = nm.GetLength(0);
        var power = Identity(n, f);
        for (int k = 0; k < m; k++)
        {
            power = Mul(power, nm, f);
        }

        var kernel = NullSpace(power, f, "", quiet: true);
        var image = LinearSystems.Eliminate((T[,])power.Clone(), n, f, false, false, -1, "", true).Pivots;
        if (kernel.Count + image.Count != n)
        {
            throw new InvalidOperationException("Kernel and image do not span the space.");
        }

        var t = new T[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < kernel.Count; k++)
            {
                t[i, k] = kernel[k][i];
            }

            for (int k = 0; k < image.Count; k++)
            {
                t[i, kernel.Count + k] = power[i, image[k]];
            }
        }
        var inv = Inverse(t, f) ?? throw new InvalidOperationException("Kernel and image are not complementary.");
        var p = new T[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var s = f.Zero;
                for (int k = 0; k < kernel.Count; k++)
                {
                    s = f.Add(s, f.Mul(t[i, k], inv[k, j]));
                }

                p[i, j] = s;
            }
        }

        return p;
    }

    /// <summary>The matrices $(A - \lambda I)^k\Pi_\lambda$ for $k = 0, 1, \dots$ up to the last non-zero one (at most $m$).</summary>
    public static List<T[,]> NilpotentParts<T>(T[,] nm, int m, Field<T> f)
    {
        var list = new List<T[,]>();
        var c = Projector(nm, m, f);
        for (int k = 0; k < m; k++)
        {
            if (k > 0)
            {
                c = Mul(nm, c, f);
            }

            bool any = false;
            foreach (var x in c)
            {
                if (!f.IsZero(x)) { any = true; break; }
            }

            if (!any)
            {
                break;
            }

            list.Add(c);
        }
        return list;
    }

    /// <summary>
    /// The Jordan chains $(N^{k-1}v, \dots, Nv, v)$ of the eigenvalue $\lambda$ ($N = A - \lambda I$), longest first, computed in the
    /// field of $\lambda$. The ranks $r_k = \operatorname{rank} N^k$ give the number of blocks of size $\ge k$ as $r_{k-1} - r_k$.
    /// </summary>
    public static List<(List<T[]> Chain, int Size)> JordanChains<T>(Rational[,] r, T lambda, int multiplicity, Func<Rational, T> embed,
        Field<T> f, Func<T[], string> vectorLatex)
    {
        int n = r.GetLength(0);
        var nm = Shift(r, lambda, embed, f);
        var kernels = new List<List<T[]>> { new() };
        var power = Identity(n, f);
        while (kernels[^1].Count < multiplicity)
        {
            power = Mul(power, nm, f);
            kernels.Add(NullSpace(power, f, "", quiet: true));
            if (kernels.Count > n + 1)
            {
                throw new InvalidOperationException("The generalised eigenspace did not reach the algebraic multiplicity.");
            }
        }
        int s = kernels.Count - 1;
        if (Steps.IsRecording)
        {
            var ranks = kernels.Select(k => n - k.Count).ToList();
            Steps.AddFormula("Ranks of the powers of N = A - lambda I",
                string.Join(@",\; ", ranks.Select((x, k) => $@"\operatorname{{rank}} N^{{{k}}} = {x}")), "rank sequence");
            Steps.AddFormula("Number of Jordan blocks of size at least k",
                string.Join(@",\; ", Enumerable.Range(1, s).Select(k => $"b_{{\\ge {k}}} = {ranks[k - 1] - ranks[k]}")), "Jordan blocks");
        }

        var tops = new List<(T[] V, int Length)>();
        for (int k = s; k >= 1; k--)
        {
            var w = new List<T[]>(kernels[k - 1]);
            foreach (var (v, len) in tops)
            {
                var x = v;
                for (int t = 0; t < len - k; t++)
                {
                    x = Mul(nm, x, f);
                }

                w.Add(x);
            }
            int rank = Rank(w, f);
            foreach (var b in kernels[k])
            {
                w.Add(b);
                int next = Rank(w, f);
                if (next > rank) { rank = next; tops.Add((b, k)); }
                else
                {
                    w.RemoveAt(w.Count - 1);
                }
            }
        }
        var chains = new List<(List<T[]>, int)>();
        foreach (var (v, len) in tops.OrderByDescending(t => t.Length))
        {
            var chain = new List<T[]> { v };
            for (int t = 1; t < len; t++)
            {
                chain.Insert(0, Mul(nm, chain[0], f));
            }

            chains.Add((chain, len));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Chain of length {len}", string.Join(@",\; ", chain.Select(vectorLatex)), "Jordan chain");
            }
        }
        return chains;
    }
}
