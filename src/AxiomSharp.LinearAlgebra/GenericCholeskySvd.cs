#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The root-free Cholesky variant $P A P^{\mathsf T} = L D L^{\mathsf T}$ of a symmetric matrix: $L$ unit lower triangular, $D$ diagonal, $P$ a
/// permutation, which is the identity unless pivoting is needed. A matrix such as $\begin{pmatrix}0&amp;1\\1&amp;0\end{pmatrix}$ has no diagonal $D$; it gets
/// symmetric $2 \times 2$ blocks on the diagonal. No square roots occur, so the factorization is exact over $\mathbb{Q}$.
/// </summary>
/// <typeparam name="T">The entry type.</typeparam>
/// <param name="L">The unit lower triangular factor.</param>
/// <param name="D">The diagonal of $D$.</param>
public sealed partial record LdltFactorization<T>(Matrix<T> L, ImmutableArray<T> D) where T : INumber<T>
{
    /// <summary>The entries $d_{k+1,k}$ next to the diagonal; a non-zero one belongs to a $2 \times 2$ block.</summary>
    public ImmutableArray<T> OffDiagonal { get; init; } = [.. Enumerable.Repeat(T.Zero, Math.Max(0, D.Length - 1))];

    /// <summary>Row $k$ of $P A P^{\mathsf T}$ is row <c>Permutation[k]</c> of $A$.</summary>
    public ImmutableArray<int> Permutation { get; init; } = [.. Enumerable.Range(0, D.Length)];

    /// <summary>The permutation matrix $P$.</summary>
    public Matrix<T> P
    {
        get
        {
            int n = D.Length;
            var a = Matrix<T>.ZeroArray(n * n);
            for (int i = 0; i < n; i++)
            {
                a[i * n + Permutation[i]] = T.One;
            }

            return Matrix<T>.Wrap(n, n, a);
        }
    }

    /// <summary>True when all $d_i > 0$ and $D$ has no $2 \times 2$ block, i.e. the matrix is symmetric positive definite.</summary>
    public bool IsPositiveDefinite => D.All(d => d > T.Zero) && OffDiagonal.All(T.IsZero);

    /// <summary>
    /// The numbers of positive, negative and zero eigenvalues of $A$ (Sylvester's law of inertia: $A$ and $D$ have the same). Every $2 \times 2$ block has a
    /// negative determinant, so it counts once as positive and once as negative.
    /// </summary>
    public (int Positive, int Negative, int Zero) Inertia
    {
        get
        {
            int positive = 0, negative = 0, zero = 0;
            for (int k = 0; k < D.Length; k++)
            {
                if (k + 1 < D.Length && !T.IsZero(OffDiagonal[k])) { positive++; negative++; k++; }
                else if (T.IsZero(D[k]))
                {
                    zero++;
                }
                else if (D[k] > T.Zero)
                {
                    positive++;
                }
                else
                {
                    negative++;
                }
            }
            return (positive, negative, zero);
        }
    }

    /// <summary>The matrix $D$ with its $2 \times 2$ blocks.</summary>
    public Matrix<T> DiagonalMatrix
    {
        get
        {
            int n = D.Length;
            var a = CreateDiagonal(D).AsSpan().ToArray();
            for (int k = 0; k + 1 < n; k++)
            {
                a[k * n + k + 1] = a[(k + 1) * n + k] = OffDiagonal[k];
            }

            return Matrix<T>.Wrap(n, n, a);
        }
    }

    internal static Matrix<T> CreateDiagonal(ImmutableArray<T> d)
    {
        int n = d.Length;
        var a = Matrix<T>.ZeroArray(n * n);
        for (int i = 0; i < n; i++)
        {
            a[i * n + i] = d[i];
        }

        return Matrix<T>.Wrap(n, n, a);
    }
}

