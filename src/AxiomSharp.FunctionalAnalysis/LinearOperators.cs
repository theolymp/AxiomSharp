using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.Formulas.Calculus;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>
/// Linear operators on Banach and Hilbert spaces
/// Bounded and unbounded linear operators (finite-dimensional case: linear maps)
/// </summary>
public abstract class LinearOperator<TDomain, TRange>
{
    /// <summary>
    /// Applies the linear operator T: X → Y
    /// Must satisfy: T(ax + by) = aT(x) + bT(y)
    /// </summary>
    public abstract TRange Apply(TDomain x);

    /// <summary>
    /// Operator norm: ||T|| = sup{||T(x)|| : ||x|| ≤ 1}
    /// </summary>
    public abstract Rational OperatorNorm { get; }

    /// <summary>
    /// Checks if operator is bounded: ||T(x)|| ≤ M||x|| for some M > 0
    /// </summary>
    public virtual bool IsBounded => true;

    /// <summary>
    /// Composition of operators: (S ∘ T)(x) = S(T(x))
    /// </summary>
    public static CompositeOperator<TDomain, TIntermediate, TRange> Compose<TIntermediate>(
        LinearOperator<TIntermediate, TRange> second,
        LinearOperator<TDomain, TIntermediate> first)
    {
        return new CompositeOperator<TDomain, TIntermediate, TRange>(second, first);
    }
}

/// <summary>
/// Composition of two linear operators
/// </summary>
public class CompositeOperator<TDomain, TIntermediate, TRange> : LinearOperator<TDomain, TRange>
{
    private readonly LinearOperator<TIntermediate, TRange> _second;
    private readonly LinearOperator<TDomain, TIntermediate> _first;

    /// <summary>
    /// Creates $S \circ T$ from the operators <paramref name="second"/> ($S$) and <paramref name="first"/> ($T$).
    /// </summary>
    public CompositeOperator(LinearOperator<TIntermediate, TRange> second, LinearOperator<TDomain, TIntermediate> first)
    {
        _second = second;
        _first = first;
    }

    /// <summary>
    /// Returns $S(T(x))$.
    /// </summary>
    public override TRange Apply(TDomain x) => _second.Apply(_first.Apply(x));

    /// <summary>
    /// Upper bound $\|S\|\,\|T\|$ for $\|S \circ T\|$ (the product, not the exact norm of the composition).
    /// </summary>
    public override Rational OperatorNorm => _second.OperatorNorm * _first.OperatorNorm;
}

/// <summary>
/// Self-adjoint operators on Hilbert spaces
/// Self-adjoint operators (finite-dimensional case: symmetric matrices)
/// </summary>
public abstract class SelfAdjointOperator<T> : LinearOperator<T, T>
{
    /// <summary>
    /// The Hilbert space in which the operator acts.
    /// </summary>
    protected readonly HilbertSpace<T> _space;

    /// <summary>
    /// Initialises the operator on <paramref name="space"/>.
    /// </summary>
    protected SelfAdjointOperator(HilbertSpace<T> space)
    {
        _space = space;
    }

    /// <summary>
    /// Checks the self-adjoint property $\langle Tx, y\rangle = \langle x, Ty\rangle$ for the given elements, exactly.
    /// For matrices use <see cref="MatrixOperator.IsSelfAdjoint"/>, which decides it for all $x, y$.
    /// </summary>
    public bool VerifySelfAdjoint(T x, T y) =>
        _space.InnerProduct.Compute(Apply(x), y) == _space.InnerProduct.Compute(x, Apply(y));

    /// <summary>
    /// Rayleigh quotient: R(x) = ⟨T(x),x⟩ / ⟨x,x⟩
    /// Used for eigenvalue approximation
    /// </summary>
    public Rational RayleighQuotient(T x)
    {
        var innerProductTx = _space.InnerProduct.Compute(Apply(x), x);
        var innerProductX = _space.InnerProduct.Compute(x, x);

        if (innerProductX.IsZero)
        {
            throw new ArgumentException("Vector x cannot be zero");
        }

        return innerProductTx / innerProductX;
    }
}

/// <summary>
/// Matrix representation of linear operators in finite dimensions
/// Matrix representation of linear maps
/// </summary>
public class MatrixOperator : LinearOperator<ImmutableArray<Rational>, ImmutableArray<Rational>>
{
    private readonly ImmutableArray<ImmutableArray<Rational>> _matrix;
    private readonly int _rows;
    private readonly int _cols;

