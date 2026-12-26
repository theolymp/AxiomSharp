#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.LinearAlgebra;

/// <summary>Gauss-Jordan elimination over a field witness (shared by every <see cref="Matrix{TElement}"/> field operation).</summary>
internal static class Elimination
{
    /// <summary>True for <see cref="Rational"/> with one of our own exact witnesses.</summary>
    public static bool HasExactRationals<T, TF>() where TF : IFieldOps<T>
        => typeof(T) == typeof(Rational) && (typeof(TF) == typeof(ElementField<Rational>) || typeof(TF) == typeof(FieldOf<Rational>));

    /// <summary>
    /// Reduces the row-major <paramref name="rows"/> x <paramref name="cols"/> array in place over the first
    /// <paramref name="pivotCols"/> columns. <paramref name="full"/> gives the reduced row echelon form (pivot rows scaled to 1,
    /// entries above cleared); otherwise plain forward elimination. <paramref name="det"/> is the sign times the product of the
    /// pivots (the determinant when the pivot block is square and full rank). Approximate fields pivot on the largest magnitude
    /// and drop entries below <c>scale * eps</c> (reported in <paramref name="scale"/>).
    /// </summary>
    public static void Run<T, TF>(T[] a, int rows, int cols, int pivotCols, bool full, List<int> pivots, out T det, out double scale)
        where TF : IFieldOps<T>
    {
        scale = 0;
        // our own exact witnesses for Rational: elimination in integers, the same unique pivots, determinant and reduced form
        if (HasExactRationals<T, TF>()
            && FractionFreeElimination.TryRun((Rational[])(object)a, rows, cols, pivotCols, full, pivots, out Rational exact))
        {
            det = (T)(object)exact;
            return;
        }

        if (!TF.IsExact)
        {
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < pivotCols; j++)
                {
                    scale = Math.Max(scale, TF.Magnitude(a[i * cols + j]));
                }
            }

            scale *= Math.Max(rows, pivotCols);
        }
        det = TF.One;
        int r = 0;
        for (int c = 0; c < pivotCols && r < rows; c++)
        {
            int best = -1;
            double bestMag = -1;
            for (int i = r; i < rows; i++)
            {
                T x = a[i * cols + c];
                if (TF.IsZero(x) || TF.IsNegligible(x, scale)) { a[i * cols + c] = TF.Zero; continue; }
                double m = TF.Magnitude(x);
                if (m > bestMag) { best = i; bestMag = m; }
            }
            if (best < 0)
            {
                continue;
            }

            if (best != r)
            {
                for (int k = 0; k < cols; k++)
                {
                    (a[r * cols + k], a[best * cols + k]) = (a[best * cols + k], a[r * cols + k]);
                }

                det = TF.Subtract(TF.Zero, det);
            }
            T p = a[r * cols + c];
            det = TF.Multiply(det, p);
            if (full)
            {
                for (int k = c + 1; k < cols; k++)
                {
                    a[r * cols + k] = TF.Divide(a[r * cols + k], p);
                }

                a[r * cols + c] = TF.One;
            }
            for (int i = full ? 0 : r + 1; i < rows; i++)
            {
                if (i == r)
                {
                    continue;
                }

                T f = full ? a[i * cols + c] : TF.Divide(a[i * cols + c], p);
                a[i * cols + c] = TF.Zero;
                if (TF.IsZero(f))
                {
                    continue;
                }

                for (int k = c + 1; k < cols; k++)
                {
                    a[i * cols + k] = TF.Subtract(a[i * cols + k], TF.Multiply(f, a[r * cols + k]));
                }
            }
            pivots.Add(c);
            r++;
        }
    }
}

