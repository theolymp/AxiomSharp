using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>
/// The unitary space $\mathbb{C}^n$ with the Hermitian inner product $\langle x, y\rangle = \sum_k x_k\overline{y_k}$, for vectors
/// with Gaussian rational entries (exact arithmetic in $\mathbb{Q}(i)$).
/// </summary>
/// <remarks>
/// The inner product is linear in the first and conjugate-linear in the second argument, Hermitian
/// ($\langle x, y\rangle = \overline{\langle y, x\rangle}$) and positive definite ($\langle x, x\rangle = \sum_k |x_k|^2 \gt 0$ for
/// $x \ne 0$). Projections, Gram–Schmidt and Fourier coefficients use the order of the arguments that keeps the coefficients
/// linear: $\operatorname{proj}_v u = \frac{\langle u, v\rangle}{\langle v, v\rangle}v$.
/// </remarks>
public sealed class ComplexHilbertSpace
{
    /// <summary>Creates $\mathbb{C}^n$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The dimension is not positive.</exception>
    public ComplexHilbertSpace(int dimension)
    {
        if (dimension <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dimension), "The dimension must be positive.");
        }

        Dimension = dimension;
    }

    /// <summary>The dimension $n$.</summary>
    public int Dimension { get; }

    private void Check(ImmutableArray<ComplexOf<Rational>> x)
    {
        if (x.Length != Dimension)
        {
            throw new ArgumentException($"The vector must have {Dimension} components.");
        }
    }

    /// <summary>$\langle x, y\rangle = \sum_k x_k\overline{y_k}$.</summary>
    public ComplexOf<Rational> InnerProduct(ImmutableArray<ComplexOf<Rational>> x, ImmutableArray<ComplexOf<Rational>> y)
    {
        Check(x); Check(y);
        var s = ComplexOf<Rational>.Zero;
        for (int k = 0; k < Dimension; k++)
        {
            s += x[k] * y[k].Conjugate();
        }

        return s;
    }

    /// <summary>$\|x\|^2 = \langle x, x\rangle = \sum_k |x_k|^2$ (exact).</summary>
    public Rational NormSquared(ImmutableArray<ComplexOf<Rational>> x) => InnerProduct(x, x).Re;

    /// <summary>$\|x\| = \sqrt{\langle x, x\rangle}$ (exact when the radicand is a rational square, otherwise to <c>context.Digits</c>).</summary>
    public Rational Norm(ImmutableArray<ComplexOf<Rational>> x, EvaluationContext? context = null)
        => RationalMath.Sqrt(NormSquared(x), (context ?? EvaluationContext.Empty).Digits);

    /// <summary>$\langle x, y\rangle = 0$.</summary>
    public bool AreOrthogonal(ImmutableArray<ComplexOf<Rational>> x, ImmutableArray<ComplexOf<Rational>> y) => InnerProduct(x, y).IsZero;

    /// <summary>
    /// Checks the axioms for the given vectors and scalar exactly: Hermitian symmetry $\langle x, y\rangle = \overline{\langle y, x\rangle}$,
    /// linearity $\langle ax + y, z\rangle = a\langle x, z\rangle + \langle y, z\rangle$, conjugate linearity in the second argument
    /// $\langle z, ax\rangle = \bar a\langle z, x\rangle$, and $\langle x, x\rangle \gt 0$ for $x \ne 0$.
    /// </summary>
    public bool VerifyInnerProductAxioms(ImmutableArray<ComplexOf<Rational>> x, ImmutableArray<ComplexOf<Rational>> y, ImmutableArray<ComplexOf<Rational>> z, ComplexOf<Rational> a)
    {
        bool hermitian = InnerProduct(x, y) == InnerProduct(y, x).Conjugate();
        var ax = Scale(a, x);
        bool linear = InnerProduct(Add(ax, y), z) == a * InnerProduct(x, z) + InnerProduct(y, z);
        bool conjugateLinear = InnerProduct(z, ax) == a.Conjugate() * InnerProduct(z, x);
        bool positive = x.All(c => c.IsZero) ? NormSquared(x).IsZero : NormSquared(x).IsPositive;
        return hermitian && linear && conjugateLinear && positive;
    }

    /// <summary>Cauchy–Schwarz inequality $|\langle x, y\rangle|^2 \le \langle x, x\rangle\langle y, y\rangle$, checked exactly.</summary>
    public bool VerifyCauchySchwarz(ImmutableArray<ComplexOf<Rational>> x, ImmutableArray<ComplexOf<Rational>> y)
    {
        var p = InnerProduct(x, y);
        return p.Re * p.Re + p.Im * p.Im <= NormSquared(x) * NormSquared(y);
    }

    /// <summary>$\operatorname{proj}_v u = \frac{\langle u, v\rangle}{\langle v, v\rangle}\,v$ (the zero vector for $v = 0$).</summary>
    public ImmutableArray<ComplexOf<Rational>> Project(ImmutableArray<ComplexOf<Rational>> u, ImmutableArray<ComplexOf<Rational>> v)
    {
        var vv = NormSquared(v);
        if (vv.IsZero)
        {
            return [.. Enumerable.Repeat(ComplexOf<Rational>.Zero, Dimension)];
        }

        return Scale(InnerProduct(u, v) / new ComplexOf<Rational>(vv), v);
    }

    /// <summary>
    /// Gram–Schmidt orthogonalisation without normalisation (exact over $\mathbb{Q}(i)$):
    /// $w_k = v_k - \sum_{j \lt k}\frac{\langle v_k, w_j\rangle}{\langle w_j, w_j\rangle}w_j$. Linearly dependent vectors (with $w_k = 0$) are dropped.
    /// </summary>
    public ImmutableArray<ImmutableArray<ComplexOf<Rational>>> GramSchmidtOrthogonal(IEnumerable<ImmutableArray<ComplexOf<Rational>>> vectors)
    {
        var result = new List<ImmutableArray<ComplexOf<Rational>>>();
        foreach (var v in vectors)
        {
            var w = v;
            foreach (var u in result)
            {
                w = Subtract(w, Project(v, u));
            }

            if (w.All(c => c.IsZero))
            {
                Steps.Add("Gram–Schmidt: the vector depends linearly on the previous ones and is dropped", rule: "Gram–Schmidt");
                continue;
            }
            result.Add(w);
        }
        Steps.Add($"Gram–Schmidt (Hermitian inner product): {result.Count} orthogonal vectors", rule: "Gram–Schmidt");
        return [.. result];
    }

    /// <summary>
    /// Orthonormal Gram–Schmidt basis $e_k = w_k/\|w_k\|$, exact: with $\|w_k\|^2 = r$ and $\sqrt r = c\sqrt d$ ($d$ square-free), the components
    /// of $e_k$ lie in $\mathbb{Q}(\sqrt d, i)$ (every vector may use its own $d$).
    /// </summary>
    public ImmutableArray<ImmutableArray<AlgebraicNumber>> GramSchmidt(IEnumerable<ImmutableArray<ComplexOf<Rational>>> vectors)
        => [.. GramSchmidtOrthogonal(vectors).Select(w =>
        {
            var (c, d) = PolynomialRoots.SqrtParts(NormSquared(w));
            // z / (c sqrt d) = z sqrt d / (c d)
            return w.Select(z => d.IsOne
                ? AlgebraicNumber.Gaussian(z.Re / c, z.Im / c)
                : AlgebraicNumber.Make(Rational.Zero, z.Re / (c * d), Rational.Zero, z.Im / (c * d), d)).ToImmutableArray();
        })];

    /// <summary>The Gram matrix $G_{jk} = \langle v_j, v_k\rangle$; it is Hermitian and positive semidefinite.</summary>
    public ImmutableArray<ImmutableArray<ComplexOf<Rational>>> GramMatrix(IReadOnlyList<ImmutableArray<ComplexOf<Rational>>> vectors)
        => [.. vectors.Select(a => vectors.Select(b => InnerProduct(a, b)).ToImmutableArray())];

    /// <summary>Fourier coefficients $c_k = \langle u, e_k\rangle/\langle e_k, e_k\rangle$ of $u$ with respect to an orthogonal system.</summary>
    public ImmutableArray<ComplexOf<Rational>> FourierCoefficients(ImmutableArray<ComplexOf<Rational>> u, IReadOnlyList<ImmutableArray<ComplexOf<Rational>>> orthogonalSystem)
        => [.. orthogonalSystem.Select(e => InnerProduct(u, e) / new ComplexOf<Rational>(NormSquared(e)))];

    internal static ImmutableArray<ComplexOf<Rational>> Scale(ComplexOf<Rational> a, ImmutableArray<ComplexOf<Rational>> x) => [.. x.Select(c => a * c)];
    internal static ImmutableArray<ComplexOf<Rational>> Add(ImmutableArray<ComplexOf<Rational>> x, ImmutableArray<ComplexOf<Rational>> y) => [.. x.Zip(y, (a, b) => a + b)];
    internal static ImmutableArray<ComplexOf<Rational>> Subtract(ImmutableArray<ComplexOf<Rational>> x, ImmutableArray<ComplexOf<Rational>> y) => [.. x.Zip(y, (a, b) => a - b)];
}

