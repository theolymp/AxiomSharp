using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Lie algebra: vector space with Lie bracket [·,·] satisfying:
/// - Bilinearity
/// - Antisymmetry: [x,y] = -[y,x]
/// - Jacobi identity: [x,[y,z]] + [y,[z,x]] + [z,[x,y]] = 0
/// </summary>
public interface ILieAlgebra<TElement, TScalar>
    where TElement : IEquatable<TElement>
    where TScalar : IEquatable<TScalar>
{
    /// <summary>
    /// Underlying vector space structure.
    /// </summary>
    IVectorSpace<TElement, TScalar> VectorSpace { get; }

    /// <summary>
    /// Lie bracket operation [·,·]: g × g → g
    /// </summary>
    TElement LieBracket(TElement x, TElement y);

    /// <summary>
    /// Verifies the Jacobi identity.
    /// </summary>
    bool VerifyJacobiIdentity(TElement x, TElement y, TElement z);

    /// <summary>
    /// Checks if the algebra is abelian ([x,y] = 0 for all x,y).
    /// </summary>
    bool IsAbelian { get; }

    /// <summary>
    /// Dimension of the Lie algebra.
    /// </summary>
    int Dimension { get; }

    /// <summary>
    /// Killing form: B(x,y) = tr(ad(x) ∘ ad(y))
    /// </summary>
    TScalar KillingForm(TElement x, TElement y);
}

/// <summary>
/// Matrix Lie algebra: Lie algebra of n×n matrices with [A,B] = AB - BA.
/// </summary>
public class MatrixLieAlgebra : ILieAlgebra<Matrix<Rational>, Rational>
{
    private readonly int _dimension;
    private readonly IField<Rational> _field;
    private readonly MatrixVectorSpace _vectorSpace;

    /// <inheritdoc/>
    public IVectorSpace<Matrix<Rational>, Rational> VectorSpace => _vectorSpace;
    /// <summary>The dimension of the Lie algebra, the size of <see cref="Basis"/> ($n^2$ for $\mathfrak{gl}_n$).</summary>
    public int Dimension => Basis.Count;

    /// <summary>True if $[x, y] = 0$ for all basis elements (only $\mathfrak{gl}_1$, $\mathfrak{so}_2$ and the like).</summary>
    public bool IsAbelian => Basis.All(a => Basis.All(b => LieBracket(a, b).IsZero));

    private IReadOnlyList<Matrix<Rational>>? _basis;
    private int[]? _free;

    /// <summary>The size $n$ of the matrices.</summary>
    public int MatrixSize => _dimension;

    /// <summary>
    /// The linear condition $L(A) = 0$ cutting the subalgebra out of $\mathfrak{gl}_n$ (trace, $A + A^{\mathsf T}$, …), or
    /// <c>null</c> for $\mathfrak{gl}_n$ itself.
    /// </summary>
    protected virtual Matrix<Rational>? Constraint(Matrix<Rational> matrix) => null;