    /// <summary>
    /// Creates the operator $x \mapsto Ax$ from the rows of a rectangular matrix.
    /// </summary>
    /// <exception cref="ArgumentException">The matrix is empty or not rectangular.</exception>
    public MatrixOperator(ImmutableArray<ImmutableArray<Rational>> matrix)
    {
        if (matrix.IsEmpty)
        {
            throw new ArgumentException("Matrix cannot be empty");
        }

        _matrix = matrix;
        _rows = matrix.Length;
        _cols = matrix[0].Length;

        // Verify rectangular matrix
        if (matrix.Any(row => row.Length != _cols))
        {
            throw new ArgumentException("Matrix must be rectangular");
        }
    }

    /// <summary>
    /// Matrix-vector product $(Ax)_i = \sum_j a_{ij} x_j$; exact.
    /// </summary>
    /// <exception cref="ArgumentException">The vector length differs from the number of columns.</exception>
    public override ImmutableArray<Rational> Apply(ImmutableArray<Rational> x)
    {
        if (x.Length != _cols)
        {
            throw new ArgumentException($"Vector dimension {x.Length} must match matrix columns {_cols}");
        }

        var result = new Rational[_rows];
        for (int i = 0; i < _rows; i++)
        {
            result[i] = Rational.Zero;
            for (int j = 0; j < _cols; j++)
            {
                result[i] += _matrix[i][j] * x[j];
            }
        }

        return result.ToImmutableArray();
    }

    /// <summary>Number of rows $m$ of $A$.</summary>
    public int RowCount => _rows;

    /// <summary>Number of columns $n$ of $A$.</summary>
    public int ColumnCount => _cols;

    /// <summary>The rows of $A$.</summary>
    public ImmutableArray<ImmutableArray<Rational>> Entries => _matrix;

    /// <summary>
    /// Operator norm for the Euclidean norms: the spectral norm $\|A\|_2 = \sqrt{\lambda_{\max}(A^{\mathsf T}A)}$
    /// (exact when $\lambda_{\max}$ is the square of a rational, otherwise accurate to <see cref="RationalMath.DefaultDigits"/> digits).
    /// </summary>
    public override Rational OperatorNorm => RationalMath.Sqrt(SpectralNormSquared());

    /// <summary>
    /// $\|A\|_2^2 = \lambda_{\max}(A^{\mathsf T}A)$, the largest eigenvalue of the symmetric positive semidefinite matrix
    /// $A^{\mathsf T}A$ (exact when it is rational; eigenvalues from the LinearAlgebra module).
    /// </summary>
    public Rational SpectralNormSquared(EvaluationContext? context = null)
    {
        var ctx = context ?? EvaluationContext.Empty;
        var ata = ToMatrix().Transpose() * ToMatrix();
        var eig = Decompositions.Eigenvalues(ata, context: ctx);
        var max = eig.Eigenvalues.Elements.Select(e => e.Evaluate(ctx)).Max();
        Steps.AddValue("Largest eigenvalue of A^T A", @"\lambda_{\max}(A^{\mathsf T}A)", max);
        return max;
    }

    /// <summary>
    /// Operator norm $\|A\|_1 = \max_j \sum_i |a_{ij}|$ for the norm $\|x\|_1$ on both sides (largest absolute column sum); exact.
    /// </summary>
    public Rational OneNorm =>
        Enumerable.Range(0, _cols).Select(j => _matrix.Aggregate(Rational.Zero, (s, row) => s + Rational.Abs(row[j]))).Max();

    /// <summary>
    /// Operator norm $\|A\|_\infty = \max_i \sum_j |a_{ij}|$ for the maximum norm on both sides (largest absolute row sum); exact.
    /// </summary>
    public Rational InfinityNorm =>
        _matrix.Select(row => row.Aggregate(Rational.Zero, (s, a) => s + Rational.Abs(a))).Max();

    /// <summary>
    /// Operator norm for the given vector $p$-norm on domain and range: $p = 1$ and $p = \infty$ (pass <c>null</c>) are exact,
    /// $p = 2$ is the spectral norm.
    /// </summary>
    /// <exception cref="NotSupportedException">Other $p$ (no closed formula).</exception>
    public Rational OperatorNormFor(Rational? p)
    {
        if (p is null)
        {
            return InfinityNorm;
        }

        if (p.Value == Rational.One)
        {
            return OneNorm;
        }

        if (p.Value == new Rational(2))
        {
            return OperatorNorm;
        }

        throw new NotSupportedException("Matrix operator norms are available for p = 1, 2 and infinity.");
    }

    /// <summary>Frobenius norm $\sqrt{\sum a_{ij}^2}$ (an upper bound of the spectral norm).</summary>
    public Rational FrobeniusNorm
    {
        get
        {
            var sumSquares = Rational.Zero;
            foreach (var row in _matrix)
            {
                foreach (var element in row)
                {
                    sumSquares += element * element;
                }
            }

            return RationalMath.Sqrt(sumSquares);
        }
    }

