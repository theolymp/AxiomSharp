using AxiomSharp.Core.Algebra;
using BigInteger = System.Numerics.BigInteger;
namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// Matrix decompositions (LU with row exchanges, QR, Cholesky), eigenvalues, rank and condition number.
/// Rational matrices are processed with exact arithmetic; every algorithm reports its steps through <see cref="Steps"/>.
/// </summary>
public static partial class Decompositions
{
    /// <summary>LU decomposition result: $PA = LU$.</summary>
    public record LUDecomposition(Matrix L, Matrix U, Matrix P);

    /// <summary>QR decomposition result: $A = QR$.</summary>
    public record QRDecomposition(Matrix Q, Matrix R);

    /// <summary>Eigenvalue decomposition result: the eigenvectors are the columns of <see cref="Eigenvectors"/>.</summary>
    public partial record EigenDecomposition(Vector Eigenvalues, Matrix Eigenvectors)
    {
        /// <summary>True if the columns of <see cref="Eigenvectors"/> are a basis of eigenvectors. False if an eigenvalue is
        /// defective (the missing columns are then generalised eigenvectors) or its eigenspace could not be determined.</summary>
        public bool IsComplete { get; init; } = true;

        /// <summary>The distinct eigenvalues with their multiplicities, eigenvectors and Jordan chains.</summary>
        public ImmutableArray<Eigenspace> Eigenspaces { get; init; } = [];

        /// <summary>
        /// Expressions that must not vanish for the structure of <see cref="Eigenspaces"/> to hold: the pivots used for multiple
        /// eigenvalues and the differences of distinct eigenvalues (sufficient, not necessary; empty for rational matrices).
        /// </summary>
        public ImmutableArray<Expression> Conditions { get; init; } = [];
    }

    /// <summary>One distinct eigenvalue of an <see cref="EigenDecomposition"/>.</summary>
    /// <param name="Eigenvalue">The eigenvalue $\lambda$.</param>
    /// <param name="AlgebraicMultiplicity">Its multiplicity as a root of the characteristic polynomial.</param>
    /// <param name="GeometricMultiplicity">$\dim\ker(A - \lambda I)$.</param>
    /// <param name="Eigenvectors">A basis of the eigenspace (genuine eigenvectors only).</param>
    /// <param name="Chains">Jordan chains $p_1, \dots, p_k$ with $(A - \lambda I)p_1 = 0$ and $(A - \lambda I)p_j = p_{j-1}$, longest first.</param>
    public sealed partial record Eigenspace(Expression Eigenvalue, int AlgebraicMultiplicity, int GeometricMultiplicity,
        ImmutableArray<Vector> Eigenvectors, ImmutableArray<ImmutableArray<Vector>> Chains)
    {
        /// <summary>True if there are fewer independent eigenvectors than the algebraic multiplicity.</summary>
        public bool IsDefective => GeometricMultiplicity < AlgebraicMultiplicity;
    }

    /// <summary>Singular value decomposition result (declared for completeness; see <see cref="SingularValueDecomposition"/>).</summary>
    public record SVDecomposition(Matrix U, Matrix Sigma, Matrix V);

    private static Expression Fold(Expression e, EvaluationContext? context = null) => Exact.Fold(e, context);

    #region LU

    /// <summary>
    /// LU decomposition with row exchanges: $PA = LU$ with a permutation matrix $P$, a unit lower triangular $L$ and an
    /// upper triangular $U$. A zero pivot is exchanged with the first row below it that has a non-zero entry in the
    /// column (a symbolic pivot counts as zero only if it simplifies to $0$). A singular matrix is allowed: the column
    /// without pivot is skipped.
    /// </summary>
    public static LUDecomposition LU(Matrix a, EvaluationContext? context = null)
    {
        var (l, u, p) = ExpressionDecompositions.LU(a, context);
        return new LUDecomposition((Matrix)l, (Matrix)u, (Matrix)p);
    }

    #endregion

    #region QR and Cholesky

    /// <summary>
    /// QR decomposition by Gram-Schmidt orthogonalisation of the columns: $A = QR$ with orthonormal columns in $Q$ and
    /// upper triangular $R$. The orthogonal (not yet normalised) vectors $u_j = a_j - \sum_{k&lt;j}\mu_{kj}u_k$,
    /// $\mu_{kj} = \langle a_j,u_k\rangle/\langle u_k,u_k\rangle$ are computed exactly; only the final normalisation introduces
    /// the square roots $\sqrt{\langle u_j,u_j\rangle}$ (a constant when the radicand is a perfect square).
    /// </summary>
    /// <exception cref="InvalidOperationException">The columns are linearly dependent.</exception>
    public static QRDecomposition QR(Matrix a, EvaluationContext? context = null)
    {
        var (q, r) = ExpressionDecompositions.QR(a, context);
        return new QRDecomposition((Matrix)q, (Matrix)r);
    }

    /// <summary>
    /// Cholesky decomposition $A = LL^{\mathsf T}$ of a symmetric positive definite matrix with lower triangular $L$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The matrix is not positive definite.</exception>
    public static Matrix Cholesky(Matrix a, EvaluationContext? context = null)
        => (Matrix)ExpressionDecompositions.Cholesky(a, context);

    private static int Sign(this Rational r) => r.IsZero ? 0 : r.IsPositive ? 1 : -1;

    #endregion

    #region Rank

    /// <summary>
    /// Rank by Gaussian elimination: the number of pivots. Exact for rational entries; zero tests on symbolic
    /// entries simplify first (see <see cref="LinearSystems.Rank(Matrix, EvaluationContext?)"/>).
    /// </summary>
    public static int Rank(Matrix a, EvaluationContext? context = null) => LinearSystems.Rank(a, context);

    #endregion

    #region Eigenvalues

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Expression CharacteristicPolynomial(Matrix a, string variable = "lambda", EvaluationContext? context = null)
        => CharacteristicPolynomial((Matrix<Expression>)a, variable, context);

    /// <inheritdoc cref="CharacteristicPolynomial(Matrix{Expression}, VariableExpression, EvaluationContext?)"/>
    public static Expression CharacteristicPolynomial(Matrix a, VariableExpression variable, EvaluationContext? context = null)
        => CharacteristicPolynomial((Matrix<Expression>)a, variable, context);

    /// <summary>
    /// Characteristic polynomial $\det(\lambda I - A)$ (the division-free Berkowitz algorithm, exactly for
    /// rational matrices and symbolically via <see cref="Berkowitz"/> otherwise), as an expression in
    /// <paramref name="variable"/>.
    /// </summary>
    public static Expression CharacteristicPolynomial(Matrix<Expression> a, string variable = "lambda", EvaluationContext? context = null)
        => CharacteristicPolynomial(a, Expression.Variable(variable), context);

    /// <summary>
    /// Characteristic polynomial $\det(tI - A)$ as an expression in the variable <paramref name="variable"/> itself (a variable
    /// that occurs in the entries under the same name stays a different one).
    /// </summary>
    public static Expression CharacteristicPolynomial(Matrix<Expression> a, VariableExpression variable, EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(variable);
        if (!a.IsSquare)
        {
            throw new ArgumentException("Characteristic polynomial requires a square matrix");
        }

        if (!Exact.TryRationals(a, context, out var r))
        {
            return Berkowitz.CharacteristicPolynomial(a, variable);
        }

        var c = new Matrix<Rational>(r).CharacteristicPolynomial().Coefficients;
        var x = variable;
        Expression sum = Expression.Constant(Rational.Zero);
        for (int i = c.Length - 1; i >= 0; i--)
        {
            if (!c[i].IsZero)
            {
                sum = sum + Expression.Constant(c[i]) * Expression.Pow(x, Expression.Constant(new Rational(i)));
            }
        }

        return sum.Simplify();
    }

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static EigenDecomposition Eigenvalues(Matrix a, int maxIterations = 100, EvaluationContext? context = null)
        => Eigenvalues((Matrix<Expression>)a, maxIterations, context);

    /// <summary>
    /// Eigenvalues and eigenvectors, real and complex. For a matrix with rational entries the characteristic polynomial is
    /// computed exactly and factored over $\mathbb{Q}$ (<see cref="Spectral.Eigen(Matrix, EvaluationContext?)"/>): eigenvalues in a
    /// field $\mathbb{Q}(\sqrt d, i)$ (roots of linear, quadratic and suitable quartic factors) are exact expressions with exact
    /// eigenvectors (null space of $A - \lambda I$ in that field); roots of other irreducible factors are approximations
    /// accurate to <c>context.Digits</c> decimals whose eigenvectors come from the exact null space over $\mathbb{Q}(\theta)$ (see
    /// <see cref="Spectral.Eigen(Matrix, EvaluationContext?)"/>). Complex values use the variable
    /// <c>i</c>. Eigenvalues are sorted by real part, then imaginary part, and appear with their algebraic multiplicity; for a
    /// defective eigenvalue the missing columns are generalised eigenvectors from the Jordan chains of
    /// <see cref="Spectral.Jordan(Matrix, EvaluationContext?)"/> (the first vector of each chain is an eigenvector), so the column matrix is invertible. A symbolic
    /// $2\times 2$ matrix is solved in closed form, a symbolic $3\times 3$ one by <see cref="SymbolicCubicEigenvalues(Matrix, EvaluationContext?)"/>
    /// and larger ones by <see cref="SymbolicEigenvalues(Matrix, EvaluationContext?)"/> with a null-space basis of $A - \lambda I$ per eigenvalue
    /// (modulo the factor $g$ of the characteristic polynomial where the radicals cannot be tested for zero). Multiple eigenvalues of
    /// symbolic matrices get Jordan chains (<see cref="Eigenspace.Chains"/>); a defective one makes <see cref="EigenDecomposition.IsComplete"/>
    /// false. The result holds for generic parameter values, see <see cref="EigenDecomposition.Conditions"/>.
    /// </summary>
    /// <param name="a">Square matrix.</param>
    /// <param name="maxIterations">Retained for compatibility; the algorithm is not iterative in the matrix.</param>
    /// <param name="context">Accuracy (<c>Digits</c>) and variable values.</param>
    public static EigenDecomposition Eigenvalues(Matrix<Expression> a, int maxIterations = 100, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new ArgumentException("Eigenvalues require square matrix");
        }

