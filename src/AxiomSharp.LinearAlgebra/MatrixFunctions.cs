using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.LinearAlgebra;


/// <summary>
/// Functions of matrices through the Jordan normal form: the matrix exponential $e^{At}$ in closed form and the solution of
/// linear systems of differential equations $x' = Ax$, $x(0) = x_0$.
/// </summary>
/// <remarks>
/// With $A = PJP^{-1}$ and a Jordan block $J_k(\lambda) = \lambda I + N$ ($N$ nilpotent, $N^k = 0$, $\lambda I$ and $N$ commute)
/// $$ e^{J_k(\lambda)t} = e^{\lambda t}\sum_{j=0}^{k-1}\frac{t^j}{j!}N^j, \qquad e^{At} = P\,e^{Jt}P^{-1} . $$
/// Collecting the blocks of one eigenvalue gives $e^{At} = \sum_\lambda e^{\lambda t}\sum_{j=0}^{m_\lambda-1}\frac{t^j}{j!}(A-\lambda I)^j\Pi_\lambda$,
/// where $\Pi_\lambda$ is the projection onto the generalised eigenspace $\ker(A - \lambda I)^{m_\lambda}$ along
/// $\operatorname{im}(A - \lambda I)^{m_\lambda}$ (the part of $P e^{Jt} P^{-1}$ that belongs to the blocks of $\lambda$). Each term is
/// computed exactly in the field $\mathbb{Q}(\sqrt d, i)$ of $\lambda$. For a real matrix the terms of $\lambda = \alpha + i\beta$ and
/// $\bar\lambda$ are conjugate, and their sum is real: $2e^{\alpha t}\left(\operatorname{Re}c\,\cos\beta t - \operatorname{Im}c\,\sin\beta t\right)$.
/// </remarks>
public static partial class MatrixFunctions
{
    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Exp(Matrix a, Expression t, EvaluationContext? context = null) => (Matrix)Exp((Matrix<Expression>)a, t, context);

    /// <summary>
    /// The matrix exponential $e^{At} = \sum_{k\ge 0} \frac{t^k}{k!}A^k$ in closed form (entries are sums of
    /// $t^j e^{\alpha t}$, $t^j e^{\alpha t}\cos\beta t$ and $t^j e^{\alpha t}\sin\beta t$ with exact coefficients).
    /// </summary>
    /// <param name="a">Square matrix with rational entries. Eigenvalues in fields $\mathbb{Q}(\sqrt d, i)$ give exact coefficients; the
    /// terms of other eigenvalues (roots of irreducible factors of higher degree) have approximate $\lambda$ and coefficients
    /// accurate to <c>context.Digits</c> decimals.</param>
    /// <param name="t">The parameter $t$ (usually a variable).</param>
    /// <param name="context">Variable values for the entries.</param>
    /// <exception cref="NotSupportedException">An entry is not rational.</exception>
    public static Matrix<Expression> Exp(Matrix<Expression> a, Expression t, EvaluationContext? context = null)
    {
        if (!a.IsSquare || !Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("The matrix exponential needs a square matrix with rational entries.");
        }

        int n = a.Rows;
        var ctx = context ?? EvaluationContext.Empty;
        var sys = Spectral.Eigen(r, ctx);

        var terms = new List<Expression>[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                terms[i, j] = [];
            }
        }