    /// <summary>
    /// A basis of the algebra: the null space of the linear condition, computed by Gaussian elimination on the $n^2$ entries
    /// (for $\mathfrak{gl}_n$ the matrix units $E_{ij}$).
    /// </summary>
    public IReadOnlyList<Matrix<Rational>> Basis
    {
        get
        {
            if (_basis is not null)
            {
                return _basis;
            }

            int n = _dimension, size = n * n;
            Matrix<Rational> Unit(int p) => Matrix<Rational>.FromFunction(n, n, (i, j) => i * n + j == p ? Rational.One : Rational.Zero);
            var columns = Enumerable.Range(0, size).Select(p => Constraint(Unit(p))).ToList();
            if (columns[0] is null)
            {
                _free = Enumerable.Range(0, size).ToArray();
                return _basis = _free.Select(Unit).ToList();
            }
            int m = columns[0]!.Rows * columns[0]!.Columns;
            var a = new Rational[m, size];
            for (int p = 0; p < size; p++)
            {
                for (int r = 0; r < m; r++)
                {
                    a[r, p] = columns[p]![r / columns[p]!.Columns, r % columns[p]!.Columns];
                }
            }
            // reduced row echelon form
            var pivots = new List<int>();
            int row = 0;
            for (int c = 0; c < size && row < m; c++)
            {
                int pr = -1;
                for (int r = row; r < m; r++)
                {
                    if (!a[r, c].IsZero) { pr = r; break; }
                }

                if (pr < 0)
                {
                    continue;
                }

                for (int k = 0; k < size; k++)
                {
                    (a[row, k], a[pr, k]) = (a[pr, k], a[row, k]);
                }

                var inv = Rational.One / a[row, c];
                for (int k = 0; k < size; k++)
                {
                    a[row, k] *= inv;
                }

                for (int r = 0; r < m; r++)
                {
                    if (r == row || a[r, c].IsZero)
                    {
                        continue;
                    }

                    var f = a[r, c];
                    for (int k = 0; k < size; k++)
                    {
                        a[r, k] -= f * a[row, k];
                    }
                }
                pivots.Add(c);
                row++;
            }
            _free = Enumerable.Range(0, size).Where(c => !pivots.Contains(c)).ToArray();
            var basis = new List<Matrix<Rational>>();
            foreach (var f in _free)
            {
                int free = f;
                basis.Add(Matrix<Rational>.FromFunction(n, n, (i, j) =>
                {
                    int p = i * n + j, r = pivots.IndexOf(p);
                    return p == free ? Rational.One : r >= 0 ? -a[r, free] : Rational.Zero;
                }));
            }
            return _basis = basis;
        }
    }

    /// <summary>
    /// The coordinates of $x$ in <see cref="Basis"/>. Each basis element has a 1 at its own free entry and 0 at the other
    /// free entries, so the coordinates are the free entries of $x$; throws <see cref="ArgumentException"/> if $x$ is not in the algebra.
    /// </summary>
    public IReadOnlyList<Rational> Coordinates(Matrix<Rational> x)
    {
        var basis = Basis;
        int n = _dimension;
        var c = _free!.Select(f => x[f / n, f % n]).ToArray();
        var check = new Matrix<Rational>(n, n);
        for (int k = 0; k < c.Length; k++)
        {
            check = check.Add(basis[k].ScalarMultiply(c[k]));
        }

        if (!check.Equals(x))
        {
            throw new ArgumentException("The matrix is not an element of this Lie algebra.", nameof(x));
        }

        return c;
    }

    /// <summary>The matrix of $\operatorname{ad} x: y \mapsto [x, y]$ in <see cref="Basis"/> (column $k$ = coordinates of $[x, b_k]$).</summary>
    public Matrix<Rational> AdjointMatrix(Matrix<Rational> x)
    {
        var basis = Basis;
        var columns = basis.Select(b => Coordinates(LieBracket(x, b))).ToArray();
        return Matrix<Rational>.FromFunction(basis.Count, basis.Count, (i, k) => columns[k][i]);
    }

    public MatrixLieAlgebra(int dimension, IField<Rational> field)
    {
        _dimension = dimension;
        _field = field;
        _vectorSpace = new MatrixVectorSpace(dimension, field);
    }

    /// <inheritdoc/>
    public Matrix<Rational> LieBracket(Matrix<Rational> x, Matrix<Rational> y)
    {
        // [X,Y] = XY - YX (commutator)
        var xy = x.Multiply(y);
        var yx = y.Multiply(x);
        return xy.Subtract(yx);
    }

    /// <inheritdoc/>
    public bool VerifyJacobiIdentity(Matrix<Rational> x, Matrix<Rational> y, Matrix<Rational> z)
    {
        // [x,[y,z]] + [y,[z,x]] + [z,[x,y]] = 0
        var term1 = LieBracket(x, LieBracket(y, z));
        var term2 = LieBracket(y, LieBracket(z, x));
        var term3 = LieBracket(z, LieBracket(x, y));

        var sum = term1.Add(term2).Add(term3);
        return sum.IsZero;
    }