/// <summary>
/// The thin singular value decomposition $A = U \Sigma V^{\mathsf T}$ of an $m \times n$ matrix with $k = \min(m, n)$: $U$ is
/// $m \times k$ and $V$ is $n \times k$ with orthonormal columns, $\Sigma = \mathrm{diag}(\sigma_1 \ge \dots \ge \sigma_k \ge 0)$.
/// </summary>
/// <typeparam name="T">A floating-point type.</typeparam>
/// <param name="U">The left singular vectors (columns).</param>
/// <param name="S">The singular values, descending.</param>
/// <param name="V">The right singular vectors (columns).</param>
public sealed partial record SvdResult<T>(Matrix<T> U, ImmutableArray<T> S, Matrix<T> V) where T : IFloatingPointIeee754<T>
{
    /// <summary>The number of singular values larger than <paramref name="tolerance"/> (default $\max(m,n)\,\varepsilon\,\sigma_1$).</summary>
    public int Rank(T? tolerance = default)
    {
        if (S.IsEmpty)
        {
            return 0;
        }

        T tol = tolerance ?? T.CreateChecked(Math.Max(U.Rows, V.Rows)) * (T.BitIncrement(T.One) - T.One) * S[0];
        return S.Count(s => s > tol);
    }

    /// <summary>$\sigma_1 / \sigma_k$ (the 2-norm condition number); $+\infty$ for a singular matrix.</summary>
    public T ConditionNumber => S.IsEmpty ? T.One : T.IsZero(S[^1]) ? T.PositiveInfinity : S[0] / S[^1];

    /// <summary>The diagonal matrix $\Sigma$ ($k \times k$).</summary>
    public Matrix<T> Sigma => LdltFactorization<T>.CreateDiagonal(S);
}