    /// <summary>
    /// Adjoint $A^*$ with respect to the Euclidean inner products, $\langle Ax, y\rangle = \langle x, A^* y\rangle$: for a real
    /// matrix the transpose $A^{\mathsf T}$.
    /// </summary>
    public MatrixOperator Adjoint()
    {
        var rows = new ImmutableArray<Rational>[_cols];
        for (int j = 0; j < _cols; j++)
        {
            rows[j] = [.. Enumerable.Range(0, _rows).Select(i => _matrix[i][j])];
        }

        return new MatrixOperator([.. rows]);
    }

    /// <summary>Self-adjoint ($A = A^*$, a symmetric matrix); decided exactly.</summary>
    public bool IsSelfAdjoint =>
        _rows == _cols && Enumerable.Range(0, _rows).All(i => Enumerable.Range(0, i).All(j => _matrix[i][j] == _matrix[j][i]));

    /// <summary>Normal ($AA^* = A^*A$); self-adjoint, skew-symmetric and orthogonal matrices are normal. Decided exactly.</summary>
    public bool IsNormal
    {
        get
        {
            if (_rows != _cols)
            {
                return false;
            }

            var adj = Adjoint();
            return (this * adj)._matrix.Zip((adj * this)._matrix).All(p => p.First.SequenceEqual(p.Second));
        }
    }

    /// <summary>Composition $(S \circ T)$ as the exact matrix product $ST$.</summary>
    /// <exception cref="ArgumentException">The sizes do not fit.</exception>
    public static MatrixOperator operator *(MatrixOperator s, MatrixOperator t)
    {
        if (s._cols != t._rows)
        {
            throw new ArgumentException("Matrix sizes do not fit for the product.");
        }

        var rows = new ImmutableArray<Rational>[s._rows];
        for (int i = 0; i < s._rows; i++)
        {
            var row = new Rational[t._cols];
            for (int j = 0; j < t._cols; j++)
            {
                var sum = Rational.Zero;
                for (int k = 0; k < s._cols; k++)
                {
                    sum += s._matrix[i][k] * t._matrix[k][j];
                }

                row[j] = sum;
            }
            rows[i] = [.. row];
        }
        return new MatrixOperator([.. rows]);
    }

    private AxiomSharp.LinearAlgebra.Matrix ToMatrix() => FiniteSpectrum.ToMatrix(_matrix);

    /// <summary>
    /// Computes determinant for square matrices using Gaussian elimination
    /// </summary>
    public Rational Determinant()
    {
        if (_rows != _cols)
        {
            throw new InvalidOperationException("Determinant is only defined for square matrices");
        }

        var n = _rows;
        var matrix = _matrix.Select(row => row.ToArray()).ToArray();
        var det = Rational.One;

        for (int i = 0; i < n; i++)
        {
            int pivot = -1;
            for (int k = i; k < n; k++)
            {
                if (!matrix[k][i].IsZero) { pivot = k; break; }
            }

            if (pivot < 0)
            {
                return Rational.Zero; // singular
            }

            if (pivot != i)
            {
                (matrix[i], matrix[pivot]) = (matrix[pivot], matrix[i]);
                det = -det;
            }

            det *= matrix[i][i];
            for (int k = i + 1; k < n; k++)
            {
                var factor = matrix[k][i] / matrix[i][i];
                for (int j = i; j < n; j++)
                {
                    matrix[k][j] -= factor * matrix[i][j];
                }
            }
        }
        return det;
    }

    /// <summary>Characteristic polynomial $\det(\lambda I - A)$ (exact).</summary>
    /// <exception cref="InvalidOperationException">The matrix is not square.</exception>
    public Polynomial<Rational> CharacteristicPolynomial()
    {
        if (_rows != _cols)
        {
            throw new InvalidOperationException("The characteristic polynomial is only defined for square matrices");
        }

        return FiniteSpectrum.CharacteristicPolynomial(_matrix);
    }

    /// <summary>
    /// The spectrum $\sigma(A)$: all eigenvalues, complex ones included, with algebraic multiplicities
    /// (see <see cref="FiniteSpectrum"/>; rational eigenvalues are exact, others accurate to <c>context.Digits</c>).
    /// In finite dimension the spectrum consists of eigenvalues only: $A - \lambda I$ is invertible exactly when
    /// $\det(\lambda I - A) \ne 0$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The matrix is not square.</exception>
    public ImmutableArray<SpectralValue> Spectrum(EvaluationContext? context = null)
    {
        if (_rows != _cols)
        {
            throw new InvalidOperationException("Eigenvalues are only defined for square matrices");
        }

        return FiniteSpectrum.Eigenvalues(_matrix, context);
    }

