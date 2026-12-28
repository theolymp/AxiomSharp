using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>Lyapunov equations with rational matrices, solved exactly as a linear system for the $n(n+1)/2$ entries of the symmetric solution.</summary>
public static partial class Lyapunov
{
    /// <summary>The largest number of rows.</summary>
    internal const int Limit = 16;

    /// <summary>The symmetric solution $X$ of $AX + XA^{T} + Q = 0$. For a stable $A$ it is $\int_0^\infty e^{At}Qe^{A^{T}t}\,dt$.</summary>
    /// <param name="a">The square matrix $A$, at most 16 rows.</param>
    /// <param name="q">The symmetric matrix $Q$ of the same size.</param>
    /// <exception cref="ArgumentException">The sizes do not fit, or $Q$ is not symmetric.</exception>
    /// <exception cref="InvalidOperationException">Two eigenvalues of $A$ add up to zero: there is no unique solution.</exception>
    public static Matrix Continuous(Matrix a, Matrix q)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(q);
        return RMat.ToMatrix(Solve(RMat.From(a), RMat.From(q), discrete: false));
    }

    /// <summary>The symmetric solution $X$ of $AXA^{T} - X + Q = 0$. For a stable $A$ it is $\sum_{k\ge0} A^kQ(A^{T})^k$.</summary>
    /// <param name="a">The square matrix $A$, at most 16 rows.</param>
    /// <param name="q">The symmetric matrix $Q$ of the same size.</param>
    /// <exception cref="ArgumentException">The sizes do not fit, or $Q$ is not symmetric.</exception>
    /// <exception cref="InvalidOperationException">Two eigenvalues of $A$ have the product 1: there is no unique solution.</exception>
    public static Matrix Discrete(Matrix a, Matrix q)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(q);
        return RMat.ToMatrix(Solve(RMat.From(a), RMat.From(q), discrete: true));
    }

    internal static Rational[,] Solve(Rational[,] a, Rational[,] q, bool discrete)
    {
        int n = a.GetLength(0);
        RMat.CheckSize(n, nameof(a), Limit);
        if (a.GetLength(1) != n || q.GetLength(0) != n || q.GetLength(1) != n)
        {
            throw new ArgumentException("A and Q must be square matrices of the same size.");
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (q[i, j] != q[j, i])
                {
                    throw new ArgumentException("Q must be symmetric.", nameof(q));
                }
            }
        }

        // one equation and one unknown per entry (i, j) with j <= i
        static int Index(int i, int j) => i >= j ? (i * (i + 1) / 2) + j : (j * (j + 1) / 2) + i;
        int size = n * (n + 1) / 2;
        var m = new Rational[size][];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                var row = new Rational[size + 1];
                for (int k = 0; k < n; k++)
                {
                    if (discrete)
                    {
                        for (int l = 0; l < n && !a[i, k].IsZero; l++)
                        {
                            row[Index(k, l)] += a[i, k] * a[j, l];
                        }
                    }
                    else
                    {
                        row[Index(k, j)] += a[i, k];
                        row[Index(i, k)] += a[j, k];
                    }
                }

                if (discrete)
                {
                    row[Index(i, j)] -= Rational.One;
                }

                row[size] = -q[i, j];
                m[Index(i, j)] = row;
            }
        }

        var x = Eliminate(m, size);
        var result = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                result[i, j] = x[Index(i, j)];
            }
        }

        return result;
    }

    private static Rational[] Eliminate(Rational[][] m, int size)
    {
        for (int c = 0; c < size; c++)
        {
            int p = Array.FindIndex(m, c, row => !row[c].IsZero);
            if (p < 0)
            {
                throw new InvalidOperationException("The Lyapunov equation has no unique solution.");
            }

            (m[c], m[p]) = (m[p], m[c]);
            var pivot = m[c];
            for (int i = c + 1; i < size; i++)
            {
                if (m[i][c].IsZero)
                {
                    continue;
                }

                var f = m[i][c] / pivot[c];
                for (int j = c; j <= size; j++)
                {
                    if (!pivot[j].IsZero)
                    {
                        m[i][j] -= f * pivot[j];
                    }
                }
            }
        }

        var x = new Rational[size];
        for (int i = size - 1; i >= 0; i--)
        {
            var sum = m[i][size];
            for (int j = i + 1; j < size; j++)
            {
                sum -= m[i][j] * x[j];
            }

            x[i] = sum / m[i][i];
        }

        return x;
    }
}