/// <summary>Algorithms behind <see cref="MatrixSpdExtensions"/>.</summary>
internal static class SpdDecomp
{
    public static LdltFactorization<T> Ldlt<T>(Matrix<T> m, T tol) where T : INumber<T>
    {
        if (!m.IsSquare)
        {
            throw new InvalidOperationException("LDLT needs a square matrix.");
        }

        int n = m.Rows;
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (T.Abs(m[i, j] - m[j, i]) > tol)
                {
                    throw new ArgumentException("The matrix is not symmetric.", nameof(m));
                }
            }
        }
        // a positive definite matrix needs no pivoting, not even for rounding errors; exact numbers need it only for a zero pivot
        bool exact = T.IsZero(tol);
        return Plain(m, n, exact) ?? Pivoted(m, n, tol, exact);
    }

    private static LdltFactorization<T>? Plain<T>(Matrix<T> m, int n, bool exact) where T : INumber<T>
    {
        var l = Matrix<T>.ZeroArray(n * n);
        var d = new T[n];
        for (int j = 0; j < n; j++)
        {
            T dj = m[j, j];
            for (int k = 0; k < j; k++)
            {
                dj -= l[j * n + k] * l[j * n + k] * d[k];
            }

            if (!exact && dj <= T.Zero)
            {
                return null;
            }

            d[j] = dj;
            l[j * n + j] = T.One;
            for (int i = j + 1; i < n; i++)
            {
                T s = m[i, j];
                for (int k = 0; k < j; k++)
                {
                    s -= l[i * n + k] * l[j * n + k] * d[k];
                }

                if (!T.IsZero(dj))
                {
                    l[i * n + j] = s / dj;
                }
                else if (!T.IsZero(s))
                {
                    return null;
                }
            }
        }
        return new(Matrix<T>.Wrap(n, n, l), [.. d]);
    }

    // Bunch and Kaufman: a 1x1 pivot that is large enough in its column, otherwise a 2x2 block. Exact numbers: any non-zero pivot
    private static LdltFactorization<T> Pivoted<T>(Matrix<T> m, int n, T tol, bool exact) where T : INumber<T>
    {
        var a = m.AsSpan().ToArray();       // the remaining matrix, both triangles
        var l = Matrix<T>.ZeroArray(n * n);
        var (d, e) = (new T[n], new T[Math.Max(0, n - 1)]);
        Array.Fill(d, T.Zero);
        Array.Fill(e, T.Zero);
        var p = Enumerable.Range(0, n).ToArray();
        T alpha = exact ? T.Zero : T.CreateChecked(0.6403882032022076);       // (1 + sqrt 17)/8
        for (int k = 0; k < n; k++)
        {
            var (r, size) = Column(k, k + 1);
            T diagonal = T.Abs(a[k * n + k]);
            if (size <= tol && diagonal <= tol) { l[k * n + k] = T.One; continue; }
            bool block = false;
            if (exact)
            {
                if (T.IsZero(diagonal))
                {
                    int other = Enumerable.Range(k + 1, n - k - 1).FirstOrDefault(i => !T.IsZero(a[i * n + i]), -1);
                    if (other >= 0)
                    {
                        Swap(k, other);
                    }
                    else { Swap(k + 1, r); block = true; }
                }
            }
            else if (diagonal < alpha * size)
            {
                var (_, next) = Column(r, k, r);
                if (diagonal * next >= alpha * size * size) { }
                else if (T.Abs(a[r * n + r]) >= alpha * next)
                {
                    Swap(k, r);
                }
                else { Swap(k + 1, r); block = true; }
            }

            l[k * n + k] = T.One;
            d[k] = a[k * n + k];
            if (!block)
            {
                for (int i = k + 1; i < n; i++)
                {
                    l[i * n + k] = a[i * n + k] / d[k];
                }

                for (int i = k + 1; i < n; i++)
                {
                    for (int j = k + 1; j <= i; j++)
                    {
                        a[j * n + i] = a[i * n + j] -= l[i * n + k] * a[j * n + k];
                    }
                }

                continue;
            }
            T b = a[(k + 1) * n + k], c = a[(k + 1) * n + k + 1], det = d[k] * c - b * b;
            (e[k], d[k + 1], l[(k + 1) * n + k + 1]) = (b, c, T.One);
            for (int i = k + 2; i < n; i++)
            {
                T x = a[i * n + k], y = a[i * n + k + 1];
                l[i * n + k] = (c * x - b * y) / det;
                l[i * n + k + 1] = (d[k] * y - b * x) / det;
            }
            for (int i = k + 2; i < n; i++)
            {
                for (int j = k + 2; j <= i; j++)
                {
                    a[j * n + i] = a[i * n + j] -= l[i * n + k] * a[j * n + k] + l[i * n + k + 1] * a[j * n + k + 1];
                }
            }

            k++;
        }
        return new(Matrix<T>.Wrap(n, n, l), [.. d]) { OffDiagonal = [.. e], Permutation = [.. p] };

        // the largest entry of a column of the remaining matrix, outside the diagonal
        (int Row, T Size) Column(int column, int from, int skip = -1)
        {
            int row = -1;
            T size = T.Zero;
            for (int i = from; i < n; i++)
            {
                if (i != skip && T.Abs(a[i * n + column]) > size)
                {
                    (row, size) = (i, T.Abs(a[i * n + column]));
                }
            }

            return (row, size);
        }

        void Swap(int i, int j)
        {
            if (i == j)
            {
                return;
            }

            for (int c = 0; c < n; c++)
            {
                (a[i * n + c], a[j * n + c]) = (a[j * n + c], a[i * n + c]);
            }

            for (int c = 0; c < n; c++)
            {
                (a[c * n + i], a[c * n + j]) = (a[c * n + j], a[c * n + i]);
            }

            for (int c = 0; c < Math.Min(i, j); c++)
            {
                (l[i * n + c], l[j * n + c]) = (l[j * n + c], l[i * n + c]);
            }

            (p[i], p[j]) = (p[j], p[i]);
        }
    }

    public static T SymmetryTolerance<T>(Matrix<T> m) where T : IFloatingPointIeee754<T>
    {
        T scale = T.Zero;
        foreach (var x in m.AsSpan())
        {
            scale = T.Max(scale, T.Abs(x));
        }

        return scale * T.CreateChecked(m.Rows) * (T.BitIncrement(T.One) - T.One);
    }

    /// <summary>Thin SVD by one-sided (Hestenes) Jacobi rotations.</summary>
    public static SvdResult<T> Svd<T>(Matrix<T> m) where T : IFloatingPointIeee754<T>
    {
        int rows = m.Rows, n = m.Columns;
        if (rows < n)
        {
            var t = Svd(m.Transpose());                  // A^T = U S V^T  =>  A = V S U^T
            return new(t.V, t.S, t.U);
        }
        var u = m.AsSpan().ToArray();                    // rows x n, the columns get orthogonalised
        var v = Matrix<T>.ZeroArray(n * n);
        for (int i = 0; i < n; i++)
        {
            v[i * n + i] = T.One;
        }

        T eps = T.BitIncrement(T.One) - T.One;
        for (int sweep = 0; sweep < 60; sweep++)
        {
            bool rotated = false;
            for (int p = 0; p < n - 1; p++)
            {
                for (int q = p + 1; q < n; q++)
                {
                    T alpha = T.Zero, beta = T.Zero, gamma = T.Zero;
                    for (int i = 0; i < rows; i++)
                    {
                        T up = u[i * n + p], uq = u[i * n + q];
                        alpha += up * up; beta += uq * uq; gamma += up * uq;
                    }
                    if (T.IsZero(gamma) || T.Abs(gamma) <= eps * T.Sqrt(alpha * beta))
                    {
                        continue;
                    }

                    rotated = true;
                    T zeta = (beta - alpha) / (gamma + gamma);
                    T t = (zeta >= T.Zero ? T.One : -T.One) / (T.Abs(zeta) + T.Sqrt(T.One + zeta * zeta));
                    T c = T.One / T.Sqrt(T.One + t * t), s = c * t;
                    for (int i = 0; i < rows; i++)
                    {
                        T up = u[i * n + p], uq = u[i * n + q];
                        u[i * n + p] = c * up - s * uq;
                        u[i * n + q] = s * up + c * uq;
                    }
                    for (int i = 0; i < n; i++)
                    {
                        T vp = v[i * n + p], vq = v[i * n + q];
                        v[i * n + p] = c * vp - s * vq;
                        v[i * n + q] = s * vp + c * vq;
                    }
                }
            }

            if (!rotated)
            {
                break;
            }
        }
        var sig = new T[n];
        for (int j = 0; j < n; j++)
        {
            T ss = T.Zero;
            for (int i = 0; i < rows; i++)
            {
                ss += u[i * n + j] * u[i * n + j];
            }

            sig[j] = T.Sqrt(ss);
        }
        var order = Enumerable.Range(0, n).OrderByDescending(j => sig[j]).ToArray();
        T cut = n == 0 ? T.Zero : T.CreateChecked(Math.Max(rows, n)) * eps * sig[order[0]];
        var uo = Matrix<T>.ZeroArray(rows * n);
        var vo = Matrix<T>.ZeroArray(n * n);
        var so = ImmutableArray.CreateBuilder<T>(n);
        var filled = new bool[n];
        for (int j = 0; j < n; j++)
        {
            int src = order[j];
            for (int i = 0; i < n; i++)
            {
                vo[i * n + j] = v[i * n + src];
            }

            if (sig[src] > cut)
            {
                so.Add(sig[src]);
                for (int i = 0; i < rows; i++)
                {
                    uo[i * n + j] = u[i * n + src] / sig[src];
                }

                filled[j] = true;
            }
            else
            {
                so.Add(T.Zero);
            }
        }
        for (int j = 0; j < n; j++)                      // zero singular value: complete U by an orthonormal column
        {
            if (filled[j])
            {
                continue;
            }

            for (int e = 0; e < rows && !filled[j]; e++)
            {
                var w = new T[rows];
                for (int i = 0; i < rows; i++)
                {
                    w[i] = i == e ? T.One : T.Zero;
                }

                for (int pass = 0; pass < 2; pass++)
                {
                    for (int k = 0; k < n; k++)
                    {
                        if (!filled[k])
                        {
                            continue;
                        }

                        T dot = T.Zero;
                        for (int i = 0; i < rows; i++)
                        {
                            dot += uo[i * n + k] * w[i];
                        }

                        for (int i = 0; i < rows; i++)
                        {
                            w[i] -= dot * uo[i * n + k];
                        }
                    }
                }

                T nn = T.Zero;
                foreach (var x in w)
                {
                    nn += x * x;
                }

                nn = T.Sqrt(nn);
                if (nn < T.CreateChecked(0.5))
                {
                    continue;
                }

                for (int i = 0; i < rows; i++)
                {
                    uo[i * n + j] = w[i] / nn;
                }

                filled[j] = true;
            }
        }
        return new(Matrix<T>.Wrap(rows, n, uo), so.MoveToImmutable(), Matrix<T>.Wrap(n, n, vo));
    }
}

