#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The LU factorization $P A = L U$ of an $m \times n$ matrix: $P$ ($m \times m$) a permutation matrix, $L$ ($m \times m$) unit lower
/// triangular and $U$ ($m \times n$) in row echelon form (upper triangular for a square matrix).
/// </summary>
/// <typeparam name="T">The entry type.</typeparam>
/// <param name="P">The row permutation.</param>
/// <param name="L">The unit lower triangular factor.</param>
/// <param name="U">The echelon factor.</param>
/// <param name="Sign">$+1$ or $-1$: the parity of the permutation, so $\det A = \text{Sign} \cdot \prod u_{ii}$ for a square matrix.</param>
public sealed record LuFactorization<T>(Matrix<T> P, Matrix<T> L, Matrix<T> U, int Sign)
    where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, T, T>, IUnaryNegationOperators<T, T>,
        IAdditiveIdentity<T, T>, IMultiplicativeIdentity<T, T>, IEqualityOperators<T, T, bool>;

/// <summary>
/// A QR factorization $A = Q R$. Over a floating-point type $Q$ is the orthogonal $m \times m$ matrix and $R$ the upper triangular
/// $m \times n$ matrix (Householder reflections). Over an exact field ($\mathbb{Q}$, $\mathrm{GF}(p)$) it is the *unnormalised*
/// Gram-Schmidt factorization: $Q$ is $m \times n$ with pairwise orthogonal columns (a column is zero where the matrix columns are
/// dependent) and $R$ is the unit upper triangular $n \times n$ matrix, so no square roots are needed.
/// </summary>
/// <typeparam name="T">The entry type.</typeparam>
/// <param name="Q">The orthogonal (or orthogonal-column) factor.</param>
/// <param name="R">The upper triangular factor.</param>
public sealed record QrFactorization<T>(Matrix<T> Q, Matrix<T> R)
    where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, T, T>, IUnaryNegationOperators<T, T>,
        IAdditiveIdentity<T, T>, IMultiplicativeIdentity<T, T>, IEqualityOperators<T, T, bool>;

/// <summary>An eigenvalue with its algebraic multiplicity and a basis of its eigenspace $\ker(A - \lambda I)$.</summary>
/// <typeparam name="T">The entry type.</typeparam>
/// <param name="Value">The eigenvalue $\lambda$.</param>
/// <param name="AlgebraicMultiplicity">Its multiplicity as a root of the characteristic polynomial.</param>
/// <param name="Eigenvectors">A basis of the eigenspace (its size is the geometric multiplicity).</param>
public sealed partial record Eigenspace<T>(T Value, int AlgebraicMultiplicity, IReadOnlyList<Vector<T>> Eigenvectors)
    where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, T, T>, IUnaryNegationOperators<T, T>,
        IAdditiveIdentity<T, T>, IMultiplicativeIdentity<T, T>, IEqualityOperators<T, T, bool>
{
    /// <summary>The dimension of the eigenspace.</summary>
    public int GeometricMultiplicity => Eigenvectors.Count;

    /// <summary>True when the geometric multiplicity is smaller than the algebraic one.</summary>
    public bool IsDefective => GeometricMultiplicity < AlgebraicMultiplicity;
}

/// <summary>
/// The eigenvalues and eigenvectors of a rational matrix: the rational ones as <see cref="Rational"/> data, the irrational and
/// non-real ones through <see cref="NonRationalEigenvalues"/>.
/// </summary>
/// <param name="Eigenspaces">One entry per distinct rational eigenvalue, ascending.</param>
/// <param name="Remainder">The part of the characteristic polynomial without rational roots (ascending coefficients; <c>[1]</c> when
/// every eigenvalue is rational).</param>
public sealed partial record RationalEigenSystem(IReadOnlyList<Eigenspace<Rational>> Eigenspaces, ImmutableArray<Rational> Remainder)
{
    /// <summary>True when the characteristic polynomial splits into linear factors over $\mathbb{Q}$.</summary>
    public bool IsFullySplit => Remainder.Length <= 1;

    /// <summary>The rational eigenvalues, ascending, each once.</summary>
    public IEnumerable<Rational> Values => Eigenspaces.Select(e => e.Value);