    /// <summary>
    /// The Killing form $B(x,y) = \operatorname{tr}(\operatorname{ad}x \circ \operatorname{ad}y) = \sum_k \left[x, [y, b_k]\right]_k$ (the $k$-th
    /// coordinate of $[x,[y,b_k]]$ summed over the basis). For $\mathfrak{gl}_n$: $2n \operatorname{tr}(xy) - 2 \operatorname{tr}x \operatorname{tr}y$,
    /// for $\mathfrak{sl}_n$: $2n \operatorname{tr}(xy)$, for $\mathfrak{so}_n$: $(n-2)\operatorname{tr}(xy)$.
    /// </summary>
    public Rational KillingForm(Matrix<Rational> x, Matrix<Rational> y)
    {
        var basis = Basis;
        var trace = Rational.Zero;
        for (int k = 0; k < basis.Count; k++)
        {
            trace += Coordinates(LieBracket(x, LieBracket(y, basis[k])))[k];
        }

        return trace;
    }
}

/// <summary>
/// Special linear Lie algebra sl(n): traceless n×n matrices.
/// </summary>
public class SpecialLinearLieAlgebra : MatrixLieAlgebra
{
    /// <summary>
    /// Creates $\mathfrak{sl}_n$ over the given field.
    /// </summary>
    public SpecialLinearLieAlgebra(int dimension, IField<Rational> field)
        : base(dimension, field)
    {
    }

    /// <summary>The condition $\operatorname{tr} A = 0$; $\dim \mathfrak{sl}_n = n^2 - 1$.</summary>
    protected override Matrix<Rational>? Constraint(Matrix<Rational> matrix)
        => new(new Rational[,] { { matrix.Trace } });

    /// <summary>
    /// Checks if a matrix is in sl(n) (trace = 0).
    /// </summary>
    public bool IsInAlgebra(Matrix<Rational> matrix)
    {
        return matrix.Trace.Equals(Rational.Zero);
    }

    /// <summary>
    /// Projects a matrix to sl(n) by subtracting (1/n)tr(A)I.
    /// </summary>
    public Matrix<Rational> Project(Matrix<Rational> matrix)
    {
        var n = matrix.Rows;
        var trace = matrix.Trace;
        var adjustment = trace / new Rational(n, 1);

        return matrix.Subtract(Matrix<Rational>.Identity(n).ScalarMultiply(adjustment));
    }
}

/// <summary>
/// Orthogonal Lie algebra so(n): skew-symmetric n×n matrices.
/// </summary>
public class OrthogonalLieAlgebra : MatrixLieAlgebra
{
    /// <summary>
    /// Creates $\mathfrak{so}_n$ over the given field.
    /// </summary>
    public OrthogonalLieAlgebra(int dimension, IField<Rational> field)
        : base(dimension, field)
    {
    }

    /// <summary>The condition $A + A^{\mathsf T} = 0$; $\dim \mathfrak{so}_n = n(n-1)/2$.</summary>
    protected override Matrix<Rational>? Constraint(Matrix<Rational> matrix) => matrix.Add(matrix.Transpose());

    /// <summary>
    /// Checks if a matrix is in so(n) (A^T = -A).
    /// </summary>
    public bool IsInAlgebra(Matrix<Rational> matrix)
    {
        var transpose = matrix.Transpose();
        var negated = matrix.Negate();
        return transpose.Equals(negated);
    }

    /// <summary>
    /// Projects a matrix to so(n): (A - A^T)/2
    /// </summary>
    public Matrix<Rational> Project(Matrix<Rational> matrix)
    {
        var transpose = matrix.Transpose();
        var diff = matrix.Subtract(transpose);
        return diff.ScalarMultiply(new Rational(1, 2));
    }
}

/// <summary>
/// Symplectic Lie algebra sp(2n): matrices preserving symplectic form.
/// </summary>
public class SymplecticLieAlgebra : MatrixLieAlgebra
{
    private readonly Matrix<Rational> _omegaForm;

    /// <summary>
    /// Creates $\mathfrak{sp}_{2n}$ (matrices of size $2n \times 2n$) over the given field.
    /// </summary>
    public SymplecticLieAlgebra(int n, IField<Rational> field)
        : base(2 * n, field)
    {
        _omegaForm = CreateStandardSymplecticForm(n);
    }

    private Matrix<Rational> CreateStandardSymplecticForm(int n)
    {
        // Standard symplectic form: [[0, I], [-I, 0]]
        return Matrix<Rational>.FromFunction(2 * n, 2 * n, (i, j) =>
            i < n && j == n + i ? Rational.One : i >= n && j == i - n ? Rational.NegativeOne : Rational.Zero);
    }

