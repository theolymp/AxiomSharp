using System;
using System.Linq;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Extended matrix operations.
/// Implements exact arithmetic for matrix computations
/// </summary>
public static class MatrixOperations
{
    /// <summary>
    /// Determinant of a square matrix of expressions: Laplace expansion along the first row, and from $5 \times 5$ on the
    /// division-free Berkowitz algorithm ($O(n^4)$). Worked steps as in <see cref="Matrix.Determinant"/>.
    /// </summary>
    internal static Expression Determinant(Matrix<Expression> a)
    {
        if (!a.IsSquare)
        {
            throw new InvalidOperationException("Determinant is only defined for square matrices");
        }

        // Numbers only: elimination needs O(n^3) operations where Berkowitz needs O(n^4); the exact value is the same.
        if (a.Rows >= 5 && !Steps.IsRecording && Berkowitz.TryConstants(a, out var numbers))
        {
            return Expression.Constant(new Matrix<Rational>(numbers).Det);
        }

        return a.Rows >= 5 ? Berkowitz.Determinant(a) : DeterminantByExpansion(Exact.ToArray(a));
    }

    private static Expression DeterminantByExpansion(Expression[,] a)
    {
        int n = a.GetLength(0);
        if (n == 1)
        {
            return a[0, 0];
        }

        if (n == 2)
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Determinant of a 2x2 matrix: ad - bc",
                    $@"{LatexFormatter.Format(a[0, 0])} \cdot {LatexFormatter.Format(a[1, 1])} - {LatexFormatter.Format(a[0, 1])} \cdot {LatexFormatter.Format(a[1, 0])}",
                    "2x2 determinant");
            }

            return a[0, 0] * a[1, 1] - a[0, 1] * a[1, 0];
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Laplace expansion of the {n}x{n} determinant along the first row",
                @"\det A = \sum_{j} (-1)^{j}\, a_{0j} \det A_{0j}", "Laplace expansion");
        }

        Expression det = Expression.Constant(Rational.Zero);
        for (int j = 0; j < n; j++)
        {
            var minor = new Expression[n - 1, n - 1];
            for (int i = 1; i < n; i++)
            {
                for (int c = 0, t = 0; c < n; c++)
                {
                    if (c != j)
                    {
                        minor[i - 1, t++] = a[i, c];
                    }
                }
            }

            using (Steps.Section($"Minor of the entry in column {j + 1} (sign {(j % 2 == 0 ? "+" : "-")})"))
            {
                var cofactor = (j % 2 == 0 ? Expression.Constant(Rational.One) : Expression.Constant(new Rational(-1))) * DeterminantByExpansion(minor);
                det = det + a[0, j] * cofactor;
            }
        }
        return det;
    }

    /// <summary>
    /// Create identity matrix of size n
    /// </summary>
    public static Matrix Identity(int n)
    {
        var elements = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                elements[i, j] = Expression.Constant(i == j ? Rational.One : Rational.Zero);
            }
        }
        return new Matrix(elements);
    }

    /// <summary>
    /// Create zero matrix of size m×n
    /// </summary>
    public static Matrix Zero(int m, int n)
    {
        var elements = new Expression[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                elements[i, j] = Expression.Constant(Rational.Zero);
            }
        }
        return new Matrix(elements);
    }

    /// <summary>
    /// Create diagonal matrix from vector
    /// </summary>
    public static Matrix Diagonal(Vector v)
    {
        int n = v.Elements.Length;
        var elements = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                elements[i, j] = i == j ? v.Elements[i] : Expression.Constant(Rational.Zero);
            }
        }
        return new Matrix(elements);
    }

    /// <summary>
    /// Check if matrix is square
    /// </summary>
    public static bool IsSquare(Matrix m) => IsSquare((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static bool IsSquare(Matrix<Expression> m)
    {
        return m.Rows == m.Columns;
    }

    /// <summary>
    /// Check if matrix is symmetric: A = A^T
    /// </summary>
    public static bool IsSymmetric(Matrix m) => IsSymmetric((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static bool IsSymmetric(Matrix<Expression> m)
    {
        if (!IsSquare(m))
        {
            return false;
        }

        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = i + 1; j < m.Columns; j++)
            {
                if (!Exact.IsEqual(m[i, j], m[j, i]))
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Check if matrix is diagonal
    /// </summary>
    public static bool IsDiagonal(Matrix m) => IsDiagonal((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static bool IsDiagonal(Matrix<Expression> m)
    {
        if (!IsSquare(m))
        {
            return false;
        }

        var zero = Expression.Constant(Rational.Zero);
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                if (i != j && !Exact.IsZero(m[i, j]))
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Check if matrix is upper triangular
    /// </summary>
    public static bool IsUpperTriangular(Matrix m) => IsUpperTriangular((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static bool IsUpperTriangular(Matrix<Expression> m)
    {
        if (!IsSquare(m))
        {
            return false;
        }

        var zero = Expression.Constant(Rational.Zero);
        for (int i = 1; i < m.Rows; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (!Exact.IsZero(m[i, j]))
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Check if matrix is lower triangular
    /// </summary>
    public static bool IsLowerTriangular(Matrix m) => IsLowerTriangular((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static bool IsLowerTriangular(Matrix<Expression> m)
    {
        if (!IsSquare(m))
        {
            return false;
        }

        var zero = Expression.Constant(Rational.Zero);
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = i + 1; j < m.Columns; j++)
            {
                if (!Exact.IsZero(m[i, j]))
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Calculate trace (sum of diagonal elements)
    /// </summary>
    public static Expression Trace(Matrix m) => Trace((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static Expression Trace(Matrix<Expression> m)
    {
        if (!IsSquare(m))
        {
            throw new ArgumentException("Trace is only defined for square matrices");
        }

        var sum = m[0, 0];
        for (int i = 1; i < m.Rows; i++)
        {
            sum = sum + m[i, i];
        }
        return sum;
    }

    /// <summary>
    /// Extract diagonal as vector
    /// </summary>
    public static Vector GetDiagonal(Matrix m) => GetDiagonal((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static Vector GetDiagonal(Matrix<Expression> m)
    {
        if (!IsSquare(m))
        {
            throw new ArgumentException("Diagonal extraction requires square matrix");
        }

        var diag = new Expression[m.Rows];
        for (int i = 0; i < m.Rows; i++)
        {
            diag[i] = m[i, i];
        }
        return new Vector(diag);
    }

    /// <summary>
    /// Create skew-symmetric matrix: A = -A^T
    /// </summary>
    public static Matrix SkewSymmetric(Matrix m) => (Matrix)SkewSymmetric((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static Matrix<Expression> SkewSymmetric(Matrix<Expression> m)
    {
        if (!IsSquare(m))
        {
            throw new ArgumentException("Skew-symmetric requires square matrix");
        }

        return ExpressionMatrixKernel.Scale(ExpressionMatrixKernel.Subtract(m, ExpressionMatrixKernel.Transpose(m)), Expression.Constant(new Rational(1, 2)));
    }

    /// <summary>
    /// Frobenius norm: ||A||_F = sqrt(sum(a_ij^2))
    /// </summary>
    public static Expression FrobeniusNorm(Matrix m) => FrobeniusNorm((Matrix<Expression>)m);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static Expression FrobeniusNorm(Matrix<Expression> m)
    {
        var sum = Expression.Constant(Rational.Zero);
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                var elem = m[i, j];
                sum = sum + elem * elem;
            }
        }
        return Expression.Sqrt(sum);
    }

    /// <summary>
    /// Matrix power A^n for integer n
    /// </summary>
    public static Matrix Power(Matrix m, int n) => (Matrix)Power((Matrix<Expression>)m, n);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static Matrix<Expression> Power(Matrix<Expression> m, int n)
    {
        if (!IsSquare(m))
        {
            throw new ArgumentException("Matrix power requires square matrix");
        }

        if (n < 0)
        {
            // A^(-n) = (A^(-1))^n
            var inv = ExpressionMatrixKernel.Inverse(m);
            return Power(inv, -n);
        }

        if (n == 0)
        {
            return (Matrix<Expression>)Identity(m.Rows);
        }

        if (n == 1)
        {
            return m;
        }

        // Efficient power by squaring
        if (n % 2 == 0)
        {
            var half = Power(m, n / 2);
            return ExpressionMatrixKernel.Multiply(half, half);
        }
        else
        {
            return ExpressionMatrixKernel.Multiply(m, Power(m, n - 1));
        }
    }

    /// <summary>
    /// Kronecker product (tensor product) of two matrices
    /// </summary>
    public static Matrix KroneckerProduct(Matrix a, Matrix b) => (Matrix)KroneckerProduct((Matrix<Expression>)a, (Matrix<Expression>)b);

    /// <summary>The same for generic matrices of expressions.</summary>
    public static Matrix<Expression> KroneckerProduct(Matrix<Expression> a, Matrix<Expression> b)
    {
        int m = a.Rows * b.Rows;
        int n = a.Columns * b.Columns;
        var result = new Expression[m, n];

        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                for (int k = 0; k < b.Rows; k++)
                {
                    for (int l = 0; l < b.Columns; l++)
                    {
                        result[i * b.Rows + k, j * b.Columns + l] = a[i, j] * b[k, l];
                    }
                }
            }
        }

        return new Matrix<Expression>(result);
    }

    /// <summary>
    /// Hadamard product (element-wise multiplication)
    /// </summary>
    /// <remarks>
    /// Entry-wise product $(A\circ B)_{ij} = a_{ij} b_{ij}$.
    /// </remarks>
    public static Matrix HadamardProduct(Matrix a, Matrix b) => (Matrix)HadamardProduct((Matrix<Expression>)a, (Matrix<Expression>)b);

    /// <summary>The same for generic matrices of expressions.</summary>
    public static Matrix<Expression> HadamardProduct(Matrix<Expression> a, Matrix<Expression> b)
    {
        if (a.Rows != b.Rows || a.Columns != b.Columns)
        {
            throw new ArgumentException("Hadamard product requires matrices of same size");
        }

        var result = new Expression[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                result[i, j] = a[i, j] * b[i, j];
            }
        }

        return new Matrix<Expression>(result);
    }

    /// <summary>
    /// Create Vandermonde matrix from vector
    /// </summary>
    public static Matrix Vandermonde(Vector v, int n)
    {
        int m = v.Elements.Length;
        var result = new Expression[m, n];

        for (int i = 0; i < m; i++)
        {
            result[i, 0] = Expression.Constant(Rational.One);
            for (int j = 1; j < n; j++)
            {
                result[i, j] = result[i, j - 1] * v.Elements[i];
            }
        }

        return new Matrix(result);
    }

    /// <summary>
    /// Create Hilbert matrix of size n
    /// </summary>
    public static Matrix Hilbert(int n)
    {
        var result = new Expression[n, n];

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                result[i, j] = Expression.Constant(new Rational(1, i + j + 1));
            }
        }

        return new Matrix(result);
    }

    /// <summary>
    /// Check if matrix is orthogonal: A*A^T = A^T*A = I
    /// </summary>
    /// <remarks>
    /// Exact for rational entries; entries with roots are compared with the given <c>tolerance</c> (absolute).
    /// </remarks>
    public static bool IsOrthogonal(Matrix m, double tolerance = 1e-10) => IsOrthogonal((Matrix<Expression>)m, tolerance);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static bool IsOrthogonal(Matrix<Expression> m, double tolerance = 1e-10)
    {
        if (!IsSquare(m))
        {
            return false;
        }

        var identity = Identity(m.Rows);
        var product1 = ExpressionMatrixKernel.Multiply(m, ExpressionMatrixKernel.Transpose(m));
        var product2 = ExpressionMatrixKernel.Multiply(ExpressionMatrixKernel.Transpose(m), m);

        // Check if products equal identity within tolerance
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                var expected = i == j ? Rational.One : Rational.Zero;

                // Compare with identity
                if (!ApproximatelyEqual(product1[i, j], Expression.Constant(expected), tolerance))
                {
                    return false;
                }

                if (!ApproximatelyEqual(product2[i, j], Expression.Constant(expected), tolerance))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool ApproximatelyEqual(Expression a, Expression b, double tolerance)
    {
        var diff = a - b;
        if (Exact.IsRational(diff, null))
        {
            return Exact.IsZero(diff);
        }

        if (!Exact.TryValue(diff, null, out var v))
        {
            return Exact.IsZero(diff);
        }

        return Rational.Abs(v) <= Rational.FromDouble(tolerance);
    }

    /// <summary>
    /// Create rotation matrix for 2D rotation by angle θ
    /// </summary>
    public static Matrix Rotation2D(Expression theta)
    {
        var cos = Expression.Cos(theta);
        var sin = Expression.Sin(theta);

        return new Matrix(new[,]
        {
            { cos, -sin },
            { sin, cos }
        });
    }

    /// <summary>
    /// Create rotation matrix for 3D rotation around x-axis
    /// </summary>
    public static Matrix RotationX(Expression theta)
    {
        var cos = Expression.Cos(theta);
        var sin = Expression.Sin(theta);
        var one = Expression.Constant(Rational.One);
        var zero = Expression.Constant(Rational.Zero);

        return new Matrix(new[,]
        {
            { one, zero, zero },
            { zero, cos, -sin },
            { zero, sin, cos }
        });
    }

    /// <summary>
    /// Create rotation matrix for 3D rotation around y-axis
    /// </summary>
    public static Matrix RotationY(Expression theta)
    {
        var cos = Expression.Cos(theta);
        var sin = Expression.Sin(theta);
        var one = Expression.Constant(Rational.One);
        var zero = Expression.Constant(Rational.Zero);

        return new Matrix(new[,]
        {
            { cos, zero, sin },
            { zero, one, zero },
            { -sin, zero, cos }
        });
    }

    /// <summary>
    /// Create rotation matrix for 3D rotation around z-axis
    /// </summary>
    public static Matrix RotationZ(Expression theta)
    {
        var cos = Expression.Cos(theta);
        var sin = Expression.Sin(theta);
        var one = Expression.Constant(Rational.One);
        var zero = Expression.Constant(Rational.Zero);

        return new Matrix(new[,]
        {
            { cos, -sin, zero },
            { sin, cos, zero },
            { zero, zero, one }
        });
    }
}
