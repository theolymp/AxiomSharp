using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

/// <summary>Small exact dense linear algebra and polynomial helpers on <see cref="Rational"/> (internal).</summary>
internal static class ExactLinearAlgebra
{
    /// <summary>Zero-filled array (the same as <c>new Rational[n]</c>, whose entries are 0).</summary>
    public static Rational[] Zeros(int n)
    {
        var a = new Rational[n];
        Array.Fill(a, Rational.Zero);
        return a;
    }

    public static Rational[,] Zeros(int rows, int cols)
    {
        var a = new Rational[rows, cols];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                a[i, j] = Rational.Zero;
            }
        }

        return a;
    }

    /// <summary>Solves $Ax=b$ by Gauss elimination with row pivoting; <c>null</c> if $A$ is singular.</summary>
    public static Rational[]? Solve(Rational[,] a, Rational[] b)
    {
        int n = b.Length;
        var m = new Rational[n, n + 1];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = a[i, j];
            }

            m[i, n] = b[i];
        }
        for (int k = 0; k < n; k++)
        {
            int piv = -1;
            for (int i = k; i < n; i++)
            {
                if (!m[i, k].IsZero && (piv < 0 || Rational.Abs(m[i, k]) > Rational.Abs(m[piv, k])))
                {
                    piv = i;
                }
            }

            if (piv < 0)
            {
                return null;
            }

            if (piv != k)
            {
                for (int j = k; j <= n; j++)
                {
                    (m[k, j], m[piv, j]) = (m[piv, j], m[k, j]);
                }
            }

            for (int i = k + 1; i < n; i++)
            {
                if (m[i, k].IsZero)
                {
                    continue;
                }

                var f = m[i, k] / m[k, k];
                for (int j = k; j <= n; j++)
                {
                    m[i, j] -= f * m[k, j];
                }
            }
        }
        var x = new Rational[n];
        for (int i = n - 1; i >= 0; i--)
        {
            var s = m[i, n];
            for (int j = i + 1; j < n; j++)
            {
                s -= m[i, j] * x[j];
            }

            x[i] = s / m[i, i];
        }
        return x;
    }

    /// <summary>A non-trivial vector $v$ with $Av=0$ ($A$ has more columns than its rank), or <c>null</c> if only $v=0$ exists.</summary>
    public static Rational[]? NullVector(Rational[,] a)
    {
        int rows = a.GetLength(0), cols = a.GetLength(1);
        var m = (Rational[,])a.Clone();
        var pivotCol = new List<int>();
        int r = 0;
        for (int c = 0; c < cols && r < rows; c++)
        {
            int piv = -1;
            for (int i = r; i < rows; i++)
            {
                if (!m[i, c].IsZero) { piv = i; break; }
            }

            if (piv < 0)
            {
                continue;
            }

            if (piv != r)
            {
                for (int j = 0; j < cols; j++)
                {
                    (m[r, j], m[piv, j]) = (m[piv, j], m[r, j]);
                }
            }

            var p = m[r, c];
            for (int j = 0; j < cols; j++)
            {
                m[r, j] /= p;
            }

            for (int i = 0; i < rows; i++)
            {
                if (i == r || m[i, c].IsZero)
                {
                    continue;
                }

                var f = m[i, c];
                for (int j = 0; j < cols; j++)
                {
                    m[i, j] -= f * m[r, j];
                }
            }
            pivotCol.Add(c);
            r++;
        }
        int free = -1;
        for (int c = 0; c < cols; c++)
        {
            if (!pivotCol.Contains(c)) { free = c; break; }
        }

        if (free < 0)
        {
            return null;
        }

        var v = Zeros(cols);
        v[free] = Rational.One;
        for (int i = 0; i < pivotCol.Count; i++)
        {
            v[pivotCol[i]] = -m[i, free];
        }

        return v;
    }

    /// <summary>The ascending coefficients of <paramref name="p"/>, padded with zeros to <paramref name="length"/> entries.</summary>
    public static Rational[] Padded(AxiomSharp.Core.Algebra.Polynomial<Rational> p, int length)
    {
        var r = Zeros(Math.Max(length, p.Coefficients.Length));
        p.Coefficients.CopyTo(r);
        return r;
    }
}