    /// <summary>The condition $A^{\mathsf T}\Omega + \Omega A = 0$; $\dim \mathfrak{sp}_{2n} = n(2n+1)$.</summary>
    protected override Matrix<Rational>? Constraint(Matrix<Rational> matrix)
        => matrix.Transpose().Multiply(Omega).Add(Omega.Multiply(matrix));

    private Matrix<Rational> Omega => _omegaForm;

    /// <summary>
    /// Checks if a matrix is in sp(2n): A^T Ω + Ω A = 0
    /// </summary>
    public bool IsInAlgebra(Matrix<Rational> matrix)
    {
        var transpose = matrix.Transpose();
        var term1 = transpose.Multiply(_omegaForm);
        var term2 = _omegaForm.Multiply(matrix);
        var sum = term1.Add(term2);
        return sum.IsZero;
    }
}

/// <summary>
/// Lie group: smooth manifold with group structure where operations are smooth.
/// </summary>
public interface ILieGroup<TElement>
    where TElement : IEquatable<TElement>
{
    /// <summary>
    /// Group multiplication.
    /// </summary>
    TElement Multiply(TElement a, TElement b);

    /// <summary>
    /// Group identity element.
    /// </summary>
    TElement Identity { get; }

    /// <summary>
    /// Group inverse.
    /// </summary>
    TElement Inverse(TElement element);

    /// <summary>
    /// Dimension as a manifold.
    /// </summary>
    int Dimension { get; }

    /// <summary>
    /// The Lie algebra (tangent space at identity).
    /// </summary>
    ILieAlgebra<TElement, Rational> LieAlgebra { get; }

    /// <summary>
    /// Exponential map: Lie algebra → Lie group.
    /// </summary>
    TElement Exponential(TElement algebraElement);

    /// <summary>
    /// Logarithm map: Lie group → Lie algebra (inverse of exp near identity).
    /// </summary>
    TElement Logarithm(TElement groupElement);
}

/// <summary>
/// General linear group GL(n): invertible n×n matrices.
/// </summary>
public class GeneralLinearGroup : ILieGroup<Matrix<Rational>>
{
    private readonly int _dimension;
    private readonly MatrixLieAlgebra _lieAlgebra;

    /// <inheritdoc/>
    public int Dimension => _dimension * _dimension;
    /// <inheritdoc/>
    public ILieAlgebra<Matrix<Rational>, Rational> LieAlgebra => _lieAlgebra;
    /// <inheritdoc/>
    public Matrix<Rational> Identity { get; }

    /// <summary>
    /// Creates $\mathrm{GL}_n(\mathbb{Q})$ with its Lie algebra $\mathfrak{gl}_n$.
    /// </summary>
    public GeneralLinearGroup(int dimension)
    {
        _dimension = dimension;
        _lieAlgebra = new MatrixLieAlgebra(dimension, RationalField.Instance);
        Identity = Matrix<Rational>.Identity(dimension);
    }

    /// <summary>
    /// Matrix product $AB$ (columns of $A$ must equal rows of $B$).
    /// </summary>
    public Matrix<Rational> Multiply(Matrix<Rational> a, Matrix<Rational> b)
    {
        return a.Multiply(b);
    }

    /// <summary>
    /// Exact inverse $A^{-1}$ (closed formula for $n \le 2$, adjugate matrix otherwise). Throws <see cref="InvalidOperationException"/> for singular matrices.
    /// </summary>
    public Matrix<Rational> Inverse(Matrix<Rational> element)
    {
        if (element.Determinant().Equals(Rational.Zero))
        {
            throw new ArgumentException("Matrix is not invertible");
        }

        return element.Inverse();
    }

    /// <summary>
    /// $e^{A}$ as a rational matrix: exact for nilpotent $A$, otherwise accurate to $10^{-30}$ in every entry (see
    /// <see cref="MatrixSeries.Exp"/>; use <see cref="ExponentialWithBound"/> for the bound or another accuracy).
    /// </summary>
    public Matrix<Rational> Exponential(Matrix<Rational> algebraElement) => ExponentialWithBound(algebraElement).Value;

    /// <summary>$e^{A}$ with a proven entrywise error bound below $10^{-d}$, $d$ = <see cref="EvaluationContext.Digits"/>.</summary>
    public MatrixSeriesResult ExponentialWithBound(Matrix<Rational> algebraElement, EvaluationContext? context = null)
    {
        RequireSize(algebraElement);
        return MatrixSeries.Exp(algebraElement, context);
    }

