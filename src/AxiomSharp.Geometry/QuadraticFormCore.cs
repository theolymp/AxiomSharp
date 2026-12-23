using AxiomSharp.Core.Algebra;
using LA = AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Geometry;

/// <summary>Small exact linear algebra over <see cref="Rational"/> for the 2×2 … 4×4 matrices of conics and quadrics.</summary>
internal static class RationalLinear
{
    internal static Rational[,] Copy(Rational[,] m) => (Rational[,])m.Clone();

    /// <summary>Reduced row echelon form; returns the pivot columns.</summary>
    internal static List<int> Rref(Rational[,] m) => FieldMath.RowReduce(m);

    internal static int Rank(Rational[,] m) => Rref(Copy(m)).Count;

    /// <summary>Determinant by Gaussian elimination (exact).</summary>
    internal static Rational Det(Rational[,] a)
    {
        var m = Copy(a);
        int n = m.GetLength(0);
        var det = Rational.One;
        for (int c = 0; c < n; c++)
        {
            int p = -1;
            for (int i = c; i < n; i++)
            {
                if (!m[i, c].IsZero) { p = i; break; }
            }

            if (p < 0)
            {
                return Rational.Zero;
            }

            if (p != c) { for (int j = 0; j < n; j++) { (m[c, j], m[p, j]) = (m[p, j], m[c, j]); } det = -det; }
            det *= m[c, c];
            for (int i = c + 1; i < n; i++)
            {
                if (m[i, c].IsZero)
                {
                    continue;
                }

                var f = m[i, c] / m[c, c];
                for (int j = c; j < n; j++)
                {
                    m[i, j] -= f * m[c, j];
                }
            }
        }
        return det;
    }

    /// <summary>Basis of the null space $\{x : Mx = 0\}$ (one vector per free column).</summary>
    internal static List<Rational[]> NullSpace(Rational[,] a)
    {
        var m = Copy(a);
        int cols = m.GetLength(1);
        var pivots = Rref(m);
        var basis = new List<Rational[]>();
        for (int free = 0; free < cols; free++)
        {
            if (pivots.Contains(free))
            {
                continue;
            }

            var v = Zeros(cols);
            v[free] = Rational.One;
            for (int k = 0; k < pivots.Count; k++)
            {
                v[pivots[k]] = -m[k, free];
            }

            basis.Add(v);
        }
        return basis;
    }

    /// <summary>A solution of $Mx = r$ (free variables zero), or <c>null</c> if the system is inconsistent.</summary>
    internal static Rational[]? Solve(Rational[,] a, Rational[] rhs)
    {
        int rows = a.GetLength(0), cols = a.GetLength(1);
        var m = new Rational[rows, cols + 1];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                m[i, j] = a[i, j];
            }