    /// <summary>True when all eigenvalues are rational and every eigenspace is as large as its multiplicity
    /// (diagonalisable over $\mathbb{Q}$; see <see cref="IsDiagonalizableOverComplex"/>).</summary>
    public bool IsDiagonalizable => IsFullySplit && Eigenspaces.All(e => !e.IsDefective);

    /// <summary>The matrix $A$; needed for the eigenspaces of the eigenvalues outside $\mathbb{Q}$.</summary>
    internal Matrix<Rational>? Source { get; init; }

    /// <summary>
    /// The distinct eigenvalues outside $\mathbb{Q}$ (irrational and non-real), i.e. the roots of <see cref="Remainder"/>, sorted by
    /// real part, then imaginary part; computed on each call. Roots of quadratic factors (and of quartic factors that split over
    /// some $\mathbb{Q}(\sqrt d, i)$) are exact radicals (<see cref="EigenvalueInfo.Exact"/>,
    /// <see cref="EigenvalueInfo.ExactEigenvectors"/>). Other roots are approximations with a guaranteed
    /// <see cref="EigenvalueInfo.ErrorBound"/>, and their eigenvectors are exact in $\mathbb{Q}(\theta)$
    /// (<see cref="EigenvalueInfo.Field"/>, <see cref="EigenvalueInfo.FieldEigenvectors"/>) if the factor is proven irreducible;
    /// irreducible cubics also get a closed form.
    /// </summary>
    /// <param name="context">Digits of the approximations.</param>
    /// <exception cref="InvalidOperationException">The instance was not created by <c>Matrix&lt;Rational&gt;.Eigen()</c> and has a
    /// non-trivial remainder.</exception>
    public ImmutableArray<EigenvalueInfo> NonRationalEigenvalues(EvaluationContext? context = null)
    {
        if (IsFullySplit)
        {
            return [];
        }

        if (Source is not { } a)
        {
            throw new InvalidOperationException("The eigenvalues outside Q need the matrix: use Matrix<Rational>.Eigen().");
        }

        var r = new Rational[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                r[i, j] = a[i, j];
            }
        }

        return [.. Spectral.EigenvaluesOf(r, PolynomialRoots.Factor(Remainder).Factors, context ?? EvaluationContext.Empty)];
    }

    /// <summary>True when every eigenspace, rational or not, is as large as the algebraic multiplicity (diagonalisable over
    /// $\mathbb{C}$).</summary>
    public bool IsDiagonalizableOverComplex() => Eigenspaces.All(e => !e.IsDefective) && NonRationalEigenvalues().All(e => !e.IsDefective);
}

/// <summary>Numerical eigen-decomposition of a real symmetric matrix: $A = V \,\mathrm{diag}(\lambda)\, V^{\mathsf T}$.</summary>
/// <typeparam name="T">A floating-point type.</typeparam>
/// <param name="Values">The eigenvalues, ascending.</param>
/// <param name="Vectors">The orthonormal eigenvectors as columns, in the order of <paramref name="Values"/>.</param>
public sealed partial record SymmetricEigenResult<T>(ImmutableArray<T> Values, Matrix<T> Vectors)
    where T : IFloatingPointIeee754<T>;