/// <summary>
/// Field operations of <see cref="Matrix{TElement}"/> for our own field types (<see cref="Rational"/>,
/// <c>Rational&lt;T&gt;</c>, <see cref="GF{TModulus}"/>): exact, witness found from <see cref="IFieldElement{TSelf}"/>.
/// </summary>
public static class MatrixFieldExtensions
{
    extension<T>(Matrix<T> m) where T : IFieldElement<T>
    {
        /// <summary>Short form of <c>Determinant()</c>.</summary>
        public T Det => m.Determinant<ElementField<T>>();
        /// <summary>The determinant (Gaussian elimination, exact).</summary>
        public T Determinant() => m.Determinant<ElementField<T>>();
        /// <summary>The inverse; throws <see cref="InvalidOperationException"/> if singular.</summary>
        public Matrix<T> Inverse() => m.Inverse<ElementField<T>>();
        /// <summary>The inverse or <c>null</c> if singular.</summary>
        public Matrix<T>? TryInverse() => m.TryInverse<ElementField<T>>();
        /// <summary>The rank.</summary>
        public int Rank => m.RankOver<ElementField<T>>();
        /// <summary>The reduced row echelon form.</summary>
        public Matrix<T> Rref() => m.RowReduce<ElementField<T>>().Matrix;
        /// <summary>Solves $A x = b$.</summary>
        public LinearSolution<T> Solve(Vector<T> b) => m.Solve<ElementField<T>>(b);
        /// <summary>A basis of the null space.</summary>
        public IReadOnlyList<Vector<T>> NullSpace() => m.NullSpace<ElementField<T>>();
    }
}

/// <summary>
/// Field operations of <see cref="Matrix{TElement}"/> for floating point (<c>double</c>, <c>float</c>, <c>Half</c>) through the
/// approximate field <see cref="ApproxField{T}"/>: partial pivoting, rank decided with the tolerance $n \varepsilon \max|a_{ij}|$.
/// </summary>
public static class MatrixApproxExtensions
{
    extension<T>(Matrix<T> m) where T : IFloatingPointIeee754<T>
    {
        /// <summary>Short form of <c>Determinant()</c>.</summary>
        public T Det => m.Determinant<ApproxField<T>>();
        /// <summary>The determinant (elimination with partial pivoting).</summary>
        public T Determinant() => m.Determinant<ApproxField<T>>();
        /// <summary>The inverse; throws <see cref="InvalidOperationException"/> if (numerically) singular.</summary>
        public Matrix<T> Inverse() => m.Inverse<ApproxField<T>>();
        /// <summary>The inverse or <c>null</c> if numerically singular.</summary>
        public Matrix<T>? TryInverse() => m.TryInverse<ApproxField<T>>();
        /// <summary>The numerical rank.</summary>
        public int Rank => m.RankOver<ApproxField<T>>();
        /// <summary>The reduced row echelon form.</summary>
        public Matrix<T> Rref() => m.RowReduce<ApproxField<T>>().Matrix;
        /// <summary>Solves $A x = b$.</summary>
        public LinearSolution<T> Solve(Vector<T> b) => m.Solve<ApproxField<T>>(b);
        /// <summary>A basis of the null space.</summary>
        public IReadOnlyList<Vector<T>> NullSpace() => m.NullSpace<ApproxField<T>>();
    }
}

/// <summary>
/// Field operations of complex floating-point matrices (<c>Matrix&lt;System.Numerics.Complex&gt;</c>, on .NET 11 also
/// <c>Matrix&lt;Complex&lt;T&gt;&gt;</c>) through <see cref="ApproxComplexField"/>: pivoting on the largest modulus, rank
/// decided with the tolerance $n \varepsilon \max|a_{ij}|$, exactly as for <c>double</c>.
/// </summary>
public static class MatrixComplexExtensions
{
    /// <summary>Exact symbolic elimination for <c>Matrix&lt;Expression&gt;</c> through <see cref="ExpressionField"/>.</summary>
    extension(Matrix<Expression> m)
    {
        /// <summary>The determinant, simplified.</summary>
        public Expression Det => m.Determinant<ExpressionField>();
        /// <summary>The determinant, simplified.</summary>
        public Expression Determinant() => m.Determinant<ExpressionField>();
        /// <summary>The inverse; throws if the matrix is singular.</summary>
        public Matrix<Expression> Inverse() => m.Inverse<ExpressionField>();
        /// <summary>The inverse, or null if the matrix is singular.</summary>
        public Matrix<Expression>? TryInverse() => m.TryInverse<ExpressionField>();
        /// <summary>The rank (for generic values of the variables).</summary>
        public int Rank => m.RankOver<ExpressionField>();
        /// <summary>The reduced row echelon form.</summary>
        public Matrix<Expression> Rref() => m.RowReduce<ExpressionField>().Matrix;
        /// <summary>Solves $m\,x = b$.</summary>
        public LinearSolution<Expression> Solve(Vector<Expression> b) => m.Solve<ExpressionField>(b);
        /// <summary>A basis of the null space.</summary>
        public IReadOnlyList<Vector<Expression>> NullSpace() => m.NullSpace<ExpressionField>();
    }