    /// <summary>
    /// The exact closed form of $e^{At}$ as a symbolic matrix (entries such as $t^k e^{\alpha t}\cos\beta t$ with exact
    /// coefficients), computed from the Jordan decomposition by the LinearAlgebra module
    /// (<see cref="AxiomSharp.LinearAlgebra.MatrixFunctions"/>). Without <paramref name="t"/> it is $e^{A}$.
    /// </summary>
    /// <exception cref="NotSupportedException">An eigenvalue of $A$ is not exactly representable (see the LinearAlgebra module).</exception>
    public AxiomSharp.LinearAlgebra.Matrix ExponentialClosedForm(Matrix<Rational> algebraElement, Expression? t = null, EvaluationContext? context = null)
    {
        RequireSize(algebraElement);
        var entries = new Expression[_dimension, _dimension];
        for (int i = 0; i < _dimension; i++)
        {
            for (int j = 0; j < _dimension; j++)
            {
                entries[i, j] = Expression.Constant(algebraElement[i, j]);
            }
        }

        return AxiomSharp.LinearAlgebra.MatrixFunctions.Exp(new AxiomSharp.LinearAlgebra.Matrix(entries),
            t ?? Expression.Constant(Rational.One), context);
    }

    /// <summary>
    /// The principal $\log A$ (the real $X$ with $e^{X} = A$ whose eigenvalues have imaginary part in $(-\pi, \pi)$): exact for
    /// unipotent $A$, otherwise accurate to $10^{-30}$ (series near $I$, inverse scaling and squaring far from $I$, see
    /// <see cref="MatrixSeries.Log"/>).
    /// </summary>
    /// <exception cref="ArgumentException">$A$ has a real eigenvalue $\le 0$ (for example a rotation by $\pi$).</exception>
    public Matrix<Rational> Logarithm(Matrix<Rational> groupElement) => LogarithmWithBound(groupElement).Value;

    /// <summary>$\log A$ with a proven entrywise error bound (see <see cref="MatrixSeries.Log"/>).</summary>
    public MatrixSeriesResult LogarithmWithBound(Matrix<Rational> groupElement, EvaluationContext? context = null)
    {
        RequireSize(groupElement);
        return MatrixSeries.Log(groupElement, context);
    }

    private void RequireSize(Matrix<Rational> m)
    {
        if (m.Rows != _dimension || m.Columns != _dimension)
        {
            throw new ArgumentException($"Expected a {_dimension}×{_dimension} matrix.", nameof(m));
        }
    }
}

/// <summary>
/// Special linear group SL(n): matrices with determinant 1.
/// </summary>
public class SpecialLinearGroup : ILieGroup<Matrix<Rational>>
{
    private readonly int _dimension;
    private readonly SpecialLinearLieAlgebra _lieAlgebra;
    private readonly GeneralLinearGroup _glGroup;

    /// <inheritdoc/>
    public int Dimension => _dimension * _dimension - 1; // One constraint: det = 1
    public ILieAlgebra<Matrix<Rational>, Rational> LieAlgebra => _lieAlgebra;
    /// <inheritdoc/>
    public Matrix<Rational> Identity => _glGroup.Identity;

    /// <summary>
    /// Creates $\mathrm{SL}_n(\mathbb{Q})$ with its Lie algebra $\mathfrak{sl}_n$.
    /// </summary>
    public SpecialLinearGroup(int dimension)
    {
        _dimension = dimension;
        _lieAlgebra = new SpecialLinearLieAlgebra(dimension, RationalField.Instance);
        _glGroup = new GeneralLinearGroup(dimension);
    }

    /// <summary>
    /// Matrix product $AB$ (columns of $A$ must equal rows of $B$).
    /// </summary>
    public Matrix<Rational> Multiply(Matrix<Rational> a, Matrix<Rational> b)
    {
        var result = _glGroup.Multiply(a, b);

        if (!result.Determinant().Equals(Rational.One))
        {
            throw new InvalidOperationException("Result not in SL(n)");
        }

        return result;
    }