/// <summary>Shared algorithms of the generic decompositions (witness-based).</summary>
internal static class Decomp
{
    /// <summary>
    /// $P A = L U$ with partial pivoting over the field of <typeparamref name="TField"/>: the pivot is the entry of largest
    /// <see cref="IFieldOps{T}.Magnitude"/> (floating point), else the first non-zero one (exact fields). Works for singular and
    /// rectangular matrices (a column without pivot is skipped).
    /// </summary>
    public static LuFactorization<T> Lu<T, TField>(Matrix<T> m) where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, T, T>, IUnaryNegationOperators<T, T>, IAdditiveIdentity<T, T>, IMultiplicativeIdentity<T, T>, IEqualityOperators<T, T, bool> where TField : IFieldOps<T>
    {
        int rows = m.Rows, cols = m.Columns;
        var a = m.AsSpan().ToArray();
        var l = Matrix<T>.ZeroArray(rows * rows);
        var perm = Enumerable.Range(0, rows).ToArray();
        int sign = 1;
        double scale = 0;
        if (!TField.IsExact)
        {
            foreach (var x in a)
            {
                scale = Math.Max(scale, TField.Magnitude(x));
            }

            scale *= Math.Max(rows, cols);
        }
        int k = 0;
        for (int c = 0; c < cols && k < rows; c++)
        {
            int best = -1;
            double bestMag = -1;
            for (int i = k; i < rows; i++)
            {
                T x = a[i * cols + c];
                if (TField.IsZero(x) || TField.IsNegligible(x, scale)) { a[i * cols + c] = TField.Zero; continue; }
                double mag = TField.Magnitude(x);
                if (mag > bestMag) { best = i; bestMag = mag; }
            }
            if (best < 0)
            {
                continue;
            }

            if (best != k)
            {
                for (int j = 0; j < cols; j++)
                {
                    (a[k * cols + j], a[best * cols + j]) = (a[best * cols + j], a[k * cols + j]);
                }

                for (int j = 0; j < k; j++)
                {
                    (l[k * rows + j], l[best * rows + j]) = (l[best * rows + j], l[k * rows + j]);
                }

                (perm[k], perm[best]) = (perm[best], perm[k]);
                sign = -sign;
            }
            T p = a[k * cols + c];
            for (int i = k + 1; i < rows; i++)
            {
                T f = TField.Divide(a[i * cols + c], p);
                l[i * rows + k] = f;
                a[i * cols + c] = TField.Zero;
                if (TField.IsZero(f))
                {
                    continue;
                }

                for (int j = c + 1; j < cols; j++)
                {
                    a[i * cols + j] = TField.Subtract(a[i * cols + j], TField.Multiply(f, a[k * cols + j]));
                }
            }
            k++;
        }
        for (int i = 0; i < rows; i++)
        {
            l[i * rows + i] = TField.One;
        }

        var p0 = Matrix<T>.ZeroArray(rows * rows);
        for (int i = 0; i < rows; i++)
        {
            p0[i * rows + perm[i]] = TField.One;
        }

        return new(Matrix<T>.Wrap(rows, rows, p0), Matrix<T>.Wrap(rows, rows, l), Matrix<T>.Wrap(rows, cols, a), sign);
    }

    /// <summary>
    /// The characteristic polynomial $\det(\lambda I - A) = p_0 + p_1 \lambda + \dots + \lambda^n$ as ascending coefficients, by the
    /// division-free Berkowitz algorithm (only $+, -, \times$ of entries, $O(n^4)$), valid over every commutative ring.
    /// </summary>
    // det(lambda I - A) as Polynomial<T>; Q always gets the Core default domain, so the result mixes with Polynomial.Of(...).
    public static AxiomSharp.Core.Algebra.Polynomial<T> CharPolynomial<T, TField>(Matrix<T> m, AxiomSharp.Core.Algebra.ICoefficientRing<T> domain)
        where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, T, T>, IUnaryNegationOperators<T, T>, IAdditiveIdentity<T, T>, IMultiplicativeIdentity<T, T>, IEqualityOperators<T, T, bool>
        where TField : IRingOps<T>
        => AxiomSharp.Core.Algebra.Polynomial<T>.Create(typeof(T) == typeof(Rational)
            ? (AxiomSharp.Core.Algebra.ICoefficientRing<T>)(object)AxiomSharp.Core.Algebra.WitnessField<Rational, FieldOf<Rational>>.Instance
            : domain, CharPoly<T, TField>(m).AsSpan());