    extension(Matrix<System.Numerics.Complex> m)
    {
        /// <summary>Short form of <c>Determinant()</c>.</summary>
        public System.Numerics.Complex Det => m.Determinant<ApproxComplexField>();
        /// <summary>The determinant (elimination with pivoting on the largest modulus).</summary>
        public System.Numerics.Complex Determinant() => m.Determinant<ApproxComplexField>();
        /// <summary>The inverse; throws <see cref="InvalidOperationException"/> if (numerically) singular.</summary>
        public Matrix<System.Numerics.Complex> Inverse() => m.Inverse<ApproxComplexField>();
        /// <summary>The inverse or <c>null</c> if numerically singular.</summary>
        public Matrix<System.Numerics.Complex>? TryInverse() => m.TryInverse<ApproxComplexField>();
        /// <summary>The numerical rank.</summary>
        public int Rank => m.RankOver<ApproxComplexField>();
        /// <summary>The reduced row echelon form.</summary>
        public Matrix<System.Numerics.Complex> Rref() => m.RowReduce<ApproxComplexField>().Matrix;
        /// <summary>Solves $A x = b$.</summary>
        public LinearSolution<System.Numerics.Complex> Solve(Vector<System.Numerics.Complex> b) => m.Solve<ApproxComplexField>(b);
        /// <summary>A basis of the null space.</summary>
        public IReadOnlyList<Vector<System.Numerics.Complex>> NullSpace() => m.NullSpace<ApproxComplexField>();
        /// <summary>$P A = L U$ with partial pivoting on the largest modulus.</summary>
        public LuFactorization<System.Numerics.Complex> LU() => Decomp.Lu<System.Numerics.Complex, ApproxComplexField>(m);
        /// <summary>The characteristic polynomial $\det(\lambda I - A)$ by the Berkowitz algorithm.</summary>
        public AxiomSharp.Core.Algebra.Polynomial<System.Numerics.Complex> CharacteristicPolynomial()
            => Decomp.CharPolynomial<System.Numerics.Complex, ApproxComplexField>(m, AxiomSharp.Core.Algebra.WitnessField<System.Numerics.Complex, ApproxComplexField>.Instance);
    }
#if NET11_0_OR_GREATER

    extension<T>(Matrix<Complex<T>> m) where T : IFloatingPointIeee754<T>, IMinMaxValue<T>
    {
        /// <summary>Short form of <c>Determinant()</c>.</summary>
        public Complex<T> Det => m.Determinant<ApproxComplexField<T>>();
        /// <summary>The determinant (elimination with pivoting on the largest modulus).</summary>
        public Complex<T> Determinant() => m.Determinant<ApproxComplexField<T>>();
        /// <summary>The inverse; throws <see cref="InvalidOperationException"/> if (numerically) singular.</summary>
        public Matrix<Complex<T>> Inverse() => m.Inverse<ApproxComplexField<T>>();
        /// <summary>The inverse or <c>null</c> if numerically singular.</summary>
        public Matrix<Complex<T>>? TryInverse() => m.TryInverse<ApproxComplexField<T>>();
        /// <summary>The numerical rank.</summary>
        public int Rank => m.RankOver<ApproxComplexField<T>>();
        /// <summary>The reduced row echelon form.</summary>
        public Matrix<Complex<T>> Rref() => m.RowReduce<ApproxComplexField<T>>().Matrix;
        /// <summary>Solves $A x = b$.</summary>
        public LinearSolution<Complex<T>> Solve(Vector<Complex<T>> b) => m.Solve<ApproxComplexField<T>>(b);
        /// <summary>A basis of the null space.</summary>
        public IReadOnlyList<Vector<Complex<T>>> NullSpace() => m.NullSpace<ApproxComplexField<T>>();
        /// <summary>$P A = L U$ with partial pivoting on the largest modulus.</summary>
        public LuFactorization<Complex<T>> LU() => Decomp.Lu<Complex<T>, ApproxComplexField<T>>(m);
        /// <summary>The characteristic polynomial $\det(\lambda I - A)$ by the Berkowitz algorithm.</summary>
        public AxiomSharp.Core.Algebra.Polynomial<Complex<T>> CharacteristicPolynomial()
            => Decomp.CharPolynomial<Complex<T>, ApproxComplexField<T>>(m, AxiomSharp.Core.Algebra.WitnessField<Complex<T>, ApproxComplexField<T>>.Instance);
    }
#endif
}