/// <summary>
/// An element $a + ib$ of $K(i)$ for a number field $K = \mathbb{Q}(\theta)$ whose embeddings are all real (as for the eigenvalues of a
/// Hermitian matrix); complex conjugation is $\overline{a + ib} = a - ib$.
/// </summary>
/// <param name="Real">$a \in K$.</param>
/// <param name="Imaginary">$b \in K$.</param>
public readonly record struct ComplexFieldElement(NumberFieldElement Real, NumberFieldElement Imaginary)
{
    /// <summary><c>true</c> for $0$.</summary>
    public bool IsZero => Real.IsZero && Imaginary.IsZero;

    /// <summary>$a - ib$.</summary>
    public ComplexFieldElement Conjugate() => new(Real, -Imaginary);

    /// <summary>Sum.</summary>
    public static ComplexFieldElement operator +(ComplexFieldElement x, ComplexFieldElement y) => new(x.Real + y.Real, x.Imaginary + y.Imaginary);

    /// <summary>Difference.</summary>
    public static ComplexFieldElement operator -(ComplexFieldElement x, ComplexFieldElement y) => new(x.Real - y.Real, x.Imaginary - y.Imaginary);

    /// <summary>Product $(a + ib)(c + id) = (ac - bd) + i(ad + bc)$.</summary>
    public static ComplexFieldElement operator *(ComplexFieldElement x, ComplexFieldElement y)
        => new(x.Real * y.Real - x.Imaginary * y.Imaginary, x.Real * y.Imaginary + x.Imaginary * y.Real);

    /// <summary>
    /// Quotient $\frac{x}{a + ib} = \frac{x(a - ib)}{a^2 + b^2}$; $a^2 + b^2 \ne 0$ for $a + ib \ne 0$ because every embedding of $K$ is real.
    /// </summary>
    public static ComplexFieldElement operator /(ComplexFieldElement x, ComplexFieldElement y)
    {
        var n = (y.Real * y.Real + y.Imaginary * y.Imaginary).Reciprocal();
        var p = x * y.Conjugate();
        return new(p.Real * n, p.Imaginary * n);
    }

    /// <summary>The value at a concrete root $\rho$ of the defining polynomial, exact for $\rho \in \mathbb{Q}(\sqrt d, i)$.</summary>
    public AlgebraicNumber Evaluate(AlgebraicNumber root) => At(Real, root) + AlgebraicNumber.I * At(Imaginary, root);

    /// <summary>The value at a (real) rational approximation $\rho$ of a root.</summary>
    public ComplexOf<Rational> Evaluate(Rational root)
    {
        var a = Real.Evaluate(new ComplexOf<Rational>(root)).Re;
        var b = Imaginary.Evaluate(new ComplexOf<Rational>(root)).Re;
        return new ComplexOf<Rational>(a, b);
    }

    private static AlgebraicNumber At(NumberFieldElement g, AlgebraicNumber z)
    {
        var acc = AlgebraicNumber.Zero;
        for (int k = g.Coefficients.Count - 1; k >= 0; k--)
        {
            acc = acc * z + AlgebraicNumber.Of(g.Coefficients[k]);
        }

        return acc;
    }
}

