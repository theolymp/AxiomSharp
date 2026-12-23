#nullable enable

using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>Generic algorithms over a field witness. The witness is inferred from the type where a default exists
/// (<c>double</c>, <see cref="Rational"/>) and written explicitly otherwise. The matrix versions with full
/// functionality are <c>Matrix&lt;T&gt;</c> in <c>AxiomSharp.LinearAlgebra</c>.</summary>
public static class FieldMath
{
    /// <summary>Horner evaluation of $c_0 + c_1 x + \dots + c_n x^n$ (coefficients in ascending order).</summary>
    public static T Horner<T, TField>(ReadOnlySpan<T> coefficients, T x) where TField : IFieldOps<T>
    {
        T result = TField.Zero;
        for (int i = coefficients.Length - 1; i >= 0; i--)
        {
            result = TField.Add(TField.Multiply(result, x), coefficients[i]);
        }

        return result;
    }

    /// <summary>Horner evaluation in a type that is its own field (<see cref="FieldOf{T}"/>).</summary>
    public static T Horner<T>(ReadOnlySpan<T> coefficients, T x)
        where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
        => Horner<T, FieldOf<T>>(coefficients, x);

    /// <summary>
    /// Determinant by Gaussian elimination over the field of the witness, row-major <paramref name="n"/> by
    /// <paramref name="n"/> matrix (a copy is eliminated; exact for exact fields).
    /// </summary>
    public static T Determinant<T, TField>(ReadOnlySpan<T> matrix, int n) where TField : IFieldOps<T>
    {
        if (matrix.Length != n * n)
        {
            throw new ArgumentException("Matrix must have n*n elements.", nameof(matrix));
        }

        T[] a = matrix.ToArray();
        T det = TField.One;
        for (int col = 0; col < n; col++)
        {
            int pivot = -1;
            for (int r = col; r < n; r++)
            {
                if (!TField.IsZero(a[r * n + col])) { pivot = r; break; }
            }

            if (pivot < 0)
            {
                return TField.Zero;
            }

            if (pivot != col)
            {
                for (int k = 0; k < n; k++)
                {
                    (a[col * n + k], a[pivot * n + k]) = (a[pivot * n + k], a[col * n + k]);
                }

                det = TField.Subtract(TField.Zero, det);
            }
            T p = a[col * n + col];
            det = TField.Multiply(det, p);
            for (int r = col + 1; r < n; r++)
            {
                T f = TField.Divide(a[r * n + col], p);
                if (TField.IsZero(f))
                {
                    continue;
                }

                for (int k = col; k < n; k++)
                {
                    a[r * n + k] = TField.Subtract(a[r * n + k], TField.Multiply(f, a[col * n + k]));
                }
            }
        }
        return det;
    }

    /// <summary>Determinant in a type that is its own field (<see cref="FieldOf{T}"/>).</summary>
    public static T Determinant<T>(ReadOnlySpan<T> matrix, int n)
        where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
        => Determinant<T, FieldOf<T>>(matrix, n);

