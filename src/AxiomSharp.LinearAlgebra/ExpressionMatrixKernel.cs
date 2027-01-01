using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Entry-wise kernels (product, difference, transpose, scalar multiple, adjugate, inverse) on <c>Matrix&lt;Expression&gt;</c>.
/// They build exactly the expression trees the node <see cref="Matrix"/> always built, so worked solutions do not change.
/// </summary>
internal static class ExpressionMatrixKernel
{
    internal static Matrix<Expression> Multiply(Matrix<Expression> a, Matrix<Expression> b)
    {
        if (a.Columns != b.Rows)
        {
            throw new ArgumentException($"Cannot multiply matrices: {a.Rows}×{a.Columns} × {b.Rows}×{b.Columns}. Inner dimensions must match.");
        }

        var result = new Expression[a.Rows, b.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < b.Columns; j++)
            {
                Expression sum = Expression.Constant(Rational.Zero);
                for (int k = 0; k < a.Columns; k++)
                {
                    sum = sum + a[i, k] * b[k, j];
                }

                result[i, j] = sum;
            }
        }

        return new Matrix<Expression>(result);
    }

    internal static Matrix<Expression> Add(Matrix<Expression> a, Matrix<Expression> b)
    {
        if (a.Rows != b.Rows || a.Columns != b.Columns)
        {
            throw new ArgumentException($"Cannot add matrices of different dimensions: {a.Rows}×{a.Columns} vs {b.Rows}×{b.Columns}");
        }

        var result = new Expression[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                result[i, j] = a[i, j] + b[i, j];
            }
        }

        return new Matrix<Expression>(result);
    }

    internal static Matrix<Expression> Subtract(Matrix<Expression> a, Matrix<Expression> b)
    {
        if (a.Rows != b.Rows || a.Columns != b.Columns)
        {
            throw new ArgumentException($"Cannot subtract matrices of different dimensions: {a.Rows}×{a.Columns} vs {b.Rows}×{b.Columns}");
        }

        var result = new Expression[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                result[i, j] = a[i, j] - b[i, j];
            }
        }

        return new Matrix<Expression>(result);
    }

    internal static Matrix<Expression> Transpose(Matrix<Expression> a)
    {
        var result = new Expression[a.Columns, a.Rows];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                result[j, i] = a[i, j];
            }
        }

        return new Matrix<Expression>(result);
    }

    internal static Matrix<Expression> Scale(Matrix<Expression> a, Expression scalar)
    {
        var result = new Expression[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                result[i, j] = scalar * a[i, j];
            }
        }

        return new Matrix<Expression>(result);
    }

    private static Matrix<Expression> Minor(Matrix<Expression> a, int excludeRow, int excludeCol)
    {
        var minor = new Expression[a.Rows - 1, a.Columns - 1];
        int targetRow = 0;
        for (int i = 0; i < a.Rows; i++)
        {
            if (i == excludeRow)
            {
                continue;
            }

            int targetCol = 0;
            for (int j = 0; j < a.Columns; j++)
            {
                if (j == excludeCol)
                {
                    continue;
                }

                minor[targetRow, targetCol++] = a[i, j];
            }
            targetRow++;
        }
        return new Matrix<Expression>(minor);
    }

    /// <summary>Adjugate $\operatorname{adj}(A)_{ij} = (-1)^{i+j} M_{ji}$.</summary>
    internal static Matrix<Expression> Adjugate(Matrix<Expression> a)
    {
        // the minor of a 1x1 matrix is empty and its determinant is 1
        if (a.Rows == 1 && a.Columns == 1)
        {
            return new Matrix<Expression>(new Expression[,] { { Expression.Constant(Rational.One) } });
        }

        var cof = new Expression[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                var sign = (i + j) % 2 == 0 ? Expression.Constant(Rational.One) : Expression.Constant(new Rational(-1));
                cof[j, i] = sign * MatrixOperations.Determinant(Minor(a, i, j));
            }
        }

        return new Matrix<Expression>(cof);
    }

    /// <summary>Inverse: elimination for rational entries, otherwise the adjugate divided by the determinant.</summary>
    internal static Matrix<Expression> Inverse(Matrix<Expression> a)
    {
        if (!a.IsSquare)
        {
            throw new InvalidOperationException("Inverse is only defined for square matrices");
        }

        if (Exact.TryRationals(a, null, out _))
        {
            return LinearSystems.Inverse(a);
        }

        var det = MatrixOperations.Determinant(a);
        if (Exact.IsZero(det))
        {
            throw new InvalidOperationException("Matrix is singular (determinant = 0)");
        }

        if (a.Rows == 2)
        {
            var inv = new Expression[2, 2];
            inv[0, 0] = a[1, 1] / det;
            inv[0, 1] = -a[0, 1] / det;
            inv[1, 0] = -a[1, 0] / det;
            inv[1, 1] = a[0, 0] / det;
            return new Matrix<Expression>(inv);
        }
        return Scale(Adjugate(a), Expression.Constant(Rational.One) / det);
    }
}