        if (Exact.TryRationals(a, context, out var r))
        {
            return EigenRational(a, r, context ?? EvaluationContext.Empty);
        }

        if (a.Rows == 2)
        {
            var two = Eigen2Symbolic(a, context);
            return Complete(a, two.Eigenvalues.Elements, two.Eigenvectors, []);
        }

        if (a.Rows == 3)
        {
            var cubic = SymbolicCubicEigenvalues(a, context);
            var values = !cubic.Factored.IsEmpty ? cubic.Factored : cubic.IsSymmetric ? cubic.Trigonometric : cubic.Cardano;
            return Complete(a, values, Eigenvectors3(a, values), []);
        }
        if (Structured(a, context, true) is { Vectors: { } known } structured)
        {
            return StructuredDecomposition(structured, known, context);
        }

        var groups = new List<IrreducibleGroup>();
        var spectrum = SymbolicEigenvaluesCore(a, context, groups);
        if (!spectrum.IsComplete)
        {
            throw new NotSupportedException("Eigenvectors of symbolic matrices are only supported up to 3x3; for the eigenvalues of larger ones see SymbolicEigenvalues.");
        }

        return EigenSymbolicLarge(a, spectrum.Eigenvalues, groups);
    }

    /// <summary>A factor of the characteristic polynomial (ascending monic coefficients in lambda, expressions in the parameters) and its closed-form roots.</summary>
    private sealed record IrreducibleGroup(IReadOnlyList<Expression> Roots, IReadOnlyList<Expression> Coefficients)
    {
        /// <summary>Roots too large to be expanded or simplified: they are never put through <see cref="Norm"/>.</summary>
        public bool IsLarge { get; init; }
    }

    private static Expression[] PolyMul(Expression[] x, Expression[] y)
    {
        var r = new Expression[x.Length + y.Length - 1];
        Array.Fill(r, Expression.Constant(Rational.Zero));
        for (int i = 0; i < x.Length; i++)
        {
            for (int j = 0; j < y.Length; j++)
            {
                r[i + j] = r[i + j] + x[i] * y[j];
            }
        }

        return [.. r.Select(Norm)];
    }

    /// <summary>Remainder of the polynomial <paramref name="c"/> (ascending) modulo the monic polynomial <paramref name="g"/>.</summary>
    private static Expression[] PolyRem(Expression[] c, IReadOnlyList<Expression> g)
    {
        int m = g.Count - 1;
        var w = (Expression[])c.Clone();
        for (int len = w.Length; len > m; len--)
        {
            var lead = w[len - 1];
            if (IsZeroDeep(lead))
            {
                continue;
            }

            for (int k = 0; k < m; k++)
            {
                w[len - 1 - m + k] = Norm(w[len - 1 - m + k] - lead * g[k]);
            }
        }
        // always exactly deg g coefficients, also for a polynomial of smaller degree
        return [.. Enumerable.Range(0, m).Select(i => i < w.Length ? Norm(w[i]) : Expression.Constant(Rational.Zero))];
    }

    /// <summary>
    /// An eigenvector of a simple eigenvalue $\lambda$ that is a root of the factor $g$ of the characteristic polynomial, without any zero test of
    /// radicals: row $j$ of the cofactor matrix of $A - LI$ ($L$ a symbol) is an eigenvector for every root $L$; its entries are polynomials in $L$
    /// over the parameters, reduced modulo $g$, and a row is usable if some reduced entry is not identically zero (exact polynomial arithmetic).
    /// Only then is $\lambda$ substituted. Returns null if every row reduces to zero (the eigenvalue is not simple).
    /// </summary>
    private static Expression[]? CofactorEigenvector(Matrix<Expression> a, Expression lambda, IrreducibleGroup group)
    {
        int n = a.Rows;
        Expression[] Entry(int r, int c) => r == c ? [a[r, c], Expression.Constant(-Rational.One)] : [a[r, c]];
        Expression[] Det(int[] rows, int[] cols)
        {
            if (rows.Length == 1)
            {
                return Entry(rows[0], cols[0]);
            }

            var total = new Expression[] { Expression.Constant(Rational.Zero) };
            for (int k = 0; k < cols.Length; k++)
            {
                var term = PolyMul(Entry(rows[0], cols[k]), Det(rows[1..], [.. cols.Where((_, i) => i != k)]));
                if (k % 2 == 1)
                {
                    term = [.. term.Select(t => -t)];
                }

                var sum = new Expression[Math.Max(total.Length, term.Length)];
                for (int i = 0; i < sum.Length; i++)
                {
                    sum[i] = Norm((i < total.Length ? total[i] : Expression.Constant(Rational.Zero)) + (i < term.Length ? term[i] : Expression.Constant(Rational.Zero)));
                }

                total = sum;
            }
            return total;
        }
        var all = Enumerable.Range(0, n).ToArray();
        for (int j = 0; j < n; j++)
        {
            var reduced = new Expression[n][];
            for (int i = 0; i < n; i++)
            {
                var cof = Det([.. all.Where(r => r != j)], [.. all.Where(c => c != i)]);
                if ((i + j) % 2 == 1)
                {
                    cof = [.. cof.Select(t => -t)];
                }

                reduced[i] = PolyRem(cof, group.Coefficients);
            }
            if (reduced.All(r => r.All(IsZeroDeep)))
            {
                continue;
            }

            if (!CoprimeAtSamples(group.Coefficients, reduced))
            {
                continue;
            }

            Steps.Add($"Eigenvector from the cofactors of row {j + 1} of A - L I modulo the factor of L containing {lambda.ToLatex()}", rule: "eigenvectors");
            return [.. reduced.Select(r => AtRoot(r, lambda, group.IsLarge))];
        }
        return null;
    }

    /// <summary>The polynomial in $L$ (ascending coefficients) at $L = \lambda$.</summary>
    private static Expression AtRoot(Expression[] polynomial, Expression lambda, bool large)
    {
        Expression value = Expression.Constant(Rational.Zero);
        for (int k = polynomial.Length - 1; k >= 0; k--)
        {
            value = value * lambda + polynomial[k];
        }

        return large ? value : Norm(value);
    }

    /// <summary>
    /// True if the factor and the reduced cofactor entries have no common root, tested exactly over $\mathbb{Q}$ at sample values of the
    /// parameters (the gcd of the factor and all entries must be 1 at every sample): then the vector is nonzero at every root of the factor.
    /// A sample at which the gcd is accidentally nontrivial only rejects the row (conservative); a failed evaluation counts as rejection.
    /// </summary>
    private static bool CoprimeAtSamples(IReadOnlyList<Expression> factor, Expression[][] entries)
    {
        var names = factor.Concat(entries.SelectMany(e => e)).SelectMany(e => e.GetVariables()).Distinct().ToArray();
        foreach (int shiftBy in new[] { 2, 5, 7 })
        {
            var env = new Dictionary<string, Rational>();
            for (int j = 0; j < names.Length; j++)
            {
                env[names[j]] = new Rational(shiftBy + 3 * j + (j % 2));
            }

            try
            {
                var g = factor.Select(e => e.Evaluate(env)).ToList();
                foreach (var row in entries)
                {
                    g = RationalPolyGcd(g, row.Select(e => e.Evaluate(env)).ToList());
                    if (g.Count == 1)
                    {
                        break;
                    }
                }
                if (g.Count > 1)
                {
                    return false;
                }
            }
            catch (Exception) { return false; }
        }
        return true;
    }

    /// <summary>Euclidean gcd of rational polynomials (ascending coefficients); a constant result (count 1) means coprime.</summary>
    private static List<Rational> RationalPolyGcd(List<Rational> x, List<Rational> y)
    {
        static List<Rational> Trim(List<Rational> p) { while (p.Count > 0 && p[^1].IsZero) { p.RemoveAt(p.Count - 1); } return p; }
        var (a, b) = (Trim([.. x]), Trim([.. y]));
        while (b.Count > 0)
        {
            var r = new List<Rational>(a);
            while (r.Count >= b.Count && r.Count > 0)
            {
                var q = r[^1] / b[^1];
                int shift = r.Count - b.Count;
                for (int i = 0; i < b.Count; i++)
                {
                    r[shift + i] -= q * b[i];
                }

                r.RemoveAt(r.Count - 1);
                Trim(r);
            }
            (a, b) = (b, r);
        }
        return a.Count == 0 ? [Rational.One, Rational.One] : a;   // gcd(0,0): everything is a common root
    }

    /// <summary>Eigenvectors of a larger symbolic matrix with known eigenvalues: a basis of the null space of $A - \lambda I$ per simple eigenvalue, Jordan chains for multiple ones.</summary>
    private static EigenDecomposition EigenSymbolicLarge(Matrix<Expression> a, ImmutableArray<Expression> values, List<IrreducibleGroup> groups)
    {
        int n = a.Rows;
        bool IsLarge(Expression root) => groups.Any(g => g.IsLarge && g.Roots.Any(x => ReferenceEquals(x, root)));
        var (distinct, indices) = Distinct(values, IsLarge);
        var spaces = new List<SpaceData>();
        var conditions = new List<Expression>();
        for (int d = 0; d < distinct.Count; d++)
        {
            var lambda = distinct[d];
            var group = groups.FirstOrDefault(g => g.Roots.Any(r => ReferenceEquals(r, lambda)));
            int multiplicity = indices[d].Count;
            if (multiplicity > 1)
            {
                spaces.Add(Chains(a, lambda, multiplicity, group, conditions)
                    ?? throw new NotSupportedException("No Jordan basis found for a multiple eigenvalue of a symbolic matrix: the exact zero test cannot decide the pivots."));
                continue;
            }

            var space = new List<Expression[]>();
            if (!IsLarge(lambda))
            {
                var shifted = new Expression[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        shifted[i, j] = Norm(i == j ? a[i, j] - lambda : a[i, j]);
                    }
                }

                Steps.Add($"Null space of A - ({lambda.ToLatex()}) I", rule: "eigenvectors");
                space = NullSpaceDivisionFree(shifted);
            }

            if (space.Count < 1)
            {
                // the exact zero test could not prove the pivots of A - lambda I zero (radicals): work modulo the factor that lambda is a root of
                var vector = group is null ? null : CofactorEigenvector(a, lambda, group);
                var found = vector is not null ? vector : group is null ? null : Chains(a, lambda, 1, group, conditions)?.Chains[0][0];
                space = [found ?? throw new NotSupportedException("No eigenvector found for a symbolic matrix larger than 3x3: the eigenvalue is not a root of a factor of the characteristic polynomial that is known.")];
            }

            spaces.Add(new SpaceData([[space[0]]], 1));
        }

        return Assemble(values, distinct, indices, spaces, conditions, IsLarge);
    }

    /// <summary>
    /// Closed forms of the eigenvalues of a symbolic $3\times 3$ matrix from its characteristic polynomial
    /// $\lambda^3 - t\lambda^2 + s\lambda - d$ (see <see cref="SymbolicCubicEigenvalues(Matrix, EvaluationContext?)"/>).
    /// </summary>
    /// <param name="Trace">$t = \operatorname{tr} A$.</param>
    /// <param name="MinorSum">$s$, the sum of the principal $2\times 2$ minors.</param>
    /// <param name="Determinant">$d = \det A$.</param>
    /// <param name="P">$p = s - t^2/3$ of the depressed cubic $\mu^3 + p\mu + q$, $\lambda = \mu + t/3$.</param>
    /// <param name="Q">$q = -2t^3/27 + ts/3 - d$.</param>
    /// <param name="Discriminant">$\Delta = q^2/4 + p^3/27$: $\Delta \gt 0$ one real eigenvalue and a complex pair, $\Delta \lt 0$ three
    /// distinct real ones, $\Delta = 0$ a repeated eigenvalue.</param>
    /// <param name="Cardano">Cardano's formula with real cube roots, valid where $\Delta \ge 0$ (complex values use the variable <c>i</c>).</param>
    /// <param name="Trigonometric">The trigonometric form, valid where $\Delta \le 0$ and $p \lt 0$ (always the case for a real symmetric
    /// matrix that is not a multiple of $I$); equal to <paramref name="Cardano"/> when $p = 0$ identically.</param>
    /// <param name="IsSymmetric">True if the entries satisfy $a_{ij} = a_{ji}$ structurally (real symmetric for real parameters).</param>
    public sealed partial record CubicEigenvalues(Expression Trace, Expression MinorSum, Expression Determinant, Expression P, Expression Q,
        Expression Discriminant, ImmutableArray<Expression> Cardano, ImmutableArray<Expression> Trigonometric, bool IsSymmetric)
    {
        /// <summary>The eigenvalues from a factorisation, valid for all values of the variables, if the characteristic polynomial has a
        /// root that is rational in the parameters ($\lambda_0$ first, then the roots of the quadratic factor); otherwise empty.</summary>
        public ImmutableArray<Expression> Factored { get; init; } = [];
    }

    /// <summary>Closed forms of the roots of $\lambda^3 - t\lambda^2 + s\lambda - d$ (see <see cref="SymbolicCubicEigenvalues(Matrix, EvaluationContext?)"/>).</summary>
    private static (Expression P, Expression Q, Expression Delta, ImmutableArray<Expression> Cardano, ImmutableArray<Expression> Trig) CubicClosedForms(Expression t, Expression m, Expression d)
    {
        Expression C(Rational r) => Expression.Constant(r);
        Expression S(Expression e) => e.Simplify();
        var p = S(m - t * t / C(3));
        var q = S(C(new Rational(-2, 27)) * t * t * t + t * m / C(3) - d);
        var delta = S(q * q / C(4) + p * p * p / C(27));
        Steps.AddFormula("Depressed cubic", $@"\mu^3 + p\mu + q,\; p = {LatexFormatter.Format(p)},\; q = {LatexFormatter.Format(q)}", "Cardano's formula");
        var shift = S(t / C(3));
        var root = Expression.Sqrt(delta);
        var u = Expression.Function("cbrt", S(-q / C(2) + root));
        var v = Expression.Function("cbrt", S(-q / C(2) - root));
        var i = Expression.Variable("i");
        var sigma = S(shift - (u + v) / C(2));
        var omega = S(Expression.Sqrt(C(3)) / C(2) * (u - v));
        ImmutableArray<Expression> cardano = [S(shift + u + v), S(sigma + omega * i), S(sigma - omega * i)];
        ImmutableArray<Expression> trig = cardano;   // p = 0 identically: mu^3 = -q, Cardano's form is the only one
        if (!p.IsZero)
        {
            var radius = C(2) * Expression.Sqrt(S(-p / C(3)));
            var phi = Expression.Function("arccos", S(C(3) * q / (C(2) * p) * Expression.Sqrt(S(C(-3) / p)))) / C(3);
            trig = [.. Enumerable.Range(0, 3).Select(k =>
                S(shift + radius * Expression.Cos(k == 0 ? phi : phi - C(new Rational(2 * k, 3)) * Expression.Pi)))];
        }
        return (p, q, delta, cardano, trig);
    }

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static CubicEigenvalues SymbolicCubicEigenvalues(Matrix a, EvaluationContext? context = null)
        => SymbolicCubicEigenvalues((Matrix<Expression>)a, context);

    /// <summary>
    /// The eigenvalues of a symbolic $3\times 3$ matrix in closed form. With $\lambda = \mu + t/3$ the characteristic polynomial
    /// becomes $\mu^3 + p\mu + q$. Where $\Delta = q^2/4 + p^3/27 \ge 0$, Cardano's formula with the real cube roots
    /// $u = \sqrt[3]{-q/2 + \sqrt\Delta}$, $v = \sqrt[3]{-q/2 - \sqrt\Delta}$ (so $uv = -p/3$) gives
    /// $\lambda_0 = t/3 + u + v$, $\lambda_{1,2} = t/3 - \tfrac{u+v}{2} \pm i\,\tfrac{\sqrt3}{2}(u - v)$. Where $\Delta \le 0$ and $p \lt 0$
    /// (three real eigenvalues, where Cardano's formula would need cube roots of non-real numbers) the trigonometric form
    /// $\lambda_k = t/3 + 2\sqrt{-p/3}\cos\bigl(\tfrac13\arccos\bigl(\tfrac{3q}{2p}\sqrt{-3/p}\bigr) - \tfrac{2\pi k}{3}\bigr)$ holds.
    /// Which form applies depends on the sign of $\Delta$ for the values of the variables, so both are returned with $\Delta$.
    /// </summary>
    public static CubicEigenvalues SymbolicCubicEigenvalues(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (a.Rows != 3 || a.Columns != 3)
        {
            throw new ArgumentException("A 3x3 matrix is required.", nameof(a));
        }

        Expression C(Rational r) => Expression.Constant(r);
        Expression S(Expression e) => e.Simplify();
        var t = S(a[0, 0] + a[1, 1] + a[2, 2]);
        var m = S(a[0, 0] * a[1, 1] - a[0, 1] * a[1, 0] + a[0, 0] * a[2, 2] - a[0, 2] * a[2, 0] + a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]);
        var d = S(a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0])
                  + a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]));
        Steps.AddFormula("Characteristic polynomial of a 3x3 matrix",
            $@"\lambda^3 - ({LatexFormatter.Format(t)})\lambda^2 + ({LatexFormatter.Format(m)})\lambda - ({LatexFormatter.Format(d)}) = 0", "characteristic polynomial");
        var (p, q, delta, cardano, trig) = CubicClosedForms(t, m, d);
        var shift = S(t / C(3));
        // a root of the characteristic polynomial that is rational in the parameters splits off a linear factor; the rest is a quadratic
        var factored = ImmutableArray<Expression>.Empty;
        var candidates = new List<Expression> { shift, a[0, 0], a[1, 1], a[2, 2] };
        if (p is ConstantExpression { Value: var pc } && q is ConstantExpression { Value: var qc })
        {
            candidates.AddRange(Polynomial.Of(qc, pc, Rational.Zero, Rational.One).RationalRoots().Select(r => S(shift + C(r))));
        }

        // if a candidate c is a double root, the third one is t - 2c; splitting off that one leaves a quadratic with discriminant 0,
        // so that the double root is not written as (x +- sqrt((y - z)^2)) / 2
        candidates.AddRange(candidates.Select(c => S((t - C(2) * c).Expand())).ToList());

        foreach (var lambda0 in candidates)
        {
            if (!Exact.IsEqual(S(lambda0 * lambda0 * lambda0 - t * lambda0 * lambda0 + m * lambda0 - d), C(Rational.Zero), context))
            {
                continue;
            }
            // lambda^3 - t lambda^2 + s lambda - d = (lambda - lambda0)(lambda^2 + b lambda + c) with b = lambda0 - t, c = s + lambda0 b
            var b = S(lambda0 - t);
            var c = S(m + lambda0 * b);
            var disc = S((b * b - C(4) * c).Expand());
            var sq = disc is ConstantExpression { Value.IsNegative: true } neg ? Expression.Sqrt(C(-neg.Value)) * Expression.Variable("i") : Expression.Sqrt(disc);
            var (mid, half) = (S(-b / C(2)), S(sq / C(2)));
            factored = [S(lambda0), S(mid - half), S(mid + half)];
            bool doubleRoot = disc is ConstantExpression { Value.IsZero: true };
            if (!doubleRoot && candidates.Any(x => IsSimpleRootBesideADoubleOne(x)))
            {
                continue;
            }

            Steps.AddFormula("Root rational in the parameters", $@"\lambda = {LatexFormatter.Format(factored[0])}:\; \lambda^2 + ({LatexFormatter.Format(b)})\lambda + ({LatexFormatter.Format(c)})", "factoring");
            break;
        }
        // x is a root of the characteristic polynomial and the other two coincide: (x - t)^2 = 4 (s + x (x - t))
        bool IsSimpleRootBesideADoubleOne(Expression x) =>
            Exact.IsEqual(S(x * x * x - t * x * x + m * x - d), C(Rational.Zero), context)
            && S(((x - t) * (x - t) - C(4) * (m + x * (x - t))).Expand()) is ConstantExpression { Value.IsZero: true };

        bool symmetric = Exact.IsEqual(a[0, 1], a[1, 0], context) && Exact.IsEqual(a[0, 2], a[2, 0], context) && Exact.IsEqual(a[1, 2], a[2, 1], context);
        return new CubicEigenvalues(t, m, d, p, q, delta, cardano, trig, symmetric) { Factored = factored };
    }

    /// <summary>The eigenvalues of a symbolic matrix found by <see cref="SymbolicEigenvalues(Matrix, EvaluationContext?)"/>.</summary>
    /// <param name="Eigenvalues">The eigenvalues found, each repeated according to its multiplicity.</param>
    /// <param name="Remainder">The part of the characteristic polynomial in <c>lambda</c> that is still unsolved (1 if nothing is left).</param>
    /// <param name="IsComplete">True if all $n$ eigenvalues are in <paramref name="Eigenvalues"/>.</param>
    public sealed partial record SymbolicSpectrum(ImmutableArray<Expression> Eigenvalues, Expression Remainder, bool IsComplete);

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static SymbolicSpectrum SymbolicEigenvalues(Matrix a, EvaluationContext? context = null)
        => SymbolicEigenvaluesCore((Matrix<Expression>)a, context, null);

    /// <summary>
    /// Eigenvalues of a square symbolic matrix of any size, as far as they have a closed form valid for all values of the variables.
    /// The zero pattern is split into strongly connected blocks (a block-triangular matrix has the eigenvalues of its diagonal blocks).
    /// A block of size $\le 3$ is solved as in <see cref="Eigenvalues(Matrix, int, EvaluationContext?)"/>; for a larger block the characteristic polynomial (Berkowitz)
    /// is factored: a root that is rational in the parameters (a diagonal entry or the trace divided by $n$) splits off a linear factor,
    /// a polynomial whose coefficients become rational numbers after the shift $\lambda = s + \mu$ ($s$ a diagonal entry or the mean
    /// of the roots) is solved exactly over $\mathbb{Q}$ (the eigenvalues of its companion matrix), and a
    /// quadratic factor by the quadratic formula, cubic and quartic factors in radicals (or in trigonometric form). A block of size 3 or 4 with
    /// rational entries whose eigenvalues are not all in a field $\mathbb{Q}(\sqrt d, i)$ gets these closed forms too.
    /// What cannot be split is returned as <see cref="SymbolicSpectrum.Remainder"/>.
    /// </summary>
    public static SymbolicSpectrum SymbolicEigenvalues(Matrix<Expression> a, EvaluationContext? context = null) => SymbolicEigenvaluesCore(a, context, null);

    private static SymbolicSpectrum SymbolicEigenvaluesCore(Matrix<Expression> a, EvaluationContext? context, List<IrreducibleGroup>? groups)
    {
        if (!a.IsSquare)
        {
            throw new ArgumentException("Eigenvalues require a square matrix.", nameof(a));
        }

        int n = a.Rows;
        var reach = new bool[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                reach[i, j] = i == j || !Exact.IsZero(a[i, j], context);
            }
        }

        for (int k = 0; k < n; k++)
        {
            for (int i = 0; i < n; i++)
            {
                if (reach[i, k])
                {
                    for (int j = 0; j < n; j++)
                    {
                        if (reach[k, j])
                        {
                            reach[i, j] = true;
                        }
                    }
                }
            }
        }

        var seen = new bool[n];
        var found = new List<Expression>();
        var rest = new List<Expression>();
        for (int i = 0; i < n; i++)
        {
            if (seen[i])
            {
                continue;
            }

            var block = Enumerable.Range(0, n).Where(j => reach[i, j] && reach[j, i]).ToArray();
            foreach (var j in block)
            {
                seen[j] = true;
            }

            var sub = new Expression[block.Length, block.Length];
            for (int r = 0; r < block.Length; r++)
            {
                for (int c = 0; c < block.Length; c++)
                {
                    sub[r, c] = a[block[r], block[c]];
                }
            }

            var m = new Matrix(sub);
            if (block.Length > 1 && block.Length < n)
            {
                Steps.Add($"Block of size {block.Length} (rows and columns {string.Join(", ", block.Select(b => b + 1))}) of a block-triangular matrix", rule: "block triangular");
            }

            if (block.Length == 1) { found.Add(m[0, 0].Simplify()); continue; }
            if (groups is not null && block.Length == 3 && !Exact.TryRationals(m, context, out _))
            {
                var cub = SymbolicCubicEigenvalues(m, context);
                var vals = !cub.Factored.IsEmpty ? cub.Factored : cub.IsSymmetric ? cub.Trigonometric : cub.Cardano;
                if (cub.Factored.IsEmpty)
                {
                    groups.Add(new IrreducibleGroup(vals, [-cub.Determinant, cub.MinorSum, -cub.Trace, Expression.Constant(Rational.One)]));
                }

                found.AddRange(vals);
                continue;
            }
            // a rational block of size 3 or 4 whose eigenvalues are not all in a field Q(sqrt d, i): closed forms in radicals instead of approximations
            if (block.Length is 3 or 4 && Exact.TryRationals(m, context, out var rationals)
                && !Spectral.Eigen(rationals, context ?? EvaluationContext.Empty).Eigenvalues.All(e => e.IsExact))
            {
                var own = new List<IrreducibleGroup>();
                var (closed, unsolved) = SplitPolynomial(m, context, IsStructurallySymmetric(m, context), own);
                if (unsolved is null)
                {
                    found.AddRange(closed);
                    groups?.AddRange(own);
                    continue;
                }
            }
            if (block.Length >= 4 && !Exact.TryRationals(m, context, out _) && Structured(m, context, false) is { } structured)
            {
                found.AddRange(structured.Values);
                continue;
            }
            if (block.Length <= 3 || Exact.TryRationals(m, context, out _))
            {
                var values = Eigenvalues(m, context: context).Eigenvalues.Elements;
                found.AddRange(values);
                if (block.Length == 2 && !Exact.TryRationals(m, context, out _))
                {
                    // the factor lambda^2 - (tr) lambda + det of the block, for eigenvectors modulo it
                    groups?.Add(new IrreducibleGroup([.. values],
                        [Norm(m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0]), Norm(-(m[0, 0] + m[1, 1])), Expression.Constant(Rational.One)]));
                }

                continue;
            }
            var (roots, remainder) = SplitPolynomial(m, context, IsStructurallySymmetric(m, context), groups);
            found.AddRange(roots);
            if (remainder is not null)
            {
                rest.Add(remainder);
            }
        }
        Expression rem = Expression.Constant(Rational.One);
        foreach (var r in rest)
        {
            rem = rem * r;
        }

        return new SymbolicSpectrum([.. found], rest.Count == 0 ? rem : rem.Expand().Simplify(), rest.Count == 0);
    }

    private static bool IsStructurallySymmetric(Matrix<Expression> m, EvaluationContext? context)
    {
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = i + 1; j < m.Columns; j++)
            {
                if (!Exact.IsEqual(m[i, j], m[j, i], context))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Roots of the characteristic polynomial of an irreducible symbolic block, and the unsolved remainder (if any).</summary>
    private static (List<Expression> Roots, Expression? Remainder) SplitPolynomial(Matrix<Expression> m, EvaluationContext? context, bool symmetric, List<IrreducibleGroup>? groups = null)
    {
        static Expression N(Expression e) => e.Expand().Simplify();
        Expression C(Rational r) => Expression.Constant(r);
        var zero = C(Rational.Zero);
        int n = m.Rows;
        var coef = Berkowitz.CharacteristicCoefficients(m).ToList();   // ascending, monic
        var roots = new List<Expression>();
        var diagonal = new List<Expression>();
        for (int i = 0; i < n; i++)
        {
            diagonal.Add(m[i, i]);
        }

        var lambdaVar = Expression.Variable("lambda");

        // p(s + mu) by repeated synthetic division by (lambda - s)
        List<Expression> Shift(List<Expression> c, Expression s)
        {
            var work = new List<Expression>(c);
            var result = new List<Expression>();
            while (work.Count > 0)
            {
                var carry = zero;
                var next = new Expression[work.Count - 1];
                for (int i = work.Count - 1; i >= 0; i--)
                {
                    var value = N(work[i] + carry * s);
                    if (i == 0)
                    {
                        result.Add(value);
                    }
                    else
                    {
                        next[i - 1] = value;
                    }

                    carry = value;
                }
                work = [.. next];
            }
            return result;
        }
        Expression Horner(List<Expression> c, Expression x)
        {
            var v = zero;
            for (int i = c.Count - 1; i >= 0; i--)
            {
                v = N(v * x + c[i]);
            }

            return v;
        }
        Expression Poly(List<Expression> c)
        {
            Expression sum = zero;
            for (int i = c.Count - 1; i >= 0; i--)
            {
                sum += c[i] * (i == 0 ? C(Rational.One) : i == 1 ? lambdaVar : Expression.Pow(lambdaVar, C(new Rational(i))));
            }

            return sum.Simplify();
        }

        Expression Sq(Expression e) =>
            e is ConstantExpression { Value.IsNegative: true } neg ? Expression.Sqrt(C(-neg.Value)) * Expression.Variable("i") : Expression.Sqrt(e);
        static void Factors(Expression e, List<Expression> into)
        {
            if (e is MultiplyExpression mul) { Factors(mul.Left, into); Factors(mul.Right, into); }
            else
            {
                into.Add(e);
            }
        }

        // A monic quartic with parameter coefficients, solved only where the formulas stay small: with lambda = mean + mu it is
        // mu^4 + p mu^2 + q mu + r. q = 0: biquadratic. Palindromic: w = lambda + 1/lambda is a quadratic root. Otherwise a factorisation
        // (mu^2 + alpha mu + beta)(mu^2 - alpha mu + gamma) where A = alpha^2 is a root of the resolvent cubic A^3 + 2p A^2 + (p^2 - 4r) A - q^2
        // that is a square of an expression built from the factors of q (alpha * (gamma - beta) = q); no general Ferrari formula.
        bool TryQuartic(List<Expression> c, Expression mean, List<Expression> into)
        {
            int start = into.Count;
            var sh = Shift(c, mean);
            Expression p = sh[2], q = sh[1], r = sh[0];
            var two = C(new Rational(2));
            var four = C(new Rational(4));
            if (Exact.IsZero(q, context))
            {
                var disc = Sq(N(p * p - four * r));
                foreach (var z in new[] { N((-p - disc) / two), N((-p + disc) / two) })
                {
                    var s = Sq(z);
                    into.Add(N(mean - s));
                    into.Add(N(mean + s));
                }
                groups?.Add(new IrreducibleGroup(into.Skip(start).ToList(), [.. c]));
                Steps.AddFormula("Biquadratic factor", $@"\mu^4 + ({LatexFormatter.Format(p)})\mu^2 + ({LatexFormatter.Format(r)}),\; \lambda = {LatexFormatter.Format(mean)} + \mu", "biquadratic");
                return true;
            }
            if (Exact.IsEqual(c[0], C(Rational.One), context) && Exact.IsEqual(c[1], c[3], context))
            {
                var wd = Sq(N(c[3] * c[3] - four * (c[2] - two)));
                foreach (var w in new[] { N((-c[3] - wd) / two), N((-c[3] + wd) / two) })
                {
                    var sw = Sq(N(w * w - four));
                    into.Add(N((w - sw) / two));
                    into.Add(N((w + sw) / two));
                }
                groups?.Add(new IrreducibleGroup(into.Skip(start).ToList(), [.. c]));
                Steps.AddFormula("Palindromic quartic", $@"w = \lambda + 1/\lambda:\; w^2 + ({LatexFormatter.Format(c[3])})w + ({LatexFormatter.Format(N(c[2] - two))})", "palindromic");
                return true;
            }
            var parts = new List<Expression>();
            Factors(q, parts);
            var candidates = new List<Expression>();
            foreach (var f in parts.Prepend(q))
            {
                foreach (var scale in new[] { new Rational(1), new Rational(2), new Rational(1, 2), new Rational(4), new Rational(1, 4) })
                {
                    candidates.Add(f * C(scale));
                }
            }
            // cheap exact pre-test of the resolvent cubic at sample points, so that the expensive symbolic zero test runs only for real candidates
            var names = p.GetVariables().Union(q.GetVariables()).Union(r.GetVariables()).Union(candidates.SelectMany(x => x.GetVariables())).Where(v => v != "i").ToArray();
            bool Plausible(Expression alpha)
            {
                foreach (int shiftBy in new[] { 2, 5 })
                {
                    var env = new Dictionary<string, Rational>();
                    for (int j = 0; j < names.Length; j++)
                    {
                        env[names[j]] = new Rational(shiftBy + 3 * j + (j % 2));
                    }

                    try
                    {
                        var (av, pv, qv, rv) = (alpha.Evaluate(env), p.Evaluate(env), q.Evaluate(env), r.Evaluate(env));
                        var bigv = av * av;
                        if (av.IsZero || bigv * bigv * bigv + new Rational(2) * pv * bigv * bigv + (pv * pv - new Rational(4) * rv) * bigv - qv * qv != Rational.Zero)
                        {
                            return false;
                        }
                    }
                    catch (Exception) { return false; }
                }
                return true;
            }
            foreach (var raw in candidates)
            {
                if (!Plausible(raw))
                {
                    continue;
                }

                var alpha = N(raw);
                if (alpha.IsZero)
                {
                    continue;
                }

                var big = N(alpha * alpha);
                if (!Exact.IsZero(N(big * big * big + two * p * big * big + (p * p - four * r) * big - q * q), context))
                {
                    continue;
                }

                var beta = N((p + big - q / alpha) / two);
                var gamma = N((p + big + q / alpha) / two);
                var d1 = Sq(N(big - four * beta));
                var d2 = Sq(N(big - four * gamma));
                into.Add(N(mean + (-alpha - d1) / two));
                into.Add(N(mean + (-alpha + d1) / two));
                into.Add(N(mean + (alpha - d2) / two));
                into.Add(N(mean + (alpha + d2) / two));
                if (groups is not null)
                {
                    var one = C(Rational.One);
                    var m2 = N(mean * mean);
                    var am = N(alpha * mean);
                    groups.Add(new IrreducibleGroup(into.Skip(start).Take(2).ToList(), [N(m2 - am + beta), N(alpha - two * mean), one]));
                    groups.Add(new IrreducibleGroup(into.Skip(start + 2).Take(2).ToList(), [N(m2 + am + gamma), N(-alpha - two * mean), one]));
                }
                Steps.AddFormula("Quartic as two quadratics", $@"(\mu^2 + ({LatexFormatter.Format(alpha)})\mu + {LatexFormatter.Format(beta)})(\mu^2 - ({LatexFormatter.Format(alpha)})\mu + {LatexFormatter.Format(gamma)}),\; \lambda = {LatexFormatter.Format(mean)} + \mu", "resolvent cubic");
                return true;
            }
            return TryShiftedPalindromic(c, mean, into) || TryFerrari(c, mean, p, q, r, into);
        }

        // lambda = s + mu with mu^4 + d3 mu^3 + d2 mu^2 + d3 k mu + k^2: w = mu + k/mu is a root of w^2 + d3 w + (d2 - 2k).
        // The shifts that are tried are 0, the mean, small integers, and plus or minus each parameter.
        bool TryShiftedPalindromic(List<Expression> c, Expression mean, List<Expression> into)
        {
            var shifts = new List<Expression> { zero, mean };
            foreach (var name in c.SelectMany(x => x.GetVariables()).Distinct().Where(v => v != "i").Order(StringComparer.Ordinal))
            {
                var v = Expression.Variable(name);
                shifts.Add(v);
                shifts.Add(N(-v));
            }

            foreach (int n in (int[])[1, -1, 2, -2])
            {
                shifts.Add(C(new Rational(n)));
            }

            static bool Divides(Expression e) => e is DivideExpression || e.GetChildren().Any(Divides);
            foreach (var shift in shifts)
            {
                var d = Shift(c, shift);
                if (Exact.IsZero(d[3], context))
                {
                    continue;
                }

                var k = N(d[1] / d[3]);
                if (Divides(k) || !Exact.IsZero(N(d[0] - k * k), context))
                {
                    continue;
                }

                int start = into.Count;
                var two = C(new Rational(2));
                var four = C(new Rational(4));
                var wd = Sq(N(d[3] * d[3] - four * (d[2] - two * k)));
                foreach (var w in new[] { N((-d[3] - wd) / two), N((-d[3] + wd) / two) })
                {
                    var sw = Sq(N(w * w - four * k));
                    into.Add(N(shift + (w - sw) / two));
                    into.Add(N(shift + (w + sw) / two));
                }
                groups?.Add(new IrreducibleGroup(into.Skip(start).ToList(), [.. c]));
                Steps.AddFormula("Palindromic quartic after a shift", $@"\lambda = {LatexFormatter.Format(shift)} + \mu,\; w = \mu + \frac{{{LatexFormatter.Format(k)}}}{{\mu}}:\; w^2 + ({LatexFormatter.Format(d[3])})w + ({LatexFormatter.Format(N(d[2] - two * k))})", "palindromic");
                return true;
            }
            return false;
        }

        // General quartic (last resort): mu^4 + p mu^2 + q mu + r with q != 0. A = alpha^2 is a root of the resolvent cubic
        // A^3 + 2p A^2 + (p^2 - 4r) A - q^2 (t = -2p, m = p^2 - 4r, d = q^2 in CubicClosedForms), A != 0 because q != 0. Then
        // (mu^2 + alpha mu + beta)(mu^2 - alpha mu + gamma) with beta, gamma = (p + A -+ q/alpha)/2 is the quartic (beta gamma = r follows from the
        // resolvent), so the roots are the roots of the two quadratics. The Cardano or trigonometric root is accepted only after all four
        // roots satisfy the quartic numerically (complex double) at sample points; otherwise the factor stays unsolved.
        bool TryFerrari(List<Expression> c, Expression mean, Expression p, Expression q, Expression r, List<Expression> into)
        {
            if (q.IsZero)
            {
                return false;
            }
            // the nested radicals of coefficients with many letters grow beyond what the simplifier handles (it does not terminate in reasonable time):
            // then the formulas are built for the letters _p, _q, _r and the coefficients are put in afterwards, without simplification
            bool large = ExpressionText.Key(p).Length + ExpressionText.Key(q).Length + ExpressionText.Key(r).Length > 60;
            var (pf, qf, rf) = large ? (Expression.Variable("_p"), Expression.Variable("_q"), Expression.Variable("_r")) : (p, q, r);
            Expression Insert(Expression e) => large ? e.Substitute("_p", p).Substitute("_q", q).Substitute("_r", r) : e;

            int start = into.Count;
            var two = C(new Rational(2));
            var four = C(new Rational(4));
            var cf = CubicClosedForms(N(-two * pf), N(pf * pf - four * rf), N(qf * qf));
            var names = p.GetVariables().Union(q.GetVariables()).Union(r.GetVariables()).Union(mean.GetVariables()).Where(v => v != "i").ToArray();
            var samples = new List<Dictionary<string, Rational>>();
            // formulas in the letters _p, _q, _r hold for all coefficients: check them for every combination of signs and both signs of the discriminant
            if (large)
            {
                foreach (var (sp, sq, sr) in new[] { (1, 1, 1), (-5, 1, 1), (1, -7, -2), (-9, -4, 3), (7, 2, -11), (-13, 8, 30), (2, -1, 40) })
                {
                    samples.Add(new() { ["_p"] = sp, ["_q"] = sq, ["_r"] = sr });
                }

                names = [];
            }

            foreach (int shiftBy in large ? [] : names.Length == 0 ? new[] { 0 } : new[] { 2, 5 })
            {
                var env = new Dictionary<string, Rational>();
                for (int j = 0; j < names.Length; j++)
                {
                    env[names[j]] = new Rational(shiftBy + 3 * j + (j % 2));
                }

                samples.Add(env);
            }
            var resolvents = new List<Expression> { cf.Cardano[0] };
            if (!cf.P.IsZero)
            {
                resolvents.Add(cf.Trig[0]);
            }

            // rational coefficients: a positive rational root of the resolvent cubic needs no cube roots
            if (!large && p is ConstantExpression { Value: var pr } && q is ConstantExpression { Value: var qr } && r is ConstantExpression { Value: var rr })
            {
                var rationalRoots = Polynomial.Of(-(qr * qr), pr * pr - new Rational(4) * rr, new Rational(2) * pr, Rational.One).RationalRoots();
                resolvents.InsertRange(0, rationalRoots.Where(x => x.IsPositive).Select(x => (Expression)C(x)));
            }

            foreach (var big in resolvents)
            {
                var alpha = Expression.Sqrt(big);
                var beta = N((pf + big - qf / alpha) / two);
                var gamma = N((pf + big + qf / alpha) / two);
                var d1 = Sq(N(big - four * beta));
                var d2 = Sq(N(big - four * gamma));
                var mu = new[] { N((-alpha - d1) / two), N((-alpha + d1) / two), N((alpha - d2) / two), N((alpha + d2) / two) };
                bool ok = true;
                foreach (var env in samples)
                {
                    foreach (var m in mu)
                    {
                        if (!ComplexCheck.TryEval(m, env, out var z) || !ComplexCheck.TryEval(pf, env, out var pv)
                            || !ComplexCheck.TryEval(qf, env, out var qv) || !ComplexCheck.TryEval(rf, env, out var rv)) { ok = false; break; }
                        var res = ((z * z + pv) * z + qv) * z + rv;
                        double scale = 1 + System.Numerics.Complex.Abs(z * z * z * z) + System.Numerics.Complex.Abs(pv * z * z) + System.Numerics.Complex.Abs(qv * z) + System.Numerics.Complex.Abs(rv);
                        if (System.Numerics.Complex.Abs(res) > 1e-8 * scale) { ok = false; break; }
                    }
                    if (!ok)
                    {
                        break;
                    }
                }
                if (!ok)
                {
                    continue;
                }

                foreach (var m in mu)
                {
                    into.Add(large ? mean + Insert(m) : N(mean + m));
                }

                groups?.Add(new IrreducibleGroup(into.Skip(start).ToList(), [.. c]) { IsLarge = large });
                Steps.AddFormula("General quartic factor (Ferrari)", $@"\mu^4 + ({LatexFormatter.Format(p)})\mu^2 + ({LatexFormatter.Format(q)})\mu + ({LatexFormatter.Format(r)}),\; A = {LatexFormatter.Format(Insert(big))},\; \lambda = {LatexFormatter.Format(mean)} + \mu", "Ferrari's formula");
                return true;
            }
            return false;
        }

        while (coef.Count > 1)
        {
            int k = coef.Count - 1;
            if (k == 1) { roots.Add(N(-coef[0])); coef = [C(Rational.One)]; break; }
            if (k == 2)
            {
                var (b, c) = (coef[1], coef[0]);
                var disc = N(b * b - C(4) * c);
                var sq = disc is ConstantExpression { Value.IsNegative: true } neg ? Expression.Sqrt(C(-neg.Value)) * Expression.Variable("i") : Expression.Sqrt(disc);
                roots.Add(N(-b / C(2) - sq / C(2)));
                roots.Add(N(-b / C(2) + sq / C(2)));
                groups?.Add(new IrreducibleGroup(roots.TakeLast(2).ToList(), [c, b, C(Rational.One)]));
                Steps.AddFormula("Quadratic factor", $@"\lambda^2 + ({LatexFormatter.Format(b)})\lambda + ({LatexFormatter.Format(c)})", "quadratic formula");
                coef = [C(Rational.One)];
                break;
            }
            var mean = N(-coef[k - 1] / C(k));
            var shifts = new List<Expression> { mean };
            foreach (var d in diagonal)
            {
                if (!shifts.Any(x => Exact.IsEqual(x, d, context)))
                {
                    shifts.Add(d);
                }
            }
            // 1. a shift that makes all coefficients rational numbers: solve over Q
            bool solved = false;
            foreach (var s in shifts)
            {
                var sh = Shift(coef, s).Select(e => Exact.Fold(e, context)).ToList();
                if (!sh.All(e => e is ConstantExpression))
                {
                    continue;
                }

                var r = new Rational[k, k];
                for (int i = 0; i < k; i++)
                {
                    r[i, k - 1] = -((ConstantExpression)sh[i]).Value; if (i > 0)
                    {
                        r[i, i - 1] = Rational.One;
                    }
                }
                var sys = Spectral.Eigen(r, context ?? EvaluationContext.Empty);
                if (!sys.Eigenvalues.All(e => e.IsExact))
                {
                    continue;
                }

                int rootStart = roots.Count;
                foreach (var e in sys.Eigenvalues)
                {
                    for (int t = 0; t < e.AlgebraicMultiplicity; t++)
                    {
                        roots.Add(N(s + e.Value));
                    }
                }

                groups?.Add(new IrreducibleGroup(roots.Skip(rootStart).ToList(), [.. coef]));
                Steps.AddFormula("Shift to rational coefficients", $@"\lambda = {LatexFormatter.Format(s)} + \mu", "shift");
                coef = [C(Rational.One)];
                solved = true;
                break;
            }
            if (solved)
            {
                break;
            }
            // 2. a root that is rational in the parameters splits off a linear factor
            Expression? root = shifts.FirstOrDefault(s => Exact.IsZero(Horner(coef, s), context));
            if (root is null)
            {
                if (k == 4 && TryQuartic(coef, mean, roots)) { coef = [C(Rational.One)]; break; }
                if (k != 3)
                {
                    break;
                }
                // an irreducible cubic: trigonometric form if all roots are real (real symmetric block, or a discriminant that is a constant <= 0),
                // otherwise Cardano's closed form (valid where the discriminant is >= 0, complex pair with i), see SymbolicCubicEigenvalues
                var cf = CubicClosedForms(N(-coef[2]), coef[1], N(-coef[0]));
                bool threeReal = !cf.P.IsZero && (symmetric || cf.Delta is ConstantExpression { Value.IsPositive: false });
                var cubicRoots = threeReal ? cf.Trig : cf.Cardano;
                roots.AddRange(cubicRoots);
                groups?.Add(new IrreducibleGroup(cubicRoots, [.. coef]));
                Steps.AddFormula("Irreducible cubic factor", $@"\lambda^3 + ({LatexFormatter.Format(coef[2])})\lambda^2 + ({LatexFormatter.Format(coef[1])})\lambda + ({LatexFormatter.Format(coef[0])})", "Cardano's formula");
                coef = [C(Rational.One)];
                break;
            }
            var quotient = new Expression[k];
            var carry2 = zero;
            for (int i = k; i >= 1; i--) { carry2 = N(coef[i] + carry2 * root); quotient[i - 1] = carry2; }
            roots.Add(N(root));
            Steps.AddFormula("Root rational in the parameters", $@"\lambda = {LatexFormatter.Format(root)}", "factoring");
            coef = [.. quotient];
        }
        return (roots, coef.Count > 1 ? Poly(coef) : null);
    }

    /// <summary>Generic eigenvectors $r_1 \times r_2$ (cross product of two rows of $A - \lambda I$; another pair if it vanishes identically).</summary>
    private static Matrix Eigenvectors3(Matrix<Expression> a, IReadOnlyList<Expression> values)
    {
        var vectors = new Expression[3, 3];
        for (int k = 0; k < 3; k++)
        {
            var lambda = values[k];
            Expression[] Row(int r) => [.. Enumerable.Range(0, 3).Select(j => j == r ? a[r, j] - lambda : a[r, j])];
            Expression[] Cross(Expression[] x, Expression[] y) =>
                [(x[1] * y[2] - x[2] * y[1]).Simplify(), (x[2] * y[0] - x[0] * y[2]).Simplify(), (x[0] * y[1] - x[1] * y[0]).Simplify()];
            var v = Cross(Row(0), Row(1));
            if (v.All(IsZeroDeep))
            {
                v = Cross(Row(0), Row(2));
            }

            if (v.All(IsZeroDeep))
            {
                v = Cross(Row(1), Row(2));
            }

            // a multiple eigenvalue, or a simple one whose cross products all vanish: from the null space (multiple ones are replaced by Jordan chains)
            if (v.All(IsZeroDeep))
            {
                var shifted = new Expression[3, 3];
                for (int i = 0; i < 3; i++)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        shifted[i, j] = Norm(i == j ? a[i, j] - lambda : a[i, j]);
                    }
                }

                var basis = NullSpaceDivisionFree(shifted);
                if (basis.Count > 0)
                {
                    v = basis[0];
                }
            }

            for (int r = 0; r < 3; r++)
            {
                vectors[r, k] = v[r];
            }
        }
        return new Matrix(vectors);
    }

    /// <summary>Expands and simplifies, so that radicals such as $\sqrt5^2$ cancel and zero is recognised.</summary>
    private static Expression Norm(Expression e)
    {
        for (int i = 0; i < 4; i++)
        {
            var next = e.Expand().Simplify();
            if (next.Equals(e))
            {
                break;
            }

            e = next;
        }
        return e;
    }

    // r with r^2 = e for a rational square times even powers, such as 4 or 4 b^2; null otherwise
    private static Expression? SquareRootOfSquare(Expression e)
    {
        switch (e)
        {
            case ConstantExpression { Value.IsNegative: false } c when Expression.Sqrt(c).Simplify() is ConstantExpression r:
                return r;
            case PowerExpression { Exponent: ConstantExpression { Value: var n } } power when n.IsInteger && n.Numerator.IsEven:
                return Expression.Pow(power.Left, Expression.Constant(n / 2)).Simplify();
            case MultiplyExpression m when SquareRootOfSquare(m.Left) is { } left && SquareRootOfSquare(m.Right) is { } right:
                return (left * right).Simplify();
            default:
                return null;
        }
    }

    private static bool IsZeroDeep(Expression e) => Norm(e) is ConstantExpression { Value.IsZero: true };

    /// <summary>
    /// A basis of the null space of a symbolic square matrix by division-free (fraction-free) elimination and scaled back substitution:
    /// entries stay polynomial in the parameters and radicals, so no denominator has to be rationalised and zero tests are exact.
    /// </summary>
    private static List<Expression[]> NullSpaceDivisionFree(Expression[,] m)
    {
        int n = m.GetLength(0);
        var pivotCols = new List<int>();
        int r = 0;
        for (int col = 0; col < n && r < n; col++)
        {
            int p = -1;
            for (int i = r; i < n && p < 0; i++)
            {
                if (!IsZeroDeep(m[i, col]))
                {
                    p = i;
                }
            }

            if (p < 0)
            {
                continue;
            }

            for (int j = 0; j < n; j++)
            {
                (m[r, j], m[p, j]) = (m[p, j], m[r, j]);
            }

            for (int i = r + 1; i < n; i++)
            {
                if (IsZeroDeep(m[i, col])) { m[i, col] = Expression.Constant(Rational.Zero); continue; }
                var (pr, f) = (m[r, col], m[i, col]);
                for (int j = col; j < n; j++)
                {
                    m[i, j] = Norm(pr * m[i, j] - f * m[r, j]);
                }

                m[i, col] = Expression.Constant(Rational.Zero);
            }
            pivotCols.Add(col);
            r++;
        }
        var basis = new List<Expression[]>();
        for (int free = 0; free < n; free++)
        {
            if (pivotCols.Contains(free))
            {
                continue;
            }

            var x = new Expression[n];
            Array.Fill(x, Expression.Constant(Rational.Zero));
            x[free] = Expression.Constant(Rational.One);
            for (int k = pivotCols.Count - 1; k >= 0; k--)
            {
                int c = pivotCols[k];
                Expression sum = Expression.Constant(Rational.Zero);
                for (int j = c + 1; j < n; j++)
                {
                    sum += m[k, j] * x[j];
                }

                var pivot = m[k, c];
                if (pivot is ConstantExpression pc)
                {
                    x[c] = Norm(-sum / pc);
                }
                else
                {
                    for (int j = 0; j < n; j++)
                    {
                        x[j] = Norm(x[j] * pivot);
                    }

                    x[c] = Norm(-sum);
                }
            }
            basis.Add(x);
        }
        return basis;
    }

    private static EigenDecomposition EigenRational(Matrix<Expression> a, Rational[,] r, EvaluationContext context)
    {
        int n = a.Rows;
        var sys = Spectral.Eigen(r, context ?? EvaluationContext.Empty);
        var zero = Expression.Constant(Rational.Zero);
        var values = new List<Expression>();
        var columns = new List<Expression[]>();
        if (sys.Eigenvalues.Any(e => e.IsDefective))
        {
            // defective: complete the eigenvectors by Jordan chains (same eigenvalue order; each chain starts with an eigenvector)
            Steps.Add("A defective eigenvalue: the missing columns are generalised eigenvectors (Jordan chains)");
            var jordan = Spectral.Jordan(a, context);
            foreach (var e in sys.Eigenvalues)
            {
                for (int k = 0; k < e.AlgebraicMultiplicity; k++)
                {
                    values.Add(e.Value);
                }
            }

            int column = 0, block = 0;
            var spaces = new List<Eigenspace>();
            foreach (var e in sys.Eigenvalues)
            {
                var chains = new List<ImmutableArray<Vector>>();
                for (int used = 0; used < e.AlgebraicMultiplicity; used += jordan.Blocks[block++].Size)
                {
                    int size = jordan.Blocks[block].Size;
                    chains.Add([.. Enumerable.Range(column, size).Select(c => new Vector([.. Enumerable.Range(0, n).Select(i => jordan.P[i, c])]))]);
                    column += size;
                }

                spaces.Add(new Eigenspace(e.Value, e.AlgebraicMultiplicity, e.GeometricMultiplicity, [.. chains.Select(c => c[0])], [.. chains]));
            }

            return new EigenDecomposition(new Vector([.. values]), jordan.P) { IsComplete = false, Eigenspaces = [.. spaces] };
        }
        foreach (var e in sys.Eigenvalues)
        {
            for (int k = 0; k < e.AlgebraicMultiplicity; k++)
            {
                values.Add(e.Value);
                columns.Add(k < e.Eigenvectors.Length ? [.. e.Eigenvectors[k].Elements] : [.. Enumerable.Repeat(zero, n)]);
            }
        }

        var vectors = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                vectors[i, j] = columns[j][i];
            }
        }

        return new EigenDecomposition(new Vector([.. values]), new Matrix(vectors))
        {
            Eigenspaces = [.. sys.Eigenvalues.Select(e => new Eigenspace(e.Value, e.AlgebraicMultiplicity, e.GeometricMultiplicity,
                e.Eigenvectors, [.. e.Eigenvectors.Select(v => ImmutableArray.Create(v))]))],
        };
    }

    private static EigenDecomposition Eigen2Symbolic(Matrix<Expression> a, EvaluationContext? context)
    {
        Expression p = a[0, 0], b = a[0, 1], c = a[1, 0], d = a[1, 1];
        var half = Expression.Constant(new Rational(1, 2));
        var trace = (p + d).Simplify();
        var det = (p * d - b * c).Simplify();
        // expanded, so that the trace cancels where it can: (2a)^2 - 4(a^2 - 1) = 4
        var disc = Norm(trace * trace - Expression.Constant(new Rational(4)) * det);
        Steps.AddFormula("Characteristic polynomial of a 2x2 matrix",
            $@"\lambda^2 - ({LatexFormatter.Format(trace)})\lambda + ({LatexFormatter.Format(det)}) = 0", "characteristic polynomial");
        var root = Expression.Sqrt(disc);
        var l1 = ((trace - root) * half).Simplify();
        var l2 = ((trace + root) * half).Simplify();
        if (trace is ConstantExpression { Value.IsZero: true })
        {
            // trace 0: the roots are ±sqrt(-det), without the factors 1/2 and 4 that would cancel
            var magnitude = Expression.Sqrt((-det).Simplify()).Simplify();
            l1 = (-magnitude).Simplify();
            l2 = magnitude;
        }

        if (IsZeroDeep(disc))
        {
            l1 = l2 = Norm(trace * half);
        }
        else if (Exact.IsZero(b, context) || Exact.IsZero(c, context))
        {
            // triangular: the eigenvalues are the diagonal entries
            (l1, l2) = (p.Simplify(), d.Simplify());
        }
        else if (SquareRootOfSquare(disc) is { } side)
        {
            // the two signs give the same pair, so |side| is not needed
            l1 = Norm((trace - side) * half);
            l2 = Norm((trace + side) * half);
        }
        Expression zero = Expression.Constant(Rational.Zero), one = Expression.Constant(Rational.One);

        Expression[] Vec(Expression lambda)
        {
            if (!Exact.IsZero(c, context))
            {
                return [(lambda - d).Simplify(), c];
            }

            if (!Exact.IsZero(b, context))
            {
                return [b, (lambda - p).Simplify()];
            }

            return Exact.IsEqual(lambda, p, context) ? [one, zero] : [zero, one];
        }
        var v1 = Vec(l1);
        var v2 = Vec(l2);
        var vectors = new Expression[2, 2] { { v1[0], v2[0] }, { v1[1], v2[1] } };
        return new EigenDecomposition(new Vector(l1, l2), new Matrix(vectors));
    }

    /// <summary>
    /// Power iteration for the dominant eigenvalue of a matrix with rational entries: $v \leftarrow Av/\mu$ where $\mu$ is the
    /// component of $Av$ of largest magnitude. The iterates are rounded to <c>context.Digits</c> decimals. Converges when a
    /// single eigenvalue has the largest absolute value.
    /// </summary>
    public static (Expression eigenvalue, Vector eigenvector) PowerIteration(Matrix a, int maxIterations = 100, EvaluationContext? context = null)
    {
        if (!MatrixOperations.IsSquare(a))
        {
            throw new ArgumentException("Power iteration requires square matrix");
        }

        if (!Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("Power iteration requires a matrix with rational entries.");
        }

        int n = a.Rows;
        int digits = (context ?? EvaluationContext.Empty).Digits;
        var tol = new Rational(1, BigInteger.Pow(10, Math.Max(1, digits - 2)));
        var v = new Rational[n];
        Array.Fill(v, Rational.One);
        var mu = Rational.Zero;

        for (int iter = 1; iter <= maxIterations; iter++)
        {
            var w = new Rational[n];
            for (int i = 0; i < n; i++)
            {
                var s = Rational.Zero;
                for (int j = 0; j < n; j++)
                {
                    s += r[i, j] * v[j];
                }

                w[i] = s;
            }
            var big = w.OrderByDescending(t => Rational.Abs(t)).First();
            if (big.IsZero) { mu = Rational.Zero; v = w; break; }
            var next = w.Select(t => RationalMath.Round(t / big, digits)).ToArray();
            var change = Enumerable.Range(0, n).Max(i => Rational.Abs(next[i] - v[i]));
            using (Steps.Section($"Iteration {iter}"))
            {
                Steps.AddValue("Eigenvalue estimate", @"\mu", big, approximate: true);
            }

            mu = big;
            v = next;
            if (change < tol)
            {
                break;
            }
        }
        return (Expression.Constant(mu), new Vector([.. v.Select(x => (Expression)Expression.Constant(x))]));
    }

    /// <summary>
    /// Spectral condition number $\kappa_2(A) = \sigma_{\max}/\sigma_{\min} = \sqrt{\lambda_{\max}(A^{\mathsf T}A)/\lambda_{\min}(A^{\mathsf T}A)}$
    /// for a matrix with rational entries.
    /// </summary>
    /// <exception cref="InvalidOperationException">The matrix is singular.</exception>
    public static Expression ConditionNumber(Matrix a, EvaluationContext? context = null) => ExpressionDecompositions.ConditionNumber(a, context);

    #endregion

    #region Singular values and pseudo-inverse

    /// <summary>
    /// Full singular value decomposition $A = U\Sigma V^{\mathsf T}$ of an $m\times n$ matrix with rational entries, of any shape
    /// and rank $r$: $V$ ($n\times n$, orthogonal) holds orthonormal eigenvectors of $A^{\mathsf T}A$ ordered by decreasing eigenvalue
    /// $\lambda_1 \ge \dots \ge \lambda_n \ge 0$, the singular values are $\sigma_i = \sqrt{\lambda_i}$ on the diagonal of the
    /// $m\times n$ matrix $\Sigma$, the first $r$ columns of $U$ are $u_i = Av_i/\sigma_i$ and the remaining $m - r$ columns an
    /// orthonormal basis of $\ker A^{\mathsf T}$ (which is orthogonal to the image of $A$). Exact (with square roots) where the
    /// eigenvalues of $A^{\mathsf T}A$ lie in a field $\mathbb{Q}(\sqrt d)$; otherwise accurate to <c>context.Digits</c> decimals.
    /// </summary>
    /// <exception cref="NotSupportedException">An entry is not rational.</exception>
    public static SVDecomposition SingularValueDecomposition(Matrix a, EvaluationContext? context = null) => ExpressionDecompositions.SingularValueDecomposition(a, context);

    /// <summary>
    /// Moore-Penrose pseudo-inverse $A^+$ of an $m\times n$ rational matrix, exact. With a rank factorisation $A = CF$ ($C$ the
    /// $r$ pivot columns of $A$, $F$ the non-zero rows of the reduced row echelon form, both of rank $r$)
    /// $$ A^+ = F^{\mathsf T}(FF^{\mathsf T})^{-1}(C^{\mathsf T}C)^{-1}C^{\mathsf T} , $$
    /// the unique matrix with $AA^+A = A$, $A^+AA^+ = A^+$ and symmetric $AA^+$, $A^+A$. It equals $V\Sigma^+U^{\mathsf T}$, and
    /// $x = A^+b$ is the least-squares solution of $Ax = b$ with the smallest norm.
    /// </summary>
    /// <exception cref="NotSupportedException">An entry is not rational.</exception>
    public static Matrix PseudoInverse(Matrix a, EvaluationContext? context = null) => (Matrix)ExpressionDecompositions.PseudoInverse(a, context);

    #endregion
}

/// <summary>
/// Extension methods for Matrix class
/// </summary>
public static class MatrixExtensions
{
    /// <summary>
    /// Create a copy of the matrix
    /// </summary>
    public static Matrix Copy(this Matrix m) => new(Exact.ToArray(m));
}