    /// <summary>
    /// Solves the square system $A x = b$ by Gauss-Jordan elimination in the field <typeparamref name="TField"/>
    /// (pivot of largest magnitude, zero tested by the witness). Returns null if $A$ is singular.
    /// This is the shared kernel that replaces the per-module copies on <c>Rational[,]</c>.
    /// </summary>
    public static T[]? Solve<T, TField>(T[,] a, ReadOnlySpan<T> b) where TField : IFieldOps<T>
    {
        int n = b.Length;
        if (a.GetLength(0) != n || a.GetLength(1) != n)
        {
            throw new ArgumentException("A must be n×n with n = b.Length.", nameof(a));
        }

        var m = new T[n, n + 1];
        for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) { m[i, j] = a[i, j]; } m[i, n] = b[i]; }
        if (!GaussJordan<T, TField>(m, n))
        {
            return null;
        }

        var x = new T[n];
        for (int i = 0; i < n; i++)
        {
            x[i] = m[i, n];
        }

        return x;
    }

    /// <summary>The inverse of the square matrix $A$ by Gauss-Jordan elimination on $[A \mid I]$; null if $A$ is singular.</summary>
    public static T[,]? Inverse<T, TField>(T[,] a) where TField : IFieldOps<T>
    {
        int n = a.GetLength(0);
        if (a.GetLength(1) != n)
        {
            throw new ArgumentException("A must be square.", nameof(a));
        }

        var m = new T[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < 2 * n; j++)
            {
                m[i, j] = j < n ? a[i, j] : j - n == i ? TField.One : TField.Zero;
            }
        }

        if (!GaussJordan<T, TField>(m, n))
        {
            return null;
        }

        var inv = new T[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                inv[i, j] = m[i, n + j];
            }
        }

        return inv;
    }

    /// <summary>The inverse in a type that is its own field (<see cref="FieldOf{T}"/>); null if $A$ is singular.</summary>
    public static T[,]? Inverse<T>(T[,] a)
        where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
        => Inverse<T, FieldOf<T>>(a);

    /// <summary>
    /// Brings the rectangular matrix <paramref name="m"/> into reduced row echelon form in place and returns the pivot
    /// columns. The reduced form is unique, so the choice of pivot row does not change the result.
    /// </summary>
    public static List<int> RowReduce<T, TField>(T[,] m) where TField : IFieldOps<T>
    {
        int rows = m.GetLength(0), cols = m.GetLength(1), r = 0;
        var pivots = new List<int>();
        for (int c = 0; c < cols && r < rows; c++)
        {
            int p = -1;
            for (int i = r; i < rows; i++)
            {
                if (!TField.IsZero(m[i, c])) { p = i; break; }
            }

            if (p < 0)
            {
                continue;
            }

            if (p != r)
            {
                for (int j = c; j < cols; j++)
                {
                    (m[r, j], m[p, j]) = (m[p, j], m[r, j]);
                }
            }

            T pivot = m[r, c];
            for (int j = c + 1; j < cols; j++)
            {
                m[r, j] = TField.Divide(m[r, j], pivot);
            }

            m[r, c] = TField.One;
            for (int i = 0; i < rows; i++)
            {
                if (i == r || TField.IsZero(m[i, c]))
                {
                    continue;
                }

                T f = m[i, c];
                for (int j = c + 1; j < cols; j++)
                {
                    m[i, j] = TField.Subtract(m[i, j], TField.Multiply(f, m[r, j]));
                }

                m[i, c] = TField.Zero;
            }
            pivots.Add(c);
            r++;
        }
        return pivots;
    }

    /// <summary>Reduced row echelon form in place in a type that is its own field; returns the pivot columns.</summary>
    public static List<int> RowReduce<T>(T[,] m)
        where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
        => RowReduce<T, FieldOf<T>>(m);

    // Reduces the first n columns of m (n rows) to the identity; false if a column has no pivot.
    private static bool GaussJordan<T, TField>(T[,] m, int n) where TField : IFieldOps<T>
    {
        int w = m.GetLength(1);
        for (int c = 0; c < n; c++)
        {
            int p = -1;
            double best = -1;
            for (int r = c; r < n; r++)
            {
                if (TField.IsZero(m[r, c]))
                {
                    continue;
                }

                double g = TField.Magnitude(m[r, c]);
                if (g > best) { best = g; p = r; }
            }
            if (p < 0)
            {
                return false;
            }

            if (p != c)
            {
                for (int k = c; k < w; k++)
                {
                    (m[c, k], m[p, k]) = (m[p, k], m[c, k]);
                }
            }

            T pivot = m[c, c];
            for (int k = c + 1; k < w; k++)
            {
                m[c, k] = TField.Divide(m[c, k], pivot);
            }

            m[c, c] = TField.One;
            for (int r = 0; r < n; r++)
            {
                if (r == c || TField.IsZero(m[r, c]))
                {
                    continue;
                }

                T f = m[r, c];
                for (int k = c + 1; k < w; k++)
                {
                    m[r, k] = TField.Subtract(m[r, k], TField.Multiply(f, m[c, k]));
                }

                m[r, c] = TField.Zero;
            }
        }
        return true;
    }

    /// <summary>Solves $A x = b$ in a type that is its own field (<see cref="FieldOf{T}"/>); null if $A$ is singular.</summary>
    public static T[]? Solve<T>(T[,] a, ReadOnlySpan<T> b)
        where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
        => Solve<T, FieldOf<T>>(a, b);
}