/// <summary>
/// One eigenvalue $\lambda$ of a Hermitian matrix with its eigenspace.
/// </summary>
/// <param name="Value">$\lambda$ in closed form where one exists (rational, square roots, roots of quartics in a field $\mathbb{Q}(\sqrt d)$,
/// Cardano or trigonometric form for cubics), otherwise the rational approximation.</param>
/// <param name="Exact">$\lambda$ as an element of $\mathbb{Q}(\sqrt d)$, or <c>null</c>.</param>
/// <param name="Approximation">Rational approximation of $\lambda$ (exact if <paramref name="Exact"/> is rational).</param>
/// <param name="ErrorBound">$|\lambda - \text{Approximation}| \le$ bound.</param>
/// <param name="Multiplicity">Algebraic $=$ geometric multiplicity (a Hermitian matrix is diagonalisable).</param>
/// <param name="MinimalPolynomial">The irreducible factor $f$ of $\chi$ with $f(\lambda) = 0$.</param>
/// <param name="Field">$K = \mathbb{Q}[x]/(f) = \mathbb{Q}(\theta)$; $\lambda$ is the image of $\theta$.</param>
/// <param name="FieldProjection">The orthogonal projection $P_\theta$ onto the eigenspace, exact over $K(i)$ (rows).</param>
/// <param name="FieldEigenvectors">An orthogonal basis of the eigenspace over $K(i)$ (Gram–Schmidt of the columns of $P_\theta$).</param>
/// <param name="Eigenvectors">The basis at $\theta = \lambda$: exact over $\mathbb{Q}(\sqrt d, i)$ if <paramref name="Exact"/> is set, otherwise
/// evaluated at the approximation and rounded to <c>context.Digits</c> decimals.</param>
/// <param name="Projection">$P_\lambda$ at $\theta = \lambda$ (exact or rounded like <paramref name="Eigenvectors"/>).</param>
public sealed partial record HermitianEigenvalue(
    Expression Value, AlgebraicNumber? Exact, Rational Approximation, Rational ErrorBound, int Multiplicity,
    ImmutableArray<Rational> MinimalPolynomial, NumberField Field,
    ImmutableArray<ImmutableArray<ComplexFieldElement>> FieldProjection,
    ImmutableArray<ImmutableArray<ComplexFieldElement>> FieldEigenvectors,
    ImmutableArray<ImmutableArray<AlgebraicNumber>> Eigenvectors,
    ImmutableArray<ImmutableArray<AlgebraicNumber>> Projection)
{
    /// <summary><c>true</c> if $\lambda$, its eigenvectors and $P_\lambda$ are exact elements of $\mathbb{Q}(\sqrt d, i)$.</summary>
    public bool IsExact => Exact is not null;
}