    /// <summary>
    /// Eigenvalues together with bases of the eigenspaces $\ker(A - \lambda I)$ and the geometric multiplicities (LinearAlgebra's
    /// <see cref="AxiomSharp.LinearAlgebra.Spectral.Eigen(AxiomSharp.LinearAlgebra.Matrix, EvaluationContext?)"/>): exact for eigenvalues
    /// in a field $\mathbb{Q}(\sqrt d, i)$; for roots of irreducible factors of higher degree the eigenspace is computed exactly over
    /// $\mathbb{Q}(\theta)$ and evaluated at the approximate root.
    /// </summary>
    /// <exception cref="InvalidOperationException">The matrix is not square.</exception>
    public AxiomSharp.LinearAlgebra.EigenSystem EigenSystem(EvaluationContext? context = null)
    {
        if (_rows != _cols)
        {
            throw new InvalidOperationException("Eigenvectors are only defined for square matrices");
        }

        return AxiomSharp.LinearAlgebra.Spectral.Eigen(ToMatrix(), context);
    }

    /// <summary>
    /// Spectral radius $\rho(A) = \max_{\lambda \in \sigma(A)} |\lambda|$ (exact when the extremal $|\lambda|$ is rational).
    /// It is a lower bound of every operator norm: $\rho(A) \le \|A\|$.
    /// </summary>
    public Rational SpectralRadius(EvaluationContext? context = null)
    {
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var max2 = Spectrum(context).Select(v => v.Value.Re * v.Value.Re + v.Value.Im * v.Value.Im).Max();
        return RationalMath.Sqrt(max2, digits);
    }

    /// <summary>
    /// All eigenvalues as complex numbers, each repeated according to its multiplicity (see <see cref="Spectrum"/>);
    /// complex eigenvalues of any size are supported.
    /// </summary>
    /// <param name="maxIterations">Retained for compatibility; not used.</param>
    public ImmutableList<ComplexOf<Rational>> ComputeEigenvalues(int maxIterations = 100) =>
        [.. Spectrum().SelectMany(v => Enumerable.Repeat(v.Value, v.Multiplicity))];
}

/// <summary>
/// Integral operators on function spaces
/// Fredholm integral operator with kernel $K$
/// </summary>
public class IntegralOperator : LinearOperator<Expression, Expression>
{
    private readonly Expression _kernel; // K(x,y)
    private readonly Rational _lowerBound;
    private readonly Rational _upperBound;

    /// <summary>
    /// Creates the operator $(Tf)(x) = \int_a^b K(x, y) f(y)\,dy$ with the given kernel and limits.
    /// </summary>
    public IntegralOperator(Expression kernel, Rational lowerBound, Rational upperBound)
    {
        _kernel = kernel;
        _lowerBound = lowerBound;
        _upperBound = upperBound;
    }

    /// <summary>
    /// Applies the operator: $(Tf)(x) = \int_a^b K(x, y) f(y)\,dy$. The kernel is an expression in <c>x</c> and <c>y</c>,
    /// <paramref name="f"/> an expression in <c>y</c>; the result is an expression in <c>x</c>
    /// ($F(b) - F(a)$ of an antiderivative in <c>y</c>).
    /// </summary>
    public override Expression Apply(Expression f)
    {
        var y = "y";
        var antiderivative = (_kernel * f).IntegrateStrict(y);
        var upper = antiderivative.Substitute(y, Expression.Constant(_upperBound));
        var lower = antiderivative.Substitute(y, Expression.Constant(_lowerBound));
        return (upper - lower).Simplify();
    }

    /// <summary>
    /// Hilbert-Schmidt norm $\|K\|_{HS} = \bigl(\int_a^b\int_a^b K(x,y)^2\,dy\,dx\bigr)^{1/2}$, an upper bound of the operator
    /// norm on $L^2(a, b)$. For a polynomial kernel it is computed exactly as $\|K\|_{HS}^2 = \operatorname{tr}(A^{\mathsf T} M A M)$
    /// (see <see cref="IsDegenerate"/>; the root is exact when the trace is a rational square); otherwise $K^2$ must be
    /// symbolically integrable.
    /// </summary>
    public Rational HilbertSchmidtNorm
    {
        get
        {
            if (IsDegenerate)
            {
                var (a, m) = DegenerateMatrices();
                var p = (new MatrixOperator(a).Adjoint() * new MatrixOperator(m) * new MatrixOperator(a) * new MatrixOperator(m)).Entries;
                var trace = Enumerable.Range(0, p.Length).Aggregate(Rational.Zero, (s, i) => s + p[i][i]);
                Steps.AddValue("Squared Hilbert-Schmidt norm", @"\operatorname{tr}(A^{\mathsf T} M A M)", trace);
                return RationalMath.Sqrt(trace);
            }
            var k2 = _kernel * _kernel;
            var anti = k2.IntegrateStrict("y");
            var inner = (anti.Substitute("y", Expression.Constant(_upperBound)) - anti.Substitute("y", Expression.Constant(_lowerBound))).Simplify();
            return RationalMath.Sqrt(inner.DefiniteIntegral("x", _lowerBound, _upperBound));
        }
    }

