#nullable enable

using System.Collections;
using System.Collections.Immutable;
using System.Numerics;
using System.Numerics.Tensors;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.LinearAlgebra;

/// <summary>Collection-expression support of <see cref="Matrix{TElement}"/>: <c>Matrix&lt;Rational&gt; m = [[1, 2], [3, 4]];</c>.</summary>
public static class MatrixBuilder
{
    /// <summary>Builds a matrix from its rows (all of the same length).</summary>
    public static Matrix<TElement> Create<TElement>(ReadOnlySpan<Vector<TElement>> rows)
        where TElement : IAdditionOperators<TElement, TElement, TElement>, ISubtractionOperators<TElement, TElement, TElement>,
            IMultiplyOperators<TElement, TElement, TElement>, IUnaryNegationOperators<TElement, TElement>,
            IAdditiveIdentity<TElement, TElement>, IMultiplicativeIdentity<TElement, TElement>, IEqualityOperators<TElement, TElement, bool>
    {
        if (rows.IsEmpty)
        {
            throw new ArgumentException("A matrix needs at least one row.", nameof(rows));
        }

        int n = rows[0].Dimension;
        var data = new TElement[rows.Length * n];
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Dimension != n)
            {
                throw new ArgumentException("All rows must have the same length.", nameof(rows));
            }

            rows[i].AsSpan().CopyTo(data.AsSpan(i * n, n));
        }
        return Matrix<TElement>.Wrap(rows.Length, n, data);
    }
}

/// <summary>Collection-expression support of <see cref="Vector{TElement}"/>: <c>Vector&lt;Rational&gt; v = [1, 2, 3];</c>.</summary>
public static class VectorBuilder
{
    /// <summary>Builds a vector from its components.</summary>
    public static Vector<TElement> Create<TElement>(ReadOnlySpan<TElement> elements)
        where TElement : IAdditionOperators<TElement, TElement, TElement>, ISubtractionOperators<TElement, TElement, TElement>,
            IMultiplyOperators<TElement, TElement, TElement>, IUnaryNegationOperators<TElement, TElement>,
            IAdditiveIdentity<TElement, TElement>, IMultiplicativeIdentity<TElement, TElement>, IEqualityOperators<TElement, TElement, bool>
        => Vector<TElement>.Wrap(elements.ToArray());
}

