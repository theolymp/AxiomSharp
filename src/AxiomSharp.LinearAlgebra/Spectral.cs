using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using System.Runtime.CompilerServices;
using BigInteger = System.Numerics.BigInteger;

namespace AxiomSharp.LinearAlgebra;

/// <summary>One distinct eigenvalue $\lambda$ of a matrix with its multiplicities and a basis of its eigenspace.</summary>
/// <param name="Value">$\lambda$ as an expression (square roots exact, roots of irreducible cubics in Cardano or trigonometric form,
/// otherwise the approximation; complex values use the variable <c>i</c>).</param>
/// <param name="Exact">$\lambda$ as an exact element of $\mathbb{Q}(\sqrt d, i)$, or <c>null</c> for an approximation.</param>
/// <param name="Approximation">Rational (approximate) value of $\lambda$.</param>
/// <param name="ErrorBound">$|\lambda - \text{Approximation}| \le$ bound ($0$ for exact eigenvalues).</param>
/// <param name="AlgebraicMultiplicity">Multiplicity of $\lambda$ as a root of the characteristic polynomial.</param>
/// <param name="GeometricMultiplicity">$\dim\ker(A - \lambda I) = n - \operatorname{rank}(A - \lambda I)$ (always exact).</param>
/// <param name="Eigenvectors">A basis of the eigenspace (exact for exact $\lambda$; for an approximate $\lambda$ the images of an exact basis
/// over $\mathbb{Q}(\theta)$, rounded to <c>context.Digits</c> decimals).</param>
public sealed partial record EigenvalueInfo(
    Expression Value, AlgebraicNumber? Exact, ComplexOf<Rational> Approximation, Rational ErrorBound,
    int AlgebraicMultiplicity, int GeometricMultiplicity, ImmutableArray<Vector> Eigenvectors)
{
    /// <summary><c>true</c> if the eigenvalue (and its eigenvectors) are exact.</summary>
    public bool IsExact => Exact is not null;

    /// <summary><c>true</c> if the eigenvalue is real.</summary>
    public bool IsReal => Exact is { } e ? e.IsReal : Approximation.Im.IsZero;

    /// <summary><c>true</c> if there are fewer independent eigenvectors than the algebraic multiplicity.</summary>
    public bool IsDefective => GeometricMultiplicity < AlgebraicMultiplicity;

    internal ImmutableArray<AlgebraicNumber[]> FieldVectors { get; init; } = [];

    /// <summary>The irreducible factor of $\chi$ that $\lambda$ is a root of (for the exact arithmetic in $\mathbb{Q}(\lambda)$).</summary>
    internal FactorPower<Polynomial<Rational>>? Factor { get; init; }

    /// <summary>
    /// The exact representation of an eigenvalue $\lambda$ that is a root of an irreducible factor $f$ of degree $\ge 3$: the number
    /// field $K = \mathbb{Q}[x]/(f) = \mathbb{Q}(\theta)$ in which $\lambda$ is the class $\theta$ of $x$ (<c>null</c> for roots in
    /// $\mathbb{Q}(\sqrt d, i)$, see <see cref="Exact"/>, and for factors not proven irreducible).
    /// </summary>
    public NumberField? Field { get; init; }

    /// <summary>The minimal polynomial $f$ of $\lambda$ over $\mathbb{Q}$ (monic, ascending coefficients).</summary>
    public ImmutableArray<Rational> MinimalPolynomial { get; init; } = [];

    /// <summary>
    /// A basis of $\ker(A - \theta I)$ over $K = \mathbb{Q}(\theta)$ (empty unless <see cref="Field"/> is set). Each component is a
    /// polynomial $g(\theta)$ of degree $&lt; \deg f$; substituting the concrete root $\theta \mapsto \lambda$ gives an exact
    /// eigenvector of $\lambda$, and the same vectors serve every conjugate root of $f$.
    /// </summary>
    public ImmutableArray<ImmutableArray<NumberFieldElement>> FieldEigenvectors { get; init; } = [];

    /// <summary>
    /// <c>true</c> if <see cref="Value"/> is an exact closed form: always for exact eigenvalues, and for roots of irreducible cubics
    /// (Cardano's formula or the trigonometric form); <c>false</c> if it is the rational approximation.
    /// </summary>
    public bool IsClosedForm { get; init; }

    /// <summary>
    /// Exact eigenvectors as expressions: the components $g(\theta)$ of <see cref="FieldEigenvectors"/> with $\theta$ replaced by the
    /// closed form <see cref="Value"/> (for a non-real root split into real and imaginary part, imaginary unit <c>i</c>). Empty unless
    /// the eigenvalue has a closed form and a field basis; for exact eigenvalues use <see cref="ExactEigenvectors"/>.
    /// </summary>
    public ImmutableArray<Vector> ClosedFormEigenvectors { get; init; } = [];

    /// <summary>The eigenvectors as exact vectors over $\mathbb{Q}(\sqrt d, i)$ (empty for an approximate eigenvalue).</summary>
    public ImmutableArray<ImmutableArray<AlgebraicNumber>> ExactEigenvectors => Exact is null ? [] : [.. FieldVectors.Select(v => v.ToImmutableArray())];
}

/// <summary>All eigenvalues of a matrix.</summary>
/// <param name="CharacteristicPolynomial">Coefficients of $\chi(\lambda) = \det(\lambda I - A)$, ascending.</param>
/// <param name="Factorization">$\chi$ factored over $\mathbb{Q}$.</param>
/// <param name="Eigenvalues">Distinct eigenvalues sorted by real part, then imaginary part.</param>
public sealed partial record EigenSystem(ImmutableArray<Rational> CharacteristicPolynomial, Factored<Polynomial<Rational>, Rational> Factorization,
    ImmutableArray<EigenvalueInfo> Eigenvalues)
{
    /// <summary>Diagonalisable (over $\mathbb{C}$): every geometric multiplicity equals the algebraic one.</summary>
    public bool IsDiagonalizable => Eigenvalues.All(e => !e.IsDefective);

    /// <summary><c>true</c> if all eigenvalues are exact.</summary>
    public bool IsExact => Eigenvalues.All(e => e.IsExact);

    /// <summary>The characteristic polynomial as an expression in <paramref name="variable"/>.</summary>
    public Expression CharacteristicPolynomialExpression(string variable = "lambda")
        => CharacteristicPolynomialExpression(Expression.Variable(variable));

    /// <summary>The characteristic polynomial as an expression in the variable <paramref name="variable"/> itself.</summary>
    public Expression CharacteristicPolynomialExpression(VariableExpression variable)
        => Factorization.ToExpression(variable);
}