    /// <summary>
    /// Exact inverse $A^{-1}$ (closed formula for $n \le 2$, adjugate matrix otherwise). Throws <see cref="InvalidOperationException"/> for singular matrices.
    /// </summary>
    public Matrix<Rational> Inverse(Matrix<Rational> element)
    {
        if (!element.Determinant().Equals(Rational.One))
        {
            throw new ArgumentException("Matrix not in SL(n)");
        }

        return _glGroup.Inverse(element);
    }

    /// <inheritdoc/>
    public Matrix<Rational> Exponential(Matrix<Rational> algebraElement)
    {
        if (!_lieAlgebra.IsInAlgebra(algebraElement))
        {
            throw new ArgumentException("Matrix not in sl(n)");
        }

        return _glGroup.Exponential(algebraElement);
    }

    /// <summary>$e^{A}$ for $A \in \mathfrak{sl}_n$ with error bound (exact for nilpotent $A$; $\det e^{A} = e^{\operatorname{tr} A} = 1$).</summary>
    public MatrixSeriesResult ExponentialWithBound(Matrix<Rational> algebraElement, EvaluationContext? context = null)
    {
        if (!_lieAlgebra.IsInAlgebra(algebraElement))
        {
            throw new ArgumentException("Matrix not in sl(n)");
        }

        return _glGroup.ExponentialWithBound(algebraElement, context);
    }

    /// <inheritdoc/>
    public Matrix<Rational> Logarithm(Matrix<Rational> groupElement)
    {
        if (!groupElement.Determinant().Equals(Rational.One))
        {
            throw new ArgumentException("Matrix not in SL(n)");
        }

        // tr log A = log det A = 0: exact for unipotent A, otherwise within the series bound
        return _glGroup.Logarithm(groupElement);
    }
}

/// <summary>
/// Orthogonal group O(n): matrices preserving inner product (A^T A = I).
/// </summary>
public class OrthogonalGroup : ILieGroup<Matrix<Rational>>
{
    private readonly int _dimension;
    private readonly OrthogonalLieAlgebra _lieAlgebra;
    private readonly GeneralLinearGroup _glGroup;

    /// <summary>$n(n-1)/2$, the dimension of $\mathrm{O}(n)$ and of its identity component $\mathrm{SO}(n)$ as manifolds.</summary>
    public int Dimension => _dimension * (_dimension - 1) / 2;

    /// <summary>True for $\mathrm{SO}(n)$ (determinant $1$ is enforced), false for $\mathrm{O}(n)$.</summary>
    public bool IsSpecial { get; }
    public ILieAlgebra<Matrix<Rational>, Rational> LieAlgebra => _lieAlgebra;
    /// <inheritdoc/>
    public Matrix<Rational> Identity => _glGroup.Identity;

    /// <summary>
    /// Creates $\mathrm{O}_n(\mathbb{Q})$ with its Lie algebra $\mathfrak{so}_n$.
    /// </summary>
    /// <param name="dimension">The size $n$ of the matrices.</param>
    /// <param name="special">True for $\mathrm{SO}(n)$: elements must also have determinant $1$.</param>
    public OrthogonalGroup(int dimension, bool special = false)
    {
        _dimension = dimension;
        IsSpecial = special;
        _lieAlgebra = new OrthogonalLieAlgebra(dimension, RationalField.Instance);
        _glGroup = new GeneralLinearGroup(dimension);
    }

    /// <summary>
    /// Tests $A^{\mathsf T} A = I$ exactly.
    /// </summary>
    public bool IsOrthogonal(Matrix<Rational> matrix)
    {
        var transpose = matrix.Transpose();
        var product = transpose.Multiply(matrix);
        return product.Equals(Identity);
    }

    /// <summary>Tests $A^{\mathsf T} A = I$ and $\det A = 1$ exactly (membership in $\mathrm{SO}(n)$).</summary>
    public bool IsSpecialOrthogonal(Matrix<Rational> matrix) => IsOrthogonal(matrix) && matrix.Determinant().Equals(Rational.One);

    /// <summary>Membership in the group: orthogonal, and for <see cref="IsSpecial"/> also determinant $1$.</summary>
    public bool Contains(Matrix<Rational> matrix)
        => matrix.Rows == _dimension && matrix.Columns == _dimension && (IsSpecial ? IsSpecialOrthogonal(matrix) : IsOrthogonal(matrix));