    /// <summary>
    /// Operator norm on $L^2(a, b)$. For a polynomial (degenerate) kernel $K(x, y) = \sum_{i,j} a_{ij} x^i y^j$ this is the exact
    /// value $\|T\| = \sqrt{\lambda_{\max}(A^{\mathsf T} M A M)}$ (see <see cref="IsDegenerate"/>), otherwise the
    /// <see cref="HilbertSchmidtNorm"/> upper bound.
    /// </summary>
    public override Rational OperatorNorm => IsDegenerate ? RationalMath.Sqrt(DegenerateNormSquared()) : HilbertSchmidtNorm;

    /// <summary>
    /// True when the kernel is a polynomial in <c>x</c> and <c>y</c>, $K(x, y) = \sum_{i,j} a_{ij} x^i y^j$. Then
    /// $Tf = \sum_i x^i \sum_j a_{ij}\langle f, y^j\rangle$ has finite rank: with $\Phi c = \sum_i c_i x^i$ and the moment
    /// matrix $M_{ij} = \int_a^b x^{i+j}\,dx$ one has $T = \Phi A \Phi^*$, so the non-zero eigenvalues of $T$ are those of
    /// $AM$ and $\|T\|^2 = \lambda_{\max}(T^*T) = \lambda_{\max}(A^{\mathsf T} M A M)$ (non-zero eigenvalues of $XY$ and $YX$
    /// agree). Both are computed exactly where the eigenvalues are rational.
    /// </summary>
    public bool IsDegenerate => KernelCoefficients() is not null;

    private Rational[,]? KernelCoefficients()
    {
        var terms = PolynomialExtractor.TryExtract(_kernel, ["x", "y"], EvaluationContext.Empty);
        if (terms is null)
        {
            return null;
        }

        int d = terms.Count == 0 ? 0 : terms.Keys.Max(k => Math.Max(k[0], k[1]));
        var a = new Rational[d + 1, d + 1];
        for (int i = 0; i <= d; i++)
        {
            for (int j = 0; j <= d; j++)
            {
                a[i, j] = Rational.Zero;
            }
        }

        foreach (var (k, v) in terms)
        {
            a[k[0], k[1]] = v;
        }

        return a;
    }

    private (ImmutableArray<ImmutableArray<Rational>> A, ImmutableArray<ImmutableArray<Rational>> M) DegenerateMatrices()
    {
        var a = KernelCoefficients() ?? throw new NotSupportedException("The kernel is not a polynomial in x and y.");
        int n = a.GetLength(0);
        var moments = PolynomialInnerProduct.Interval(_lowerBound, _upperBound);
        var am = ImmutableArray.CreateRange(Enumerable.Range(0, n).Select(i => ImmutableArray.CreateRange(Enumerable.Range(0, n).Select(j => a[i, j]))));
        var mm = ImmutableArray.CreateRange(Enumerable.Range(0, n).Select(i => ImmutableArray.CreateRange(Enumerable.Range(0, n).Select(j => moments.Moment(i + j)))));
        return (am, mm);
    }

    private Rational DegenerateNormSquared()
    {
        var (a, m) = DegenerateMatrices();
        var A = new MatrixOperator(a);
        var M = new MatrixOperator(m);
        var product = A.Adjoint() * M * A * M;
        var spectrum = product.Spectrum();
        var max = spectrum.Select(v => v.Value.Re).Max();
        Steps.AddValue("Squared operator norm of the degenerate kernel", @"\lambda_{\max}(A^{\mathsf T} M A M)", max, approximate: !spectrum.All(v => v.IsExact));
        return max;
    }

    /// <summary>
    /// Non-zero eigenvalues of $T$ for a polynomial kernel: the eigenvalues of $AM$ (see <see cref="IsDegenerate"/>), with
    /// multiplicities; $0$ is always in the spectrum of the infinite-dimensional operator as well.
    /// </summary>
    /// <exception cref="NotSupportedException">The kernel is not a polynomial in <c>x</c> and <c>y</c>.</exception>
    public ImmutableArray<SpectralValue> Eigenvalues(EvaluationContext? context = null)
    {
        var (a, m) = DegenerateMatrices();
        return [.. (new MatrixOperator(a) * new MatrixOperator(m)).Spectrum(context).Where(v => !v.Value.IsZero)];
    }