/// <summary>
/// Spectral decomposition $A = \sum_\lambda \lambda P_\lambda$ of a Hermitian matrix: real eigenvalues, mutually orthogonal eigenspaces and
/// orthogonal projections $P_\lambda = P_\lambda^* = P_\lambda^2$ with $\sum_\lambda P_\lambda = I$.
/// </summary>
/// <param name="CharacteristicPolynomial">$\chi(\lambda) = \det(\lambda I - A)$, ascending; its coefficients are rational.</param>
/// <param name="Eigenvalues">The distinct eigenvalues, ascending.</param>
public sealed partial record HermitianSpectralDecomposition(ImmutableArray<Rational> CharacteristicPolynomial, ImmutableArray<HermitianEigenvalue> Eigenvalues)
{
    /// <summary><c>true</c> if all eigenvalues are exact.</summary>
    public bool IsExact => Eigenvalues.All(e => e.IsExact);

    /// <summary>
    /// $\sum_\lambda \lambda^k P_\lambda$, computed exactly: the conjugate roots of one factor $f$ contribute
    /// $\sum_\rho \sigma_\rho(\theta^k P_\theta) = \operatorname{Tr}_{K/\mathbb{Q}}(\theta^k P_\theta)$ (entrywise field trace), a matrix over $\mathbb{Q}(i)$.
    /// $k = 0$ gives $I$ and $k = 1$ gives $A$ (spectral theorem).
    /// </summary>
    public ImmutableArray<ImmutableArray<ComplexOf<Rational>>> Reconstruct(int power = 1)
    {
        if (power < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(power));
        }