    public static ImmutableArray<T> CharPoly<T, TField>(Matrix<T> m) where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, T, T>, IUnaryNegationOperators<T, T>, IAdditiveIdentity<T, T>, IMultiplicativeIdentity<T, T>, IEqualityOperators<T, T, bool> where TField : IRingOps<T>
    {
        if (!m.IsSquare)
        {
            throw new InvalidOperationException("The characteristic polynomial needs a square matrix.");
        }

        int n = m.Rows;
        T[] c = [TField.One];
        for (int k = 0; k < n; k++)
        {
            var col = new T[k + 2];
            col[0] = TField.One;
            col[1] = TField.Subtract(TField.Zero, m[k, k]);
            var v = new T[k];                       // A_{k-1}^j S, S = column k above the diagonal
            for (int i = 0; i < k; i++)
            {
                v[i] = m[i, k];
            }

            for (int j = 2; j <= k + 1; j++)
            {
                T rs = TField.Zero;                 // R A^{j-2} S, R = row k left of the diagonal
                for (int i = 0; i < k; i++)
                {
                    rs = TField.Add(rs, TField.Multiply(m[k, i], v[i]));
                }

                col[j] = TField.Subtract(TField.Zero, rs);
                if (j == k + 1)
                {
                    break;
                }

                var next = new T[k];
                for (int i = 0; i < k; i++)
                {
                    T s = TField.Zero;
                    for (int t = 0; t < k; t++)
                    {
                        s = TField.Add(s, TField.Multiply(m[i, t], v[t]));
                    }

                    next[i] = s;
                }
                v = next;
            }
            var nc = new T[k + 2];
            for (int i = 0; i < nc.Length; i++)
            {
                T s = TField.Zero;
                for (int j = 0; j <= Math.Min(i, k); j++)
                {
                    s = TField.Add(s, TField.Multiply(col[i - j], c[j]));
                }

                nc[i] = s;
            }
            c = nc;
        }
        Array.Reverse(c);                           // (1, p_{n-1}, ..., p_0) -> ascending
        return [.. c];
    }
}

/// <summary>Exact LU, QR (unnormalised Gram-Schmidt) and characteristic polynomial for <see cref="IFieldElement{TSelf}"/> types.</summary>
public static class MatrixFieldDecompositionExtensions
{
    extension<T>(Matrix<T> m) where T : IFieldElement<T>
    {
        /// <summary>$P A = L U$ with partial pivoting (first non-zero pivot); exact.</summary>
        public LuFactorization<T> LU() => Decomp.Lu<T, ElementField<T>>(m);

        /// <summary>The characteristic polynomial $\det(\lambda I - A)$, exact and division-free.</summary>
        public AxiomSharp.Core.Algebra.Polynomial<T> CharacteristicPolynomial()
            => Decomp.CharPolynomial<T, ElementField<T>>(m, AxiomSharp.Core.Algebra.WitnessField<T, ElementField<T>>.Instance);

        /// <summary>
        /// Unnormalised Gram-Schmidt $A = Q R$: the columns of $Q$ are pairwise orthogonal ($Q^{\mathsf T} Q$ is diagonal), $R$ is unit upper
        /// triangular. Exact because no square roots occur; a dependent column of $A$ gives a zero column of $Q$.
        /// </summary>
        /// <exception cref="InvalidOperationException">A non-zero orthogonalised column has $q \cdot q = 0$ (only in fields that are not ordered, e.g. $\mathrm{GF}(p)$).</exception>
        public QrFactorization<T> QR()
        {
            int rows = m.Rows, cols = m.Columns;
            var q = new T[cols][];
            var norms = new T[cols];
            var r = Matrix<T>.ZeroArray(cols * cols);
            for (int j = 0; j < cols; j++)
            {
                var v = new T[rows];
                for (int i = 0; i < rows; i++)
                {
                    v[i] = m[i, j];
                }

                for (int p = 0; p < j; p++)
                {
                    if (norms[p] == T.AdditiveIdentity)
                    {
                        continue;
                    }

                    T dot = T.AdditiveIdentity;
                    for (int i = 0; i < rows; i++)
                    {
                        dot += q[p][i] * m[i, j];
                    }

                    T f = dot / norms[p];
                    r[p * cols + j] = f;
                    for (int i = 0; i < rows; i++)
                    {
                        v[i] -= f * q[p][i];
                    }
                }
                T nn = T.AdditiveIdentity;
                for (int i = 0; i < rows; i++)
                {
                    nn += v[i] * v[i];
                }

                if (nn == T.AdditiveIdentity && v.Any(x => x != T.AdditiveIdentity))
                {
                    throw new InvalidOperationException("Gram-Schmidt hit an isotropic vector (q . q = 0); the field is not ordered.");
                }

                q[j] = v;
                norms[j] = nn;
                r[j * cols + j] = T.MultiplicativeIdentity;
            }
            var qd = Matrix<T>.ZeroArray(rows * cols);
            for (int j = 0; j < cols; j++)
            {
                for (int i = 0; i < rows; i++)
                {
                    qd[i * cols + j] = q[j][i];
                }
            }

            return new(Matrix<T>.Wrap(rows, cols, qd), Matrix<T>.Wrap(cols, cols, r));
        }
    }

}