    /// <summary>
    /// Certified enclosures of the spectrum of $T$ on $L^2(a, b)$ for any kernel of the supported kinds. A polynomial kernel $K_n$ with a
    /// rigorous bound $\varepsilon \ge \|K - K_n\|_{HS} \ge \|T - T_n\|$ is built as follows:
    /// <list type="bullet">
    /// <item>polynomial kernel: $K_n = K$, $\varepsilon = 0$;</item>
    /// <item>kernel that is a polynomial on each side of the diagonal, written with $|c(x - y)|$ (for example
    /// $\min(x, y) = \frac12(x + y - |x - y|)$, Green's functions): $K_n$ is the $L^2$ projection onto the polynomials of degree
    /// $\le$ <paramref name="degree"/> in each variable and $\varepsilon^2 = \|K\|_{HS}^2 - 2\langle K, K_n\rangle + \|K_n\|_{HS}^2$ is exact;</item>
    /// <item>smooth kernel built from $+, -, \cdot, /$, powers, exp, ln, sqrt, sin, cos, sinh, cosh, tanh, arctan, abs: $K_n$ is the
    /// Taylor polynomial of total degree <paramref name="degree"/> about the centre of the square, and the Lagrange remainder is bounded by
    /// interval arithmetic on <paramref name="boxes"/>$^2$ boxes; then $\varepsilon = (b - a)\sup|K - K_n|$.</item>
    /// </list>
    /// The spectrum of $T_n = \Phi C \Phi^*$ is that of $CM$ ($M$ the moment matrix); its eigenvalues are enclosed exactly by counting
    /// the roots of $\det(\lambda I - CM)$ above a rational $t$ (Descartes' rule of signs is exact because all roots are real for a
    /// symmetric kernel) and bisection. Weyl's inequality $|\lambda_k^{\pm}(T) - \lambda_k^{\pm}(T_n)| \le \|T - T_n\|$ for the positive
    /// (negative) eigenvalues in decreasing (increasing) order then encloses those of $T$; singular values obey
    /// $|s_k(T) - s_k(T_n)| \le \|T - T_n\|$ for any kernel. Eigenvalues are certified only for kernels proved symmetric.
    /// </summary>
    /// <param name="degree">Polynomial degree of $K_n$ (per variable for the projection, total for the Taylor polynomial).</param>
    /// <param name="boxes">Subdivisions per axis for the interval bound of the Taylor remainder.</param>
    /// <param name="context">Working precision (<c>Digits</c>) of the interval arithmetic and of the rounded coefficients.</param>
    /// <exception cref="NotSupportedException">The kernel is of none of the supported kinds (for example a function without interval
    /// enclosure, or a division by an expression that may vanish on the square).</exception>
    public SpectralEnclosure CertifiedSpectrum(int degree = 12, int boxes = 4, EvaluationContext? context = null)
    {
        if (degree < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(degree));
        }