/// <summary>
/// Rank, inverse and linear systems of integer matrices exactly over $\mathbb{Q}$, and the determinant (<c>int</c>, <c>long</c>, <see cref="BigInteger"/>, <see cref="Integer"/>) by the fraction-free
/// Bareiss algorithm: all intermediate divisions are exact, no rationals appear. Fixed-width types throw
/// <see cref="OverflowException"/> instead of wrapping.
/// </summary>
public static class MatrixIntegerExtensions
{
    extension<T>(Matrix<T> m) where T : IBinaryInteger<T>, ISignedNumber<T>
    {
        /// <summary>The same matrix over $\mathbb{Q}$.</summary>
        public Matrix<Rational> ToRational() => m.Map(x => new Rational(BigInteger.CreateChecked(x)));
        /// <summary>The exact inverse over $\mathbb{Q}$ (an integer matrix only if $\det A = \pm 1$).</summary>
        /// <exception cref="InvalidOperationException">The matrix is singular or not square.</exception>
        public Matrix<Rational> Inverse() => m.ToRational().Inverse<FieldOf<Rational>>();
        /// <summary>The exact inverse over $\mathbb{Q}$, or <c>null</c> for a singular matrix.</summary>
        public Matrix<Rational>? TryInverse() => m.ToRational().TryInverse<FieldOf<Rational>>();
        /// <summary>The exact rank (over $\mathbb{Q}$).</summary>
        public int Rank => m.ToRational().RankOver<FieldOf<Rational>>();
        /// <summary>Solves $A x = b$ exactly over $\mathbb{Q}$.</summary>
        public LinearSolution<Rational> Solve(Vector<T> b)
            => m.ToRational().Solve<FieldOf<Rational>>(Vector<Rational>.Wrap([.. b.AsSpan().ToArray().Select(x => new Rational(BigInteger.CreateChecked(x)))]));
        /// <summary>Short form of <c>Determinant()</c>.</summary>
        public T Det => m.Determinant();
        /// <summary>The determinant by Bareiss elimination; large <see cref="BigInteger"/> and <see cref="Integer"/> matrices
        /// by residues modulo several primes.</summary>
        public T Determinant()
        {
            if (!m.IsSquare)
            {
                throw new InvalidOperationException("The determinant needs a square matrix.");
            }

            int n = m.Rows;
            if (n == 0)
            {
                return T.One;
            }

            var a = m.AsSpan().ToArray();
            // large matrices of unbounded integers go by residues (fixed widths keep their overflow behaviour)
            if ((typeof(T) == typeof(BigInteger) || typeof(T) == typeof(Integer)) && n >= ModularElimination.MinDimension
                && ModularElimination.TrySolve(Array.ConvertAll(a, x => BigInteger.CreateChecked(x)), n, n) is { } residues)
            {
                return T.CreateChecked(residues[0]);
            }

            T prev = T.One;
            bool negate = false;
            for (int k = 0; k < n - 1; k++)
            {
                if (T.IsZero(a[k * n + k]))
                {
                    int s = -1;
                    for (int i = k + 1; i < n; i++)
                    {
                        if (!T.IsZero(a[i * n + k])) { s = i; break; }
                    }

                    if (s < 0)
                    {
                        return T.Zero;
                    }

                    for (int j = 0; j < n; j++)
                    {
                        (a[k * n + j], a[s * n + j]) = (a[s * n + j], a[k * n + j]);
                    }

                    negate = !negate;
                }
                T pivot = a[k * n + k];
                for (int i = k + 1; i < n; i++)
                {
                    for (int j = k + 1; j < n; j++)
                    {
                        a[i * n + j] = checked(a[i * n + j] * pivot - a[i * n + k] * a[k * n + j]) / prev;
                    }
                }

                prev = pivot;
            }
            T d = a[n * n - 1];
            return negate ? checked(-d) : d;
        }
    }
}