/// <summary>LU, Householder QR, characteristic polynomial and Jacobi eigen-decomposition for floating-point matrices.</summary>
public static class MatrixApproxDecompositionExtensions
{
    extension<T>(Matrix<T> m) where T : IFloatingPointIeee754<T>
    {
        /// <summary>$P A = L U$ with partial pivoting on the largest magnitude.</summary>
        public LuFactorization<T> LU() => Decomp.Lu<T, ApproxField<T>>(m);

        /// <summary>The characteristic polynomial $\det(\lambda I - A)$ by the Berkowitz algorithm.</summary>
        public AxiomSharp.Core.Algebra.Polynomial<T> CharacteristicPolynomial()
            => Decomp.CharPolynomial<T, ApproxField<T>>(m, AxiomSharp.Core.Algebra.WitnessField<T, ApproxField<T>>.Instance);

        /// <summary>$A = Q R$ by Householder reflections: $Q$ orthogonal ($m \times m$), $R$ upper triangular ($m \times n$).</summary>
        public QrFactorization<T> QR()
        {
            int rows = m.Rows, cols = m.Columns;
            var r = m.AsSpan().ToArray();
            var q = Matrix<T>.ZeroArray(rows * rows);
            for (int i = 0; i < rows; i++)
            {
                q[i * rows + i] = T.One;
            }

            var two = T.One + T.One;
            for (int k = 0; k < Math.Min(rows - 1, cols); k++)
            {
                T norm = T.Zero;
                for (int i = k; i < rows; i++)
                {
                    norm += r[i * cols + k] * r[i * cols + k];
                }

                norm = T.Sqrt(norm);
                if (T.IsZero(norm))
                {
                    continue;
                }

                T alpha = r[k * cols + k] >= T.Zero ? -norm : norm;
                var v = new T[rows];
                for (int i = k; i < rows; i++)
                {
                    v[i] = r[i * cols + k];
                }

                v[k] -= alpha;
                T vv = T.Zero;
                for (int i = k; i < rows; i++)
                {
                    vv += v[i] * v[i];
                }

                if (T.IsZero(vv))
                {
                    continue;
                }

                for (int j = 0; j < cols; j++)          // R <- (I - 2 v v^T / v^T v) R
                {
                    T s = T.Zero;
                    for (int i = k; i < rows; i++)
                    {
                        s += v[i] * r[i * cols + j];
                    }

                    s = two * s / vv;
                    for (int i = k; i < rows; i++)
                    {
                        r[i * cols + j] -= s * v[i];
                    }
                }
                for (int i = 0; i < rows; i++)          // Q <- Q (I - 2 v v^T / v^T v)
                {
                    T s = T.Zero;
                    for (int j = k; j < rows; j++)
                    {
                        s += q[i * rows + j] * v[j];
                    }

                    s = two * s / vv;
                    for (int j = k; j < rows; j++)
                    {
                        q[i * rows + j] -= s * v[j];
                    }
                }
                for (int i = k + 1; i < rows; i++)
                {
                    r[i * cols + k] = T.Zero;
                }
            }
            return new(Matrix<T>.Wrap(rows, rows, q), Matrix<T>.Wrap(rows, cols, r));
        }

        /// <summary>
        /// Eigenvalues (ascending) and orthonormal eigenvectors of a symmetric matrix by cyclic Jacobi rotations.
        /// </summary>
        /// <exception cref="ArgumentException">The matrix is not symmetric (tolerance $n\varepsilon\max|a_{ij}|$).</exception>
        public SymmetricEigenResult<T> SymmetricEigen()
        {
            if (!m.IsSquare)
            {
                throw new InvalidOperationException("Eigenvalues need a square matrix.");
            }

            int n = m.Rows;
            var a = m.AsSpan().ToArray();
            double scale = 0;
            foreach (var x in a)
            {
                scale = Math.Max(scale, double.CreateTruncating(T.Abs(x)));
            }

            double tol = scale * n * double.CreateTruncating(T.BitIncrement(T.One) - T.One);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (double.CreateTruncating(T.Abs(a[i * n + j] - a[j * n + i])) > tol)
                    {
                        throw new ArgumentException("The matrix is not symmetric.", nameof(m));
                    }
                }
            }

