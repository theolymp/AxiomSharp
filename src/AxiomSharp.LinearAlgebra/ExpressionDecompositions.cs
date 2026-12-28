using AxiomSharp.Core.Algebra;
namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The worked-solution LU, QR and Cholesky decompositions implemented on <c>Matrix&lt;Expression&gt;</c>; <see cref="Decompositions"/> and the generic extension members delegate here.
/// </summary>
internal static class ExpressionDecompositions
{
    private static Expression Fold(Expression e, EvaluationContext? context = null) => Exact.Fold(e, context);

    private static int Sign(this Rational r) => r.IsZero ? 0 : r.IsPositive ? 1 : -1;

    private static Expression[,] Copy(Matrix<Expression> a)
    {
        var r = new Expression[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                r[i, j] = a[i, j];
            }
        }

        return r;
    }

    private static string Latex(Matrix<Expression> m) => Exact.MatrixLatex(m.Rows, m.Columns, (i, j) => LatexFormatter.Format(m[i, j]), -1);

    internal static (Matrix<Expression> L, Matrix<Expression> U, Matrix<Expression> P) LU(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new ArgumentException("LU decomposition requires square matrix");
        }

        int n = a.Rows;
        var f = Fields.Expressions(context);
        var u = Copy(a);
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                u[i, j] = Fold(u[i, j], context);
            }
        }

        var l = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                l[i, j] = i == j ? f.One : f.Zero;
            }
        }

        var perm = Enumerable.Range(0, n).ToArray();

        for (int k = 0; k < n - 1; k++)
        {
            int pivotRow = -1;
            for (int i = k; i < n; i++)
            {
                if (!f.IsZero(u[i, k])) { pivotRow = i; break; }
            }

            if (pivotRow < 0)
            {
                continue;
            }

            if (pivotRow != k)
            {
                for (int j = 0; j < n; j++)
                {
                    (u[k, j], u[pivotRow, j]) = (u[pivotRow, j], u[k, j]);
                }

                for (int j = 0; j < k; j++)
                {
                    (l[k, j], l[pivotRow, j]) = (l[pivotRow, j], l[k, j]);
                }

                (perm[k], perm[pivotRow]) = (perm[pivotRow], perm[k]);
                Steps.Add($"Pivot in column {k + 1} is zero: exchange rows {k + 1} and {pivotRow + 1}", rule: "row exchange");
            }

            for (int i = k + 1; i < n; i++)
            {
                if (f.IsZero(u[i, k]))
                {
                    continue;
                }

                var factor = Fold(f.Div(u[i, k], u[k, k]), context);
                l[i, k] = factor;
                for (int j = k; j < n; j++)
                {
                    u[i, j] = Fold(f.Sub(u[i, j], f.Mul(factor, u[k, j])), context);
                }

                u[i, k] = f.Zero;
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Row {i + 1} := row {i + 1} - ({LatexFormatter.Format(factor)}) * row {k + 1}; the multiplier goes to L",
                        $@"l_{{{i + 1}{k + 1}}} = {LatexFormatter.Format(factor)}", "elimination");
                }
            }
        }

        var p = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                p[i, j] = perm[i] == j ? f.One : f.Zero;
            }
        }

        var result = (L: new Matrix<Expression>(l), U: new Matrix<Expression>(u), P: new Matrix<Expression>(p));
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Result", $@"PA = LU,\quad L = {Latex(result.L)},\; U = {Latex(result.U)}");
        }

        return result;
    }

    internal static (Matrix<Expression> Q, Matrix<Expression> R) QR(Matrix<Expression> a, EvaluationContext? context = null)
    {
        int m = a.Rows, n = a.Columns;
        var u = new Expression[m, n];
        var mu = new Expression[n, n];
        var d = new Expression[n];
        var zero = Expression.Constant(Rational.Zero);

        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < m; i++)
            {
                u[i, j] = Fold(a[i, j], context);
            }

            for (int k = 0; k < j; k++)
            {
                Expression dot = zero;
                for (int i = 0; i < m; i++)
                {
                    dot = Fold(dot + a[i, j] * u[i, k], context);
                }

                mu[k, j] = Fold(dot / d[k], context);
                for (int i = 0; i < m; i++)
                {
                    u[i, j] = Fold(u[i, j] - mu[k, j] * u[i, k], context);
                }
            }
            Expression norm2 = zero;
            for (int i = 0; i < m; i++)
            {
                norm2 = Fold(norm2 + u[i, j] * u[i, j], context);
            }

            if (Exact.IsZero(norm2, context))
            {
                throw new InvalidOperationException($"Column {j + 1} is linearly dependent on the previous columns; QR needs independent columns.");
            }

            d[j] = norm2;
            Steps.AddFormula($"Orthogonalise column {j + 1}: subtract the projections onto the previous vectors",
                $@"\langle u_{{{j + 1}}},u_{{{j + 1}}}\rangle = {LatexFormatter.Format(norm2)}", "Gram-Schmidt");
        }

        var q = new Expression[m, n];
        var r = new Expression[n, n];
        for (int j = 0; j < n; j++)
        {
            var root = Exact.SqrtOf(d[j], context);
            for (int i = 0; i < m; i++)
            {
                q[i, j] = Fold(u[i, j] / root, context);
            }

            for (int k = 0; k < n; k++)
            {
                r[k, j] = k < j ? Fold(Exact.SqrtOf(d[k], context) * mu[k, j], context) : k == j ? root : zero;
            }
        }
        return (new Matrix<Expression>(q), new Matrix<Expression>(r));
    }

    /// <summary>
    /// Cholesky decomposition $A = LL^{\mathsf T}$ of a symmetric positive definite matrix with lower triangular $L$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The matrix is not positive definite.</exception>
    internal static Matrix<Expression> Cholesky(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new ArgumentException("Cholesky decomposition requires square matrix");
        }

        if (!a.IsSymmetric)
        {
            throw new ArgumentException("Cholesky decomposition requires symmetric matrix");
        }

        int n = a.Rows;
        var l = new Expression[n, n];
        var zero = Expression.Constant(Rational.Zero);
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                l[i, j] = zero;
            }
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                var sum = a[i, j];
                for (int k = 0; k < j; k++)
                {
                    sum = Fold(sum - l[i, k] * l[j, k], context);
                }

                if (i == j)
                {
                    if (Exact.TryValue(sum, context, out var sv) && sv.Sign() <= 0)
                    {
                        throw new InvalidOperationException("Matrix is not positive definite.");
                    }

                    l[i, j] = Exact.SqrtOf(sum, context);
                    Steps.AddFormula($"Diagonal entry {i + 1}", $@"l_{{{i + 1}{i + 1}}} = \sqrt{{{LatexFormatter.Format(sum)}}}", "Cholesky");
                }
                else
                {
                    l[i, j] = Fold(sum / l[j, j], context);
                    Steps.AddFormula($"Entry ({i + 1},{j + 1})", $@"l_{{{i + 1}{j + 1}}} = {LatexFormatter.Format(l[i, j])}", "Cholesky");
                }
            }
        }
        return new Matrix<Expression>(l);
    }

    internal static Expression ConditionNumber(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!a.IsSquare)
        {
            throw new ArgumentException("Condition number requires square matrix");
        }

        var ata = a.Transpose() * a;
        var eigen = Decompositions.Eigenvalues(ata, context: context);
        var ev = eigen.Eigenvalues.Elements;
        var digits = (context ?? EvaluationContext.Empty).Digits;
        var values = ev.Select(e => e.Evaluate(context ?? EvaluationContext.Empty)).ToArray();
        var max = values.Max();
        var min = values.Min();
        if (min.IsZero || (min.IsNegative))
        {
            throw new InvalidOperationException("Matrix is singular: the condition number is infinite.");
        }

        if (Exact.IsRational(ev[0], context) && Exact.IsRational(ev[^1], context))
        {
            return Exact.SqrtOf(max / min);
        }

        return Expression.Constant(RationalMath.Sqrt(max / min, digits));
    }

    internal static Decompositions.SVDecomposition SingularValueDecomposition(Matrix<Expression> a, EvaluationContext? context = null)
    {
        context ??= EvaluationContext.Empty;
        if (!Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("The singular value decomposition needs a matrix with rational entries.");
        }

        int m = a.Rows, n = a.Columns;
        var ata = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var s = Rational.Zero;
                for (int k = 0; k < m; k++)
                {
                    s += r[k, i] * r[k, j];
                }

                ata[i, j] = s;
            }
        }

        Steps.AddFormula("Gram matrix", $@"A^{{\mathsf T}}A = {Exact.MatrixLatex(Exact.ToMatrix(ata))}", "singular value decomposition");
        EigenSystem sys;
        List<Expression[]> vCols;
        List<Expression> lambdas;
        List<AlgebraicNumber?> exactLambdas;
        using (Steps.Section("Orthonormal eigenvectors of A^T A"))
        {
            sys = Spectral.Eigen(ata, context);
            (vCols, lambdas, _, exactLambdas) = Spectral.OrthonormalEigenbasis(sys, n, context);
        }
        vCols.Reverse();
        lambdas.Reverse();
        exactLambdas.Reverse();
        var sigmaVals = lambdas.Select((l, i) => Exact.IsZero(l, context) ? Expression.Constant(Rational.Zero)
            : exactLambdas[i] is { } z ? Exact.SqrtOf(z) : Exact.SqrtOf(l, context)).ToArray();
        int rank = sigmaVals.Count(s => !Exact.IsZero(s, context));
        Steps.AddFormula("Singular values (square roots of the eigenvalues, descending)",
            string.Join(@",\; ", sigmaVals.Select((s, i) => $@"\sigma_{{{i + 1}}} = {LatexFormatter.Format(s)}")), "singular values");

        var v = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                v[i, j] = vCols[j][i];
            }
        }

        var u = new Expression[m, m];
        for (int j = 0; j < rank; j++)
        {
            for (int i = 0; i < m; i++)
            {
                Expression s = Expression.Constant(Rational.Zero);
                for (int k = 0; k < n; k++)
                {
                    if (!r[i, k].IsZero)
                    {
                        s = s + Expression.Constant(r[i, k]) * vCols[j][k];
                    }
                }

                u[i, j] = Fold(s / sigmaVals[j], context);
            }
        }

        if (rank < m)
        {
            // complete U with an orthonormal basis of ker A^T (exact rational Gram-Schmidt, then normalisation)
            var at = new Rational[n, m];
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    at[j, i] = r[i, j];
                }
            }

            var basis = LinearSystems.NullSpace(Exact.ToMatrix(at), context).Select(b => b.Elements.Select(e => e.Evaluate(context)).ToArray()).ToList();
            var ortho = new List<Rational[]>();
            foreach (var b in basis)
            {
                var w = (Rational[])b.Clone();
                foreach (var q in ortho)
                {
                    var mu = Dot(b, q) / Dot(q, q);
                    for (int i = 0; i < m; i++)
                    {
                        w[i] -= mu * q[i];
                    }
                }
                ortho.Add(w);
            }
            for (int k = 0; k < ortho.Count; k++)
            {
                var root = Exact.SqrtOf(Dot(ortho[k], ortho[k]));
                for (int i = 0; i < m; i++)
                {
                    u[i, rank + k] = Fold(Expression.Constant(ortho[k][i]) / root, context);
                }
            }
            Steps.Add($"Complete U with an orthonormal basis of the null space of A^T ({m - rank} vector(s))", rule: "orthogonal complement");
        }

        var sigma = new Expression[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                sigma[i, j] = i == j ? sigmaVals[i] : Expression.Constant(Rational.Zero);
            }
        }

        return new Decompositions.SVDecomposition(new Matrix(u), new Matrix(sigma), new Matrix(v));
    }

    // a part without letters such as sqrt(-2) that has no real value
    private static bool HasNonRealConstant(Expression e)
    {
        if (e.GetVariables().Any())
        {
            return e.GetChildren().Any(HasNonRealConstant);
        }

        try
        {
            e.Evaluate(EvaluationContext.Empty);
            return false;
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException)
        {
            return true;
        }
    }

    // letters: (A^T A)^-1 A^T or A^T (A A^T)^-1 where A has full rank for general values of the real parameters
    private static Matrix<Expression> FullRankPseudoInverse(Matrix<Expression> a, EvaluationContext? context)
    {
        int m = a.Rows, n = a.Columns;
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (a[i, j].GetVariables().Contains("i") || HasNonRealConstant(a[i, j]))
                {
                    throw new NotSupportedException("The pseudo-inverse of complex entries is not implemented.");
                }
            }
        }

        var transposed = new Expression[n, m];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                transposed[j, i] = a[i, j];
            }
        }

        var t = new Matrix<Expression>(transposed);
        bool tall = m >= n;
        var gram = tall ? t * a : a * t;
        if (LinearSystems.Rank((Matrix)gram, context) < Math.Min(m, n))
        {
            throw new NotSupportedException("The pseudo-inverse of a matrix with letters needs full rank.");
        }

        var inverse = LinearSystems.Inverse(gram, context);
        var result = tall ? inverse * t : t * inverse;
        var entries = new Expression[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                entries[i, j] = Exact.Fold(result[i, j], context);
            }
        }

        Steps.Add(tall ? "A^+ = (A^T A)^-1 A^T, valid where the real parameters make det(A^T A) non-zero"
            : "A^+ = A^T (A A^T)^-1, valid where the real parameters make det(A A^T) non-zero", rule: "pseudo-inverse");
        return new Matrix<Expression>(entries);
    }

    internal static Matrix<Expression> PseudoInverse(Matrix<Expression> a, EvaluationContext? context = null)
    {
        if (!Exact.TryRationals(a, context, out var r))
        {
            return FullRankPseudoInverse(a, context);
        }

        int m = a.Rows, n = a.Columns;
        var red = (Rational[,])r.Clone();
        var (rank, pivots, _, _) = LinearSystems.Eliminate(red, n, Fields.Rationals, true, true, -1, "A", true);
        if (rank == 0)
        {
            Steps.Add("A is the zero matrix: its pseudo-inverse is the zero matrix", rule: "pseudo-inverse");
            return Exact.ToMatrix(Filled(n, m));
        }
        var c = new Rational[m, rank];
        for (int i = 0; i < m; i++)
        {
            for (int k = 0; k < rank; k++)
            {
                c[i, k] = r[i, pivots[k]];
            }
        }

        var f = new Rational[rank, n];
        for (int k = 0; k < rank; k++)
        {
            for (int j = 0; j < n; j++)
            {
                f[k, j] = red[k, j];
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Rank factorisation A = CF (pivot columns, non-zero rows of the reduced echelon form)",
                $@"C = {Exact.MatrixLatex(Exact.ToMatrix(c))},\; F = {Exact.MatrixLatex(Exact.ToMatrix(f))}", "rank factorisation");
        }

        var ct = Transpose(c);
        var ft = Transpose(f);
        var result = Mul(Mul(ft, InverseQuiet(Mul(f, ft))), Mul(InverseQuiet(Mul(ct, c)), ct));
        var matrix = Exact.ToMatrix(result);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Pseudo-inverse", $@"A^+ = F^{{\mathsf T}}(FF^{{\mathsf T}})^{{-1}}(C^{{\mathsf T}}C)^{{-1}}C^{{\mathsf T}} = {Exact.MatrixLatex(matrix)}", "pseudo-inverse");
        }

        return matrix;
    }

    private static Rational Dot(Rational[] a, Rational[] b)
    {
        var s = Rational.Zero;
        for (int i = 0; i < a.Length; i++)
        {
            s += a[i] * b[i];
        }

        return s;
    }

    private static Rational[,] Filled(int m, int n)
    {
        var z = new Rational[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                z[i, j] = Rational.Zero;
            }
        }

        return z;
    }

    private static Rational[,] Transpose(Rational[,] a)
    {
        var t = new Rational[a.GetLength(1), a.GetLength(0)];
        for (int i = 0; i < a.GetLength(0); i++)
        {
            for (int j = 0; j < a.GetLength(1); j++)
            {
                t[j, i] = a[i, j];
            }
        }

        return t;
    }

    private static Rational[,] Mul(Rational[,] a, Rational[,] b)
    {
        int m = a.GetLength(0), k = a.GetLength(1), n = b.GetLength(1);
        var c = new Rational[m, n];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var s = Rational.Zero;
                for (int t = 0; t < k; t++)
                {
                    s += a[i, t] * b[t, j];
                }

                c[i, j] = s;
            }
        }

        return c;
    }

    private static Rational[,] InverseQuiet(Rational[,] a)
    {
        int n = a.GetLength(0);
        var aug = new Rational[n, 2 * n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++) { aug[i, j] = a[i, j]; aug[i, n + j] = i == j ? Rational.One : Rational.Zero; }
        }

        LinearSystems.Eliminate(aug, n, Fields.Rationals, true, true, n, "", true);
        var inv = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                inv[i, j] = aug[i, n + j];
            }
        }

        return inv;
    }
}