            m[i, cols] = rhs[i];
        }
        var pivots = Rref(m);
        if (pivots.Contains(cols))
        {
            return null;
        }

        var x = Zeros(cols);
        for (int k = 0; k < pivots.Count; k++)
        {
            x[pivots[k]] = m[k, cols];
        }

        return x;
    }

    internal static Rational[] Zeros(int n)
    {
        var v = new Rational[n];
        Array.Fill(v, Rational.Zero);
        return v;
    }

    internal static Rational Dot(Rational[] u, Rational[] v)
    {
        var s = Rational.Zero;
        for (int i = 0; i < u.Length; i++)
        {
            s += u[i] * v[i];
        }

        return s;
    }

    internal static Rational[] MulVec(Rational[,] a, Rational[] v)
    {
        int n = a.GetLength(0);
        var r = Zeros(n);
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < v.Length; j++)
            {
                r[i] += a[i, j] * v[j];
            }
        }

        return r;
    }

    internal static bool IsZero(Rational[] v) => v.All(x => x.IsZero);

    /// <summary>Exact Gram-Schmidt orthogonalisation without normalisation; linearly dependent vectors are dropped.</summary>
    internal static List<Rational[]> Orthogonalize(IEnumerable<Rational[]> vectors)
    {
        var result = new List<Rational[]>();
        foreach (var v0 in vectors)
        {
            var v = (Rational[])v0.Clone();
            foreach (var u in result)
            {
                var f = Dot(v, u) / Dot(u, u);
                for (int i = 0; i < v.Length; i++)
                {
                    v[i] -= f * u[i];
                }
            }
            if (!IsZero(v))
            {
                result.Add(v);
            }
        }
        return result;
    }

    /// <summary>Square root of a non-negative rational as an expression, folded to a constant for perfect squares.</summary>
    internal static Expression SqrtOf(Rational value)
    {
        if (value.IsNegative)
        {
            throw new ArgumentException("Square root of a negative number is not real.", nameof(value));
        }

        var r = RationalMath.Sqrt(value);
        return r * r == value ? Expression.Constant(r) : Expression.Sqrt(Expression.Constant(value));
    }

    /// <summary>Square root of an expression: simplified first, folded when the radicand becomes a rational constant.</summary>
    internal static Expression SqrtOf(Expression value)
    {
        var s = value.Simplify();
        return s is ConstantExpression c && !c.Value.IsNegative ? SqrtOf(c.Value) : Expression.Sqrt(s);
    }

    internal static Expression Fold(Expression e) => e.Simplify();

    internal static string VectorLatex(IReadOnlyList<Rational> v)
        => @"\left(" + string.Join(", ", v.Select(LatexFormatter.Format)) + @"\right)";

    internal static string MatrixLatex(Rational[,] m)
    {
        var rows = new List<string>();
        for (int i = 0; i < m.GetLength(0); i++)
        {
            rows.Add(string.Join(" & ", Enumerable.Range(0, m.GetLength(1)).Select(j => LatexFormatter.Format(m[i, j]))));
        }

        return @"\begin{pmatrix}" + string.Join(@" \\ ", rows) + @"\end{pmatrix}";
    }
}

/// <summary>
/// One principal axis: eigenvalue (exact constant or closed form) and an unnormalised direction. <see cref="Direction"/> is exact for a
/// rational eigenvalue and an approximation otherwise; the exact data are $\lambda$ and the eigenvector $\mathbf v$ over the field
/// $K$ of <see cref="Embedding"/>.
/// </summary>
internal sealed record PrincipalAxis(Expression Eigenvalue, Rational Approx, bool IsExact, Rational[] Direction)
{
    /// <summary>The field $K \ni \lambda$ and its embedding; <c>null</c> for an approximate eigenvalue.</summary>
    internal FieldEmbedding? Embedding { get; init; }
    /// <summary>$\lambda$ as an element of $K$.</summary>
    internal NumberFieldElement Lambda { get; init; }
    /// <summary>The eigenvector $\mathbf v \in K^n$ (<c>null</c> for an approximate eigenvalue).</summary>
    internal NumberFieldElement[]? Vector { get; init; }
    /// <summary>True if the eigenvalue is rational.</summary>
    internal bool IsRational => Embedding is { IsRational: true };

    /// <summary>The components of $\mathbf v$ as exact expressions (the approximate direction without exact data).</summary>
    internal ImmutableArray<Expression> VectorExpressions()
        => Vector is { } v && Embedding is { } e ? [.. v.Select(e.ToExpression)] : [.. Direction.Select(x => (Expression)Expression.Constant(x))];

    /// <summary>The axis with the opposite direction.</summary>
    internal PrincipalAxis Flipped() => this with { Direction = [.. Direction.Select(x => -x)], Vector = Vector?.Select(x => -x).ToArray() };

    /// <summary>An axis of a rational eigenvalue with a rational direction.</summary>
    internal static PrincipalAxis OfRational(Rational lambda, Rational[] direction)
    {
        var q = FieldEmbedding.Rationals;
        return new PrincipalAxis(Expression.Constant(lambda), lambda, true, direction) { Embedding = q, Lambda = q.Of(lambda), Vector = [.. direction.Select(q.Of)] };
    }
}