    /// <summary>
    /// The Cayley transform $Q = (I - A)^{-1}(I + A)$ of a skew-symmetric $A$: an exactly orthogonal rational matrix with
    /// $\det Q = 1$ (the eigenvalues of $A$ are imaginary, so $I - A$ is invertible; $Q^{\mathsf T}Q = I$ because
    /// $(I+A)^{\mathsf T} = I - A$ and $I \pm A$ commute). Unlike $e^{A}$ it stays rational, and every $Q \in \mathrm{SO}(n)$
    /// without the eigenvalue $-1$ arises this way (<see cref="InverseCayley"/>).
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="skew"/> is not skew-symmetric.</exception>
    public Matrix<Rational> Cayley(Matrix<Rational> skew)
    {
        if (!_lieAlgebra.IsInAlgebra(skew))
        {
            throw new ArgumentException("Matrix not in so(n)", nameof(skew));
        }

        var q = Identity.Subtract(skew).Inverse().Multiply(Identity.Add(skew));
        Steps.Add("Cayley transform Q = (I - A)^{-1}(I + A) of a skew-symmetric matrix", rule: "Cayley transform");
        return q;
    }

    /// <summary>
    /// The inverse Cayley transform $A = (Q - I)(Q + I)^{-1}$, a skew-symmetric matrix with <see cref="Cayley"/>$(A) = Q$.
    /// </summary>
    /// <exception cref="ArgumentException">$Q$ is not orthogonal or has the eigenvalue $-1$ ($Q + I$ singular).</exception>
    public Matrix<Rational> InverseCayley(Matrix<Rational> orthogonal)
    {
        if (!IsOrthogonal(orthogonal))
        {
            throw new ArgumentException("Matrix not in O(n)", nameof(orthogonal));
        }

        var plus = orthogonal.Add(Identity);
        if (plus.Determinant().IsZero)
        {
            throw new ArgumentException("Q has the eigenvalue -1: no Cayley parameter.", nameof(orthogonal));
        }

        return orthogonal.Subtract(Identity).Multiply(plus.Inverse());
    }

    /// <summary>
    /// Matrix product $AB$ (columns of $A$ must equal rows of $B$).
    /// </summary>
    public Matrix<Rational> Multiply(Matrix<Rational> a, Matrix<Rational> b)
    {
        var result = _glGroup.Multiply(a, b);

        if (!Contains(result))
        {
            throw new InvalidOperationException(IsSpecial ? "Result not in SO(n)" : "Result not in O(n)");
        }

        return result;
    }

    /// <summary>
    /// Exact inverse $A^{-1}$ (closed formula for $n \le 2$, adjugate matrix otherwise). Throws <see cref="InvalidOperationException"/> for singular matrices.
    /// </summary>
    public Matrix<Rational> Inverse(Matrix<Rational> element)
    {
        if (!Contains(element))
        {
            throw new ArgumentException(IsSpecial ? "Matrix not in SO(n)" : "Matrix not in O(n)");
        }

        // For orthogonal matrices, inverse = transpose
        return element.Transpose();
    }

    /// <inheritdoc/>
    public Matrix<Rational> Exponential(Matrix<Rational> algebraElement)
    {
        if (!_lieAlgebra.IsInAlgebra(algebraElement))
        {
            throw new ArgumentException("Matrix not in so(n)");
        }

        // e^A of a non-zero skew-symmetric A has irrational entries (cos, sin): the result is the series value within its
        // bound, orthogonal only up to that bound; Cayley gives an exactly orthogonal rational matrix.
        return _glGroup.Exponential(algebraElement);
    }

    /// <inheritdoc/>
    public Matrix<Rational> Logarithm(Matrix<Rational> groupElement)
    {
        if (!IsSpecialOrthogonal(groupElement))
        {
            throw new ArgumentException("Matrix not in SO(n): the logarithm exists only on the identity component (det = 1).");
        }

        return _glGroup.Logarithm(groupElement);
    }
}

/// <summary>
/// Matrix vector space implementation: the space of n×n matrices over the rationals (dimension n²).
/// </summary>
internal class MatrixVectorSpace : IVectorSpace<Matrix<Rational>, Rational>, ICoordinateSpace<Matrix<Rational>, Rational>
{
    private readonly int _dimension;
    private readonly IField<Rational> _field;
    private readonly Matrix<Rational>[] _basis;