/// <summary>Cholesky ($L D L^{\mathsf T}$, $L L^{\mathsf T}$) and singular value decomposition for <c>Matrix&lt;T&gt;</c>.</summary>
public static class MatrixSpdExtensions
{
    extension<T>(Matrix<T> m) where T : IFloatingPointIeee754<T>
    {
        /// <summary>$P A P^{\mathsf T} = L D L^{\mathsf T}$ of a symmetric matrix (no square roots). A positive definite matrix is not permuted; any other one is
        /// factored with the pivoting of Bunch and Kaufman.</summary>
        /// <exception cref="ArgumentException">The matrix is not symmetric (tolerance $n\varepsilon\max|a_{ij}|$).</exception>
        public LdltFactorization<T> Ldlt() => SpdDecomp.Ldlt(m, SpdDecomp.SymmetryTolerance(m));

        /// <summary>The Cholesky factor $L$ (lower triangular, positive diagonal) with $A = L L^{\mathsf T}$.</summary>
        /// <exception cref="ArgumentException">The matrix is not symmetric.</exception>
        /// <exception cref="InvalidOperationException">The matrix is not positive definite.</exception>
        public Matrix<T> Cholesky()
        {
            var f = SpdDecomp.Ldlt(m, SpdDecomp.SymmetryTolerance(m));
            if (!f.IsPositiveDefinite)
            {
                throw new InvalidOperationException("The matrix is not positive definite (Cholesky needs all pivots > 0).");
            }

            int n = m.Rows;
            var l = f.L.AsSpan().ToArray();
            for (int j = 0; j < n; j++)
            {
                T r = T.Sqrt(f.D[j]);
                for (int i = j; i < n; i++)
                {
                    l[i * n + j] *= r;
                }
            }
            return Matrix<T>.Wrap(n, n, l);
        }