        foreach (var (z, m, parts) in SpectralCoefficients(r, sys, ctx.Digits))
        {
            using (Steps.Section($"Eigenvalue lambda = {z.ToLatex()} (multiplicity {m})"))
            {
                var factorial = Rational.One;
                for (int k = 0; k < parts.Count; k++)
                {
                    if (k > 0)
                    {
                        factorial *= k;
                    }

                    var c = parts[k];
                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            if (!c[i, j].IsZero)
                            {
                                terms[i, j].Add(Term((Rational.One / factorial) * c[i, j], z, k, t));
                            }
                        }
                    }

                    if (Steps.IsRecording)
                    {
                        Steps.AddFormula($"Coefficient of t^{k} e^(lambda t)",
                            $@"\frac{{1}}{{{k}!}}(A - \lambda I)^{{{k}}}\Pi_\lambda = {AlgebraicMatrices.MatrixLatex(c)}", "matrix exponential");
                    }
                }
            }
        }
        var result = new Expression[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                result[i, j] = terms[i, j].Count == 0 ? Expression.Constant(Rational.Zero) : terms[i, j].Aggregate((x, y) => x + y).Simplify();
            }
        }

        var exp = new Matrix(result);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Matrix exponential", $@"e^{{At}} = {Exact.MatrixLatex(exp)}", "matrix exponential");
        }

        return exp;
    }

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Exp(Matrix a, EvaluationContext? context = null) => (Matrix)Exp((Matrix<Expression>)a, context);

    /// <summary>$e^{A}$ (the matrix exponential at $t = 1$).</summary>
    public static Matrix<Expression> Exp(Matrix<Expression> a, EvaluationContext? context = null) => Exp(a, Expression.Constant(Rational.One), context);

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Vector SolveLinearOde(Matrix a, Vector x0, Expression t, EvaluationContext? context = null) => SolveLinearOde((Matrix<Expression>)a, x0, t, context);

    /// <summary>
    /// Solution $x(t) = e^{At}x_0$ of the linear system of differential equations $x'(t) = Ax(t)$ with $x(0) = x_0$
    /// (unique, since the right-hand side is Lipschitz continuous).
    /// </summary>
    public static Vector SolveLinearOde(Matrix<Expression> a, Vector x0, Expression t, EvaluationContext? context = null)
    {
        if (x0.Dimension != a.Rows)
        {
            throw new ArgumentException("The initial value has the wrong dimension.", nameof(x0));
        }

        var e = Exp(a, t, context);
        var x = new Expression[a.Rows];
        for (int i = 0; i < a.Rows; i++)
        {
            Expression s = Expression.Constant(Rational.Zero);
            for (int j = 0; j < a.Columns; j++)
            {
                if (!Exact.IsZero(x0[j], context))
                {
                    s = s + e[i, j] * x0[j];
                }
            }

            x[i] = s.Simplify();
        }
        var result = new Vector(x);
        Steps.AddFormula("Solution of x' = Ax, x(0) = x_0", $@"x(t) = e^{{At}}x_0 = {Exact.MatrixLatex(a.Rows, 1, (i, _) => LatexFormatter.Format(x[i]), -1)}", "matrix exponential");
        return result;
    }

    /// <summary>
    /// For every eigenvalue $\lambda$ with $\operatorname{Im}\lambda \ge 0$ (the conjugate is handled together with it) the matrices
    /// $(A - \lambda I)^k\Pi_\lambda$, $k = 0, 1, \dots$, where $\Pi_\lambda$ is the spectral projection onto the generalised eigenspace.
    /// For an exact $\lambda \in \mathbb{Q}(\sqrt d, i)$ they are exact; for a root $\rho$ of an irreducible factor $f$ of higher degree they
    /// are computed exactly over $K = \mathbb{Q}(\theta) = \mathbb{Q}[x]/(f)$, mapped to $\rho$ by $\theta \mapsto \rho$ and rounded to
    /// <paramref name="digits"/> decimals (together with the approximate $\rho$ itself).
    /// </summary>
    internal static List<(AlgebraicNumber Lambda, int Multiplicity, List<AlgebraicNumber[,]> Parts)> SpectralCoefficients(
        Rational[,] r, EigenSystem sys, int digits)
    {
        int n = r.GetLength(0);
        var result = new List<(AlgebraicNumber, int, List<AlgebraicNumber[,]>)>();
        var cache = new Dictionary<FactorPower<Polynomial<Rational>>, List<NumberFieldElement[,]>>(ReferenceEqualityComparer.Instance);
        foreach (var e in sys.Eigenvalues)
        {
            int m = e.AlgebraicMultiplicity;
            if (e.Exact is { } z)
            {
                if (z.ImaginarySign < 0)
                {
                    continue;
                }

                var parts = FieldMatrices.NilpotentParts(AlgebraicMatrices.Shift(r, z), m, Fields.Algebraic);
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Projection onto the generalised eigenspace of lambda = {z.ToLatex()}",
                        $@"\Pi_\lambda = {AlgebraicMatrices.MatrixLatex(parts[0])}", "spectral projection");
                }

                result.Add((z, m, parts));
                continue;
            }
            if (e.Approximation.Im.IsNegative)
            {
                continue;
            }

            var factor = e.Factor;
            var field = factor is null ? null : Spectral.FactorField(factor);
            if (field is null)
            {
                throw new NotSupportedException("An approximate eigenvalue of a factor not proven irreducible over Q is not supported.");
            }

            if (!cache.TryGetValue(factor!, out var exactParts))
            {
                var fk = Fields.Of(field);
                using (Steps.Section("Spectral projection over Q(theta), theta a root of the irreducible factor"))
                {
                    exactParts = FieldMatrices.NilpotentParts(FieldMatrices.Shift(r, field.Generator, field.FromRational, fk), m, fk);
                }

                cache[factor!] = exactParts;
            }
            var rho = e.Approximation;
            var approx = exactParts.Select(c =>
            {
                var a = new AlgebraicNumber[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        var v = c[i, j].Evaluate(rho);
                        a[i, j] = AlgebraicNumber.Gaussian(RationalMath.Round(v.Re, digits), RationalMath.Round(v.Im, digits));
                    }
                }

                return a;
            }).ToList();
            Steps.Add($"Approximate eigenvalue {e.Value}: exact coefficients over Q(theta) evaluated at the root", rule: "spectral projection");
            result.Add((AlgebraicNumber.Of(rho), m, approx));
        }
        return result;
    }

    /// <summary>
    /// $c\,t^k e^{\lambda t}$ for real $\lambda$; for $\lambda = \alpha + i\beta$ with $\beta &gt; 0$ the real sum with the conjugate term,
    /// $2t^k e^{\alpha t}(\operatorname{Re}c\cos\beta t - \operatorname{Im}c\sin\beta t)$.
    /// </summary>
    private static Expression Term(AlgebraicNumber c, AlgebraicNumber lambda, int k, Expression t)
    {
        Expression? power = k == 0 ? null : k == 1 ? t : Expression.Pow(t, Expression.Constant(new Rational(k)));
        Expression? exp(AlgebraicNumber alpha) => alpha.IsZero ? null : Expression.Exp(alpha == AlgebraicNumber.One ? t : alpha.ToExpression() * t);
        if (lambda.IsReal)
        {
            return Combine(c.ToExpression(), power, exp(lambda));
        }

        var re = lambda.Re;
        var beta = lambda.Im.ToExpression();
        Expression? osc = null;
        if (!c.Re.IsZero)
        {
            osc = (new Rational(2) * c.Re).ToExpression() * Expression.Cos(beta * t);
        }

        if (!c.Im.IsZero)
        {
            var sin = (new Rational(2) * c.Im).ToExpression() * Expression.Sin(beta * t);
            osc = osc is null ? -sin : osc - sin;
        }
        return Combine(osc!, power, exp(re));
    }

    private static Expression Combine(Expression coefficient, Expression? power, Expression? exp)
    {
        var x = coefficient;
        if (power is not null)
        {
            x = x * power;
        }

        if (exp is not null)
        {
            x = x * exp;
        }

        return x;
    }
}