        if (boxes < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(boxes));
        }

        if (_upperBound <= _lowerBound)
        {
            throw new ArgumentException("The interval [a, b] must have a < b.");
        }

        int digits = Math.Max(20, (context ?? EvaluationContext.Empty).Digits);
        var a = KernelCoefficients();
        if (a is not null)
        {
            Steps.Add("Polynomial kernel: the spectrum of the finite-rank operator is enclosed directly", rule: "degenerate kernel");
            bool sym = true;
            for (int i = 0; i < a.GetLength(0); i++)
            {
                for (int j = 0; j < i; j++)
                {
                    sym &= a[i, j] == a[j, i];
                }
            }

            return KernelSpectrumCertifier.Certify(SpectralMethod.Exact, a, _lowerBound, _upperBound, Rational.Zero, sym, digits);
        }
        if (KernelSpectrumCertifier.DiagonalPieces(_kernel) is { } pieces)
        {
            var (below, above) = pieces;
            Steps.Add($"Kernel polynomial on both sides of the diagonal: L2 projection onto degree {degree}", rule: "L2 projection");
            bool sym = true;
            for (int i = 0; i < below.GetLength(0); i++)
            {
                for (int j = 0; j < below.GetLength(0); j++)
                {
                    sym &= below[i, j] == above[j, i];
                }
            }

            var (c, err2) = KernelSpectrumCertifier.Project(below, above, _lowerBound, _upperBound, degree, digits);
            return KernelSpectrumCertifier.Certify(SpectralMethod.L2Projection, c, _lowerBound, _upperBound, KernelSpectrumCertifier.SqrtUpper(err2, digits), sym, digits);
        }
        {
            bool sym = KernelSpectrumCertifier.IsSymmetric(_kernel);
            Steps.Add($"Smooth kernel: Taylor polynomial of total degree {degree} with interval remainder ({(sym ? "symmetric" : "non-symmetric")})", rule: "Taylor remainder");
            var (c, sup) = KernelSpectrumCertifier.Taylor(_kernel, _lowerBound, _upperBound, degree, sym, digits, boxes);
            return KernelSpectrumCertifier.Certify(SpectralMethod.Taylor, c, _lowerBound, _upperBound, (_upperBound - _lowerBound) * sup, sym, digits);
        }
    }

    /// <summary>
    /// Nyström approximation for an arbitrary (continuous) kernel: with the $n$-point Gauss–Legendre nodes $x_i$ and weights $w_i$ on
    /// $[a, b]$ the operator is replaced by the matrix $B_{ij} = \sqrt{w_i}\,K(x_i, x_j)\sqrt{w_j}$ (similar to $K(x_i, x_j)w_j$). Its eigenvalues
    /// approximate the eigenvalues of $T$, its largest singular value the operator norm; the error decreases like the quadrature
    /// error of the integrands, i.e. exponentially in $n$ for analytic kernels. Eigenvalues (cyclic Jacobi rotations, rational
    /// arithmetic rounded to <c>context.Digits</c>) are returned for symmetric kernels; for other kernels only the singular values
    /// (Jacobi on $B^{\mathsf T}B$).
    /// </summary>
    public NystromApproximation Nystrom(int nodes = 16, EvaluationContext? context = null)
    {
        if (nodes < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(nodes));
        }

        var ctx = context ?? EvaluationContext.Empty;
        var digits = ctx.Digits;
        var (t, w) = AxiomSharp.NumericalAnalysis.NumericalIntegration.GaussLegendreRule(nodes, ctx);
        var half = (_upperBound - _lowerBound) / 2;
        var mid = (_upperBound + _lowerBound) / 2;
        var x = t.Select(ti => mid + half * ti).ToArray();
        var sw = w.Select(wi => RationalMath.Sqrt(half * wi, digits + 5)).ToArray();
        var k = _kernel.Compile(ctx, "x", "y");
        var b = new Rational[nodes, nodes];
        for (int i = 0; i < nodes; i++)
        {
            for (int j = 0; j < nodes; j++)
            {
                b[i, j] = RationalMath.Round(sw[i] * k.Invoke(x[i], x[j]) * sw[j], digits + 5);
            }
        }

        var tolerance = new Rational(1, System.Numerics.BigInteger.Pow(10, Math.Max(2, digits - 5)));
        var symmetric = true;
        for (int i = 0; i < nodes && symmetric; i++)
        {
            for (int j = i + 1; j < nodes; j++)
            {
                if (Rational.Abs(b[i, j] - b[j, i]) > tolerance) { symmetric = false; break; }
            }
        }

        Steps.Add($"Nyström matrix with {nodes} Gauss-Legendre nodes ({(symmetric ? "symmetric" : "non-symmetric")} kernel)", rule: "Nyström method");
        var btb = new Rational[nodes, nodes];
        for (int i = 0; i < nodes; i++)
        {
            for (int j = 0; j < nodes; j++)
            {
                var s = Rational.Zero;
                for (int l = 0; l < nodes; l++)
                {
                    s += b[l, i] * b[l, j];
                }

                btb[i, j] = RationalMath.Round(s, digits + 5);
            }
        }

        var singular = JacobiEigenvalues(btb, digits).Select(v => RationalMath.Sqrt(v.IsNegative ? Rational.Zero : v, digits)).OrderByDescending(v => v).ToImmutableArray();
        var eigen = symmetric
            ? JacobiEigenvalues(b, digits).Select(v => RationalMath.Round(v, digits)).OrderByDescending(Rational.Abs).ToImmutableArray()
            : [];
        return new NystromApproximation(nodes, symmetric, eigen, singular, singular[0]);
    }

    /// <summary>Eigenvalues of a symmetric matrix by cyclic Jacobi rotations (rational arithmetic, rounded).</summary>
    private static Rational[] JacobiEigenvalues(Rational[,] matrix, int digits)
    {
        int n = matrix.GetLength(0);
        var a = (Rational[,])matrix.Clone();
        int work = digits + 5;
        var eps = new Rational(1, System.Numerics.BigInteger.Pow(10, digits + 2));
        for (int sweep = 0; sweep < 100; sweep++)
        {
            var off = Rational.Zero;
            for (int p = 0; p < n; p++)
            {
                for (int q = p + 1; q < n; q++)
                {
                    off += a[p, q] * a[p, q];
                }
            }

            if (off < eps * eps)
            {
                break;
            }

            for (int p = 0; p < n; p++)
            {
                for (int q = p + 1; q < n; q++)
                {
                    if (Rational.Abs(a[p, q]) < eps)
                    {
                        continue;
                    }
                    // rotation angle: tan of the angle t solves t^2 + 2 tau t - 1 = 0, the smaller root
                    var tau = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    var root = RationalMath.Sqrt(1 + tau * tau, work);
                    var tt = RationalMath.Round((tau.IsNegative ? -1 : 1) / (Rational.Abs(tau) + root), work);
                    var c = RationalMath.Round(1 / RationalMath.Sqrt(1 + tt * tt, work), work);
                    var s = RationalMath.Round(tt * c, work);
                    for (int r = 0; r < n; r++)
                    {
                        var arp = a[r, p];
                        var arq = a[r, q];
                        a[r, p] = RationalMath.Round(c * arp - s * arq, work);
                        a[r, q] = RationalMath.Round(s * arp + c * arq, work);
                    }
                    for (int r = 0; r < n; r++)
                    {
                        var apr = a[p, r];
                        var aqr = a[q, r];
                        a[p, r] = RationalMath.Round(c * apr - s * aqr, work);
                        a[q, r] = RationalMath.Round(s * apr + c * aqr, work);
                    }
                }
            }
        }
        return [.. Enumerable.Range(0, n).Select(i => a[i, i])];
    }
}