/// <summary>$A = PDP^{-1}$ with the eigenvectors in the columns of $P$ and the eigenvalues on the diagonal of $D$.</summary>
public sealed record Diagonalization(Matrix P, Matrix D, bool IsExact);

/// <summary>$Q^{\mathsf T} A Q = D$ for a symmetric $A$ with an orthogonal $Q$ (orthonormal eigenvectors in the columns).</summary>
public sealed record OrthogonalDiagonalization(Matrix Q, Matrix D, bool IsExact);

/// <summary>Definiteness of a symmetric matrix or quadratic form.</summary>
public enum Definiteness
{
    /// <summary>$x^{\mathsf T}Ax &gt; 0$ for all $x \ne 0$ (all eigenvalues positive).</summary>
    PositiveDefinite,
    /// <summary>$x^{\mathsf T}Ax \ge 0$ (eigenvalues $\ge 0$, at least one $0$).</summary>
    PositiveSemidefinite,
    /// <summary>$x^{\mathsf T}Ax &lt; 0$ for all $x \ne 0$.</summary>
    NegativeDefinite,
    /// <summary>$x^{\mathsf T}Ax \le 0$ (eigenvalues $\le 0$, at least one $0$).</summary>
    NegativeSemidefinite,
    /// <summary>Eigenvalues of both signs.</summary>
    Indefinite,
}

/// <summary>Definiteness with the inertia (numbers of positive, negative and zero eigenvalues) and the leading principal minors.</summary>
public sealed partial record DefinitenessResult(Definiteness Kind, int Positive, int Negative, int Zero, ImmutableArray<Rational> LeadingMinors);

/// <summary>Principal axis transformation $x = Qy$ of a quadratic form $q(x) = x^{\mathsf T}Ax$ to $\sum_i \lambda_i y_i^2$.</summary>
/// <param name="Matrix">The symmetric matrix $A$ of the form.</param>
/// <param name="Q">Orthogonal matrix whose columns are the principal axes.</param>
/// <param name="Coefficients">$\lambda_1, \dots, \lambda_n$ (eigenvalues of $A$, ascending).</param>
/// <param name="NormalForm">$\sum_i \lambda_i y_i^2$ in the new variables.</param>
/// <param name="Definiteness">Definiteness of the form.</param>
public sealed partial record PrincipalAxisTransformation(Matrix Matrix, Matrix Q, ImmutableArray<Expression> Coefficients, Expression NormalForm,
    Definiteness Definiteness);

/// <summary>A Jordan block $J_k(\lambda)$ of size $k$.</summary>
public sealed record JordanBlock(Expression Eigenvalue, AlgebraicNumber? Exact, int Size);

/// <summary>Jordan normal form $A = PJP^{-1}$ ($AP = PJ$); the columns of $P$ are Jordan chains.</summary>
public sealed partial record JordanDecomposition(Matrix P, Matrix J, ImmutableArray<JordanBlock> Blocks, bool IsExact)
{
    /// <summary>The columns of $P$ as exact vectors (empty unless <see cref="IsExact"/>).</summary>
    public ImmutableArray<ImmutableArray<AlgebraicNumber>> ExactColumns { get; init; } = [];

    /// <summary>
    /// For a symbolic matrix: expressions that must not vanish for the block structure to hold (sufficient, not necessary); see
    /// <see cref="Decompositions.EigenDecomposition.Conditions"/>. Empty for rational matrices.
    /// </summary>
    public ImmutableArray<Expression> Conditions { get; init; } = [];
}

/// <summary>
/// Spectral theory of matrices with rational entries: eigenvalues (real and complex) with algebraic and geometric
/// multiplicity, eigenvectors, diagonalisation, orthogonal diagonalisation of symmetric matrices, definiteness, principal axis
/// transformation and Jordan normal form.
/// </summary>
/// <remarks>
/// The characteristic polynomial $\chi(\lambda) = \det(\lambda I - A)$ is computed exactly and factored over $\mathbb{Q}$
/// (<see cref="PolynomialRoots"/>). Eigenvalues that are roots of linear, quadratic or suitable quartic factors are exact elements
/// of a field $\mathbb{Q}(\sqrt d, i)$; their eigenvectors are computed by exact Gaussian elimination in that field. Roots of other
/// irreducible factors $f$ are approximations with a guaranteed error bound; their eigenspaces (and Jordan chains) are computed
/// exactly in the number field $\mathbb{Q}(\theta) = \mathbb{Q}[x]/(f)$ and then mapped to each root by $\theta \mapsto \rho$; roots of
/// irreducible cubics additionally get a closed form (<see cref="CubicFormula"/>).
/// </remarks>
public static class Spectral
{
    #region Eigenvalues

    /// <inheritdoc cref="Eigen(Matrix{Expression}, EvaluationContext?)"/>
    public static EigenSystem Eigen(Matrix a, EvaluationContext? context = null) => Eigen((Matrix<Expression>)a, context);

    /// <summary>
    /// All distinct eigenvalues with algebraic multiplicity (exponent in $\chi$), geometric multiplicity
    /// $n - \operatorname{rank}(A - \lambda I)$ and a basis of the eigenspace. Complex eigenvalues are included.
    /// </summary>
    /// <exception cref="ArgumentException">The matrix is not square.</exception>
    /// <exception cref="NotSupportedException">An entry is not rational.</exception>
    public static EigenSystem Eigen(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new ArgumentException("Eigenvalues require a square matrix.", nameof(a));
        }

        if (!Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("The eigen analysis needs a matrix with rational entries.");
        }