/// <summary>
/// Exact analysis of $Q(\mathbf x) = \mathbf x^{\mathsf T} A \mathbf x + 2\mathbf b^{\mathsf T}\mathbf x + c$ in two or three variables:
/// ranks, invariants, eigenvalue signs (Descartes' rule on the characteristic polynomial, exact because a symmetric matrix has only
/// real eigenvalues), centre or vertex (exact rational), and the principal axes (via the eigen routine of the LinearAlgebra module).
/// </summary>
internal sealed class QuadraticFormCore
{
    internal int N { get; }
    internal Rational[,] A { get; }
    internal Rational[] B { get; }
    internal Rational C { get; }
    internal bool Negated { get; }
    internal int Rank { get; }
    internal int ExtendedRank { get; }
    internal Rational Det { get; }
    internal Rational ExtendedDet { get; }
    internal Rational[] CharacteristicCoefficients { get; }
    internal int Positive { get; }
    internal int Negative { get; }
    /// <summary>Particular point: the centre (if $A\mathbf x = -\mathbf b$ is consistent) or the vertex (otherwise).</summary>
    internal Rational[] Origin { get; }
    internal bool HasCenter { get; }
    /// <summary>$k = Q(\text{centre})$ for central forms.</summary>
    internal Rational CenterConstant { get; }
    /// <summary>Component of $\mathbf b$ in the null space of $A$ (zero for central forms).</summary>
    internal Rational[] KernelPart { get; }
    internal Rational KernelSquared { get; }

    /// <param name="a">Symmetric matrix of the quadratic part.</param>
    /// <param name="b">Half the coefficients of the linear part.</param>
    /// <param name="c">Constant.</param>
    /// <param name="what">"conic" or "quadric" for messages.</param>
    internal QuadraticFormCore(Rational[,] a, Rational[] b, Rational c, string what)
    {
        N = b.Length;
        int n = N;
        var rank = RationalLinear.Rank(a);
        if (rank == 0)
        {
            throw new ArgumentException($"The equation has no quadratic terms, so it is not a {what}.");
        }

        var cp = CharPoly(a);
        int pos = SignChanges(cp), neg = rank - pos;
        Negated = neg > pos;
        if (Negated)
        {
            a = Scale(a, Rational.NegativeOne);
            b = b.Select(x => -x).ToArray();
            c = -c;
            (pos, neg) = (neg, pos);
            cp = CharPoly(a);
        }
        A = a; B = b; C = c;
        Rank = rank;
        Positive = pos; Negative = neg;
        CharacteristicCoefficients = cp;
        Det = RationalLinear.Det(a);
        var ext = Extended(a, b, c);
        ExtendedRank = RationalLinear.Rank(ext);
        ExtendedDet = RationalLinear.Det(ext);

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Matrix of the quadratic form and extended matrix",
                $@"A = {RationalLinear.MatrixLatex(A)},\quad \hat A = {RationalLinear.MatrixLatex(ext)}", "matrix form x^T A x + 2 b^T x + c");
            if (Negated)
            {
                Steps.Add("More negative than positive eigenvalues: multiply the equation by -1 (same point set)");
            }