        int n = Eigenvalues.Length == 0 ? 0 : Eigenvalues[0].FieldProjection.Length;
        var sum = new ComplexOf<Rational>[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                sum[i, j] = ComplexOf<Rational>.Zero;
            }
        }

        foreach (var group in Eigenvalues.GroupBy(e => e.Field))
        {
            var e = group.First();
            var t = e.Field.Generator.Pow(power);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    var p = e.FieldProjection[i][j];
                    sum[i, j] += new ComplexOf<Rational>(Trace(t * p.Real), Trace(t * p.Imaginary));
                }
            }
        }
        return [.. Enumerable.Range(0, n).Select(i => Enumerable.Range(0, n).Select(j => sum[i, j]).ToImmutableArray())];
    }

    /// <summary>$\operatorname{Tr}_{K/\mathbb{Q}}(g) = \sum_j [\theta^j]\,(g\theta^j)$, the trace of multiplication by $g$.</summary>
    internal static Rational Trace(NumberFieldElement g)
    {
        var k = g.Field;
        var s = Rational.Zero;
        var power = k.One;
        for (int j = 0; j < k.Degree; j++)
        {
            s += (g * power).Coefficients[j];
            power *= k.Generator;
        }
        return s;
    }
}

/// <summary>
/// A linear operator $x \mapsto Ax$ between unitary spaces $\mathbb{C}^m \to \mathbb{C}^n$ with Gaussian rational entries: adjoint
/// (conjugate transpose), Hermitian, skew-Hermitian, unitary and normal operators, and the spectral theorem for Hermitian matrices.
/// </summary>
/// <remarks>
/// <para>The adjoint $A^*$ is defined by $\langle Ax, y\rangle = \langle x, A^*y\rangle$; for the Hermitian inner product it is the
/// conjugate transpose $(A^*)_{jk} = \overline{a_{kj}}$. $A$ is Hermitian if $A^* = A$, skew-Hermitian if $A^* = -A$, unitary if
/// $A^*A = I$ (it preserves inner products) and normal if $AA^* = A^*A$.</para>
/// <para><b>Spectral theorem.</b> A Hermitian matrix has real eigenvalues ($\lambda\langle v, v\rangle = \langle Av, v\rangle = \langle v, Av\rangle = \bar\lambda\langle v, v\rangle$),
/// eigenvectors of different eigenvalues are orthogonal, and it is unitarily diagonalisable, $A = \sum_\lambda \lambda P_\lambda$. Since
/// $\chi_A$ is real and has coefficients in $\mathbb{Q}(i)$, it lies in $\mathbb{Q}[\lambda]$ and is factored over $\mathbb{Q}$; the minimal
/// polynomial is $m = \prod_f f$ (the distinct irreducible factors, $A$ being diagonalisable). For one factor $f$ with root $\theta$ in
/// $K = \mathbb{Q}[x]/(f)$ the projection onto the eigenspace is the Lagrange-type polynomial</para>
/// $$ P_\theta = \frac{q(A)}{m'(\theta)}, \qquad q(x) = \frac{m(x)}{x - \theta} \in K[x], $$
/// <para>because $q(A)$ vanishes on every eigenspace except that of $\theta$, where it is $q(\theta) = m'(\theta) \ne 0$. $P_\theta$ has
/// entries in $K(i)$ and is computed exactly; its columns span the eigenspace, and Gram–Schmidt over $K(i)$ gives an orthogonal basis.
/// Every root $\rho$ of $f$ receives the image under $\theta \mapsto \rho$ (exact when $\rho \in \mathbb{Q}(\sqrt d)$).</para>
/// </remarks>
public sealed partial class ComplexMatrixOperator
{
    private readonly ComplexOf<Rational>[,] _a;

    /// <summary>Creates the operator from its rows.</summary>
    /// <exception cref="ArgumentException">The matrix is empty or not rectangular.</exception>
    public ComplexMatrixOperator(ImmutableArray<ImmutableArray<ComplexOf<Rational>>> rows)
    {
        if (rows.IsDefaultOrEmpty || rows[0].IsDefaultOrEmpty)
        {
            throw new ArgumentException("The matrix must not be empty.", nameof(rows));
        }

        if (rows.Any(r => r.Length != rows[0].Length))
        {
            throw new ArgumentException("The matrix must be rectangular.", nameof(rows));
        }

        _a = new ComplexOf<Rational>[rows.Length, rows[0].Length];
        for (int i = 0; i < rows.Length; i++)
        {
            for (int j = 0; j < rows[0].Length; j++)
            {
                _a[i, j] = rows[i][j];
            }
        }
    }