/// <summary>
/// A dense matrix over any ring <typeparamref name="TElement"/> (anything with <c>+ - *</c>, the identities and equality:
/// <c>int</c>, <see cref="Integer"/>, <see cref="Rational"/>, <c>double</c>, <see cref="GF{TModulus}"/>, ...), immutable, stored
/// row-major in one array. Ring operations (<c>+ - *</c>, <see cref="Transpose"/>, <see cref="Pow"/>, <see cref="Trace"/>)
/// are members. Operations that need division (<c>Det</c>, <c>Inverse()</c>, <c>Rank</c>, <c>Rref()</c>, <c>Solve</c>,
/// <c>NullSpace()</c>) are extension members that find the field witness from the element type
/// (<see cref="IFieldElement{TSelf}"/>, <c>double</c>/<c>float</c> through <see cref="ApproxField{T}"/>, integer types for
/// <c>Det</c> by Bareiss); the witness-taking forms <c>Determinant&lt;TField&gt;()</c> etc. are members for every other field
/// (<see cref="FieldOf{T}"/> for <c>decimal</c> or <c>Complex</c>, or your own).
/// </summary>
/// <remarks>
/// The symbolic case (entries are <see cref="Expression"/>) is the non-generic <see cref="Matrix"/>; the two are separate
/// types because <see cref="Expression"/> has no additive identity. Convert with <see cref="Matrix.ToRationalMatrix"/> and
/// <c>MatrixConversions.ToSymbolic</c>.
/// </remarks>
/// <typeparam name="TElement">The entry type.</typeparam>
[CollectionBuilder(typeof(MatrixBuilder), nameof(MatrixBuilder.Create))]
public sealed class Matrix<TElement> : IEquatable<Matrix<TElement>>, IEnumerable<Vector<TElement>>, IMathFormattable
    where TElement : IAdditionOperators<TElement, TElement, TElement>, ISubtractionOperators<TElement, TElement, TElement>,
        IMultiplyOperators<TElement, TElement, TElement>, IUnaryNegationOperators<TElement, TElement>,
        IAdditiveIdentity<TElement, TElement>, IMultiplicativeIdentity<TElement, TElement>, IEqualityOperators<TElement, TElement, bool>
{
    private readonly TElement[] _d;

    /// <summary>Number of rows.</summary>
    public int Rows { get; }

    /// <summary>Number of columns.</summary>
    public int Columns { get; }

    private Matrix(int rows, int columns, TElement[] data)
    {
        Rows = rows;
        Columns = columns;
        _d = data;
    }

    internal static Matrix<TElement> Wrap(int rows, int columns, TElement[] data) => new(rows, columns, data);

    internal static TElement[] ZeroArray(int length)
    {
        var a = new TElement[length];
        if (length > 0)
        {
            Array.Fill(a, TElement.AdditiveIdentity);
        }

        return a;
    }

    /// <summary>The zero matrix of the given size.</summary>
    public Matrix(int rows, int columns)
    {
        if (rows < 0 || columns < 0)
        {
            throw new ArgumentOutOfRangeException(rows < 0 ? nameof(rows) : nameof(columns));
        }

        Rows = rows;
        Columns = columns;
        _d = ZeroArray(rows * columns);
    }

    /// <summary>A matrix holding a copy of the two-dimensional array.</summary>
    public Matrix(TElement[,] data)
    {
        Rows = data.GetLength(0);
        Columns = data.GetLength(1);
        _d = new TElement[Rows * Columns];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                _d[i * Columns + j] = data[i, j];
            }
        }
    }

    /// <summary>A matrix from <paramref name="rows"/> * <paramref name="columns"/> row-major entries (copied).</summary>
    public static Matrix<TElement> Create(int rows, int columns, ReadOnlySpan<TElement> rowMajor)
    {
        if (rowMajor.Length != rows * columns)
        {
            throw new ArgumentException("Entry count must be rows * columns.", nameof(rowMajor));
        }

        return new(rows, columns, rowMajor.ToArray());
    }

    /// <summary>A matrix from row arrays: <c>Matrix&lt;int&gt;.FromRows([1, 2], [3, 4])</c>.</summary>
    public static Matrix<TElement> FromRows(params TElement[][] rows)
    {
        if (rows.Length == 0)
        {
            throw new ArgumentException("A matrix needs at least one row.", nameof(rows));
        }

        int n = rows[0].Length;
        var d = new TElement[rows.Length * n];
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Length != n)
            {
                throw new ArgumentException("All rows must have the same length.", nameof(rows));
            }

            rows[i].CopyTo(d, i * n);
        }
        return new(rows.Length, n, d);
    }

    /// <summary>The matrix with entries <c>f(i, j)</c>: <c>Matrix&lt;Rational&gt;.FromFunction(2, 2, (i, j) =&gt; i + j)</c>.</summary>
    public static Matrix<TElement> FromFunction(int rows, int columns, Func<int, int, TElement> f)
    {
        if (rows < 0 || columns < 0)
        {
            throw new ArgumentOutOfRangeException(rows < 0 ? nameof(rows) : nameof(columns));
        }

        var d = new TElement[rows * columns];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < columns; j++)
            {
                d[i * columns + j] = f(i, j);
            }
        }

        return new(rows, columns, d);
    }

    /// <summary>The identity matrix $I_n$.</summary>
    public static Matrix<TElement> Identity(int size)
    {
        var m = new Matrix<TElement>(size, size);
        for (int i = 0; i < size; i++)
        {
            m._d[i * size + i] = TElement.MultiplicativeIdentity;
        }

        return m;
    }

    /// <summary>The zero matrix.</summary>
    public static Matrix<TElement> Zero(int rows, int columns) => new(rows, columns);

    /// <summary>The diagonal matrix with the given diagonal.</summary>
    public static Matrix<TElement> Diagonal(params ReadOnlySpan<TElement> diagonal)
    {
        int n = diagonal.Length;
        var m = new Matrix<TElement>(n, n);
        for (int i = 0; i < n; i++)
        {
            m._d[i * n + i] = diagonal[i];
        }

        return m;
    }

    /// <summary>The entry $a_{ij}$ (zero-based).</summary>
    public TElement this[int row, int column]
    {
        get
        {
            if ((uint)row >= (uint)Rows || (uint)column >= (uint)Columns)
            {
                throw new IndexOutOfRangeException();
            }

            return _d[row * Columns + column];
        }
    }

    /// <summary>The entry at indices that may count from the end, e.g. <c>m[^1, ^1]</c>.</summary>
    public TElement this[Index row, Index column] => this[row.GetOffset(Rows), column.GetOffset(Columns)];

    /// <summary>A row or a part of it, e.g. <c>m[0, ..]</c>.</summary>
    public Vector<TElement> this[Index row, Range columns]
    {
        get
        {
            int i = row.GetOffset(Rows);
            if ((uint)i >= (uint)Rows)
            {
                throw new IndexOutOfRangeException();
            }

            var (start, length) = columns.GetOffsetAndLength(Columns);
            return Vector<TElement>.Wrap(_d.AsSpan(i * Columns + start, length).ToArray());
        }
    }

    /// <summary>A column or a part of it, e.g. <c>m[.., 0]</c>.</summary>
    public Vector<TElement> this[Range rows, Index column]
    {
        get
        {
            int j = column.GetOffset(Columns);
            if ((uint)j >= (uint)Columns)
            {
                throw new IndexOutOfRangeException();
            }

            var (start, length) = rows.GetOffsetAndLength(Rows);
            var c = new TElement[length];
            for (int i = 0; i < length; i++)
            {
                c[i] = _d[(start + i) * Columns + j];
            }

            return Vector<TElement>.Wrap(c);
        }
    }

    /// <summary>A submatrix, e.g. <c>m[..2, 1..]</c>.</summary>
    public Matrix<TElement> this[Range rows, Range columns]
    {
        get
        {
            var (r, rowCount) = rows.GetOffsetAndLength(Rows);
            var (c, columnCount) = columns.GetOffsetAndLength(Columns);
            var m = new Matrix<TElement>(rowCount, columnCount);
            for (int i = 0; i < rowCount; i++)
            {
                _d.AsSpan((r + i) * Columns + c, columnCount).CopyTo(m._d.AsSpan(i * columnCount));
            }

            return m;
        }
    }

    /// <summary>The entries row-major without copying (for <see cref="TensorPrimitives"/> and <c>Tensor&lt;T&gt;</c>).</summary>
    public ReadOnlySpan<TElement> AsSpan() => _d;

    /// <summary>Row <paramref name="row"/> as a vector.</summary>
    public Vector<TElement> Row(int row)
    {
        if ((uint)row >= (uint)Rows)
        {
            throw new IndexOutOfRangeException();
        }

        return Vector<TElement>.Wrap(_d.AsSpan(row * Columns, Columns).ToArray());
    }

    /// <summary>Column <paramref name="column"/> as a vector.</summary>
    public Vector<TElement> Column(int column)
    {
        if ((uint)column >= (uint)Columns)
        {
            throw new IndexOutOfRangeException();
        }

        var c = new TElement[Rows];
        for (int i = 0; i < Rows; i++)
        {
            c[i] = _d[i * Columns + column];
        }

        return Vector<TElement>.Wrap(c);
    }

    /// <summary>True for a square matrix.</summary>
    public bool IsSquare => Rows == Columns;

    /// <summary>True when every entry equals the additive identity.</summary>
    public bool IsZero
    {
        get
        {
            foreach (var x in _d)
            {
                if (x != TElement.AdditiveIdentity)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <inheritdoc/>
    public IEnumerator<Vector<TElement>> GetEnumerator()
    {
        for (int i = 0; i < Rows; i++)
        {
            yield return Row(i);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Deconstruction into two rows.</summary>
    public void Deconstruct(out Vector<TElement> row1, out Vector<TElement> row2)
    {
        if (Rows != 2)
        {
            throw new InvalidOperationException("Matrix does not have exactly 2 rows.");
        }

        (row1, row2) = (Row(0), Row(1));
    }

    /// <summary>Deconstruction into three rows.</summary>
    public void Deconstruct(out Vector<TElement> row1, out Vector<TElement> row2, out Vector<TElement> row3)
    {
        if (Rows != 3)
        {
            throw new InvalidOperationException("Matrix does not have exactly 3 rows.");
        }

        (row1, row2, row3) = (Row(0), Row(1), Row(2));
    }

    private void RequireSameShape(Matrix<TElement> other)
    {
        if (Rows != other.Rows || Columns != other.Columns)
        {
            throw new ArgumentException($"Dimensions differ: {Rows}x{Columns} and {other.Rows}x{other.Columns}.");
        }
    }

    /// <summary>$A + B$.</summary>
    public Matrix<TElement> Add(Matrix<TElement> other)
    {
        RequireSameShape(other);
        var r = new TElement[_d.Length];
        TensorPrimitives.Add<TElement>(_d, other._d, r);
        return new(Rows, Columns, r);
    }

    /// <summary>$A - B$.</summary>
    public Matrix<TElement> Subtract(Matrix<TElement> other)
    {
        RequireSameShape(other);
        var r = new TElement[_d.Length];
        TensorPrimitives.Subtract<TElement>(_d, other._d, r);
        return new(Rows, Columns, r);
    }

    /// <summary>$-A$.</summary>
    public Matrix<TElement> Negate()
    {
        var r = new TElement[_d.Length];
        TensorPrimitives.Negate<TElement>(_d, r);
        return new(Rows, Columns, r);
    }

    /// <summary>$\lambda A$.</summary>
    public Matrix<TElement> ScalarMultiply(TElement scalar)
    {
        var r = new TElement[_d.Length];
        TensorPrimitives.Multiply<TElement>(_d, scalar, r);
        return new(Rows, Columns, r);
    }

    /// <summary>The product $AB$ (columns of $A$ = rows of $B$).</summary>
    /// <remarks>
    /// Rational matrices are multiplied in integers, with one common denominator per row of $A$ and per column of $B$ and one
    /// reduction per entry (in machine words while everything fits into 62 bits, else in <see cref="System.Numerics.BigInteger"/>
    /// or, for large matrices, by residues modulo several primes).
    /// If a common denominator is far larger than the entries of its row or column, the whole product is computed term by term.
    /// </remarks>
    public Matrix<TElement> Multiply(Matrix<TElement> other)
    {
        if (Columns != other.Rows)
        {
            throw new ArgumentException($"Cannot multiply {Rows}x{Columns} by {other.Rows}x{other.Columns}.");
        }

        int m = Rows, k = Columns, n = other.Columns;
        // rationals: integer dot products over one denominator per row and column; the loop below takes what does not fit
        if (typeof(TElement) == typeof(Rational)
            && RationalProduct.TryMultiply((Rational[])(object)_d, (Rational[])(object)other._d, m, k, n) is { } product)
        {
            return new(m, n, (TElement[])(object)product);
        }

        var c = ZeroArray(m * n);
        // i-k-j order: the inner loop is one contiguous row update c_i += a_ik * b_k, delegated to the BCL (SIMD for double/float/int/long).
        if (typeof(TElement) == typeof(double) || typeof(TElement) == typeof(float) || typeof(TElement) == typeof(int) || typeof(TElement) == typeof(long))
        {
            for (int i = 0; i < m; i++)
            {
                var ci = c.AsSpan(i * n, n);
                for (int t = 0; t < k; t++)
                {
                    TensorPrimitives.MultiplyAdd<TElement>(other._d.AsSpan(t * n, n), _d[i * k + t], ci, ci);
                }
            }
        }
        else
        {
            // Other types (Rational, Integer, GF, ...) have no SIMD path: a plain loop that skips zero entries
            // (the generic TensorPrimitives fallback was ~1.8x slower for Rational, see the benchmarks).
            var zero = TElement.AdditiveIdentity;
            var b = other._d;
            for (int i = 0; i < m; i++)
            {
                for (int t = 0; t < k; t++)
                {
                    var aik = _d[i * k + t];
                    if (aik == zero)
                    {
                        continue;
                    }

                    int bi = t * n, ci = i * n;
                    for (int j = 0; j < n; j++)
                    {
                        c[ci + j] += aik * b[bi + j];
                    }
                }
            }
        }
        return new(m, n, c);
    }

    /// <summary>The product $A v$.</summary>
    public Vector<TElement> Multiply(Vector<TElement> v)
    {
        if (Columns != v.Dimension)
        {
            throw new ArgumentException($"Cannot multiply {Rows}x{Columns} by a vector of dimension {v.Dimension}.");
        }

        var r = new TElement[Rows];
        for (int i = 0; i < Rows; i++)
        {
            r[i] = TensorPrimitives.Dot<TElement>(_d.AsSpan(i * Columns, Columns), v.AsSpan());
        }

        return Vector<TElement>.Wrap(r);
    }

    /// <summary>The transpose $A^T$.</summary>
    public Matrix<TElement> Transpose()
    {
        var r = new TElement[_d.Length];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                r[j * Rows + i] = _d[i * Columns + j];
            }
        }

        return new(Columns, Rows, r);
    }

    /// <summary>Short form of <see cref="Transpose"/>.</summary>
    public Matrix<TElement> T => Transpose();

    /// <summary>The trace of a square matrix.</summary>
    public TElement Trace
    {
        get
        {
            if (!IsSquare)
            {
                throw new InvalidOperationException("The trace needs a square matrix.");
            }

            var s = TElement.AdditiveIdentity;
            for (int i = 0; i < Rows; i++)
            {
                s += _d[i * Columns + i];
            }

            return s;
        }
    }

    /// <summary>$A^n$ by repeated squaring; for $n \lt 0$ the power $(A^{-1})^{-n}$ with the field of the element type <typeparamref name="TField"/>:
    /// <c>m.Pow&lt;ElementField&lt;GF&lt;P7&gt;&gt;&gt;(-2)</c>.</summary>
    /// <exception cref="InvalidOperationException">The matrix is not square, or singular for a negative exponent.</exception>
    public Matrix<TElement> Pow<TField>(int n) where TField : IFieldOps<TElement>
        => n >= 0 ? Pow(n) : Inverse<TField>().Pow(checked(-n));

    /// <summary>$A^n$ by repeated squaring. Negative exponents are supported for <c>Rational</c>, <c>double</c>, <c>float</c>, <c>decimal</c>, <c>Complex</c>
    /// and <c>Expression</c>; for other fields use <see cref="Pow{TField}(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The matrix is not square, or singular for a negative exponent.</exception>
    /// <exception cref="NotSupportedException">Negative exponent, and the element type is none of those above.</exception>
    public Matrix<TElement> Pow(int n)
    {
        if (!IsSquare)
        {
            throw new InvalidOperationException("Powers need a square matrix.");
        }

        if (n < 0)
        {
            object inverse = this switch
            {
                Matrix<Rational> q => q.Inverse(),
                Matrix<double> r => r.Inverse(),
                Matrix<float> f => f.Inverse(),
                Matrix<decimal> d => d.Inverse<FieldOf<decimal>>(),
                Matrix<Complex> c => c.Inverse(),
                Matrix<Expression> e => e.Inverse(),
                _ => throw new NotSupportedException($"A negative power needs a field: name it, as in m.Pow<TField>({n})."),
            };
            return ((Matrix<TElement>)inverse).Pow(checked(-n));
        }
        var result = Identity(Rows);
        var b = this;
        while (n > 0)
        {
            if ((n & 1) != 0)
            {
                result = result.Multiply(b);
            }

            n >>= 1;
            if (n > 0)
            {
                b = b.Multiply(b);
            }
        }
        return result;
    }

    /// <summary>Applies <paramref name="f"/> to every entry (e.g. a conversion <c>Matrix&lt;int&gt;</c> to <c>Matrix&lt;Rational&gt;</c>).</summary>
    public Matrix<TResult> Map<TResult>(Func<TElement, TResult> f)
        where TResult : IAdditionOperators<TResult, TResult, TResult>, ISubtractionOperators<TResult, TResult, TResult>,
            IMultiplyOperators<TResult, TResult, TResult>, IUnaryNegationOperators<TResult, TResult>,
            IAdditiveIdentity<TResult, TResult>, IMultiplicativeIdentity<TResult, TResult>, IEqualityOperators<TResult, TResult, bool>
    {
        var r = new TResult[_d.Length];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = f(_d[i]);
        }

        return Matrix<TResult>.Wrap(Rows, Columns, r);
    }

    // ---- Operators ----

    /// <summary>$A + B$.</summary>
    public static Matrix<TElement> operator +(Matrix<TElement> a, Matrix<TElement> b) => a.Add(b);
    /// <summary>$A - B$.</summary>
    public static Matrix<TElement> operator -(Matrix<TElement> a, Matrix<TElement> b) => a.Subtract(b);
    /// <summary>$-A$.</summary>
    public static Matrix<TElement> operator -(Matrix<TElement> a) => a.Negate();
    /// <summary>$AB$.</summary>
    public static Matrix<TElement> operator *(Matrix<TElement> a, Matrix<TElement> b) => a.Multiply(b);
    /// <summary>$A v$.</summary>
    public static Vector<TElement> operator *(Matrix<TElement> a, Vector<TElement> v) => a.Multiply(v);
    /// <summary>$\lambda A$.</summary>
    public static Matrix<TElement> operator *(TElement s, Matrix<TElement> a) => a.ScalarMultiply(s);
    /// <summary>$A \lambda$.</summary>
    public static Matrix<TElement> operator *(Matrix<TElement> a, TElement s) => a.ScalarMultiply(s);
    /// <summary>Entry-wise equality (shape and entries).</summary>
    public static bool operator ==(Matrix<TElement>? a, Matrix<TElement>? b) => a is null ? b is null : a.Equals(b);
    /// <summary>Entry-wise inequality.</summary>
    public static bool operator !=(Matrix<TElement>? a, Matrix<TElement>? b) => !(a == b);

    /// <inheritdoc/>
    public bool Equals(Matrix<TElement>? other)
    {
        if (other is null || Rows != other.Rows || Columns != other.Columns)
        {
            return false;
        }

        for (int i = 0; i < _d.Length; i++)
        {
            if (!(_d[i] == other._d[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Matrix<TElement> m && Equals(m);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(Rows);
        h.Add(Columns);
        foreach (var x in _d)
        {
            h.Add(x);
        }

        return h.ToHashCode();
    }

    /// <summary>The matrix as nested brackets, e.g. <c>[[1, 2], [3, 4]]</c> (the literal form).</summary>
    public override string ToString()
    {
        var sb = new StringBuilder("[");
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

                sb.Append(_d[i * Columns + j]);
            }
            sb.Append(']');
        }
        return sb.Append(']').ToString();
    }

    /// <summary>LaTeX <c>pmatrix</c> of the entries' <c>ToString()</c>.</summary>
    public string ToLatex()
    {
        var sb = new StringBuilder("\\begin{pmatrix}");
        for (int i = 0; i < Rows; i++)
        {
            if (i > 0)
            {
                sb.Append(" \\\\ ");
            }

            for (int j = 0; j < Columns; j++)
            {
                if (j > 0)
                {
                    sb.Append(" & ");
                }

                sb.Append(_d[i * Columns + j]);
            }
        }
        return sb.Append("\\end{pmatrix}").ToString();
    }

    // ---- Field algorithms with an explicit witness ----

    /// <summary>The determinant by Gaussian elimination over the field of <typeparamref name="TField"/>.</summary>
    /// <remarks>Rational matrices are eliminated fraction-free in integers, for this and the other field operations.</remarks>
    public TElement Determinant<TField>() where TField : IFieldOps<TElement>
    {
        if (!IsSquare)
        {
            throw new InvalidOperationException("The determinant needs a square matrix.");
        }

        int n = Rows;
        if (n == 0)
        {
            return TField.One;
        }

        using var work = new Scratch<TElement>(_d.Length);
        var a = work.Array;
        _d.CopyTo(a, 0);
        var pivots = new List<int>(n);
        Elimination.Run<TElement, TField>(a, n, n, n, false, pivots, out TElement det, out _);
        return pivots.Count < n ? TField.Zero : det;
    }

    /// <summary>The inverse over the field of <typeparamref name="TField"/>.</summary>
    /// <exception cref="InvalidOperationException">The matrix is not square or is singular.</exception>
    public Matrix<TElement> Inverse<TField>() where TField : IFieldOps<TElement>
        => TryInverse<TField>() ?? throw new InvalidOperationException("The matrix is singular.");

    /// <summary>The inverse, or <c>null</c> for a singular matrix.</summary>
    public Matrix<TElement>? TryInverse<TField>() where TField : IFieldOps<TElement>
    {
        if (!IsSquare)
        {
            throw new InvalidOperationException("The inverse needs a square matrix.");
        }

        int n = Rows, w = 2 * n;
        using var work = new Scratch<TElement>(n * w);
        var a = work.Array;
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i * w + j] = _d[i * n + j];
            }

            for (int j = 0; j < n; j++)
            {
                a[i * w + n + j] = i == j ? TField.One : TField.Zero;
            }
        }
        var pivots = new List<int>(n);
        Elimination.Run<TElement, TField>(a, n, w, n, true, pivots, out _, out _);
        if (pivots.Count < n)
        {
            return null;
        }

        var r = new TElement[n * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                r[i * n + j] = a[i * w + n + j];
            }
        }

        return new(n, n, r);
    }

    /// <summary>The rank over the field of <typeparamref name="TField"/>.</summary>
    public int RankOver<TField>() where TField : IFieldOps<TElement>
    {
        if (Elimination.HasExactRationals<TElement, TField>()
            && FractionFreeElimination.TryFullRank((Rational[])(object)_d, Rows, Columns, out int full))
        {
            return full;
        }

        var a = (TElement[])_d.Clone();
        var pivots = new List<int>();
        Elimination.Run<TElement, TField>(a, Rows, Columns, Columns, false, pivots, out _, out _);
        return pivots.Count;
    }

    /// <summary>The reduced row echelon form with its pivot columns.</summary>
    public (Matrix<TElement> Matrix, IReadOnlyList<int> Pivots) RowReduce<TField>() where TField : IFieldOps<TElement>
    {
        var a = (TElement[])_d.Clone();
        var pivots = new List<int>();
        Elimination.Run<TElement, TField>(a, Rows, Columns, Columns, true, pivots, out _, out _);
        return (new(Rows, Columns, a), pivots);
    }

    /// <summary>Solves $A x = b$: unique, none, or a particular solution with a null-space basis.</summary>
    public LinearSolution<TElement> Solve<TField>(Vector<TElement> b) where TField : IFieldOps<TElement>
    {
        if (b.Dimension != Rows)
        {
            throw new ArgumentException($"b needs dimension {Rows}, got {b.Dimension}.", nameof(b));
        }

        int w = Columns + 1;
        using var work = new Scratch<TElement>(Rows * w);
        var a = work.Array;
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                a[i * w + j] = _d[i * Columns + j];
            }

            a[i * w + Columns] = b[i];
        }
        var pivots = new List<int>();
        Elimination.Run<TElement, TField>(a, Rows, w, Columns, true, pivots, out _, out double scale);
        for (int i = 0; i < Rows; i++)
        {
            scale = Math.Max(scale, TField.Magnitude(a[i * w + Columns]) * Math.Max(Rows, Columns));
        }

        for (int i = pivots.Count; i < Rows; i++)
        {
            var rhs = a[i * w + Columns];
            if (!TField.IsZero(rhs) && !TField.IsNegligible(rhs, scale))
            {
                return LinearSolution<TElement>.Inconsistent();
            }
        }
        var x = new TElement[Columns];
        Array.Fill(x, TField.Zero);
        for (int i = 0; i < pivots.Count; i++)
        {
            x[pivots[i]] = a[i * w + Columns];
        }

        return LinearSolution<TElement>.Create(Vector<TElement>.Wrap(x), NullSpaceFrom<TField>(a, w, pivots));
    }

    /// <summary>
    /// $P A = L U$ with partial pivoting over the field of <typeparamref name="TField"/> (largest <see cref="IFieldOps{T}.Magnitude"/>
    /// for approximate fields, first non-zero pivot otherwise); works for singular and rectangular matrices.
    /// </summary>
    public LuFactorization<TElement> LU<TField>() where TField : IFieldOps<TElement> => Decomp.Lu<TElement, TField>(this);

    /// <summary>
    /// The characteristic polynomial $\det(\lambda I - A)$ by the division-free Berkowitz algorithm (valid over every
    /// commutative ring), over the domain of the witness <typeparamref name="TField"/> (over $\mathbb{Q}$ the domain of
    /// <c>Polynomial.Of</c>).
    /// </summary>
    public AxiomSharp.Core.Algebra.Polynomial<TElement> CharacteristicPolynomial<TField>() where TField : IRingOps<TElement>
        => Decomp.CharPolynomial<TElement, TField>(this, AxiomSharp.Core.Algebra.WitnessRing<TElement, TField>.Instance);

    /// <summary>A basis of the null space $\{x : A x = 0\}$ over the field of <typeparamref name="TField"/>.</summary>
    public IReadOnlyList<Vector<TElement>> NullSpace<TField>() where TField : IFieldOps<TElement>
    {
        var a = (TElement[])_d.Clone();
        var pivots = new List<int>();
        Elimination.Run<TElement, TField>(a, Rows, Columns, Columns, true, pivots, out _, out _);
        return NullSpaceFrom<TField>(a, Columns, pivots);
    }

    private IReadOnlyList<Vector<TElement>> NullSpaceFrom<TField>(TElement[] rref, int stride, List<int> pivots) where TField : IFieldOps<TElement>
    {
        var basis = new List<Vector<TElement>>();
        for (int fc = 0; fc < Columns; fc++)
        {
            if (pivots.Contains(fc))
            {
                continue;
            }

            var v = new TElement[Columns];
            Array.Fill(v, TField.Zero);
            v[fc] = TField.One;
            for (int i = 0; i < pivots.Count; i++)
            {
                v[pivots[i]] = TField.Subtract(TField.Zero, rref[i * stride + fc]);
            }

            basis.Add(Vector<TElement>.Wrap(v));
        }
        return basis;
    }
}

