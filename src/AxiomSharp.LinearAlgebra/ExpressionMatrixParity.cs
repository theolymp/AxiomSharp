#nullable enable

using System.Runtime.InteropServices;
namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The members of the Expression-based <see cref="Matrix"/> that <c>Matrix&lt;Expression&gt;</c> and
/// <c>Vector&lt;Expression&gt;</c> were missing: shape predicates, submatrices, parsing, the worked-solution
/// decompositions and the exact spectrum. The generic matrix over
/// <see cref="Expression"/> becomes the matrix type users work with, the old class stays as the node in formula trees.
/// </summary>
public static class ExpressionMatrixParity
{
    extension(Matrix<Expression> m)
    {
        /// <summary>True if all off-diagonal entries are exactly zero.</summary>
        public bool IsDiagonal
        {
            get
            {
                if (!m.IsSquare)
                {
                    return false;
                }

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
        }

        /// <summary>True for the identity matrix.</summary>
        public bool IsIdentity
        {
            get
            {
                if (!m.IsSquare)
                {
                    return false;
                }

                for (int i = 0; i < m.Rows; i++)
                {
                    for (int j = 0; j < m.Columns; j++)
                    {
                        if (!Exact.IsEqual(m[i, j], Expression.Constant(i == j ? Rational.One : Rational.Zero)))
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
        }

        /// <summary>True if $m = m^T$ (entries compared exactly).</summary>
        public bool IsSymmetric
        {
            get
            {
                if (!m.IsSquare)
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
        }

        /// <summary>The matrix without row <paramref name="excludeRow"/> and column <paramref name="excludeColumn"/>.</summary>
        public Matrix<Expression> GetSubmatrix(int excludeRow, int excludeColumn)
        {
            if (m.Rows <= 1 || m.Columns <= 1)
            {
                throw new InvalidOperationException("Cannot get submatrix of 1×1 or smaller matrix");
            }

            var r = new Expression[m.Rows - 1, m.Columns - 1];
            for (int i = 0, ti = 0; i < m.Rows; i++)
            {
                if (i == excludeRow)
                {
                    continue;
                }

                for (int j = 0, tj = 0; j < m.Columns; j++)
                {
                    if (j == excludeColumn)
                    {
                        continue;
                    }

                    r[ti, tj++] = m[i, j];
                }
                ti++;
            }
            return new Matrix<Expression>(r);
        }

        /// <summary>The same matrix as an expression node (see <see cref="Matrix"/>).</summary>
        public Matrix ToNode() => (Matrix)m;

        /// <summary>The exact spectrum: characteristic polynomial, eigenvalues, eigenspaces (see <see cref="Spectral.Eigen(Matrix{Expression}, EvaluationContext?)"/>).</summary>
        public EigenSystem Eigen(EvaluationContext? context = null) => Spectral.Eigen(m, context);

        /// <summary>The rank as an <c>int</c> (the same as <c>Rank</c>), with variable values from <paramref name="context"/>.</summary>
        public int ComputeRank(EvaluationContext? context = null) => LinearSystems.Rank((Matrix)m, context);

        /// <summary>The eigenvalues with their algebraic multiplicities (see <see cref="Matrix.Eigenvalues"/>).</summary>
        public Vector Eigenvalues(EvaluationContext? context = null) => ((Matrix)m).Eigenvalues(context);

        /// <summary>The LU decomposition with partial pivoting (worked steps are recorded).</summary>
        public Decompositions.LUDecomposition LUDecomposition(EvaluationContext? context = null)
        {
            var (l, u, pm) = ExpressionDecompositions.LU(m, context);
            return new((Matrix)l, (Matrix)u, (Matrix)pm);
        }

        /// <summary>The QR decomposition.</summary>
        public Decompositions.QRDecomposition QR(EvaluationContext? context = null)
        {
            var (q, r) = ExpressionDecompositions.QR(m, context);
            return new((Matrix)q, (Matrix)r);
        }

        /// <summary>The Cholesky factor $L$ with $m = L L^T$.</summary>
        public Matrix<Expression> Cholesky(EvaluationContext? context = null) => ExpressionDecompositions.Cholesky(m, context);

        /// <summary>The singular value decomposition.</summary>
        public Decompositions.SVDecomposition SingularValueDecomposition(EvaluationContext? context = null) => ExpressionDecompositions.SingularValueDecomposition(m, context);

        /// <summary>The Moore-Penrose pseudo-inverse.</summary>
        public Matrix<Expression> PseudoInverse(EvaluationContext? context = null) => ExpressionDecompositions.PseudoInverse(m, context);

        /// <summary>The characteristic polynomial in <paramref name="variable"/> as an expression.</summary>
        public Expression CharacteristicPolynomialExpression(string variable = "lambda", EvaluationContext? context = null)
            => Decompositions.CharacteristicPolynomial((Matrix)m, variable, context);

        /// <summary>The characteristic polynomial as an expression in the variable <paramref name="variable"/> itself.</summary>
        public Expression CharacteristicPolynomialExpression(VariableExpression variable, EvaluationContext? context = null)
            => Decompositions.CharacteristicPolynomial((Matrix)m, variable, context);

        /// <summary>The condition number.</summary>
        public Expression ConditionNumber(EvaluationContext? context = null) => ExpressionDecompositions.ConditionNumber(m, context);
    }

    extension(Matrix<Expression>)
    {
        /// <summary>Parses <c>[[1, 2], [3, 4]]</c> (the format of <see cref="Matrix.Parse"/>).</summary>
        public static Matrix<Expression> Parse(string text) => ParseCore(text);
    }

    internal static string Format(Matrix<Expression> m)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Matrix[{m.Rows}×{m.Columns}]:");
        for (int i = 0; i < m.Rows; i++)
        {
            sb.Append('[');
            for (int j = 0; j < m.Columns; j++)
            {
                if (j > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(m[i, j].ToString());
            }
            sb.AppendLine("]");
        }
        return sb.ToString();
    }

    private static Rational ParseEntry(string text)
    {
        if (Rational.TryParse(text, out var r))
        {
            return r;
        }
        // decimal notation such as 2.5 or -0.125 is converted exactly
        var neg = text.StartsWith('-');
        var digits = text.TrimStart('-', '+');
        var dot = digits.IndexOf('.');
        if (dot < 0 || !System.Numerics.BigInteger.TryParse(digits.Remove(dot, 1), out var n))
        {
            throw new FormatException($"Invalid matrix entry '{text}'.");
        }

        var value = new Rational(n, System.Numerics.BigInteger.Pow(10, digits.Length - dot - 1));
        return neg ? -value : value;
    }

    /// <summary>Parses <c>[[1, 2], [3, 4]]</c>; entries may be integers, fractions (<c>1/3</c>) or decimals (<c>2.5</c>), all parsed exactly.</summary>
    internal static Matrix<Expression> ParseCore(string matrixString)
    {
        matrixString = matrixString.Trim().Trim('[', ']');
        var rows = matrixString.Split("],");
        var elements = new List<Expression[]>();
        foreach (var row in rows)
        {
            var values = row.Trim().Trim('[', ']').Split(',');
            elements.Add(values.Select(v => (Expression)Expression.Constant(ParseEntry(v.Trim()))).ToArray());
        }
        int cols = elements[0].Length;
        var a = new Expression[elements.Count, cols];
        for (int i = 0; i < elements.Count; i++)
        {
            if (elements[i].Length != cols)
            {
                throw new ArgumentException("All rows must have the same number of columns");
            }

            for (int j = 0; j < cols; j++)
            {
                a[i, j] = elements[i][j];
            }
        }
        return new Matrix<Expression>(a);
    }

    /// <summary>The same vector as a generic <c>Vector&lt;Expression&gt;</c>.</summary>
    public static Vector<Expression> ToGeneric(this Vector v) => new(ImmutableCollectionsMarshal.AsArray(v.Elements)!);

    /// <summary>The same vector as an expression node.</summary>
    public static Vector ToNode(this Vector<Expression> v)
    {
        var a = new Expression[v.Dimension];
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = v[i];
        }

        return new Vector(a);
    }
}