    /// <summary>Creates the operator from a two-dimensional array.</summary>
    public ComplexMatrixOperator(ComplexOf<Rational>[,] matrix)
    {
        if (matrix.GetLength(0) == 0 || matrix.GetLength(1) == 0)
        {
            throw new ArgumentException("The matrix must not be empty.", nameof(matrix));
        }

        _a = (ComplexOf<Rational>[,])matrix.Clone();
    }

    /// <summary>Number of rows $n$.</summary>
    public int Rows => _a.GetLength(0);

    /// <summary>Number of columns $m$.</summary>
    public int Columns => _a.GetLength(1);

    /// <summary>The entry $a_{ij}$.</summary>
    public ComplexOf<Rational> this[int i, int j] => _a[i, j];

    /// <summary>$Ax$.</summary>
    public ImmutableArray<ComplexOf<Rational>> Apply(ImmutableArray<ComplexOf<Rational>> x)
    {
        if (x.Length != Columns)
        {
            throw new ArgumentException($"The vector must have {Columns} components.", nameof(x));
        }

        var y = new ComplexOf<Rational>[Rows];
        for (int i = 0; i < Rows; i++)
        {
            var s = ComplexOf<Rational>.Zero;
            for (int j = 0; j < Columns; j++)
            {
                s += _a[i, j] * x[j];
            }

            y[i] = s;
        }
        return [.. y];
    }

    /// <summary>The product $AB$.</summary>
    public ComplexMatrixOperator Multiply(ComplexMatrixOperator b) => new(Mul(_a, b._a));