/// <summary>The solution set of a linear system $A x = b$ over a field.</summary>
/// <typeparam name="TElement">The entry type.</typeparam>
public sealed class LinearSolution<TElement>
    where TElement : IAdditionOperators<TElement, TElement, TElement>, ISubtractionOperators<TElement, TElement, TElement>,
        IMultiplyOperators<TElement, TElement, TElement>, IUnaryNegationOperators<TElement, TElement>,
        IAdditiveIdentity<TElement, TElement>, IMultiplicativeIdentity<TElement, TElement>, IEqualityOperators<TElement, TElement, bool>
{
    private LinearSolution(Vector<TElement>? particular, IReadOnlyList<Vector<TElement>> nullSpace)
    {
        Particular = particular;
        NullSpace = nullSpace;
    }

    internal static LinearSolution<TElement> Inconsistent() => new(null, []);
    internal static LinearSolution<TElement> Create(Vector<TElement> particular, IReadOnlyList<Vector<TElement>> nullSpace) => new(particular, nullSpace);

    /// <summary>True if at least one solution exists.</summary>
    public bool IsConsistent => Particular is not null;

    /// <summary>True if there is exactly one solution.</summary>
    public bool IsUnique => Particular is not null && NullSpace.Count == 0;

    /// <summary>One solution (free variables set to 0), or <c>null</c> if the system is inconsistent.</summary>
    public Vector<TElement>? Particular { get; }

    /// <summary>A basis of the homogeneous solutions; every solution is <see cref="Particular"/> plus a combination of these.</summary>
    public IReadOnlyList<Vector<TElement>> NullSpace { get; }

    /// <summary>The unique solution.</summary>
    /// <exception cref="InvalidOperationException">No solution or more than one.</exception>
    public Vector<TElement> Solution => IsUnique
        ? Particular!
        : throw new InvalidOperationException(IsConsistent ? "The system has infinitely many solutions." : "The system has no solution.");

    /// <summary>The unique solution as a vector (same as <see cref="Solution"/>).</summary>
    public static explicit operator Vector<TElement>(LinearSolution<TElement> s) => s.Solution;
}

/// <summary>Conversions between the generic and the symbolic matrix.</summary>
public static class MatrixConversions
{
    /// <summary>The same matrix with <see cref="Expression"/> entries (the symbolic <see cref="Matrix"/>).</summary>
    public static Matrix ToSymbolic(this Matrix<Rational> m)
    {
        var e = new Expression[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                e[i, j] = Expression.Constant(m[i, j]);
            }
        }

        return new Matrix(e);
    }
}