/// <summary>Result of <see cref="IntegralOperator.Nystrom"/>.</summary>
/// <param name="Nodes">Number of quadrature nodes $n$.</param>
/// <param name="IsSymmetric">Whether the kernel was symmetric on the nodes ($K(x_i, x_j) = K(x_j, x_i)$).</param>
/// <param name="Eigenvalues">Approximate eigenvalues of $T$ by decreasing absolute value (symmetric kernels only, otherwise empty).</param>
/// <param name="SingularValues">Approximate singular values, decreasing.</param>
/// <param name="OperatorNorm">Approximate $\|T\|$ on $L^2(a, b)$ (the largest singular value).</param>
public sealed partial record NystromApproximation(int Nodes, bool IsSymmetric, ImmutableArray<Rational> Eigenvalues,
    ImmutableArray<Rational> SingularValues, Rational OperatorNorm);

/// <summary>
/// Differential operators
/// Differential operator $D^n$
/// </summary>
public class DifferentialOperator : LinearOperator<Expression, Expression>
{
    private readonly int _order;
    private readonly string _variable;

    /// <summary>
    /// Creates the operator $D^n = \frac{d^n}{dx^n}$ with respect to <paramref name="variable"/>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="order"/> is negative.</exception>
    public DifferentialOperator(int order, string variable = "x")
    {
        if (order < 0)
        {
            throw new ArgumentException("Order must be non-negative");
        }

        _order = order;
        _variable = variable;
    }

    /// <summary>
    /// Applies differential operator: D^n f where D = d/dx
    /// </summary>
    public override Expression Apply(Expression f)
    {
        var result = f;
        for (int i = 0; i < _order; i++)
        {
            result = result.DifferentiateStrict(_variable);
        }
        return result;
    }

    /// <summary>
    /// Differentiation is unbounded for order $\ge 1$ (its norm would be $+\infty$, which a <see cref="Rational"/> cannot hold):
    /// this throws <see cref="NotSupportedException"/>; check <see cref="IsBounded"/> first. Order $0$ is the identity with norm $1$.
    /// </summary>
    public override Rational OperatorNorm =>
        _order == 0 ? Rational.One : throw new NotSupportedException("Differential operators of order >= 1 are unbounded (norm +infinity).");

    /// <summary>False for order $\ge 1$.</summary>
    public override bool IsBounded => _order == 0;

    /// <summary>
    /// Matrix of $D^n$ restricted to the polynomials of degree $\le d$ in the monomial basis $1, x, \dots, x^d$
    /// (column $k$ holds the coefficients of $D^n x^k$). On this finite-dimensional space $D$ is bounded and nilpotent
    /// ($D^{d+1} = 0$), so its spectrum is $\{0\}$.
    /// </summary>
    public MatrixOperator OnPolynomials(int maxDegree)
    {
        if (maxDegree < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDegree));
        }

        int m = maxDegree + 1;
        var rows = new Rational[m][];
        for (int i = 0; i < m; i++) { rows[i] = new Rational[m]; Array.Fill(rows[i], Rational.Zero); }
        for (int k = _order; k < m; k++)
        {
            // D^n x^k = k (k-1) ... (k-n+1) x^(k-n)
            Rational f = Rational.One;
            for (int j = 0; j < _order; j++)
            {
                f *= k - j;
            }

            rows[k - _order][k] = f;
        }
        return new MatrixOperator([.. rows.Select(r => r.ToImmutableArray())]);
    }
}