    /// <summary>The adjoint $A^* = \bar A^{\mathsf T}$, characterised by $\langle Ax, y\rangle = \langle x, A^*y\rangle$.</summary>
    public ComplexMatrixOperator Adjoint()
    {
        var t = new ComplexOf<Rational>[Columns, Rows];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                t[j, i] = _a[i, j].Conjugate();
            }
        }

        return new(t);
    }

    /// <summary>Checks $\langle Ax, y\rangle = \langle x, A^*y\rangle$ exactly.</summary>
    public bool VerifyAdjoint(ImmutableArray<ComplexOf<Rational>> x, ImmutableArray<ComplexOf<Rational>> y)
        => new ComplexHilbertSpace(Rows).InnerProduct(Apply(x), y) == new ComplexHilbertSpace(Columns).InnerProduct(x, Adjoint().Apply(y));

    /// <summary>$A^* = A$ (self-adjoint).</summary>
    public bool IsHermitian => Rows == Columns && Equal(Adjoint()._a, _a);

    /// <summary>$A^* = -A$.</summary>
    public bool IsSkewHermitian
    {
        get
        {
            if (Rows != Columns)
            {
                return false;
            }

            var adj = Adjoint()._a;
            for (int i = 0; i < Rows; i++)
            {
                for (int j = 0; j < Columns; j++)
                {
                    if (adj[i, j] != -_a[i, j])
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>$A^*A = I$ (square): $A$ preserves inner products, $\langle Ax, Ay\rangle = \langle x, y\rangle$.</summary>
    public bool IsUnitary => Rows == Columns && Equal(Mul(Adjoint()._a, _a), Identity(Rows));

    /// <summary>$AA^* = A^*A$.</summary>
    public bool IsNormal
    {
        get
        {
            if (Rows != Columns)
            {
                return false;
            }

            var adj = Adjoint()._a;
            return Equal(Mul(_a, adj), Mul(adj, _a));
        }
    }

    /// <summary>
    /// $\chi(\lambda) = \det(\lambda I - A)$ with coefficients in $\mathbb{Q}(i)$, ascending (Faddeev–LeVerrier:
    /// $M_k = AM_{k-1} + c_{n-k+1}I$, $c_{n-k} = -\tfrac1k\operatorname{tr}(AM_k)$).
    /// </summary>
    public ImmutableArray<ComplexOf<Rational>> CharacteristicPolynomial()
    {
        if (Rows != Columns)
        {
            throw new InvalidOperationException("The characteristic polynomial needs a square matrix.");
        }

        int n = Rows;
        var c = new ComplexOf<Rational>[n + 1];
        c[n] = ComplexOf<Rational>.One;
        var m = new ComplexOf<Rational>[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = ComplexOf<Rational>.Zero;
            }
        }

        for (int k = 1; k <= n; k++)
        {
            var am = Mul(_a, m);
            for (int i = 0; i < n; i++)
            {
                am[i, i] += c[n - k + 1];
            }

            m = am;
            var tr = ComplexOf<Rational>.Zero;
            var a2 = Mul(_a, m);
            for (int i = 0; i < n; i++)
            {
                tr += a2[i, i];
            }

            c[n - k] = -tr / new ComplexOf<Rational>(new Rational(k));
        }
        return [.. c];
    }

    /// <summary>
    /// Spectral decomposition of a Hermitian matrix (see the remarks): real eigenvalues with multiplicities, orthogonal eigenvectors and the
    /// orthogonal projections, exact over $K(i)$ and, for eigenvalues in a field $\mathbb{Q}(\sqrt d)$, exact at the eigenvalue itself.
    /// </summary>
    /// <exception cref="InvalidOperationException">The matrix is not Hermitian.</exception>
    /// <exception cref="NotSupportedException">A factor of $\chi$ could not be proven irreducible (only for very large coefficients).</exception>
    public HermitianSpectralDecomposition SpectralDecomposition(EvaluationContext? context = null)
    {
        if (!IsHermitian)
        {
            throw new InvalidOperationException("The spectral theorem in this form needs a Hermitian matrix (A* = A).");
        }

        var ctx = context ?? EvaluationContext.Empty;
        int n = Rows;
        var cp = CharacteristicPolynomial();
        var chi = cp.Select(z => z.Re).ToImmutableArray();   // real since A is Hermitian, rational since it lies in Q(i)
        Steps.Add("Characteristic polynomial of the Hermitian matrix (real, hence rational coefficients)", rule: "characteristic polynomial");
        var factorization = PolynomialRoots.Factor(chi);
        if (factorization.Factors.Any(f => !f.IsIrreducible))
        {
            throw new NotSupportedException("A factor of the characteristic polynomial could not be proven irreducible.");
        }

        // minimal polynomial m = product of the distinct irreducible factors
        var minimal = new[] { Rational.One };
        foreach (var f in factorization.Factors)
        {
            minimal = PolyMul(minimal, [.. f.Factor.Coefficients]);
        }

        Steps.Add($"Minimal polynomial: product of the {factorization.Factors.Count} distinct irreducible factors (A is diagonalisable)", rule: "spectral theorem");

        // powers A^0 .. A^(deg m - 1)
        int dm = minimal.Length - 1;
        var powers = new List<ComplexOf<Rational>[,]> { Identity(n) };
        for (int k = 1; k < dm; k++)
        {
            powers.Add(Mul(powers[^1], _a));
        }

        var list = new List<HermitianEigenvalue>();
        foreach (var factor in factorization.Factors)
        {
            var k = new NumberField(factor.Factor.Coefficients);
            var theta = k.Generator;
            // q(x) = m(x) / (x - theta) by synthetic division over K; m'(theta)
            var q = new NumberFieldElement[dm];
            q[dm - 1] = k.FromRational(minimal[dm]);
            for (int j = dm - 1; j >= 1; j--)
            {
                q[j - 1] = k.FromRational(minimal[j]) + theta * q[j];
            }

            var derivative = k.Zero;
            for (int j = dm; j >= 1; j--)
            {
                derivative = derivative * theta + k.FromRational(j * minimal[j]);
            }

            var scale = derivative.Reciprocal();
            var p = new ComplexFieldElement[n][];
            for (int i = 0; i < n; i++)
            {
                p[i] = new ComplexFieldElement[n];
                for (int j = 0; j < n; j++)
                {
                    var re = k.Zero;
                    var im = k.Zero;
                    for (int t = 0; t < dm; t++)
                    {
                        var z = powers[t][i, j];
                        if (!z.Re.IsZero)
                        {
                            re += z.Re * q[t];
                        }

                        if (!z.Im.IsZero)
                        {
                            im += z.Im * q[t];
                        }
                    }
                    p[i][j] = new ComplexFieldElement(re * scale, im * scale);
                }
            }
            Steps.Add($"Projection P = q(A)/m'(θ) onto the eigenspace of the roots of a degree-{factor.Degree} factor (exact over Q(θ)(i))", rule: "spectral projection");

            // orthogonal basis of the column space of P over K(i)
            var basis = new List<ComplexFieldElement[]>();
            for (int j = 0; j < n && basis.Count < factor.Multiplicity; j++)
            {
                var w = Enumerable.Range(0, n).Select(i => p[i][j]).ToArray();
                foreach (var u in basis)
                {
                    var coefficient = Inner(w, u) / Inner(u, u);
                    for (int i = 0; i < n; i++)
                    {
                        w[i] -= coefficient * u[i];
                    }
                }
                if (w.Any(z => !z.IsZero))
                {
                    basis.Add(w);
                }
            }

            var fieldProjection = p.Select(r => r.ToImmutableArray()).ToImmutableArray();
            var fieldBasis = basis.Select(v => v.ToImmutableArray()).ToImmutableArray();
            var roots = PolynomialRoots.RootsOfFactor(factor, ctx);
            var cubic = factor.Degree == 3 ? CubicFormula.Roots(factor.Factor.Coefficients, ctx.Digits + 2) : (ImmutableArray<CubicRoot>?)null;
            foreach (var root in roots)
            {
                Expression value;
                ImmutableArray<ImmutableArray<AlgebraicNumber>> vectors, projection;
                if (root.Exact is { } z)
                {
                    value = z.ToExpression();
                    vectors = [.. basis.Select(v => v.Select(x => x.Evaluate(z)).ToImmutableArray())];
                    projection = [.. p.Select(r => r.Select(x => x.Evaluate(z)).ToImmutableArray())];
                }
                else
                {
                    value = cubic is { } c ? c.MinBy(r => Rational.Abs(r.Approximation.Re - root.Real))!.Value : root.Value;
                    AlgebraicNumber Round(ComplexFieldElement x)
                    {
                        var w = x.Evaluate(root.Real);
                        return AlgebraicNumber.Gaussian(RationalMath.Round(w.Re, ctx.Digits), RationalMath.Round(w.Im, ctx.Digits));
                    }
                    vectors = [.. basis.Select(v => v.Select(Round).ToImmutableArray())];
                    projection = [.. p.Select(r => r.Select(Round).ToImmutableArray())];
                }
                list.Add(new HermitianEigenvalue(value, root.Exact, root.Real, root.ErrorBound, factor.Multiplicity,
                    factor.Factor.Coefficients, k, fieldProjection, fieldBasis, vectors, projection));
            }
        }
        list.Sort((x, y) => x.Approximation.CompareTo(y.Approximation));
        return new HermitianSpectralDecomposition(chi, [.. list]);
    }

    private static ComplexFieldElement Inner(ComplexFieldElement[] x, ComplexFieldElement[] y)
    {
        var s = new ComplexFieldElement(x[0].Real.Field.Zero, x[0].Real.Field.Zero);
        for (int i = 0; i < x.Length; i++)
        {
            s += x[i] * y[i].Conjugate();
        }

        return s;
    }

    private static Rational[] PolyMul(Rational[] a, Rational[] b)
    {
        var c = new Rational[a.Length + b.Length - 1];
        Array.Fill(c, Rational.Zero);
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                c[i + j] += a[i] * b[j];
            }
        }

        return c;
    }

    private static ComplexOf<Rational>[,] Identity(int n)
    {
        var e = new ComplexOf<Rational>[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                e[i, j] = i == j ? ComplexOf<Rational>.One : ComplexOf<Rational>.Zero;
            }
        }

        return e;
    }

    private static ComplexOf<Rational>[,] Mul(ComplexOf<Rational>[,] a, ComplexOf<Rational>[,] b)
    {
        int n = a.GetLength(0), m = b.GetLength(1), l = a.GetLength(1);
        if (b.GetLength(0) != l)
        {
            throw new ArgumentException("The matrix dimensions do not match.");
        }

        var c = new ComplexOf<Rational>[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                var s = ComplexOf<Rational>.Zero;
                for (int t = 0; t < l; t++)
                {
                    s += a[i, t] * b[t, j];
                }

                c[i, j] = s;
            }
        }

        return c;
    }

    private static bool Equal(ComplexOf<Rational>[,] a, ComplexOf<Rational>[,] b)
    {
        if (a.GetLength(0) != b.GetLength(0) || a.GetLength(1) != b.GetLength(1))
        {
            return false;
        }

        for (int i = 0; i < a.GetLength(0); i++)
        {
            for (int j = 0; j < a.GetLength(1); j++)
            {
                if (a[i, j] != b[i, j])
                {
                    return false;
                }
            }
        }

        return true;
    }
}