        /// <summary>The thin SVD $A = U \Sigma V^{\mathsf T}$ by one-sided Jacobi rotations; singular values descending.</summary>
        public SvdResult<T> SVD() => SpdDecomp.Svd(m);

        /// <summary>The singular values, descending.</summary>
        public ImmutableArray<T> SingularValues() => SpdDecomp.Svd(m).S;

        /// <summary>The 2-norm condition number $\sigma_1 / \sigma_k$ ($+\infty$ when singular).</summary>
        public T ConditionNumber() => SpdDecomp.Svd(m).ConditionNumber;
    }

    extension(Matrix<Rational> m)
    {
        /// <summary>
        /// $P A P^{\mathsf T} = L D L^{\mathsf T}$ of a symmetric rational matrix, exact (no square roots), with $P = I$ unless a zero pivot occurs; <see cref="LdltFactorization{T}.IsPositiveDefinite"/>
        /// decides positive definiteness.
        /// </summary>
        /// <exception cref="ArgumentException">The matrix is not symmetric.</exception>
        public LdltFactorization<Rational> Ldlt() => SpdDecomp.Ldlt(m, Rational.Zero);

        /// <summary>
        /// The exact Cholesky factor $L$ with $A = LL^{\mathsf T}$ of a symmetric positive definite rational matrix. With the root-free
        /// factorization $A = L_1 D L_1^{\mathsf T}$ (<c>Ldlt</c>) the entries are $l_{ij} = (L_1)_{ij}\sqrt{d_j}$: each is a rational
        /// multiple of one square root of a positive rational, so nothing is rounded; a perfect square $d_j$ gives rational entries.
        /// </summary>
        /// <returns>The lower triangular factor with positive diagonal, as a symbolic <see cref="Matrix"/>.</returns>
        /// <exception cref="ArgumentException">The matrix is not symmetric.</exception>
        /// <exception cref="InvalidOperationException">The matrix is not positive definite.</exception>
        public Matrix Cholesky()
        {
            var f = m.Ldlt();
            if (!f.IsPositiveDefinite)
            {
                throw new InvalidOperationException("The matrix is not positive definite (Cholesky needs all pivots > 0).");
            }

            int n = m.Rows;
            var roots = f.D.Select(Exact.SqrtOf).ToArray();
            var l = new Expression[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    var c = f.L[i, j];
                    l[i, j] = c == Rational.Zero ? Expression.Constant(Rational.Zero)
                        : c == Rational.One ? roots[j]
                        : roots[j] is ConstantExpression r ? Expression.Constant(c * r.Value)
                        : Expression.Constant(c) * roots[j];
                }
            }

