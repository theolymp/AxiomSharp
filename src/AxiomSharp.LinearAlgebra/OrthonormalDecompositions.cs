namespace AxiomSharp.LinearAlgebra;

public static partial class Decompositions
{
    private static Rational Dot(Rational[] a, Rational[] b)
    {
        var sum = Rational.Zero;
        for (int i = 0; i < a.Length; i++)
        {
            sum += a[i] * b[i];
        }

        return sum;
    }

    /// <summary>A polar decomposition $A = UH$, see <see cref="Polar"/>.</summary>
    /// <param name="U">A matrix with orthonormal columns.</param>
    /// <param name="H">The symmetric positive semidefinite square root of $A^{\mathsf T}A$.</param>
    public sealed record PolarDecomposition(Matrix U, Matrix H);

    /// <summary>
    /// The full QR decomposition $A = QR$ of a rational $m\times n$ matrix of any rank: $Q$ is an orthogonal $m\times m$ matrix and $R$ an
    /// $m\times n$ matrix in row echelon form with positive leading entries, so that the rows of $R$ below the rank of $A$ vanish.
    /// Gram-Schmidt runs over $\mathbb{Q}$, dependent columns are skipped and the basis is completed by vectors orthogonal to the
    /// columns of $A$; square roots enter only through the normalisation.
    /// </summary>
    /// <remarks><see cref="QR"/> is the thin form for independent columns, also of symbolic matrices.</remarks>
    /// <exception cref="NotSupportedException">An entry is not rational.</exception>
    public static QRDecomposition OrthogonalQR(Matrix a, EvaluationContext? context = null) => OrthogonalQR((Matrix<Expression>)a, context);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static QRDecomposition OrthogonalQR(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("The orthogonal QR decomposition needs a matrix with rational entries.");
        }

        int m = a.Rows, n = a.Columns;
        var basis = new List<Rational[]>();
        var norms = new List<Rational>();
        for (int j = 0; j < n + m && basis.Count < m; j++)
        {
            // the columns of A first, then the unit vectors to complete the basis
            var w = new Rational[m];
            for (int i = 0; i < m; i++)
            {
                w[i] = j < n ? r[i, j] : i == j - n ? Rational.One : Rational.Zero;
            }

            for (int k = 0; k < basis.Count; k++)
            {
                var mu = Dot(w, basis[k]) / norms[k];
                for (int i = 0; i < m; i++)
                {
                    w[i] -= mu * basis[k][i];
                }
            }

            var norm = Dot(w, w);
            if (!norm.IsZero)
            {
                basis.Add(w);
                norms.Add(norm);
                Steps.Add($"{(j < n ? $"Column {j + 1}" : $"Unit vector {j - n + 1}")} gives an orthogonal vector with squared length {norm}", rule: "Gram-Schmidt");
            }
        }

        var scales = norms.Select(d => Exact.SqrtOf(Rational.One / d)).ToArray();
        var q = new Expression[m, m];
        var upper = new Expression[m, n];
        var column = new Rational[m];
        for (int k = 0; k < m; k++)
        {
            for (int i = 0; i < m; i++)
            {
                q[i, k] = Fold(Expression.Constant(basis[k][i]) * scales[k], context);
            }

            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < m; i++)
                {
                    column[i] = r[i, j];
                }