        return Eigen(r, context ?? EvaluationContext.Empty);
    }

    internal static EigenSystem Eigen(Rational[,] r, EvaluationContext context)
    {
        int n = r.GetLength(0);
        Rational[] cp = [.. new Matrix<Rational>(r).CharacteristicPolynomial().Coefficients];
        Steps.AddFormula("Characteristic polynomial (Berkowitz)", $@"\chi(\lambda) = \det(\lambda I - A) = {PolyLatex(cp)}", "characteristic polynomial");
        Factored<Polynomial<Rational>, Rational> factorization;
        using (Steps.Section("Factor the characteristic polynomial over Q"))
        {
            factorization = PolynomialRoots.Factor(cp);
        }

        var list = EigenvaluesOf(r, factorization.Factors, context);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Eigenvalues (algebraic / geometric multiplicity)",
                string.Join(@",\; ", list.Select(e => $@"\lambda = {(e.Exact is { } z ? z.ToLatex() : LatexFormatter.Format(e.Value))}\ ({e.AlgebraicMultiplicity}/{e.GeometricMultiplicity})")),
                "eigenvalues", approximate: list.Any(e => !e.IsExact));
        }

        return new EigenSystem([.. cp], factorization, [.. list]);
    }

    /// <summary>
    /// The eigenvalues of $A$ that are roots of the given factors of $\chi$, with their eigenspaces, sorted by real part, then
    /// imaginary part.
    /// </summary>
    internal static List<EigenvalueInfo> EigenvaluesOf(Rational[,] r, IEnumerable<FactorPower<Polynomial<Rational>>> factors,
        EvaluationContext context)
    {
        int n = r.GetLength(0);
        var list = new List<EigenvalueInfo>();
        foreach (var factor in factors)
        {
            var roots = PolynomialRoots.RootsOfFactor(factor, context);
            int? numericGeometric = null;
            List<NumberFieldElement[]>? fieldBasis = null;
            ImmutableArray<CubicRoot>? cubic = null;
            foreach (var root in roots)
            {
                if (root.Exact is { } z)
                {
                    List<AlgebraicNumber[]> basis;
                    using (Steps.Section($"Eigenvectors for lambda = {z.ToLatex()}: null space of A - lambda I"))
                    {
                        basis = AlgebraicMatrices.NullSpace(AlgebraicMatrices.Shift(r, z), @"A - \lambda I");
                        Steps.Add($"Geometric multiplicity {basis.Count} (algebraic multiplicity {factor.Multiplicity})", rule: "multiplicity");
                    }
                    list.Add(new EigenvalueInfo(z.ToExpression(), z, z.Approximate(context.Digits + 2), Rational.Zero,
                        factor.Multiplicity, basis.Count, [.. basis.Select(AlgebraicMatrices.ToVector)])
                    { FieldVectors = [.. basis], IsClosedForm = true, MinimalPolynomial = factor.IsIrreducible ? factor.Factor.Coefficients : [] });
                }
                else
                {
                    var field = FactorField(factor);
                    List<AlgebraicNumber[]> vectors;
                    if (field is not null)
                    {
                        // exact eigenspace over K = Q(theta), mapped to the concrete root by theta -> root
                        fieldBasis ??= EigenspaceInField(r, field, factor);
                        numericGeometric ??= fieldBasis.Count;
                        vectors = [.. fieldBasis.Select(v => Normalize(AtRoot(v, root.Approximation), context.Digits))];
                    }
                    else
                    {
                        // dim ker f(A) = deg f * (geometric multiplicity of each root of f): the roots of f are conjugate
                        numericGeometric ??= (n - LinearSystems.Rank(Exact.ToMatrix(EvaluateAt(factor, r)))) / factor.Degree;
                        vectors = [InverseIteration(r, root.Approximation, context.Digits)];
                    }
                    CubicRoot? closed = null;
                    if (field is not null && factor.Degree == 3)
                    {
                        cubic ??= CubicFormula.Roots(factor.Factor.Coefficients, context.Digits + 2);
                        closed = cubic.Value.MinBy(c => Distance2(c.Approximation, root.Approximation));
                    }
                    list.Add(new EigenvalueInfo(closed?.Value ?? root.Value, null, root.Approximation, root.ErrorBound,
                        factor.Multiplicity, numericGeometric.Value, [.. vectors.Select(AlgebraicMatrices.ToVector)])
                    {
                        FieldVectors = [.. vectors],
                        Factor = factor,
                        Field = field,
                        MinimalPolynomial = factor.IsIrreducible ? factor.Factor.Coefficients : [],
                        FieldEigenvectors = field is null ? [] : [.. fieldBasis!.Select(v => v.ToImmutableArray())],
                        IsClosedForm = closed is not null,
                        ClosedFormEigenvectors = closed is null ? [] : [.. fieldBasis!.Select(v => AtClosedForm(v, closed))],
                    });
                }
            }
        }
        list.Sort((x, y) => x.Approximation.Re != y.Approximation.Re
            ? x.Approximation.Re.CompareTo(y.Approximation.Re)
            : x.Approximation.Im.CompareTo(y.Approximation.Im));
        return list;
    }

    /// <summary>
    /// The number field $K = \mathbb{Q}[x]/(f)$ of an irreducible factor $f$ of degree $\ge 2$, or <c>null</c> if $f$ is not
    /// proven irreducible.
    /// </summary>
    internal static NumberField? FactorField(FactorPower<Polynomial<Rational>> factor)
        => factor.IsIrreducible && factor.Degree >= 2 ? new NumberField(factor.Factor.Coefficients) : null;

    /// <summary>
    /// Basis of $\ker(A - \theta I)$ over $K = \mathbb{Q}(\theta)$ by exact Gaussian elimination in $K$. Since
    /// $g(\theta) \mapsto g(\rho)$ is a field homomorphism for every root $\rho$ of $f$, the images of these vectors are a basis of
    /// the eigenspace of each root (all conjugate roots have the same geometric multiplicity).
    /// </summary>
    internal static List<NumberFieldElement[]> EigenspaceInField(Rational[,] r, NumberField k, FactorPower<Polynomial<Rational>> factor)
    {
        using (Steps.Section($"Eigenvectors over Q(theta), theta a root of {PolyLatex([.. factor.Factor.Coefficients])}"))
        {
            var basis = FieldMatrices.NullSpace(FieldMatrices.Shift(r, k.Generator, k.FromRational, Fields.Of(k)), Fields.Of(k), @"A - \theta I");
            Steps.Add($"Geometric multiplicity {basis.Count} (algebraic multiplicity {factor.Multiplicity}), exact in Q(theta)", rule: "multiplicity");
            return basis;
        }
    }

    private static Rational Distance2(ComplexOf<Rational> x, ComplexOf<Rational> y)
    {
        var d = x - y;
        return d.Re * d.Re + d.Im * d.Im;
    }

    /// <summary>
    /// $v(\rho)$ for a closed-form root $\rho = \sigma + i\omega$ of a cubic: with $\rho^k = a_k + i b_k$ from
    /// $\rho^{k+1} = (a_k\sigma - b_k\omega) + i(a_k\omega + b_k\sigma)$, each component $\sum_k g_k\rho^k$ is
    /// $\sum_k g_k a_k + i\sum_k g_k b_k$.
    /// </summary>
    private static Vector AtClosedForm(NumberFieldElement[] v, CubicRoot root)
    {
        var sigma = root.RealPart;
        var omega = root.ImaginaryPart;
        bool real = root.IsReal;
        int degree = v.Length == 0 ? 0 : v[0].Field.Degree;
        var re = new Expression[degree];
        var im = new Expression[degree];
        re[0] = Expression.Constant(Rational.One);
        im[0] = Expression.Constant(Rational.Zero);
        for (int k = 1; k < degree; k++)
        {
            re[k] = real ? (re[k - 1] * sigma).Simplify() : (re[k - 1] * sigma - im[k - 1] * omega).Simplify();
            im[k] = real ? Expression.Constant(Rational.Zero) : (re[k - 1] * omega + im[k - 1] * sigma).Simplify();
        }
        var i = Expression.Variable("i");
        return new Vector([.. v.Select(x =>
        {
            Expression a = Expression.Constant(Rational.Zero), b = Expression.Constant(Rational.Zero);
            for (int k = 0; k < x.Coefficients.Count; k++)
            {
                var g = x.Coefficients[k];
                if (g.IsZero) { continue; } a += Expression.Constant(g) * re[k];
                if (!real) { b += Expression.Constant(g) * im[k]; } }
            a = a.Simplify();
            if (real) { return a; } b = b.Simplify();
            return b is ConstantExpression { Value.IsZero: true } ? a : (a + b * i).Simplify();
        })]);
    }

    /// <summary>The vector $v(\rho)$: every component $g(\theta)$ evaluated at the root $\rho$ (exact rational complex arithmetic).</summary>
    internal static AlgebraicNumber[] AtRoot(NumberFieldElement[] v, ComplexOf<Rational> root)
        => [.. v.Select(x => AlgebraicNumber.Of(x.Evaluate(root)))];

    /// <summary>Rounds the real and imaginary parts to <paramref name="digits"/> decimals.</summary>
    internal static AlgebraicNumber[] Round(AlgebraicNumber[] v, int digits)
        => [.. v.Select(z => AlgebraicNumber.Gaussian(RationalMath.Round(z.A, digits), RationalMath.Round(z.C, digits)))];

    /// <summary>$f(A)$ by Horner's scheme with exact rational matrices.</summary>
    private static Rational[,] EvaluateAt(FactorPower<Polynomial<Rational>> f, Rational[,] a)
    {
        int n = a.GetLength(0);
        var result = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                result[i, j] = Rational.Zero;
            }
        }

        for (int k = f.Degree; k >= 0; k--)
        {
            var next = new Rational[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    var s = i == j ? f.Factor.Coefficients[k] : Rational.Zero;
                    for (int t = 0; t < n; t++)
                    {
                        s += result[i, t] * a[t, j];
                    }

                    next[i, j] = s;
                }
            }

            result = next;
        }
        return result;
    }

    /// <summary>Eigenvector of an approximate eigenvalue $\mu$ by inverse iteration $(A - \mu I)x_{k+1} = x_k$ in exact complex rational arithmetic.</summary>
    private static AlgebraicNumber[] InverseIteration(Rational[,] a, ComplexOf<Rational> mu, int digits)
    {
        int n = a.GetLength(0);
        var shifted = AlgebraicMatrices.Shift(a, AlgebraicNumber.Of(mu));
        var v = new AlgebraicNumber[n];
        for (int i = 0; i < n; i++)
        {
            v[i] = AlgebraicNumber.Of(new Rational(i + 1));
        }

        for (int it = 0; it < 3; it++)
        {
            var x = AlgebraicMatrices.Solve(shifted, v);
            if (x is null)
            {
                break;
            }

            v = Normalize(x, digits + 4);
        }
        return Normalize(v, digits);
    }

    /// <summary>Divides by the component of largest modulus (which becomes 1) and rounds to <paramref name="digits"/> decimals.</summary>
    private static AlgebraicNumber[] Normalize(AlgebraicNumber[] x, int digits)
    {
        var big = x.OrderByDescending(z => (z.A * z.A + z.C * z.C)).First();
        return [.. x.Select(z =>
        {
            var q = z / big;
            return AlgebraicNumber.Gaussian(RationalMath.Round(q.A, digits), RationalMath.Round(q.C, digits));
        })];
    }

    private static string PolyLatex(Rational[] c)
    {
        var sb = new StringBuilder();
        for (int i = c.Length - 1; i >= 0; i--)
        {
            if (c[i].IsZero)
            {
                continue;
            }

            var abs = Rational.Abs(c[i]);
            var term = i == 0 ? LatexFormatter.Format(abs)
                : (abs.IsOne ? "" : LatexFormatter.Format(abs)) + (i == 1 ? @"\lambda" : $@"\lambda^{{{i}}}");
            if (sb.Length == 0)
            {
                sb.Append(c[i].IsNegative ? "-" : "").Append(term);
            }
            else
            {
                sb.Append(c[i].IsNegative ? " - " : " + ").Append(term);
            }
        }
        return sb.Length == 0 ? "0" : sb.ToString();
    }

    #endregion

    #region Diagonalisation

    /// <inheritdoc cref="Diagonalize(Matrix{Expression}, EvaluationContext?)"/>
    public static Diagonalization Diagonalize(Matrix a, EvaluationContext? context = null) => Diagonalize((Matrix<Expression>)a, context);

    /// <summary>
    /// Diagonalisation $A = PDP^{-1}$ over $\mathbb{C}$: the columns of $P$ are bases of the eigenspaces, $D$ holds each eigenvalue
    /// as often as its multiplicity. A matrix is diagonalisable iff every geometric multiplicity equals the algebraic one.
    /// </summary>
    /// <exception cref="InvalidOperationException">The matrix is not diagonalisable.</exception>
    public static Diagonalization Diagonalize(Matrix<Expression> a, EvaluationContext? context = null)
    {
        var sys = Eigen(a, context);
        int n = a.Rows;
        foreach (var e in sys.Eigenvalues)
        {
            if (e.IsDefective)
            {
                throw new InvalidOperationException(
                    $"The matrix is not diagonalisable: the eigenvalue {e.Value} has geometric multiplicity {e.GeometricMultiplicity} < algebraic multiplicity {e.AlgebraicMultiplicity}.");
            }
        }

        var p = new Expression[n, n];
        var d = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                d[i, j] = Expression.Constant(Rational.Zero);
            }
        }

        int col = 0;
        foreach (var e in sys.Eigenvalues)
        {
            if (e.Eigenvectors.Length < e.AlgebraicMultiplicity)
            {
                throw new NotSupportedException("An approximate eigenvalue with several eigenvectors is not supported.");
            }

            foreach (var v in e.Eigenvectors)
            {
                for (int i = 0; i < n; i++)
                {
                    p[i, col] = v[i];
                }

                d[col, col] = e.Value;
                col++;
            }
        }
        var result = new Diagonalization(new Matrix(p), new Matrix(d), sys.IsExact);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Eigenvectors as columns of P, eigenvalues on the diagonal of D",
                $@"A = PDP^{{-1}},\quad P = {Exact.MatrixLatex(result.P)},\; D = {Exact.MatrixLatex(result.D)}", "diagonalisation");
        }

        return result;
    }

    /// <inheritdoc cref="OrthogonalDiagonalize(Matrix{Expression}, EvaluationContext?)"/>
    public static OrthogonalDiagonalization OrthogonalDiagonalize(Matrix a, EvaluationContext? context = null) => OrthogonalDiagonalize((Matrix<Expression>)a, context);

    /// <summary>
    /// Orthogonal diagonalisation $Q^{\mathsf T}AQ = D$ of a symmetric matrix (spectral theorem): all eigenvalues are real,
    /// eigenvectors of different eigenvalues are orthogonal, and inside each eigenspace the basis is orthogonalised by
    /// Gram-Schmidt (exactly, in the field of the eigenvalue) and normalised, $q = w/\sqrt{\langle w, w\rangle}$.
    /// </summary>
    /// <exception cref="ArgumentException">The matrix is not symmetric.</exception>
    public static OrthogonalDiagonalization OrthogonalDiagonalize(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare || !Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("Orthogonal diagonalisation needs a square matrix with rational entries.");
        }

        int n = a.Rows;
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (r[i, j] != r[j, i])
                {
                    throw new ArgumentException("Orthogonal diagonalisation requires a symmetric matrix.", nameof(a));
                }
            }
        }

        var ctx = context ?? EvaluationContext.Empty;
        var sys = Eigen(r, ctx);
        var (q, values, exact, _) = OrthonormalEigenbasis(sys, n, ctx);
        var qm = new Expression[n, n];
        var d = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                qm[i, j] = q[j][i];
                d[i, j] = i == j ? values[i] : Expression.Constant(Rational.Zero);
            }
        }

        var result = new OrthogonalDiagonalization(new Matrix(qm), new Matrix(d), exact);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Orthonormal eigenvectors as columns of Q",
                $@"Q^{{\mathsf T}}AQ = D,\quad Q = {Exact.MatrixLatex(result.Q)},\; D = {Exact.MatrixLatex(result.D)}", "spectral theorem");
        }

        return result;
    }

    /// <summary>Orthonormal eigenvectors (columns) and the eigenvalue of each column, ascending.</summary>
    internal static (List<Expression[]> Columns, List<Expression> Values, bool Exact, List<AlgebraicNumber?> ExactValues) OrthonormalEigenbasis(EigenSystem sys, int n, EvaluationContext context)
    {
        var columns = new List<Expression[]>();
        var values = new List<Expression>();
        var exactValues = new List<AlgebraicNumber?>();
        bool exact = true;
        foreach (var e in sys.Eigenvalues)
        {
            if (e.Exact is { } z)
            {
                if (!z.IsReal)
                {
                    throw new InvalidOperationException("A symmetric matrix has real eigenvalues.");
                }

                var ortho = new List<AlgebraicNumber[]>();
                using (Steps.Section($"Gram-Schmidt in the eigenspace of lambda = {z.ToLatex()}"))
                {
                    foreach (var v in e.FieldVectors)
                    {
                        var w = (AlgebraicNumber[])v.Clone();
                        foreach (var u in ortho)
                        {
                            var mu = AlgebraicMatrices.Dot(v, u) / AlgebraicMatrices.Dot(u, u);
                            for (int i = 0; i < n; i++)
                            {
                                w[i] -= mu * u[i];
                            }
                        }
                        ortho.Add(w);
                        if (Steps.IsRecording)
                        {
                            Steps.AddFormula("Orthogonal eigenvector", $@"w = {AlgebraicMatrices.VectorLatex(w)},\; \langle w,w\rangle = {AlgebraicMatrices.Dot(w, w).ToLatex()}", "Gram-Schmidt");
                        }
                    }
                }

                foreach (var w in ortho)
                {
                    var norm2 = AlgebraicMatrices.Dot(w, w);
                    var root = Exact.SqrtOf(norm2);
                    columns.Add([.. w.Select(x => Exact.Fold(x.IsZero ? Expression.Constant(Rational.Zero) : x.ToExpression() / root))]);
                    values.Add(e.Value);
                    exactValues.Add(z);
                }
            }
            else
            {
                exact = false;
                if (e.FieldVectors.Length < e.AlgebraicMultiplicity)
                {
                    throw new NotSupportedException("An approximate multiple eigenvalue whose eigenspace is not known exactly is not supported.");
                }
                // Gram-Schmidt on the (real, approximate) eigenspace basis, then normalisation
                var ortho = new List<Rational[]>();
                foreach (var fv in e.FieldVectors)
                {
                    var w = fv.Select(x => x.A).ToArray();
                    foreach (var u in ortho)
                    {
                        var mu = Dot(w, u);
                        for (int i = 0; i < n; i++)
                        {
                            w[i] -= mu * u[i];
                        }
                    }
                    var norm = RationalMath.Sqrt(Dot(w, w), context.Digits + 8);
                    ortho.Add([.. w.Select(x => RationalMath.Round(x / norm, context.Digits + 6))]);
                }
                foreach (var u in ortho)
                {
                    columns.Add([.. u.Select(x => (Expression)Expression.Constant(RationalMath.Round(x, context.Digits)))]);
                    values.Add(e.Value);
                    exactValues.Add(null);
                }
            }
        }
        return (columns, values, exact, exactValues);
    }

    private static Rational Dot(Rational[] u, Rational[] v)
    {
        var s = Rational.Zero;
        for (int i = 0; i < u.Length; i++)
        {
            s += u[i] * v[i];
        }

        return s;
    }

    #endregion

    #region Definiteness and quadratic forms

    /// <inheritdoc cref="ClassifyDefiniteness(Matrix{Expression}, EvaluationContext?)"/>
    public static DefinitenessResult ClassifyDefiniteness(Matrix a, EvaluationContext? context = null) => ClassifyDefiniteness((Matrix<Expression>)a, context);

    /// <summary>
    /// Definiteness of a symmetric rational matrix. The leading principal minors $D_k = \det(a_{ij})_{i,j\le k}$ decide by
    /// Sylvester's criterion ($A$ positive definite iff all $D_k &gt; 0$, negative definite iff $(-1)^k D_k &gt; 0$); the inertia
    /// (numbers of positive, negative and zero eigenvalues) comes from the characteristic polynomial: all its roots are real, so
    /// Descartes' rule of signs is exact — the number of positive roots equals the number of sign changes of the coefficients.
    /// </summary>
    /// <exception cref="ArgumentException">The matrix is not symmetric.</exception>
    public static DefinitenessResult ClassifyDefiniteness(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare || !Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("Definiteness needs a square matrix with rational entries.");
        }

        int n = a.Rows;
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (r[i, j] != r[j, i])
                {
                    throw new ArgumentException("Definiteness is defined for symmetric matrices.", nameof(a));
                }
            }
        }

        var minors = new Rational[n];
        for (int k = 1; k <= n; k++)
        {
            var sub = new Rational[k, k];
            for (int i = 0; i < k; i++)
            {
                for (int j = 0; j < k; j++)
                {
                    sub[i, j] = r[i, j];
                }
            }

            minors[k - 1] = DeterminantQuiet(sub);
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Leading principal minors", string.Join(@",\; ", minors.Select((m, k) => $"D_{{{k + 1}}} = {LatexFormatter.Format(m)}")), "Sylvester's criterion");
        }

        Rational[] cp = [.. new Matrix<Rational>(r).CharacteristicPolynomial().Coefficients];
        int zero = 0;
        while (zero < cp.Length && cp[zero].IsZero)
        {
            zero++;
        }

        int positive = SignChanges(cp.Skip(zero));
        int negative = SignChanges(cp.Skip(zero).Select((c, k) => (k + zero) % 2 == 0 ? c : -c));
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Descartes' rule of signs for the (real-rooted) characteristic polynomial",
                $@"\chi(\lambda) = {PolyLatex(cp)}:\; {positive}\ \text{{positive}},\ {negative}\ \text{{negative}},\ {zero}\ \text{{zero eigenvalues}}", "rule of signs");
        }

        Definiteness kind;
        if (minors.All(m => m.IsPositive))
        {
            kind = Definiteness.PositiveDefinite;
        }
        else if (minors.Select((m, k) => k % 2 == 0 ? -m : m).All(m => m.IsPositive))
        {
            kind = Definiteness.NegativeDefinite;
        }
        else if (negative == 0)
        {
            kind = Definiteness.PositiveSemidefinite;
        }
        else if (positive == 0)
        {
            kind = Definiteness.NegativeSemidefinite;
        }
        else
        {
            kind = Definiteness.Indefinite;
        }

        Steps.Add($"The matrix is {kind}", rule: kind is Definiteness.PositiveDefinite or Definiteness.NegativeDefinite ? "Sylvester's criterion" : "inertia");
        return new DefinitenessResult(kind, positive, negative, zero, [.. minors]);
    }

    private static int SignChanges(IEnumerable<Rational> coefficients)
    {
        int changes = 0, last = 0;
        foreach (var c in coefficients)
        {
            if (c.IsZero)
            {
                continue;
            }

            int s = c.IsPositive ? 1 : -1;
            if (last != 0 && s != last)
            {
                changes++;
            }

            last = s;
        }
        return changes;
    }

    private static Rational DeterminantQuiet(Rational[,] a)
    {
        int n = a.GetLength(0);
        var m = (Rational[,])a.Clone();
        var (rank, _, swaps, prod) = LinearSystems.Eliminate(m, n, Fields.Rationals, false, false, -1, "", true);
        return rank < n ? Rational.Zero : swaps % 2 == 0 ? prod : -prod;
    }

    /// <summary>
    /// The symmetric matrix $A$ of a quadratic form $q(x) = x^{\mathsf T}Ax = \sum_{i,j} a_{ij}x_ix_j$ with rational coefficients:
    /// $a_{ii} = q(e_i)$ and $a_{ij} = \tfrac12\left(q(e_i + e_j) - q(e_i) - q(e_j)\right)$.
    /// </summary>
    /// <exception cref="ArgumentException">The expression is not a quadratic form in the variables.</exception>
    [OverloadResolutionPriority(1)]
    public static Matrix QuadraticFormMatrix(Expression form, params string[] variables)
    {
        ArgumentNullException.ThrowIfNull(form);
        var symbols = form.GetSymbols();
        return QuadraticFormMatrix(form, VariableList.Create([.. variables.Select(v => SymbolIsolation.Meant(symbols, v))]));
    }

    /// <summary>
    /// The symmetric matrix $A$ of a quadratic form in the variables themselves: <c>Spectral.QuadraticFormMatrix(q, x, y)</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The expression is not a quadratic form in the variables.</exception>
    public static Matrix QuadraticFormMatrix(Expression form, params VariableList variables)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(variables);
        int n = variables.Count;
        Rational Q(Func<int, Rational> x)
        {
            var ctx = EvaluationContext.Empty;
            for (int i = 0; i < n; i++)
            {
                ctx = ctx.With(variables[i].Is(x(i)));
            }

            return form.Evaluate(ctx);
        }
        var a = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            a[i, i] = Q(k => k == i ? Rational.One : Rational.Zero);
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                a[i, j] = a[j, i] = (Q(k => k == i || k == j ? Rational.One : Rational.Zero) - a[i, i] - a[j, j]) / 2;
            }
        }
        // check q(x) = x^T A x at two points (a quadratic form is determined by these values)
        foreach (var seed in new[] { 3, 7 })
        {
            Rational X(int k) => new(seed * (k + 2) - k * k, k + seed);
            var s = Rational.Zero;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    s += a[i, j] * X(i) * X(j);
                }
            }

            if (Q(X) != s)
            {
                throw new ArgumentException("The expression is not a quadratic form in the given variables.", nameof(form));
            }
        }
        return Exact.ToMatrix(a);
    }

    /// <summary>
    /// Principal axis transformation of a quadratic form: with the orthogonal diagonalisation $Q^{\mathsf T}AQ = D$ the
    /// substitution $x = Qy$ gives $q = y^{\mathsf T}Dy = \sum_i \lambda_i y_i^2$; the columns of $Q$ are the principal axes.
    /// </summary>
    /// <param name="form">Quadratic form in <paramref name="variables"/>.</param>
    /// <param name="variables">The variables $x_1, \dots, x_n$.</param>
    /// <param name="newVariables">Names of $y_1, \dots, y_n$ (default <c>y1</c>, <c>y2</c>, ...).</param>
    /// <param name="context">Accuracy for approximate eigenvalues.</param>
    public static PrincipalAxisTransformation PrincipalAxes(Expression form, string[] variables, string[]? newVariables = null, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(form);
        var symbols = form.GetSymbols();
        return PrincipalAxes(form, VariableList.Create([.. variables.Select(v => SymbolIsolation.Meant(symbols, v))]),
            newVariables is null ? null : VariableList.FromNames(newVariables), context);
    }

    /// <summary>
    /// Principal axis transformation of a quadratic form in the variables themselves: <c>Spectral.PrincipalAxes(q, [x, y], [u, v])</c>.
    /// </summary>
    /// <param name="form">Quadratic form in <paramref name="variables"/>.</param>
    /// <param name="variables">The variables $x_1, \dots, x_n$.</param>
    /// <param name="newVariables">The variables $y_1, \dots, y_n$ of the result (default <c>y1</c>, <c>y2</c>, ...).</param>
    /// <param name="context">Accuracy for approximate eigenvalues.</param>
    public static PrincipalAxisTransformation PrincipalAxes(Expression form, VariableList variables, VariableList? newVariables = null, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (newVariables is not null && newVariables.Count != variables.Count)
        {
            throw new ArgumentException($"{newVariables.Count} new variables for {variables.Count} variables.", nameof(newVariables));
        }

        var a = QuadraticFormMatrix(form, variables);
        Steps.AddFormula("Symmetric matrix of the form", $@"q(x) = x^{{\mathsf T}}Ax,\quad A = {Exact.MatrixLatex(a)}", "quadratic form");
        var od = OrthogonalDiagonalize(a, context);
        var definiteness = ClassifyDefiniteness(a, context).Kind;
        int n = variables.Count;
        newVariables ??= VariableList.FromNames(Enumerable.Range(1, n).Select(i => $"y{i}"));
        var coefficients = Enumerable.Range(0, n).Select(i => od.D[i, i]).ToArray();
        Expression? sum = null;
        for (int i = 0; i < n; i++)
        {
            if (Exact.IsZero(coefficients[i], context))
            {
                continue;
            }

            var y = newVariables[i];
            Expression term = Exact.IsOne(coefficients[i], context) ? y * y : coefficients[i] * (y * y);
            sum = sum is null ? term : sum + term;
        }
        var normal = sum ?? Expression.Constant(Rational.Zero);
        Steps.Add("Principal axis form after x = Q y", normal, "principal axis transformation");
        return new PrincipalAxisTransformation(a, od.Q, [.. coefficients], normal, definiteness);
    }

    #endregion

    #region Jordan normal form

    /// <inheritdoc cref="Jordan(Matrix{Expression}, EvaluationContext?)"/>
    public static JordanDecomposition Jordan(Matrix a, EvaluationContext? context = null) => Jordan((Matrix<Expression>)a, context);

    /// <summary>
    /// Jordan normal form $A = PJP^{-1}$. For each eigenvalue $\lambda$ with $N = A - \lambda I$ the ranks $r_k = \operatorname{rank} N^k$
    /// give the number of blocks of size $\ge k$ as $r_{k-1} - r_k$. The chains are built from the top: a vector $v$ in
    /// $\ker N^k$ that is independent of $\ker N^{k-1}$ and of the level-$k$ vectors of longer chains starts the chain
    /// $N^{k-1}v, \dots, Nv, v$, which are the columns of $P$ for one block (so $AP = PJ$ with ones above the diagonal).
    /// Exact for eigenvalues in a field $\mathbb{Q}(\sqrt d, i)$. For a root $\rho$ of an irreducible factor $f$ of higher degree the
    /// ranks and chains are computed exactly over $K = \mathbb{Q}(\theta) = \mathbb{Q}[x]/(f)$ with $N = A - \theta I$; the block sizes
    /// are therefore exact (the same for all conjugate roots), and the chain vectors are mapped to $\rho$ by $\theta \mapsto \rho$ and
    /// rounded to <c>context.Digits</c> decimals (<see cref="JordanDecomposition.IsExact"/> is then <c>false</c>).
    /// A matrix with parameters is solved exactly for generic parameter values (the eigenvalues as in
    /// <see cref="Decompositions.Eigenvalues(Matrix, int, EvaluationContext?)"/>, the chains by division-free elimination); special values
    /// can change the block structure, and <see cref="JordanDecomposition.Conditions"/> lists expressions whose non-vanishing guarantees it.
    /// </summary>
    /// <exception cref="NotSupportedException">The matrix is not square, or a multiple eigenvalue belongs to a factor not proven irreducible; for a symbolic matrix,
    /// the eigenvalues have no complete closed form or an exact zero test cannot decide a pivot.</exception>
    public static JordanDecomposition Jordan(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new NotSupportedException("The Jordan form needs a square matrix.");
        }

        if (!Exact.TryRationals(a, context, out var r))
        {
            return JordanSymbolic(a, context);
        }

        int n = a.Rows;
        var sys = Eigen(r, context ?? EvaluationContext.Empty);
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var fieldChains = new Dictionary<FactorPower<Polynomial<Rational>>, List<(List<NumberFieldElement[]> Chain, int Size)>>(ReferenceEqualityComparer.Instance);
        var columns = new List<Expression[]>();
        var blocks = new List<JordanBlock>();
        var exactColumns = new List<AlgebraicNumber[]>();
        foreach (var e in sys.Eigenvalues)
        {
            if (e.Exact is not { } z)
            {
                if (e.AlgebraicMultiplicity == 1)
                {
                    columns.Add([.. e.Eigenvectors[0].Elements]);
                    blocks.Add(new JordanBlock(e.Value, null, 1));
                    continue;
                }
                // multiple root of an irreducible factor f: chains exact over K = Q(theta), then theta -> the concrete root
                var k = (e.Factor is { } factor ? FactorField(factor) : null)
                    ?? throw new NotSupportedException("The Jordan form of a multiple eigenvalue needs a factor proven irreducible over Q.");
                if (!fieldChains.TryGetValue(e.Factor!, out var kc))
                {
                    var fk = Fields.Of(k);
                    using (Steps.Section($"Jordan chains over Q(theta), theta a root of {PolyLatex([.. e.Factor!.Factor.Coefficients])}"))
                    {
                        kc = FieldMatrices.JordanChains(r, k.Generator, e.AlgebraicMultiplicity, k.FromRational, fk,
                            v => Exact.MatrixLatex(v.Length, 1, (i, _) => v[i].ToString(), -1));
                    }

                    fieldChains[e.Factor!] = kc;
                }
                foreach (var (chain, size) in kc)
                {
                    foreach (var v in chain)
                    {
                        columns.Add([.. Round(AtRoot(v, e.Approximation), digits).Select(AlgebraicMatrices.ToExpression)]);
                    }

                    blocks.Add(new JordanBlock(e.Value, null, size));
                }
                continue;
            }
            using (Steps.Section($"Jordan chains for lambda = {z.ToLatex()}"))
            {
                foreach (var (chain, size) in JordanChains(r, z, e.AlgebraicMultiplicity))
                {
                    foreach (var v in chain)
                    {
                        columns.Add([.. v.Select(AlgebraicMatrices.ToExpression)]);
                        exactColumns.Add(v);
                    }
                    blocks.Add(new JordanBlock(e.Value, z, size));
                }
            }
        }
        var result = new JordanDecomposition(Columns(columns), BlockDiagonal(blocks), [.. blocks], sys.IsExact)
        {
            ExactColumns = sys.IsExact ? [.. exactColumns.Select(c => c.ToImmutableArray())] : [],
        };
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Jordan normal form", $@"AP = PJ,\quad P = {Exact.MatrixLatex(result.P)},\; J = {Exact.MatrixLatex(result.J)}", "Jordan normal form");
        }

        return result;
    }

    private static JordanDecomposition JordanSymbolic(Matrix<Expression> a, EvaluationContext? context)
    {
        var eigen = Decompositions.Eigenvalues(a, context: context);
        if (eigen.Eigenspaces.IsEmpty)
        {
            throw new NotSupportedException("No Jordan basis found: the exact zero test cannot decide the pivots of a multiple eigenvalue.");
        }

        var columns = new List<Expression[]>();
        var blocks = new List<JordanBlock>();
        foreach (var space in eigen.Eigenspaces)
        {
            foreach (var chain in space.Chains)
            {
                columns.AddRange(chain.Select(v => v.Elements.ToArray()));
                blocks.Add(new JordanBlock(space.Eigenvalue, null, chain.Length));
            }
        }

        var result = new JordanDecomposition(Columns(columns), BlockDiagonal(blocks), [.. blocks], true) { Conditions = eigen.Conditions };
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Jordan normal form", $@"AP = PJ,\quad P = {Exact.MatrixLatex(result.P)},\; J = {Exact.MatrixLatex(result.J)}", "Jordan normal form");
        }

        return result;
    }

    private static Matrix Columns(List<Expression[]> columns)
    {
        var p = new Expression[columns.Count, columns.Count];
        for (int i = 0; i < columns.Count; i++)
        {
            for (int k = 0; k < columns.Count; k++)
            {
                p[i, k] = columns[k][i];
            }
        }

        return new Matrix(p);
    }

    private static Matrix BlockDiagonal(List<JordanBlock> blocks)
    {
        int n = blocks.Sum(b => b.Size);
        var j = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int k = 0; k < n; k++)
            {
                j[i, k] = Expression.Constant(Rational.Zero);
            }
        }

        int pos = 0;
        foreach (var b in blocks)
        {
            for (int k = 0; k < b.Size; k++)
            {
                j[pos + k, pos + k] = b.Eigenvalue;
                if (k + 1 < b.Size)
                {
                    j[pos + k, pos + k + 1] = Expression.Constant(Rational.One);
                }
            }
            pos += b.Size;
        }

        return new Matrix(j);
    }

    /// <summary>The Jordan chains $(N^{k-1}v, \dots, Nv, v)$ of one exact eigenvalue, longest first.</summary>
    internal static List<(List<AlgebraicNumber[]> Chain, int Size)> JordanChains(Rational[,] r, AlgebraicNumber lambda, int multiplicity)
        => FieldMatrices.JordanChains(r, lambda, multiplicity, AlgebraicNumber.Of, Fields.Algebraic, AlgebraicMatrices.VectorLatex);

    #endregion
}