            return new Matrix(l);
        }

        /// <summary>True for a symmetric matrix with all $d_i > 0$ in $L D L^{\mathsf T}$; false when not symmetric or not positive definite.</summary>
        public bool IsPositiveDefinite
        {
            get
            {
                if (!m.IsSquare || m != m.Transpose())
                {
                    return false;
                }

                return m.Ldlt().IsPositiveDefinite;
            }
        }

        /// <summary>
        /// The exact squared singular values of $A$ as the rational eigen-system of $A^{\mathsf T}A$ (eigenvalues $\sigma_i^2 \ge 0$ with
        /// multiplicities; irrational ones are the roots of <see cref="RationalEigenSystem.Remainder"/>, see
        /// <see cref="RationalEigenSystem.NonRationalEigenvalues"/>). No square roots are taken.
        /// </summary>
        public RationalEigenSystem SquaredSingularValues() => (m.Transpose() * m).Eigen();

        /// <summary>
        /// The exact SVD $A = U \Sigma V^{\mathsf T}$ with square $U$ and $V$, singular values descending, or <c>null</c> if some
        /// eigenvalue of $A^{\mathsf T}A$ has no exact closed form here (roots of an irreducible cubic, for example).
        /// </summary>
        /// <remarks>
        /// The singular values are square roots of rationals, of elements of $\mathbb{Q}(\sqrt d)$ or of roots of biquadratic
        /// quartics. This is <see cref="Decompositions.SingularValueDecomposition"/> of the same matrix with the case without exact
        /// eigenvalues refused.
        /// </remarks>
        /// <param name="context">Evaluation settings for the simplifications.</param>
        public Decompositions.SVDecomposition? SVD(Core.Expressions.EvaluationContext? context = null)
        {
            var gram = m.Transpose() * m;
            var rationals = new Rational[gram.Rows, gram.Columns];
            for (int i = 0; i < gram.Rows; i++)
            {
                for (int j = 0; j < gram.Columns; j++)
                {
                    rationals[i, j] = gram[i, j];
                }
            }

            if (!Spectral.Eigen(rationals, context ?? Core.Expressions.EvaluationContext.Empty).Eigenvalues.All(e => e.IsExact))
            {
                return null;
            }

            var entries = new Core.Expressions.Expression[m.Rows, m.Columns];
            for (int i = 0; i < m.Rows; i++)
            {
                for (int j = 0; j < m.Columns; j++)
                {
                    entries[i, j] = Core.Expressions.Expression.Constant(m[i, j]);
                }
            }

            return Decompositions.SingularValueDecomposition(new Matrix(entries), context);
        }
    }
}