                upper[k, j] = Fold(Expression.Constant(Dot(column, basis[k])) * scales[k], context);
            }
        }

        return new QRDecomposition(new Matrix(q), new Matrix(upper));
    }

    /// <summary>
    /// The polar decomposition $A = UH$ of a rational $m\times n$ matrix with $m\ge n$: $U$ has orthonormal columns and
    /// $H = \sqrt{A^{\mathsf T}A}$. For an invertible $2\times 2$ matrix
    /// $U = (A + \sigma\operatorname{cof}A)/s$ and $H = (A^{\mathsf T}A + |\det A|\,I)/s$ with $\sigma = \operatorname{sgn}\det A$ and
    /// $s = \sqrt{\operatorname{tr}A^{\mathsf T}A + 2|\det A|}$; other matrices go through the singular value decomposition
    /// $A = W\Sigma V^{\mathsf T}$, $U = WV^{\mathsf T}$, $H = V\Sigma V^{\mathsf T}$; with rational eigenvalues $\lambda$ of $A^{\mathsf T}A$ and
    /// their projectors $P_\lambda$, $H = \sum\sqrt\lambda P_\lambda$ and $U = \sum AP_\lambda/\sqrt\lambda$ (plus a map of $\ker A$ to $\ker A^{\mathsf T}$). $H$ is unique, $U$ only for full column rank.
    /// </summary>
    /// <exception cref="ArgumentException">The matrix has more columns than rows.</exception>
    /// <exception cref="NotSupportedException">An entry is not rational, or an eigenvalue of $A^{\mathsf T}A$ has no exact closed form.</exception>
    public static PolarDecomposition Polar(Matrix a, EvaluationContext? context = null) => Polar((Matrix<Expression>)a, context);

    /// <summary>The same for a generic matrix of expressions.</summary>
    public static PolarDecomposition Polar(Matrix<Expression> a, EvaluationContext? context = null)
    {
        int m = a.Rows, n = a.Columns;
        if (n > m)
        {
            throw new ArgumentException("The polar decomposition A = UH needs at least as many rows as columns; decompose the transpose.", nameof(a));
        }

        if (!Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("The polar decomposition needs a matrix with rational entries.");
        }

        var ata = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                for (int k = 0; k < m; k++)
                {
                    ata[i, j] += r[k, i] * r[k, j];
                }
            }
        }

        if (m == 2 && n == 2 && r[0, 0] * r[1, 1] - r[0, 1] * r[1, 0] is var det && !det.IsZero)
        {
            var sigma = det.IsNegative ? -Rational.One : Rational.One;
            var scale = Exact.SqrtOf(Rational.One / (ata[0, 0] + ata[1, 1] + 2 * Rational.Abs(det)));
            Expression Scaled(Rational value) => Fold(Expression.Constant(value) * scale, context);
            var rotation = new Expression[,]
            {
                { Scaled(r[0, 0] + sigma * r[1, 1]), Scaled(r[0, 1] - sigma * r[1, 0]) },
                { Scaled(r[1, 0] - sigma * r[0, 1]), Scaled(r[1, 1] + sigma * r[0, 0]) },
            };
            var stretch = new Expression[,]
            {
                { Scaled(ata[0, 0] + Rational.Abs(det)), Scaled(ata[0, 1]) },
                { Scaled(ata[1, 0]), Scaled(ata[1, 1] + Rational.Abs(det)) },
            };
            Steps.Add("Polar decomposition of an invertible 2x2 matrix from A, its cofactor matrix and det A", rule: "polar decomposition");
            return new PolarDecomposition(new Matrix(rotation), new Matrix(stretch));
        }

        var spectrum = Spectral.Eigen(Exact.ToMatrix(ata), context);
        if (!spectrum.IsExact)
        {
            // checked first: such values are rounded constants
            throw new NotSupportedException("An eigenvalue of A^T A has no exact closed form.");
        }

        var roots = spectrum.Eigenvalues.Select(e => e.Value.Simplify() as ConstantExpression).ToArray();
        if (roots.All(x => x is not null))
        {
            return PolarByProjectors(a, r, ata, [.. roots.Select(x => x!.Value).Distinct()], context);
        }

        var svd = ExpressionDecompositions.SingularValueDecomposition(a, context);
        var u = new Expression[m, n];
        var h = new Expression[n, n];
        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < m; i++)
            {
                Expression sum = Expression.Constant(Rational.Zero);
                for (int k = 0; k < n; k++)
                {
                    sum += svd.U[i, k] * svd.V[j, k];
                }

                u[i, j] = Fold(sum, context);
            }

            for (int i = 0; i < n; i++)
            {
                Expression sum = Expression.Constant(Rational.Zero);
                for (int k = 0; k < n; k++)
                {
                    sum += svd.V[i, k] * svd.Sigma[k, k] * svd.V[j, k];
                }

                h[i, j] = Fold(sum, context);
            }
        }

        Steps.Add("A = U H with U = W V^T and H = V Sigma V^T from the singular value decomposition A = W Sigma V^T", rule: "polar decomposition");
        return new PolarDecomposition(new Matrix(u), new Matrix(h));
    }

    // H = sum sqrt(l) P_l and U = sum A P_l / sqrt(l) with the rational projectors P_l of A^T A; the kernel of A goes to the kernel of A^T
    private static PolarDecomposition PolarByProjectors(Matrix<Expression> a, Rational[,] r, Rational[,] ata, Rational[] roots,
        EvaluationContext? context)
    {
        int m = a.Rows, n = a.Columns;
        var u = new Expression[m, n];
        var h = new Expression[n, n];
        var zero = Expression.Constant(Rational.Zero);
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                u[i, j] = zero;
            }
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                h[i, j] = zero;
            }
        }

        foreach (var root in roots.Where(x => !x.IsZero))
        {
            // Lagrange interpolation: the product of (B - mu I) / (root - mu) over the other eigenvalues mu
            var p = new Rational[n, n];
            for (int i = 0; i < n; i++)
            {
                p[i, i] = Rational.One;
            }

            foreach (var other in roots.Where(x => x != root))
            {
                var next = new Rational[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        for (int k = 0; k < n; k++)
                        {
                            next[i, j] += p[i, k] * (ata[k, j] - (k == j ? other : Rational.Zero));
                        }

                        next[i, j] /= root - other;
                    }
                }

                p = next;
            }

            var sigma = Exact.SqrtOf(root);
            var inverse = Exact.SqrtOf(Rational.One / root);
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    h[i, j] += Expression.Constant(p[i, j]) * sigma;
                }

                for (int i = 0; i < m; i++)
                {
                    var image = Rational.Zero;
                    for (int k = 0; k < n; k++)
                    {
                        image += r[i, k] * p[k, j];
                    }

                    u[i, j] += Expression.Constant(image) * inverse;
                }
            }
        }

        int rank = LinearSystems.Rank((Matrix)a, context);
        if (rank < n)
        {
            using (Steps.Suppress())
            {
                var transposed = new Expression[n, m];
                for (int i = 0; i < m; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        transposed[j, i] = a[i, j];
                    }
                }

                var right = OrthogonalQR(new Matrix(transposed), context).Q;
                var left = OrthogonalQR(a, context).Q;
                for (int k = rank; k < n; k++)
                {
                    for (int i = 0; i < m; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            u[i, j] += left[i, k] * right[j, k];
                        }
                    }
                }
            }
        }

        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                u[i, j] = Fold(u[i, j], context);
            }
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                h[i, j] = Fold(h[i, j], context);
            }
        }

        Steps.Add("H = sum sqrt(l) P_l and U = sum A P_l / sqrt(l) with the spectral projectors of A^T A", rule: "polar decomposition");
        return new PolarDecomposition(new Matrix(u), new Matrix(h));
    }
}