            var v = new T[n * n];
            Array.Fill(v, T.Zero);
            for (int i = 0; i < n; i++)
            {
                v[i * n + i] = T.One;
            }

            var two = T.One + T.One;
            for (int sweep = 0; sweep < 100; sweep++)
            {
                T off = T.Zero;
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        off += a[i * n + j] * a[i * n + j];
                    }
                }

                if (T.IsZero(off) || double.CreateTruncating(T.Sqrt(off)) <= tol * 1e-3)
                {
                    break;
                }

                for (int p = 0; p < n - 1; p++)
                {
                    for (int q = p + 1; q < n; q++)
                    {
                        T apq = a[p * n + q];
                        if (T.IsZero(apq))
                        {
                            continue;
                        }

                        T theta = (a[q * n + q] - a[p * n + p]) / (two * apq);
                        T t = (theta >= T.Zero ? T.One : -T.One) / (T.Abs(theta) + T.Sqrt(theta * theta + T.One));
                        T c = T.One / T.Sqrt(t * t + T.One), s = t * c;
                        for (int k = 0; k < n; k++)     // A <- A J (columns p, q)
                        {
                            T akp = a[k * n + p], akq = a[k * n + q];
                            a[k * n + p] = c * akp - s * akq;
                            a[k * n + q] = s * akp + c * akq;
                        }
                        for (int k = 0; k < n; k++)     // A <- J^T A (rows p, q)
                        {
                            T apk = a[p * n + k], aqk = a[q * n + k];
                            a[p * n + k] = c * apk - s * aqk;
                            a[q * n + k] = s * apk + c * aqk;
                        }
                        for (int k = 0; k < n; k++)     // V <- V J
                        {
                            T vkp = v[k * n + p], vkq = v[k * n + q];
                            v[k * n + p] = c * vkp - s * vkq;
                            v[k * n + q] = s * vkp + c * vkq;
                        }
                    }
                }
            }
            var order = Enumerable.Range(0, n).OrderBy(i => a[i * n + i]).ToArray();
            var vals = ImmutableArray.CreateBuilder<T>(n);
            var vec = new T[n * n];
            for (int j = 0; j < n; j++)
            {
                vals.Add(a[order[j] * n + order[j]]);
                for (int i = 0; i < n; i++)
                {
                    vec[i * n + j] = v[i * n + order[j]];
                }
            }
            return new(vals.MoveToImmutable(), Matrix<T>.Wrap(n, n, vec));
        }
    }

}

/// <summary>Eigenvalues and eigenvectors of <c>Matrix&lt;Rational&gt;</c>.</summary>
public static class MatrixRationalSpectralExtensions
{
    extension(Matrix<Rational> m)
    {
        /// <summary>
        /// The rational eigenvalues with multiplicities (rational root theorem on the characteristic polynomial) and, for each, a basis
        /// of $\ker(A - \lambda I)$ by exact elimination. The factor of the characteristic
        /// polynomial without rational roots is <see cref="RationalEigenSystem.Remainder"/>; its roots and eigenvectors are given by
        /// <see cref="RationalEigenSystem.NonRationalEigenvalues"/>.
        /// </summary>
        public RationalEigenSystem Eigen()
        {
            var cp = m.CharacteristicPolynomial();
            var (roots, rest) = cp.RationalRootsWithMultiplicity();
            var spaces = new List<Eigenspace<Rational>>();
            int n = m.Rows;
            foreach (var (root, multiplicity) in roots.OrderBy(r => r.Root))
            {
                var shifted = m - root * Matrix<Rational>.Identity(n);
                spaces.Add(new(root, multiplicity, shifted.NullSpace()));
            }
            return new(spaces, [.. rest.Coefficients]) { Source = m };
        }

        /// <summary>The distinct rational eigenvalues, ascending.</summary>
        public IReadOnlyList<Rational> RationalEigenvalues => [.. m.Eigen().Values];
    }
}