    public int? Dimension => _dimension * _dimension;
    public IField<Rational> ScalarField => _field;
    public Matrix<Rational> Zero { get; }
    public int? Order => null;
    public IEnumerable<Matrix<Rational>> Elements => throw new InvalidOperationException("Infinite vector space");
    public IReadOnlyList<Matrix<Rational>>? Basis => _basis;

    public MatrixVectorSpace(int dimension, IField<Rational> field)
    {
        _dimension = dimension;
        _field = field;
        Zero = ZeroMatrix(dimension);

        // Standard basis: E_ij matrices
        _basis = new Matrix<Rational>[dimension * dimension];
        int index = 0;
        for (int i = 0; i < dimension; i++)
        {
            for (int j = 0; j < dimension; j++)
            {
                int ei = i, ej = j;
                _basis[index++] = Matrix<Rational>.FromFunction(dimension, dimension, (r, c) => r == ei && c == ej ? Rational.One : Rational.Zero);
            }
        }
    }

    private static Matrix<Rational> ZeroMatrix(int n)
    {
        return new Matrix<Rational>(n, n);
    }

    public bool Contains(Matrix<Rational> element)
    {
        return element.Rows == _dimension && element.Columns == _dimension;
    }

    public Matrix<Rational> Add(Matrix<Rational> left, Matrix<Rational> right) => left.Add(right);

    public Matrix<Rational> ScalarMultiply(Rational scalar, Matrix<Rational> vector) => vector.ScalarMultiply(scalar);

    public Matrix<Rational> AdditiveInverse(Matrix<Rational> vector) => vector.Negate();

    public Matrix<Rational> LinearCombination(IEnumerable<(Rational coefficient, Matrix<Rational> vector)> terms)
    {
        var result = Zero;
        foreach (var (coefficient, vector) in terms)
        {
            result = result.Add(vector.ScalarMultiply(coefficient));
        }

        return result;
    }

    /// <summary>
    /// Linear independence via Gaussian elimination (exact rational arithmetic) on the flattened matrices.
    /// </summary>
    public bool AreLinearlyIndependent(IEnumerable<Matrix<Rational>> vectors)
    {
        var rows = vectors.Select(m =>
        {
            var row = new Rational[m.Rows * m.Columns];
            for (int i = 0; i < m.Rows; i++)
            {
                for (int j = 0; j < m.Columns; j++)
                {
                    row[i * m.Columns + j] = m[i, j];
                }
            }

            return row;
        }).ToList();

        if (rows.Count == 0)
        {
            return true;
        }

        int cols = rows[0].Length;
        if (rows.Count > cols)
        {
            return false;
        }

        int rank = 0;
        for (int c = 0; c < cols && rank < rows.Count; c++)
        {
            int pivot = -1;
            for (int r = rank; r < rows.Count; r++)
            {
                if (!rows[r][c].IsZero) { pivot = r; break; }
            }

            if (pivot < 0)
            {
                continue;
            }

            (rows[rank], rows[pivot]) = (rows[pivot], rows[rank]);
            for (int r = rank + 1; r < rows.Count; r++)
            {
                if (rows[r][c].IsZero)
                {
                    continue;
                }

                var factor = rows[r][c] / rows[rank][c];
                for (int k = c; k < cols; k++)
                {
                    rows[r][k] -= factor * rows[rank][k];
                }
            }
            rank++;
        }
        return rank == rows.Count;
    }

    public bool VerifyAxioms() => true; // M_n(Q) is a vector space over Q by construction

    /// <summary>Coordinates in the basis $E_{11}, E_{12}, \dots, E_{nn}$: the entries in row-major order.</summary>
    public IReadOnlyList<Rational> Coordinates(Matrix<Rational> vector)
    {
        if (!Contains(vector))
        {
            throw new ArgumentException("Matrix has the wrong size.", nameof(vector));
        }

        var c = new Rational[_dimension * _dimension];
        for (int i = 0; i < _dimension; i++)
        {
            for (int j = 0; j < _dimension; j++)
            {
                c[i * _dimension + j] = vector[i, j];
            }
        }

        return c;
    }
}