            Steps.AddFormula("Ranks and determinants (invariant under rotation and translation)",
                $@"\operatorname{{rank}} A = {Rank},\ \operatorname{{rank}} \hat A = {ExtendedRank},\ \det A = {LatexFormatter.Format(Det)},\ \det \hat A = {LatexFormatter.Format(ExtendedDet)}",
                "invariants");
            Steps.AddFormula("Characteristic polynomial; all roots are real, so Descartes' rule counts them exactly",
                $@"\det(\lambda I - A) = {PolyLatex(cp)}:\ {Positive}\text{{ positive}},\ {Negative}\text{{ negative}},\ {n - Rank}\text{{ zero eigenvalues}}",
                "Descartes' rule of signs");
        }

        // null space of A (orthogonal basis) and decomposition b = b_range + b_ker
        var kernel = RationalLinear.Orthogonalize(RationalLinear.NullSpace(A));
        var bKer = RationalLinear.Zeros(n);
        foreach (var k in kernel)
        {
            var f = RationalLinear.Dot(B, k) / RationalLinear.Dot(k, k);
            for (int i = 0; i < n; i++)
            {
                bKer[i] += f * k[i];
            }
        }
        var bRange = B.Select((x, i) => x - bKer[i]).ToArray();
        var x0 = RationalLinear.Solve(A, bRange.Select(x => -x).ToArray())
                 ?? throw new InvalidOperationException("A x = -b_range must be consistent.");
        foreach (var k in kernel)
        {
            var f = RationalLinear.Dot(x0, k) / RationalLinear.Dot(k, k);
            for (int i = 0; i < n; i++)
            {
                x0[i] -= f * k[i];
            }
        }
        KernelPart = bKer;
        KernelSquared = RationalLinear.Dot(bKer, bKer);
        var k0 = C + RationalLinear.Dot(B, x0);
        if (KernelSquared.IsZero)
        {
            HasCenter = true;
            Origin = x0;
            CenterConstant = k0;
            if (Steps.IsRecording)
            {
                Steps.AddFormula(Rank == n ? "Centre: solve A x = -b" : "Centre (the point of the centre set closest to the origin): solve A x = -b",
                    $@"\mathbf x_0 = {RationalLinear.VectorLatex(x0)},\quad k = Q(\mathbf x_0) = c + \mathbf b^{{\mathsf T}}\mathbf x_0 = {LatexFormatter.Format(k0)}",
                    "completing the square");
            }
        }
        else
        {
            var s = -k0 / (2 * KernelSquared);
            Origin = x0.Select((x, i) => x + s * bKer[i]).ToArray();
            CenterConstant = Rational.Zero;
            if (Steps.IsRecording)
            {
                Steps.AddFormula("No centre (A x = -b inconsistent): vertex from the null-space part of b",
                    $@"\mathbf b_{{\ker}} = {RationalLinear.VectorLatex(bKer)},\ \lVert\mathbf b_{{\ker}}\rVert^2 = {LatexFormatter.Format(KernelSquared)},\ \mathbf x_V = {RationalLinear.VectorLatex(Origin)}",
                    "vertex");
            }
        }
    }

    internal static Rational[,] Extended(Rational[,] a, Rational[] b, Rational c)
    {
        int n = b.Length;
        var m = new Rational[n + 1, n + 1];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = a[i, j];
            }

            m[i, n] = b[i];
            m[n, i] = b[i];
        }
        m[n, n] = c;
        return m;
    }

    private static Rational[,] Scale(Rational[,] a, Rational f)
    {
        var m = RationalLinear.Copy(a);
        for (int i = 0; i < m.GetLength(0); i++)
        {
            for (int j = 0; j < m.GetLength(1); j++)
            {
                m[i, j] *= f;
            }
        }

        return m;
    }

    /// <summary>Coefficients $c_0, \dots, c_n$ of $\det(\lambda I - A)$ via the principal-minor sums $E_k$.</summary>
    internal static Rational[] CharPoly(Rational[,] a)
    {
        int n = a.GetLength(0);
        var c = RationalLinear.Zeros(n + 1);
        c[n] = Rational.One;
        for (int k = 1; k <= n; k++)
        {
            // E_k = sum of principal k×k minors
            var e = Rational.Zero;
            foreach (var idx in Subsets(n, k))
            {
                var m = new Rational[k, k];
                for (int i = 0; i < k; i++)
                {
                    for (int j = 0; j < k; j++)
                    {
                        m[i, j] = a[idx[i], idx[j]];
                    }
                }

                e += RationalLinear.Det(m);
            }
            c[n - k] = (k % 2 == 0 ? e : -e);
        }
        return c;
    }

    /// <summary>Sum of the principal $k\times k$ minors of a square matrix.</summary>
    internal static Rational PrincipalMinorSum(Rational[,] a, int k)
    {
        var cp = CharPoly(a);
        int n = a.GetLength(0);
        return k % 2 == 0 ? cp[n - k] : -cp[n - k];
    }

    private static IEnumerable<int[]> Subsets(int n, int k)
    {
        for (int mask = 0; mask < 1 << n; mask++)
        {
            if (System.Numerics.BitOperations.PopCount((uint)mask) == k)
            {
                yield return Enumerable.Range(0, n).Where(i => (mask & (1 << i)) != 0).ToArray();
            }
        }
    }

    /// <summary>Number of sign changes of the non-zero coefficients.</summary>
    private static int SignChanges(Rational[] c)
    {
        int changes = 0, last = 0;
        for (int i = c.Length - 1; i >= 0; i--)
        {
            if (c[i].IsZero)
            {
                continue;
            }

            int s = c[i].IsPositive ? 1 : -1;
            if (last != 0 && s != last)
            {
                changes++;
            }

            last = s;
        }
        return changes;
    }

    private static string PolyLatex(Rational[] c)
    {
        var parts = new List<string>();
        for (int i = c.Length - 1; i >= 0; i--)
        {
            if (c[i].IsZero)
            {
                continue;
            }

            var abs = Rational.Abs(c[i]);
            var term = i == 0 ? LatexFormatter.Format(abs)
                : (abs.IsOne ? "" : LatexFormatter.Format(abs)) + (i == 1 ? @"\lambda" : $@"\lambda^{{{i}}}");
            parts.Add(parts.Count == 0 ? (c[i].IsNegative ? "-" : "") + term : (c[i].IsNegative ? " - " : " + ") + term);
        }
        return string.Concat(parts);
    }

    /// <summary>True if $A = \mu I$ (all eigenvalues equal).</summary>
    internal bool IsScalarMatrix()
    {
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j < N; j++)
            {
                if (i != j ? !A[i, j].IsZero : A[i, i] != A[0, 0])
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Principal axes in the output order: non-zero eigenvalues first (positive coefficients of the normalised form first,
    /// larger semi-axis first), then the zero eigenvalues; for forms without centre the last axis points along
    /// $-\mathbf b_{\ker}$ (the direction in which the surface opens). The frame is right-handed.
    /// </summary>
    internal List<PrincipalAxis> PrincipalAxes(EvaluationContext context)
    {
        int n = N;
        var m = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = Expression.Constant(A[i, j]);
            }
        }

        LA.EigenSystem eig;
        using (Steps.Section("Eigenvalues and eigenvectors of A"))
        {
            eig = LA.Spectral.Eigen(new LA.Matrix(m), context);
        }

        // exact rational eigenvalues: orthogonal basis per eigenspace (null space of A - λI); the zero eigenspace starts with b_ker.
        // Irrational eigenvalues are simple (their conjugates are eigenvalues too) and are kept exactly in K = Q(sqrt d) or Q(θ).
        var axes = new List<PrincipalAxis>();
        var quadratic = new Dictionary<Rational, FieldEmbedding>();
        foreach (var e in eig.Eigenvalues)
        {
            if (e.Exact is { IsRational: true } z)
            {
                var lambda = z.A;
                var shifted = RationalLinear.Copy(A);
                for (int i = 0; i < n; i++)
                {
                    shifted[i, i] -= lambda;
                }

                var basis = RationalLinear.NullSpace(shifted);
                if (lambda.IsZero && !HasCenter)
                {
                    basis.Insert(0, KernelPart.Select(x => -x).ToArray());
                }

                foreach (var v in RationalLinear.Orthogonalize(basis))
                {
                    axes.Add(PrincipalAxis.OfRational(lambda, v));
                }
            }
            else if (e.Exact is { IsReal: true } q && e.ExactEigenvectors.Length == 1)
            {
                if (!quadratic.TryGetValue(q.D, out var field))
                {
                    quadratic[q.D] = field = FieldEmbedding.Quadratic(q.D);
                }

                var v = e.ExactEigenvectors[0].Select(field.Of).ToArray();
                axes.Add(new PrincipalAxis(q.ToExpression(), field.Approximate(field.Of(q)), true, [.. v.Select(x => field.Approximate(x))])
                { Embedding = field, Lambda = field.Of(q), Vector = v });
            }
            else if (e is { Field: { } k, IsClosedForm: true, FieldEigenvectors.Length: 1 } && e.Approximation.Im.IsZero)
            {
                var field = FieldEmbedding.AtRoot(k, e.Value, e.Approximation.Re);
                var v = e.FieldEigenvectors[0].ToArray();
                axes.Add(new PrincipalAxis(e.Value, e.Approximation.Re, true, [.. v.Select(x => field.Approximate(x))])
                { Embedding = field, Lambda = k.Generator, Vector = v });
            }
            else
            {
                // fallback (not reached for symmetric 2×2 and 3×3 matrices): approximate eigenvalue and direction
                for (int j = 0; j < e.AlgebraicMultiplicity; j++)
                {
                    axes.Add(new PrincipalAxis(e.Value, e.Approximation.Re, false,
                        [.. Enumerable.Range(0, n).Select(i => e.Eigenvectors[Math.Min(j, e.Eigenvectors.Length - 1)][i].Evaluate(context))]));
                }
            }
        }

        var nonzero = axes.Where(a => !(a.IsRational && a.Approx.IsZero)).ToList();
        var zero = axes.Where(a => a.IsRational && a.Approx.IsZero).ToList();
        var k0 = CenterConstant;
        if (HasCenter && !k0.IsZero)
        {
            // coefficient alpha = -λ/k of the form sum alpha_i X_i^2 = 1: positives first, ascending (largest semi-axis first)
            nonzero = [.. nonzero.OrderBy(a => -a.Approx / k0 > 0 ? 0 : 1).ThenBy(a => Rational.Abs(a.Approx))];
        }
        else
        {
            nonzero = [.. nonzero.OrderBy(a => a.Approx.IsPositive ? 0 : 1).ThenBy(a => Rational.Abs(a.Approx))];
        }
        if (!HasCenter)
        {
            // opening direction (first vector of the zero group) goes last
            var open = zero[0];
            zero = [.. zero.Skip(1), open];
        }
        var ordered = nonzero.Concat(zero).ToList();

        if (n >= 2 && DirectionDeterminant(ordered) < 0)
        {
            ordered[0] = ordered[0].Flipped();
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Principal axes (orthogonal eigenvectors, right-handed order)",
                string.Join(@",\; ", ordered.Select((a, i) => $@"\lambda_{{{i + 1}}} = {a.Eigenvalue.ToLatex()}:\ \mathbf v_{{{i + 1}}} = \left({string.Join(", ", a.VectorExpressions().Select(x => x.ToLatex()))}\right)")),
                "spectral theorem", approximate: ordered.Any(a => !a.IsExact));
        }

        return ordered;
    }

    private static Rational DirectionDeterminant(List<PrincipalAxis> axes)
    {
        int n = axes.Count;
        var m = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                m[i, j] = axes[j].Direction[i];
            }
        }

        return RationalLinear.Det(m);
    }

    /// <summary>
    /// Unit vector $\mathbf v / \lVert\mathbf v\rVert$ as expressions: for a rational eigenvalue the square root is folded for perfect
    /// squares; otherwise $\lVert\mathbf v\rVert^2 \in K$ and its root is denested where possible.
    /// </summary>
    internal static ImmutableArray<Expression> Unit(PrincipalAxis axis, EvaluationContext context)
    {
        var v = axis.Direction;
        if (axis is { IsRational: false, Embedding: { } field, Vector: { } w })
        {
            var norm = field.Sqrt(field.Dot(w, w));
            return [.. w.Select(x => x.IsZero ? Expression.Constant(Rational.Zero) : (field.ToExpression(x) / norm).Simplify())];
        }
        var sq = RationalLinear.Dot(v, v);
        var r = RationalMath.Sqrt(sq, context.Digits);
        if (r * r == sq || !axis.IsExact)
        {
            return [.. v.Select(x => (Expression)Expression.Constant(x / r))];
        }

        var root = Expression.Sqrt(Expression.Constant(sq));
        return [.. v.Select(x => x.IsZero ? Expression.Constant(Rational.Zero) : (Expression.Constant(x) / root).Simplify())];
    }
}
