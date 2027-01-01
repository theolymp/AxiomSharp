using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Collections;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Matrix implementation.
/// Supports symbolic computation with Expression elements and lazy evaluation.
/// Implements matrix operations: addition, multiplication, transposition, inversion, determinant.
/// </summary>
[CollectionBuilder(typeof(Matrix), nameof(Create))]
public record Matrix : Expression, IEnumerable<Vector>
{
    /// <summary>Collection-expression support: <c>Matrix m = [[1, 2], [3, 4]];</c> (rows are <see cref="Vector"/> literals).</summary>
    public static Matrix Create(ReadOnlySpan<Vector> rows)
    {
        if (rows.IsEmpty)
        {
            throw new ArgumentException("Matrix must have at least one row");
        }

        var cols = rows[0].Dimension;
        var elements = new Expression[rows.Length, cols];
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Dimension != cols)
            {
                throw new ArgumentException("All rows must have the same length", nameof(rows));
            }

            for (int j = 0; j < cols; j++)
            {
                elements[i, j] = rows[i][j];
            }
        }
        return new Matrix(elements);
    }

    /// <summary>The rows as vectors (also the enumeration order of <c>foreach</c> and of collection expressions).</summary>
    public IEnumerator<Vector> GetEnumerator()
    {
        for (int i = 0; i < Rows; i++)
        {
            yield return GetRow(i);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Determinant $\det A$ (short form of <see cref="Determinant"/>).</summary>
    public Expression Det => Determinant;

    /// <summary>Transpose $A^{T}$ (short form of <see cref="Transpose()"/>), e.g. <c>m.T * m</c>.</summary>
    public Matrix T => Transpose();

    /// <summary>The same matrix as the generic <see cref="Matrix{TElement}"/> over <see cref="Rational"/> (all entries must be constants).</summary>
    public Matrix<Rational> ToRationalMatrix()
    {
        var d = new Rational[Rows * Columns];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                d[i * Columns + j] = _elements[i, j].Evaluate(new Dictionary<string, Rational>());
            }
        }

        return Matrix<Rational>.Create(Rows, Columns, d);
    }

    /// <summary>Integer power $A^{n}$ (negative $n$ uses the inverse), see <see cref="MatrixOperations.Power(Matrix, int)"/>.</summary>
    public Matrix Pow(int n) => MatrixOperations.Power(this, n);

    /// <summary>Solves $Ax = b$ (see <see cref="LinearSystems.Solve(Matrix, Vector, EvaluationContext?)"/>); <c>A.Solve(b).Unique</c> is the unique solution.</summary>
    public LinearSystemSolution Solve(Vector b, EvaluationContext? context = null) => LinearSystems.Solve(this, b, context);

    /// <summary>Reduced row echelon form (see <see cref="LinearSystems.RowReduce(Matrix, bool, EvaluationContext?)"/>).</summary>
    public Matrix Rref() => LinearSystems.RowReduce(this).Matrix;

    /// <summary>Eigenvalues and eigenvectors (see <see cref="Spectral.Eigen(Matrix, EvaluationContext?)"/>).</summary>
    public EigenSystem Eigen(EvaluationContext? context = null) => Spectral.Eigen(this, context);

    /// <summary>
    /// The rank as an <c>int</c> (<see cref="Rank"/> is the same number as a constant expression), see
    /// <see cref="LinearSystems.Rank(Matrix, EvaluationContext?)"/>. For symbolic entries the generic rank is returned.
    /// </summary>
    public int ComputeRank(EvaluationContext? context = null) => LinearSystems.Rank(this, context);

    /// <summary>
    /// Characteristic polynomial $\det(\lambda I - A)$ of a square matrix as an expression in <paramref name="variable"/>, see
    /// <see cref="Decompositions.CharacteristicPolynomial(Matrix, string, EvaluationContext?)"/>.
    /// </summary>
    public Expression CharacteristicPolynomial(string variable = "lambda", EvaluationContext? context = null)
        => Decompositions.CharacteristicPolynomial(this, variable, context);

    /// <summary>
    /// Characteristic polynomial $\det(tI - A)$ as an expression in the variable <paramref name="variable"/> itself:
    /// <c>var t = Var.New(); a.CharacteristicPolynomial(t)</c>.
    /// </summary>
    public Expression CharacteristicPolynomial(VariableExpression variable, EvaluationContext? context = null)
        => Decompositions.CharacteristicPolynomial(this, variable, context);

    /// <summary>
    /// The eigenvalues of a square matrix, each repeated according to its algebraic multiplicity, see
    /// <see cref="Decompositions.Eigenvalues(Matrix, int, EvaluationContext?)"/> (which also returns the eigenvectors and states
    /// which symbolic matrices are supported). <see cref="Eigen"/> gives multiplicities and eigenspaces of a rational matrix.
    /// </summary>
    public Vector Eigenvalues(EvaluationContext? context = null) => Decompositions.Eigenvalues(this, context: context).Eigenvalues;

    /// <summary>Deconstructs a 2x2 matrix into its rows.</summary>
    public void Deconstruct(out Vector row1, out Vector row2)
    {
        if (Rows != 2)
        {
            throw new InvalidOperationException("Deconstruct(2) needs exactly 2 rows");
        }

        row1 = GetRow(0); row2 = GetRow(1);
    }

    /// <summary>Deconstructs a matrix with three rows.</summary>
    public void Deconstruct(out Vector row1, out Vector row2, out Vector row3)
    {
        if (Rows != 3)
        {
            throw new InvalidOperationException("Deconstruct(3) needs exactly 3 rows");
        }

        row1 = GetRow(0); row2 = GetRow(1); row3 = GetRow(2);
    }

    private readonly Expression[,] _elements;

    private Matrix<Expression>? _core;

    /// <summary>The same entries as a generic <c>Matrix&lt;Expression&gt;</c> (built once; the algorithms of this class run on it).</summary>
    internal Matrix<Expression> Core => _core ??= new Matrix<Expression>(_elements);

    private Matrix(Matrix<Expression> core)
    {
        Rows = core.Rows;
        Columns = core.Columns;
        var a = new Expression[Rows, Columns];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                a[i, j] = core[i, j];
            }
        }

        _elements = a;
        _core = core;
    }

    /// <summary>
    /// Number of rows (m)
    /// </summary>
    public int Rows { get; }

    /// <summary>
    /// Number of columns (n)
    /// </summary>
    public int Columns { get; }

    /// <summary>
    /// Gets element at position (i,j) - 0-indexed
    /// </summary>
    public Expression this[int row, int column] => _elements[row, column];

    /// <summary>The entry at indices that may count from the end, e.g. <c>m[^1, ^1]</c>.</summary>
    public Expression this[Index row, Index column] => _elements[row.GetOffset(Rows), column.GetOffset(Columns)];

    /// <summary>A row or a part of it, e.g. <c>m[0, ..]</c> or <c>m[^1, 1..]</c>.</summary>
    public Vector this[Index row, Range columns]
    {
        get
        {
            int i = row.GetOffset(Rows);
            var (start, length) = columns.GetOffsetAndLength(Columns);
            var v = new Expression[length];
            for (int j = 0; j < length; j++)
            {
                v[j] = _elements[i, start + j];
            }

            return new Vector(v);
        }
    }

    /// <summary>A column or a part of it, e.g. <c>m[.., 0]</c>.</summary>
    public Vector this[Range rows, Index column]
    {
        get
        {
            int j = column.GetOffset(Columns);
            var (start, length) = rows.GetOffsetAndLength(Rows);
            var v = new Expression[length];
            for (int i = 0; i < length; i++)
            {
                v[i] = _elements[start + i, j];
            }

            return new Vector(v);
        }
    }

    /// <summary>A submatrix, e.g. <c>m[..2, 1..]</c>.</summary>
    public Matrix this[Range rows, Range columns]
    {
        get
        {
            var (r, rowCount) = rows.GetOffsetAndLength(Rows);
            var (c, columnCount) = columns.GetOffsetAndLength(Columns);
            var e = new Expression[rowCount, columnCount];
            for (int i = 0; i < rowCount; i++)
            {
                for (int j = 0; j < columnCount; j++)
                {
                    e[i, j] = _elements[r + i, c + j];
                }
            }

            return new Matrix(e);
        }
    }

    /// <summary>
    /// Gets the internal elements array for advanced operations
    /// </summary>
    public Expression[,] Elements => _elements;

    /// <summary>Structural equality like every expression node: same shape and equal entries.</summary>
    public virtual bool Equals(Matrix? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || EqualityContract != other.EqualityContract || Rows != other.Rows || Columns != other.Columns)
        {
            return false;
        }

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                if (!Equals(_elements[i, j], other._elements[i, j]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add((((ulong)(uint)Rows << 32) | (uint)Columns) * 0x6600AB570A7DF013UL); // the shape as one word
        foreach (var e in _elements)
        {
            h.Add(e);
        }

        return h.ToHashCode();
    }

    /// <summary>
    /// Creates a matrix from a 2D array of expressions
    /// </summary>
    public Matrix(Expression[,] elements)
    {
        if (elements == null)
        {
            throw new ArgumentNullException(nameof(elements));
        }

        Rows = elements.GetLength(0);
        Columns = elements.GetLength(1);

        if (Rows == 0 || Columns == 0)
        {
            throw new ArgumentException("Matrix must have at least one row and column");
        }

        _elements = (Expression[,])elements.Clone();
    }

    /// <summary>
    /// Creates a matrix from nested arrays (rows)
    /// </summary>
    public Matrix(Expression[][] rows) : this(ConvertToArray2D(rows)) { }

    /// <summary>
    /// The same entries as a generic <c>Matrix&lt;Expression&gt;</c>, which eliminates through
    /// <see cref="AxiomSharp.Core.Algebra.ExpressionField"/> (lossless, so the conversion is implicit).
    /// </summary>
    public static implicit operator Matrix<Expression>(Matrix m)
    {
        ArgumentNullException.ThrowIfNull(m);
        return m.Core;
    }

    /// <summary>A generic <c>Matrix&lt;Expression&gt;</c> as an expression node (explicit: the result joins expression trees).</summary>
    public static explicit operator Matrix(Matrix<Expression> m)
    {
        ArgumentNullException.ThrowIfNull(m);
        return new Matrix(m);
    }

    private static Expression[,] ConvertToArray2D(Expression[][] rows)
    {
        if (rows == null || rows.Length == 0)
        {
            throw new ArgumentException("Matrix must have at least one row");
        }

        int rowCount = rows.Length;
        int colCount = rows[0].Length;

        if (colCount == 0)
        {
            throw new ArgumentException("Matrix must have at least one column");
        }

        var result = new Expression[rowCount, colCount];

        for (int i = 0; i < rowCount; i++)
        {
            if (rows[i].Length != colCount)
            {
                throw new ArgumentException("All rows must have the same number of columns");
            }

            for (int j = 0; j < colCount; j++)
            {
                result[i, j] = rows[i][j] ?? Expression.Constant(Rational.Zero);
            }
        }

        return result;
    }

    /// <summary>
    /// Creates an identity matrix of size n×n
    /// </summary>
    public static Matrix Identity(int size)
    {
        if (size <= 0)
        {
            throw new ArgumentException("Size must be positive", nameof(size));
        }

        var elements = new Expression[size, size];

        for (int i = 0; i < size; i++)
        {
            for (int j = 0; j < size; j++)
            {
                elements[i, j] = i == j ? Expression.Constant(Rational.One) : Expression.Constant(Rational.Zero);
            }
        }

        return new Matrix(elements);
    }

    /// <summary>
    /// Creates a zero matrix of size m×n
    /// </summary>
    public static Matrix Zero(int rows, int columns)
    {
        if (rows <= 0 || columns <= 0)
        {
            throw new ArgumentException("Dimensions must be positive");
        }

        var elements = new Expression[rows, columns];

        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                elements[i, j] = Expression.Constant(Rational.Zero);
            }
        }

        return new Matrix(elements);
    }

    /// <summary>
    /// Creates a diagonal matrix from a vector of diagonal elements
    /// </summary>
    public static Matrix Diagonal(params Expression[] diagonalElements)
    {
        if (diagonalElements == null || diagonalElements.Length == 0)
        {
            throw new ArgumentException("Must provide at least one diagonal element");
        }

        int size = diagonalElements.Length;
        var elements = new Expression[size, size];

        for (int i = 0; i < size; i++)
        {
            for (int j = 0; j < size; j++)
            {
                elements[i, j] = i == j ? diagonalElements[i] : Expression.Constant(Rational.Zero);
            }
        }

        return new Matrix(elements);
    }

    /// <summary>
    /// Matrix addition: A + B
    /// </summary>
    public Matrix Add(Matrix other) => (Matrix)ExpressionMatrixKernel.Add(Core, other.Core);

    /// <summary>
    /// Asynchronously adds two matrices element-wise
    /// </summary>
    /// <param name="other">Matrix to add</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the matrix addition computation</returns>
    public async Task<Matrix> AddAsync(Matrix other, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var self = this;
        return await Task.Run(() => self.Add(other), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Matrix subtraction: A - B
    /// </summary>
    public Matrix Subtract(Matrix other) => (Matrix)ExpressionMatrixKernel.Subtract(Core, other.Core);

    /// <summary>
    /// Asynchronously subtracts two matrices element-wise
    /// </summary>
    /// <param name="other">Matrix to subtract</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the matrix subtraction computation</returns>
    public async Task<Matrix> SubtractAsync(Matrix other, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var self = this;
        return await Task.Run(() => self.Subtract(other), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Matrix multiplication: A × B
    /// Result[i,j] = Σ(k) A[i,k] * B[k,j]
    /// </summary>
    public Matrix Multiply(Matrix other) => (Matrix)ExpressionMatrixKernel.Multiply(Core, other.Core);

    /// <summary>
    /// Async matrix multiplication with cancellation support
    /// Useful for large matrices where computation may take significant time
    /// </summary>
    public async Task<Matrix> MultiplyAsync(Matrix other, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var self = this;
        return await Task.Run(() => self.Multiply(other), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Scalar multiplication: c × A
    /// </summary>
    public Matrix ScalarMultiply(Expression scalar) => (Matrix)ExpressionMatrixKernel.Scale(Core, scalar);

    /// <summary>
    /// Asynchronously multiplies the matrix by a scalar value
    /// </summary>
    /// <param name="scalar">Scalar to multiply by</param>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the scalar multiplication computation</returns>
    public async Task<Matrix> ScalarMultiplyAsync(Expression scalar, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var self = this;
        return await Task.Run(() => self.ScalarMultiply(scalar), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Matrix transposition: A^T
    /// </summary>
    public Matrix Transpose() => (Matrix)ExpressionMatrixKernel.Transpose(Core);

    /// <summary>
    /// Asynchronously computes the transpose of the matrix
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the matrix transpose computation</returns>
    public async Task<Matrix> TransposeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var self = this;
        return await Task.Run(() => self.Transpose(), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Checks if this is a square matrix (m = n)
    /// </summary>
    public bool IsSquare => Rows == Columns;

    /// <summary>
    /// Checks if this is a diagonal matrix
    /// </summary>
    public bool IsDiagonal
    {
        get
        {
            if (!IsSquare)
            {
                return false;
            }

            for (int i = 0; i < Rows; i++)
            {
                for (int j = 0; j < Columns; j++)
                {
                    if (i != j && !Exact.IsZero(this[i, j]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Checks if this is an identity matrix
    /// </summary>
    public bool IsIdentity
    {
        get
        {
            if (!IsSquare)
            {
                return false;
            }

            for (int i = 0; i < Rows; i++)
            {
                for (int j = 0; j < Columns; j++)
                {
                    var expected = i == j ? Expression.Constant(Rational.One) : Expression.Constant(Rational.Zero);
                    if (!Exact.IsEqual(this[i, j], expected))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Checks if this is a symmetric matrix: A = A^T
    /// </summary>
    public bool IsSymmetric
    {
        get
        {
            if (!IsSquare)
            {
                return false;
            }

            for (int i = 0; i < Rows; i++)
            {
                for (int j = i + 1; j < Columns; j++)
                {
                    if (!Exact.IsEqual(this[i, j], this[j, i]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Matrix trace (sum of diagonal elements) - only for square matrices
    /// </summary>
    public Expression Trace
    {
        get
        {
            if (!IsSquare)
            {
                throw new InvalidOperationException("Trace is only defined for square matrices");
            }

            return MatrixOperations.Trace(Core);
        }
    }

    /// <summary>
    /// Calculate determinant using Laplace expansion (cofactor expansion)
    /// </summary>
    /// <remarks>
    /// Cofactor expansion $\det A = \sum_j (-1)^{j} a_{0j} \det A_{0j}$ for $n \le 4$ (an unsimplified expression tree; call <c>Simplify()</c> or <c>Evaluate</c>);
    /// from $n = 5$ on the division-free <see cref="Berkowitz"/> algorithm with $O(n^4)$ entry operations (expanded result).
    /// </remarks>
    public Expression Determinant => MatrixOperations.Determinant(Core);

    /// <summary>
    /// Asynchronously computes the determinant of the matrix using Laplace expansion
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the determinant computation</returns>
    public async Task<Expression> DeterminantAsync(CancellationToken cancellationToken = default)
    {
        if (!IsSquare)
        {
            throw new InvalidOperationException("Determinant is only defined for square matrices");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var self = this;
        return await Task.Run(() => self.Determinant, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Calculate inverse matrix using adjugate method
    /// A^(-1) = (1/det(A)) * adj(A)
    /// </summary>
    /// <remarks>
    /// Computes $A^{-1} = \frac{1}{\det A}\operatorname{adj}(A)$. Singularity is detected only when the determinant is a constant that evaluates to zero; a symbolic determinant is not checked.
    /// </remarks>
    public Matrix Inverse => (Matrix)ExpressionMatrixKernel.Inverse(Core);
    /// <summary>
    /// Asynchronously computes the inverse of the matrix
    /// </summary>
    /// <param name="cancellationToken">Cancellation token for long-running operations</param>
    /// <returns>Task representing the matrix inversion computation</returns>
    public async Task<Matrix> InverseAsync(CancellationToken cancellationToken = default)
    {
        if (!IsSquare)
        {
            throw new InvalidOperationException("Inverse is only defined for square matrices");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var self = this;
        return await Task.Run(() => self.Inverse, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Calculate rank of matrix (number of linearly independent rows/columns)
    /// </summary>
    /// <remarks>
    /// The number of pivots of Gaussian elimination (see <see cref="LinearSystems.Rank(Matrix, EvaluationContext?)"/>); exact for rational entries.
    /// For symbolic entries the pivots are tested after simplification, i.e. the generic rank is returned.
    /// </remarks>
    public Expression Rank => Expression.Constant(new Rational(LinearSystems.Rank(this)));

    /// <summary>
    /// Matrix with row <paramref name="excludeRow"/> and column <paramref name="excludeColumn"/> removed, i.e. the minor submatrix $A_{ij}$ whose determinant is the minor $M_{ij}$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The matrix has at most one row or column.</exception>
    public Matrix GetSubmatrix(int excludeRow, int excludeColumn) => (Matrix)Core.GetSubmatrix(excludeRow, excludeColumn);

    /// <summary>
    /// Get a specific row as a vector
    /// </summary>
    public Vector GetRow(int row)
    {
        if (row < 0 || row >= Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        var elements = new Expression[Columns];
        for (int j = 0; j < Columns; j++)
        {
            elements[j] = this[row, j];
        }

        return new Vector(elements);
    }

    /// <summary>
    /// Get a specific column as a vector
    /// </summary>
    public Vector GetColumn(int column)
    {
        if (column < 0 || column >= Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(column));
        }

        var elements = new Expression[Rows];
        for (int i = 0; i < Rows; i++)
        {
            elements[i] = this[i, column];
        }

        return new Vector(elements);
    }

    // Operator overloads for natural mathematical syntax
    /// <summary>
    /// Entrywise sum $A + B$; see <see cref="Add(Matrix)"/>.
    /// </summary>
    public static Matrix operator +(Matrix left, Matrix right) => left.Add(right);
    /// <summary>
    /// Entrywise difference $A - B$; see <see cref="Subtract(Matrix)"/>.
    /// </summary>
    public static Matrix operator -(Matrix left, Matrix right) => left.Subtract(right);
    /// <summary>
    /// Matrix product $AB$ with $(AB)_{ik} = \sum_j a_{ij} b_{jk}$; see <see cref="Multiply(Matrix)"/>.
    /// </summary>
    public static Matrix operator *(Matrix left, Matrix right) => left.Multiply(right);
    /// <summary>
    /// Scalar multiple $\lambda A$.
    /// </summary>
    public static Matrix operator *(Expression scalar, Matrix matrix) => matrix.ScalarMultiply(scalar);
    /// <summary>
    /// Scalar multiple $A \lambda$.
    /// </summary>
    public static Matrix operator *(Matrix matrix, Expression scalar) => matrix.ScalarMultiply(scalar);

    /// <summary>
    /// Matrix-vector multiplication: A × v
    /// Result is a vector where result[i] = Σ(j) A[i,j] * v[j]
    /// </summary>
    public static Vector operator *(Matrix matrix, Vector vector)
    {
        if (matrix.Columns != vector.Dimension)
        {
            throw new ArgumentException($"Cannot multiply matrix and vector: {matrix.Rows}×{matrix.Columns} × {vector.Dimension}. Inner dimensions must match.");
        }

        var result = new Expression[matrix.Rows];

        for (int i = 0; i < matrix.Rows; i++)
        {
            Expression sum = Expression.Constant(Rational.Zero);

            for (int j = 0; j < matrix.Columns; j++)
            {
                sum = sum + matrix[i, j] * vector[j];
            }

            result[i] = sum;
        }

        return new Vector(result);
    }

    /// <summary>
    /// Evaluates to the trace $\operatorname{tr}(A) = \sum_i a_{ii}$ for a square matrix and to the sum of all entries otherwise.
    /// This is a scalar stand-in required by the <see cref="Expression"/> contract, not a matrix-valued evaluation.
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // For matrices, evaluation could return determinant or trace
        // Here we return trace for simplicity
        if (IsSquare)
        {
            return Trace.Evaluate(variables);
        }

        // For non-square matrices, return the sum of all elements
        Expression sum = Expression.Constant(Rational.Zero);
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                sum = sum + this[i, j];
            }
        }
        return sum.Evaluate(variables);
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        var variables = ImmutableHashSet<string>.Empty;

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                variables = variables.Union(_elements[i, j].GetVariables());
            }
        }

        return variables;
    }

    /// <inheritdoc/>
    public override bool IsConstant
    {
        get
        {
            for (int i = 0; i < Rows; i++)
            {
                for (int j = 0; j < Columns; j++)
                {
                    if (!this[i, j].IsConstant)
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }
    /// <summary>
    /// Simplifies every entry; returns this instance if no entry changed.
    /// </summary>
    public override Expression Simplify()
    {
        var simplified = new Expression[Rows, Columns];
        bool changed = false;

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                simplified[i, j] = _elements[i, j].Simplify();
                if (!ReferenceEquals(simplified[i, j], _elements[i, j]))
                {
                    changed = true;
                }
            }
        }

        return changed ? new Matrix(simplified) : this;
    }

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplified = new Expression[Rows, Columns];

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                simplified[i, j] = _elements[i, j].Simplify();
            }
        }

        return new Matrix(simplified);
    }

    /// <summary>
    /// Compact nested-bracket form such as <c>[[1, 2], [3, 4]]</c>.
    /// </summary>
    public override string ToString(string? format, IFormatProvider? formatProvider)
    {
        var sb = new StringBuilder();
        sb.Append('[');

        for (int i = 0; i < Rows; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.Append('[');

            for (int j = 0; j < Columns; j++)
            {
                if (j > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(_elements[i, j].ToString(format, formatProvider));
            }

            sb.Append(']');
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// Visitor dispatch. Matrices have no visitor method in <c>IExpressionVisitor&lt;T&gt;</c>, so this returns <c>default</c> (see Limitations in the module page).
    /// </summary>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
    {
        // For now, return default since we don't have a proper visitor implementation
        // This would need to be extended with a proper visitor pattern
        return default(T)!;
    }

    /// <summary>Format-neutral tree (matrix); each entry as printed by its own <c>ToLatex()</c>.</summary>
    public new AxiomSharp.Core.Notation.MathNode ToMathNode()
    {
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<AxiomSharp.Core.Notation.MathNode>>();
        for (int i = 0; i < Rows; i++)
        {
            var row = ImmutableArray.CreateBuilder<AxiomSharp.Core.Notation.MathNode>();
            for (int j = 0; j < Columns; j++)
            {
                row.Add(LatexFormatter.ToMathNode(_elements[i, j]));
            }

            rows.Add(row.ToImmutable());
        }
        return new AxiomSharp.Core.Notation.MathTable(rows.ToImmutable());
    }

    /// <summary>LaTeX <c>pmatrix</c> (matrix).</summary>
    public new string ToLatex() => ToMathNode().ToLatex();

    /// <summary>Typst <c>mat(...)</c> (matrix), the content between <c>$ … $</c>.</summary>
    public new string ToTypst() => ToMathNode().ToTypst();

    /// <summary>Presentation MathML: a complete <c>&lt;math&gt;</c> element with an <c>&lt;mtable&gt;</c> in parentheses.</summary>
    public new string ToMathMl(bool display = false) => ToMathNode().ToMathMl(display);

    /// <summary>
    /// Multi-line text form listing the dimensions and each row.
    /// </summary>
    public override string ToString() => ExpressionMatrixParity.Format(Core);

    /// <summary>
    /// Creates a matrix from a string representation for convenience
    /// Example: "[[1, 2], [3, 4]]"; entries may be integers, fractions (<c>1/3</c>) or decimals (<c>2.5</c>), all parsed exactly.
    /// </summary>
    public static new Matrix Parse(string matrixString) => (Matrix)ExpressionMatrixParity.ParseCore(matrixString);
}

/// <summary>
/// Vector implementation as a special case of matrix (n×1 or 1×n)
/// </summary>
[CollectionBuilder(typeof(Vector), nameof(Create))]
public record Vector : Expression, IEnumerable<Expression>
{
    /// <summary>Collection-expression support: <c>Vector v = [1, 2, 3];</c></summary>
    public static Vector Create(ReadOnlySpan<Expression> elements) => new(elements.ToArray());

    /// <summary>The components in order.</summary>
    public IEnumerator<Expression> GetEnumerator() => ((IEnumerable<Expression>)_elements).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Tuple literal: <c>Vector v = (1, 2);</c></summary>
    public static implicit operator Vector((Expression X, Expression Y) t) => new(t.X, t.Y);

    /// <summary>Tuple literal: <c>Vector v = (1, 2, 3);</c></summary>
    public static implicit operator Vector((Expression X, Expression Y, Expression Z) t) => new(t.X, t.Y, t.Z);

    /// <summary>A four-dimensional vector from a tuple: <c>Vector v = (1, 2, 3, 4);</c></summary>
    public static implicit operator Vector((Expression X, Expression Y, Expression Z, Expression W) t) => new(t.X, t.Y, t.Z, t.W);

    /// <summary>A five-dimensional vector from a tuple: <c>Vector v = (1, 2, 3, 4, 5);</c></summary>
    public static implicit operator Vector((Expression, Expression, Expression, Expression, Expression) t) => new(t.Item1, t.Item2, t.Item3, t.Item4, t.Item5);

    /// <summary>A six-dimensional vector from a tuple: <c>Vector v = (1, 2, 3, 4, 5, 6);</c></summary>
    public static implicit operator Vector((Expression, Expression, Expression, Expression, Expression, Expression) t) => new(t.Item1, t.Item2, t.Item3, t.Item4, t.Item5, t.Item6);

    /// <summary>A seven-dimensional vector from a tuple: <c>Vector v = (1, 2, 3, 4, 5, 6, 7);</c></summary>
    public static implicit operator Vector((Expression, Expression, Expression, Expression, Expression, Expression, Expression) t) =>
        new(t.Item1, t.Item2, t.Item3, t.Item4, t.Item5, t.Item6, t.Item7);

    /// <summary>Deconstructs a 2-vector: <c>var (x, y) = v;</c></summary>
    public void Deconstruct(out Expression x, out Expression y)
    {
        if (Dimension != 2)
        {
            throw new InvalidOperationException("Deconstruct(2) needs a 2-vector");
        }

        x = _elements[0]; y = _elements[1];
    }

    /// <summary>Deconstructs a 3-vector: <c>var (x, y, z) = v;</c></summary>
    public void Deconstruct(out Expression x, out Expression y, out Expression z)
    {
        if (Dimension != 3)
        {
            throw new InvalidOperationException("Deconstruct(3) needs a 3-vector");
        }

        x = _elements[0]; y = _elements[1]; z = _elements[2];
    }

    /// <summary>Dot product (short form of <see cref="DotProduct"/>); same as <c>u * v</c>.</summary>
    public Expression Dot(Vector other) => DotProduct(other);

    /// <summary>Cross product (short form of <see cref="CrossProduct"/>).</summary>
    public Vector Cross(Vector other) => CrossProduct(other);

    private readonly Expression[] _elements;

    /// <summary>
    /// Number of components
    /// </summary>
    public int Dimension { get; }

    /// <summary>
    /// Gets component at index i (0-indexed)
    /// </summary>
    public Expression this[int index] => _elements[index];

    /// <summary>The components as a read-only view of the vector's own storage (no copy).</summary>
    public ImmutableArray<Expression> Elements => ImmutableCollectionsMarshal.AsImmutableArray(_elements);

    /// <summary>Structural equality like every expression node: same dimension and equal components.</summary>
    public virtual bool Equals(Vector? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || EqualityContract != other.EqualityContract || Dimension != other.Dimension)
        {
            return false;
        }

        for (int i = 0; i < Dimension; i++)
        {
            if (!Equals(_elements[i], other._elements[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(Dimension);
        foreach (var e in _elements)
        {
            h.Add(e);
        }

        return h.ToHashCode();
    }

    /// <summary>
    /// Creates a vector from an array of expressions
    /// </summary>
    public Vector(params Expression[] elements)
    {
        if (elements == null || elements.Length == 0)
        {
            throw new ArgumentException("Vector must have at least one element");
        }

        _elements = (Expression[])elements.Clone();
        Dimension = _elements.Length;
    }

    /// <summary>
    /// Creates a zero vector of specified dimension
    /// </summary>
    public static Vector Zero(int dimension)
    {
        if (dimension <= 0)
        {
            throw new ArgumentException("Dimension must be positive");
        }

        var elements = new Expression[dimension];
        for (int i = 0; i < dimension; i++)
        {
            elements[i] = Expression.Constant(Rational.Zero);
        }

        return new Vector(elements);
    }

    /// <summary>
    /// Creates a unit vector with 1 at specified position
    /// </summary>
    public static Vector Unit(int dimension, int position)
    {
        if (dimension <= 0 || position < 0 || position >= dimension)
        {
            throw new ArgumentException("Invalid dimension or position");
        }

        var elements = new Expression[dimension];
        for (int i = 0; i < dimension; i++)
        {
            elements[i] = i == position ? Expression.Constant(Rational.One) : Expression.Constant(Rational.Zero);
        }

        return new Vector(elements);
    }

    /// <summary>
    /// Vector addition: u + v
    /// </summary>
    public Vector Add(Vector other)
    {
        if (Dimension != other.Dimension)
        {
            throw new ArgumentException($"Cannot add vectors of different dimensions: {Dimension} vs {other.Dimension}");
        }

        var result = new Expression[Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            result[i] = this[i] + other[i];
        }

        return new Vector(result);
    }

    /// <summary>
    /// Vector subtraction: u - v
    /// </summary>
    public Vector Subtract(Vector other)
    {
        if (Dimension != other.Dimension)
        {
            throw new ArgumentException($"Cannot subtract vectors of different dimensions: {Dimension} vs {other.Dimension}");
        }

        var result = new Expression[Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            result[i] = this[i] - other[i];
        }

        return new Vector(result);
    }

    /// <summary>
    /// Scalar multiplication: c × v
    /// </summary>
    public Vector ScalarMultiply(Expression scalar)
    {
        var result = new Expression[Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            result[i] = scalar * this[i];
        }

        return new Vector(result);
    }

    /// <summary>
    /// Dot product (scalar product): u · v = Σ(ui × vi)
    /// </summary>
    public Expression DotProduct(Vector other)
    {
        if (Dimension != other.Dimension)
        {
            throw new ArgumentException($"Cannot compute dot product of vectors with different dimensions: {Dimension} vs {other.Dimension}");
        }

        Expression sum = Expression.Constant(Rational.Zero);
        for (int i = 0; i < Dimension; i++)
        {
            sum = sum + this[i] * other[i];
        }

        return sum;
    }

    /// <summary>
    /// Cross product (vector product): u × v - only for 3D vectors
    /// Result: (u₂v₃ - u₃v₂, u₃v₁ - u₁v₃, u₁v₂ - u₂v₁)
    /// </summary>
    public Vector CrossProduct(Vector other)
    {
        if (Dimension != 3 || other.Dimension != 3)
        {
            throw new InvalidOperationException("Cross product is only defined for 3D vectors");
        }

        var x = this[1] * other[2] - this[2] * other[1];
        var y = this[2] * other[0] - this[0] * other[2];
        var z = this[0] * other[1] - this[1] * other[0];

        return new Vector(x, y, z);
    }

    /// <summary>
    /// Vector magnitude (length): |v| = √(Σ vi²)
    /// </summary>
    public Expression Magnitude
    {
        get
        {
            Expression sumOfSquares = Expression.Constant(Rational.Zero);
            for (int i = 0; i < Dimension; i++)
            {
                sumOfSquares = sumOfSquares + this[i] * this[i];
            }

            return new FunctionExpression(KnownFunctions.Sqrt, sumOfSquares);
        }
    }

    /// <summary>
    /// Normalized vector (unit vector): v/|v|
    /// </summary>
    public Vector Normalize()
    {
        var magnitude = Magnitude;
        return ScalarMultiply(Expression.Constant(Rational.One) / magnitude);
    }

    /// <summary>
    /// Convert vector to column matrix (n×1)
    /// </summary>
    public Matrix ToColumnMatrix()
    {
        var elements = new Expression[Dimension, 1];
        for (int i = 0; i < Dimension; i++)
        {
            elements[i, 0] = this[i];
        }

        return new Matrix(elements);
    }

    /// <summary>
    /// Convert vector to row matrix (1×n)
    /// </summary>
    public Matrix ToRowMatrix()
    {
        var elements = new Expression[1, Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            elements[0, i] = this[i];
        }

        return new Matrix(elements);
    }

    // Operator overloads
    /// <summary>
    /// Component-wise sum $\mathbf{u} + \mathbf{v}$.
    /// </summary>
    public static Vector operator +(Vector left, Vector right) => left.Add(right);
    /// <summary>
    /// Component-wise difference $\mathbf{u} - \mathbf{v}$.
    /// </summary>
    public static Vector operator -(Vector left, Vector right) => left.Subtract(right);
    /// <summary>
    /// Negation $-\mathbf{v}$.
    /// </summary>
    public static Vector operator -(Vector vector) => vector.ScalarMultiply(Expression.Constant(new Rational(-1)));
    /// <summary>
    /// Scalar multiple $\lambda \mathbf{v}$.
    /// </summary>
    public static Vector operator *(Expression scalar, Vector vector) => vector.ScalarMultiply(scalar);
    /// <summary>
    /// Scalar multiple $\mathbf{v} \lambda$.
    /// </summary>
    public static Vector operator *(Vector vector, Expression scalar) => vector.ScalarMultiply(scalar);
    /// <summary>
    /// Scalar (dot) product $\mathbf{u} \cdot \mathbf{v} = \sum_i u_i v_i$; see <see cref="DotProduct(Vector)"/>.
    /// </summary>
    public static Expression operator *(Vector left, Vector right) => left.DotProduct(right);

    /// <summary>
    /// Evaluates to the Euclidean length $|\mathbf{v}|$ of the vector.
    /// This needs a square root and therefore always throws <see cref="NotSupportedException"/> (Core cannot evaluate <c>sqrt</c>).
    /// </summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // Return magnitude for evaluation
        return Magnitude.Evaluate(variables);
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        var variables = ImmutableHashSet<string>.Empty;

        foreach (var component in _elements)
        {
            variables = variables.Union(component.GetVariables());
        }

        return variables;
    }

    /// <inheritdoc/>
    public override bool IsConstant => _elements.All(e => e.IsConstant);
    /// <summary>
    /// Simplifies every component.
    /// </summary>
    public override Expression Simplify()
    {
        var simplified = new Expression[Dimension];
        bool changed = false;

        for (int i = 0; i < Dimension; i++)
        {
            simplified[i] = _elements[i].Simplify();
            if (!ReferenceEquals(simplified[i], _elements[i]))
            {
                changed = true;
            }
        }

        return changed ? new Vector(simplified) : this;
    }

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplified = new Expression[Dimension];

        for (int i = 0; i < Dimension; i++)
        {
            simplified[i] = _elements[i].Simplify();
        }

        return new Vector(simplified);
    }

    /// <summary>
    /// Compact tuple-like text form of the components.
    /// </summary>
    public override string ToString(string? format, IFormatProvider? formatProvider)
    {
        var sb = new StringBuilder();
        sb.Append('[');

        for (int i = 0; i < Dimension; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.Append(_elements[i].ToString(format, formatProvider));
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// Visitor dispatch for vectors (see Limitations in the module page).
    /// </summary>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
    {
        // For now, return default since we don't have a proper visitor implementation
        // This would need to be extended with a proper visitor pattern
        return default(T)!;
    }

    /// <summary>Format-neutral tree (column vector as a one-column matrix); each entry as printed by its own <c>ToLatex()</c>.</summary>
    public new AxiomSharp.Core.Notation.MathNode ToMathNode()
    {
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<AxiomSharp.Core.Notation.MathNode>>();
        for (int i = 0; i < _elements.Length; i++)
        {
            var row = ImmutableArray.CreateBuilder<AxiomSharp.Core.Notation.MathNode>();
            for (int j = 0; j < 1; j++)
            {
                row.Add(LatexFormatter.ToMathNode(_elements[i]));
            }

            rows.Add(row.ToImmutable());
        }
        return new AxiomSharp.Core.Notation.MathTable(rows.ToImmutable());
    }

    /// <summary>LaTeX <c>pmatrix</c> (column vector as a one-column matrix).</summary>
    public new string ToLatex() => ToMathNode().ToLatex();

    /// <summary>Typst <c>mat(...)</c> (column vector as a one-column matrix), the content between <c>$ … $</c>.</summary>
    public new string ToTypst() => ToMathNode().ToTypst();

    /// <summary>Presentation MathML: a complete <c>&lt;math&gt;</c> element with an <c>&lt;mtable&gt;</c> in parentheses.</summary>
    public new string ToMathMl(bool display = false) => ToMathNode().ToMathMl(display);

    /// <summary>
    /// Text form of the vector.
    /// </summary>
    public override string ToString()
    {
        return $"[{string.Join(", ", _elements.Select(e => e.ToString()))}]";
    }
}

/// <summary>
/// Visitor interface for linear algebra expressions
/// </summary>
public interface ILinearAlgebraVisitor
{
    /// <summary>
    /// Visits a <see cref="Matrix"/> node.
    /// </summary>
    Expression VisitMatrix(Matrix matrix);
    /// <summary>
    /// Visits a <see cref="Vector"/> node.
    /// </summary>
    Expression VisitVector(Vector vector);
}
