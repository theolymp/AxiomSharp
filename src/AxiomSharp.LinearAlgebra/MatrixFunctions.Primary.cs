using System.Numerics;

namespace AxiomSharp.LinearAlgebra;


/// <summary>
/// Primary matrix functions $f(A)$ other than the exponential: $\sin At$, $\cos At$, rational powers $A^r$ (in particular the
/// principal square root) and the principal logarithm.
/// </summary>
/// <remarks>
/// For a function $f$ that is analytic at every eigenvalue, $f(A)$ is defined through the Jordan form: on a block
/// $J_k(\lambda) = \lambda I + N$ the Taylor series of $f$ around $\lambda$ terminates,
/// $$ f(J_k(\lambda)) = \sum_{j=0}^{k-1} \frac{f^{(j)}(\lambda)}{j!} N^j, $$
/// and collecting the blocks of each eigenvalue gives
/// $$ f(A) = \sum_\lambda \sum_{j=0}^{m_\lambda - 1} \frac{f^{(j)}(\lambda)}{j!}(A - \lambda I)^j\,\Pi_\lambda $$
/// with the spectral projections $\Pi_\lambda$ (see <see cref="Exp(Matrix, Expression, EvaluationContext?)"/>). $f(A)$ is a
/// polynomial in $A$, so it commutes with $A$, and the rules of $f$ carry over: $\sin^2 At + \cos^2 At = I$,
/// $(A^{1/2})^2 = A$, $e^{\log A} = A$. For a real matrix the terms of $\lambda$ and $\bar\lambda$ are conjugate and add up to
/// $2\operatorname{Re}\bigl(c\,f^{(j)}(\lambda)/j!\bigr)$, so the result is real. The coefficients $c$ are exact in the field
/// $\mathbb{Q}(\sqrt d, i)$ of the eigenvalue; the values $f^{(j)}(\lambda)$ are closed-form expressions.
/// </remarks>
public static partial class MatrixFunctions
{
    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Sin(Matrix a, Expression t, EvaluationContext? context = null) => (Matrix)Sin((Matrix<Expression>)a, t, context);

    /// <summary>
    /// $\sin(At) = \sum_{k \ge 0} (-1)^k \frac{t^{2k+1}}{(2k+1)!} A^{2k+1}$ in closed form, through the Jordan form.
    /// </summary>
    /// <remarks>
    /// $\frac{d^j}{d\lambda^j}\sin\lambda t = t^j \sin(\lambda t + j\pi/2)$; for $\lambda = \alpha + i\beta$
    /// $\sin\lambda t = \sin\alpha t\cosh\beta t + i\cos\alpha t\sinh\beta t$ and
    /// $\cos\lambda t = \cos\alpha t\cosh\beta t - i\sin\alpha t\sinh\beta t$.
    /// </remarks>
    /// <exception cref="NotSupportedException">The matrix is not square and rational.</exception>
    public static Matrix<Expression> Sin(Matrix<Expression> a, Expression t, EvaluationContext? context = null) =>
        Primary(a, @"\sin(At)", (z, k) => TrigDerivative(true, z, k, t), context);

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Sin(Matrix a, EvaluationContext? context = null) => (Matrix)Sin((Matrix<Expression>)a, context);

    /// <summary>$\sin A$ (<see cref="Sin(Matrix, Expression, EvaluationContext?)"/> at $t = 1$).</summary>
    public static Matrix<Expression> Sin(Matrix<Expression> a, EvaluationContext? context = null) => Sin(a, Expression.Constant(Rational.One), context);

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Cos(Matrix a, Expression t, EvaluationContext? context = null) => (Matrix)Cos((Matrix<Expression>)a, t, context);

    /// <summary>
    /// $\cos(At) = \sum_{k \ge 0} (-1)^k \frac{t^{2k}}{(2k)!} A^{2k}$ in closed form, through the Jordan form
    /// ($\frac{d^j}{d\lambda^j}\cos\lambda t = t^j\cos(\lambda t + j\pi/2)$). It solves $X'' = -A^2X$ with $X(0) = I$, $X'(0) = 0$.
    /// </summary>
    /// <exception cref="NotSupportedException">The matrix is not square and rational.</exception>
    public static Matrix<Expression> Cos(Matrix<Expression> a, Expression t, EvaluationContext? context = null) =>
        Primary(a, @"\cos(At)", (z, k) => TrigDerivative(false, z, k, t), context);

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Cos(Matrix a, EvaluationContext? context = null) => (Matrix)Cos((Matrix<Expression>)a, context);

    /// <summary>$\cos A$ (<see cref="Cos(Matrix, Expression, EvaluationContext?)"/> at $t = 1$).</summary>
    public static Matrix<Expression> Cos(Matrix<Expression> a, EvaluationContext? context = null) => Cos(a, Expression.Constant(Rational.One), context);

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Sqrt(Matrix a, EvaluationContext? context = null) => (Matrix)Sqrt((Matrix<Expression>)a, context);

    /// <summary>
    /// The principal square root $A^{1/2}$: the unique square root whose eigenvalues have positive real part
    /// (or are $0$). Equivalent to <see cref="Power(Matrix, Rational, EvaluationContext?)"/> with $r = 1/2$.
    /// </summary>
    /// <exception cref="ArgumentException">A negative real eigenvalue, or the eigenvalue $0$ in a Jordan block of size $\ge 2$
    /// (then no primary square root exists).</exception>
    public static Matrix<Expression> Sqrt(Matrix<Expression> a, EvaluationContext? context = null) => Power(a, new Rational(1, 2), context);

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Power(Matrix a, Rational r, EvaluationContext? context = null) => (Matrix)Power((Matrix<Expression>)a, r, context);

    /// <summary>
    /// The principal power $A^r = e^{r\log A}$ for a rational exponent $r$ (for an integer $r$ this is the ordinary power).
    /// </summary>
    /// <remarks>
    /// $\frac{1}{j!}\frac{d^j}{d\lambda^j}\lambda^r = \binom{r}{j}\lambda^{r-j}$ with the generalised binomial coefficient
    /// $\binom{r}{j} = r(r-1)\cdots(r-j+1)/j!$. The principal value of $\lambda^r$ for $\lambda = \alpha + i\beta$ is
    /// $\lvert\lambda\rvert^r(\cos r\varphi + i\sin r\varphi)$ with $\varphi = \arg\lambda \in (-\pi, \pi)$; for $r = \tfrac12$ the closed form
    /// $\sqrt\lambda = \sqrt{(\lvert\lambda\rvert + \alpha)/2} + i\operatorname{sgn}\beta\,\sqrt{(\lvert\lambda\rvert - \alpha)/2}$ is used.
    /// An eigenvalue $0$ contributes $0$ as long as the exponents $r - j$ that occur are positive.
    /// </remarks>
    /// <exception cref="ArgumentException">A negative real eigenvalue and a non-integer $r$ (the principal power is not real),
    /// an eigenvalue $0$ with $r &lt; 0$, or an eigenvalue $0$ whose Jordan block needs a derivative of order $j \ge r$ with
    /// $r - j \notin \mathbb{N}$.</exception>
    public static Matrix<Expression> Power(Matrix<Expression> a, Rational r, EvaluationContext? context = null)
    {
        if (r.IsInteger && BigInteger.Abs(r.Numerator) <= int.MaxValue)
        {
            // integer exponent: exact repeated squaring (through the inverse for r < 0), no eigenvalues needed
            if (!a.IsSquare || !Exact.TryRationals(a, context, out var q))
            {
                throw new NotSupportedException("Matrix functions need a square matrix with rational entries.");
            }

            var power = MatrixOperations.Power(Exact.ToMatrix(q), (int)r.Numerator);
            var folded = new Expression[power.Rows, power.Columns];
            for (int i = 0; i < power.Rows; i++)
            {
                for (int j = 0; j < power.Columns; j++)
                {
                    folded[i, j] = Exact.Fold(power[i, j], context);
                }
            }

            return new Matrix(folded);
        }
        return Primary(a, $@"A^{{{LatexFormatter.Format(r)}}}", (z, k) => PowerDerivative(z, k, r), context);
    }

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Log(Matrix a, EvaluationContext? context = null) => (Matrix)Log((Matrix<Expression>)a, context);

    /// <summary>
    /// The principal logarithm $\log A$: the unique real logarithm whose eigenvalues have imaginary parts in $(-\pi, \pi)$, so that
    /// $e^{\log A} = A$. For $\lVert A - I\rVert &lt; 1$ it equals $\sum_{k \ge 1} (-1)^{k+1}(A - I)^k/k$.
    /// </summary>
    /// <remarks>
    /// $\frac{1}{j!}\frac{d^j}{d\lambda^j}\log\lambda = \frac{(-1)^{j-1}}{j\,\lambda^j}$ for $j \ge 1$ (exact in the field of $\lambda$) and
    /// $\log\lambda = \tfrac12\log\lvert\lambda\rvert^2 + i\arg\lambda$ with
    /// $\arg(\alpha + i\beta) = \frac\pi2 - \arctan\frac\alpha\beta$ for $\beta &gt; 0$.
    /// </remarks>
    /// <exception cref="ArgumentException">An eigenvalue on the closed negative real axis $(-\infty, 0]$ (no real principal logarithm).</exception>
    public static Matrix<Expression> Log(Matrix<Expression> a, EvaluationContext? context = null) =>
        Primary(a, @"\log A", LogDerivative, context);

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix Apply(Matrix a, Func<AlgebraicNumber, int, Expression> derivative, string name = "f(A)", EvaluationContext? context = null) => (Matrix)Apply((Matrix<Expression>)a, derivative, name, context);

    /// <summary>
    /// The primary matrix function $f(A)$ of any $f$ that is analytic at the (real) eigenvalues, given through its derivatives:
    /// <paramref name="derivative"/>$(\lambda, j)$ returns $f^{(j)}(\lambda)$ as an expression ($j = 0$ is $f(\lambda)$ itself; $j$ runs up to
    /// the index of $\lambda$ minus one). The Jordan-form formula of the remarks is used, so $f(A)$ is exact whenever the values are.
    /// With the Calculus module the derivatives of an expression <c>f</c> in <c>x</c> are
    /// <c>(l, j) =&gt; f.Differentiate("x", j).Substitute("x", l.ToExpression())</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">The matrix is not square and rational, or has a non-real eigenvalue (use <see cref="ApplyComplex(Matrix{Expression}, Func{AlgebraicNumber, int, ValueTuple{Expression, Expression}}, string, EvaluationContext?)"/>).</exception>
    public static Matrix<Expression> Apply(Matrix<Expression> a, Func<AlgebraicNumber, int, Expression> derivative, string name = "f(A)", EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(derivative);
        return Primary(a, name, (z, k) =>
        {
            if (!z.IsReal)
            {
                throw new NotSupportedException("The matrix has a non-real eigenvalue; use ApplyComplex with real and imaginary parts.");
            }

            return ((derivative(z, k) / Expression.Constant(Factorial(k))).Simplify(), null);
        }, context);
    }

    /// <summary>The same for a <see cref="Matrix"/> node (delegates to the generic matrix).</summary>
    public static Matrix ApplyComplex(Matrix a, Func<AlgebraicNumber, int, (Expression Re, Expression Im)> derivative, string name = "f(A)", EvaluationContext? context = null) => (Matrix)ApplyComplex((Matrix<Expression>)a, derivative, name, context);

    /// <summary>
    /// $f(A)$ for a matrix with complex eigenvalues: <paramref name="derivative"/>$(\lambda, j)$ returns the real and imaginary part of
    /// $f^{(j)}(\lambda)$ for eigenvalues with $\operatorname{Im}\lambda \ge 0$ (the conjugate eigenvalue gets the conjugate value, so $f$
    /// must satisfy $f(\bar z) = \overline{f(z)}$, which makes $f(A)$ real).
    /// </summary>
    public static Matrix<Expression> ApplyComplex(Matrix<Expression> a, Func<AlgebraicNumber, int, (Expression Re, Expression Im)> derivative, string name = "f(A)", EvaluationContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(derivative);
        return Primary(a, name, (z, k) =>
        {
            var (re, im) = derivative(z, k);
            var f = Expression.Constant(Factorial(k));
            return ((re / f).Simplify(), (im / f).Simplify());
        }, context);
    }

    private static Rational Factorial(int k)
    {
        var f = System.Numerics.BigInteger.One;
        for (int i = 2; i <= k; i++)
        {
            f *= i;
        }

        return new Rational(f);
    }

    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>$f^{(k)}(\lambda)/k!$ as real and imaginary part (<c>null</c> = 0) for an eigenvalue with $\operatorname{Im}\lambda \ge 0$.</summary>
    private delegate (Expression? Re, Expression? Im) TaylorCoefficient(AlgebraicNumber lambda, int k);

    private static Matrix<Expression> Primary(Matrix<Expression> a, string name, TaylorCoefficient f, EvaluationContext? context)
    {
        if (!a.IsSquare || !Exact.TryRationals(a, context, out var r))
        {
            throw new NotSupportedException("Matrix functions need a square matrix with rational entries.");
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
                for (int k = 0; k < parts.Count; k++)
                {
                    var c = parts[k];
                    var (gr, gi) = f(z, k);
                    if (Steps.IsRecording)
                    {
                        Steps.AddFormula($"Taylor coefficient of order {k}",
                            $@"\frac{{f^{{({k})}}(\lambda)}}{{{k}!}} = {Latex(gr, gi)}, \quad (A - \lambda I)^{{{k}}}\Pi_\lambda = {AlgebraicMatrices.MatrixLatex(c)}",
                            "Taylor series on the Jordan blocks");
                    }

                    for (int i = 0; i < n; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            var cij = c[i, j];
                            if (cij.IsZero)
                            {
                                continue;
                            }

                            Expression? term;
                            if (z.IsReal)
                            {
                                term = Scale(cij, gr);
                            }
                            else
                            {
                                // 2 Re(c g) = 2 (Re c Re g - Im c Im g)
                                var two = (Rational)2;
                                var re = Scale(two * cij.Re, gr);
                                var im = Scale(two * cij.Im, gi);
                                term = re is null ? (im is null ? null : -im) : im is null ? re : re - im;
                            }
                            if (term is not null)
                            {
                                terms[i, j].Add(term);
                            }
                        }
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

        var fa = new Matrix(result);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Matrix function", $@"{name} = {Exact.MatrixLatex(fa)}", "primary matrix function");
        }

        return fa;
    }

    private static string Latex(Expression? re, Expression? im) =>
        (re, im) switch
        {
            (null, null) => "0",
            (_, null) => LatexFormatter.Format(re!),
            (null, _) => $@"i\left({LatexFormatter.Format(im!)}\right)",
            _ => $@"{LatexFormatter.Format(re!)} + i\left({LatexFormatter.Format(im!)}\right)",
        };

    /// <summary>The product $c\,g$ of an exact real number and an expression; <c>null</c> if either is zero.</summary>
    private static Expression? Scale(AlgebraicNumber c, Expression? g)
    {
        if (g is null || c.IsZero)
        {
            return null;
        }

        if (c == AlgebraicNumber.One)
        {
            return g;
        }

        if (c == -AlgebraicNumber.One)
        {
            return -g;
        }

        return c.ToExpression() * g;
    }

    /// <summary>$w \cdot (g_r + i g_i)$ for an exact complex $w$.</summary>
    private static (Expression? Re, Expression? Im) Times(AlgebraicNumber w, (Expression? Re, Expression? Im) g)
    {
        static Expression? Sum(Expression? x, Expression? y) => x is null ? y : y is null ? x : x + y;
        static Expression? Neg(Expression? x) => x is null ? null : -x;
        var wr = w.Re;
        var wi = w.Im;
        return (Sum(Scale(wr, g.Re), Neg(Scale(wi, g.Im))), Sum(Scale(wr, g.Im), Scale(wi, g.Re)));
    }

    private static Expression Product(AlgebraicNumber x, Expression t) =>
        x == AlgebraicNumber.One ? t : x.ToExpression() * t;

    /// <summary>$\frac{t^k}{k!}\,s^{(k)}(\lambda t)$ for $s = \sin$ or $\cos$, split into real and imaginary part.</summary>
    private static (Expression? Re, Expression? Im) TrigDerivative(bool sine, AlgebraicNumber z, int k, Expression t)
    {
        // s^(k)(y) = s(y + k pi/2): sin -> sin, cos, -sin, -cos; cos -> cos, -sin, -cos, sin
        int shift = (sine ? 0 : 1) + k;                // 0: sin, 1: cos, 2: -sin, 3: -cos (mod 4)
        bool useSine = shift % 2 == 0;
        bool negative = shift % 4 >= 2;

        var alpha = z.Re;
        var beta = z.Im;
        Expression? sinA = alpha.IsZero ? null : Expression.Sin(Product(alpha, t));
        Expression cosA = alpha.IsZero ? Expression.Constant(Rational.One) : Expression.Cos(Product(alpha, t));
        Expression? re, im;
        if (beta.IsZero)
        {
            re = useSine ? sinA : cosA;
            im = null;
        }
        else
        {
            var cosh = Expression.Function("cosh", Product(beta, t));
            var sinh = Expression.Function("sinh", Product(beta, t));
            if (useSine)
            {
                re = sinA is null ? null : sinA * cosh;           // sin(a + ib) = sin a cosh b + i cos a sinh b
                im = alpha.IsZero ? sinh : cosA * sinh;
            }
            else
            {
                re = alpha.IsZero ? cosh : cosA * cosh;            // cos(a + ib) = cos a cosh b - i sin a sinh b
                im = sinA is null ? null : -(sinA * sinh);
            }
        }
        Rational factorial = Rational.One;
        for (int j = 2; j <= k; j++)
        {
            factorial *= j;
        }

        Expression? power = k == 0 ? null : k == 1 ? t : Expression.Pow(t, Expression.Constant(new Rational(k)));
        Expression? Factor(Expression? x)
        {
            if (x is null)
            {
                return null;
            }

            if (negative)
            {
                x = -x;
            }

            if (power is not null)
            {
                x = power * x;
            }

            return factorial.IsOne ? x : Expression.Constant(Rational.One / factorial) * x;
        }
        return (Factor(re), Factor(im));
    }

    private static Rational GeneralBinomial(Rational r, int k)
    {
        Rational b = Rational.One;
        for (int j = 0; j < k; j++)
        {
            b = b * (r - j) / (j + 1);
        }

        return b;
    }

    /// <summary>$\binom{r}{k}\lambda^{r-k}$ (principal branch).</summary>
    private static (Expression? Re, Expression? Im) PowerDerivative(AlgebraicNumber z, int k, Rational r)
    {
        var binomial = GeneralBinomial(r, k);
        if (binomial.IsZero)
        {
            return (null, null);
        }

        if (z.IsZero)
        {
            if (r.IsNegative)
            {
                throw new ArgumentException("A negative power of a singular matrix does not exist.");
            }

            var e = r - k;
            if (e > Rational.Zero)
            {
                return (null, null);                              // 0^(r - k) = 0
            }

            if (e.IsZero)
            {
                return (Expression.Constant(binomial), null);        // integer r = k
            }

            throw new ArgumentException(
                $"The eigenvalue 0 lies in a Jordan block of size {k + 1}; the power {r} has no primary value there.");
        }
        if (r.Denominator.IsOne)
        {
            int exponent = (int)r.Numerator - k;                               // integer power: exact in the field
            var value = binomial * z.Pow(exponent);
            return (Constant(value.Re), Constant(value.Im));
        }
        if (z.IsReal && z.RealSign < 0)
        {
            throw new ArgumentException($"The eigenvalue {z.ToLatex()} is negative: the principal power {r} is not real.");
        }

        (Expression? Re, Expression? Im) principal;
        if (z.IsReal)
        {
            principal = (Expression.Pow(z.ToExpression(), Expression.Constant(r)), null);
        }
        else
        {
            var alpha = z.Re;
            var abs = Expression.Pow(z.AbsSquared.ToExpression(), Expression.Constant(new Rational(1, 2)));
            if (r == new Rational(1, 2))
            {
                // sqrt(a + ib) = sqrt((|z| + a)/2) + i sgn(b) sqrt((|z| - a)/2), here b > 0
                var half = Expression.Constant(new Rational(1, 2));
                principal = (Expression.Sqrt(half * (abs + alpha.ToExpression())), Expression.Sqrt(half * (abs - alpha.ToExpression())));
            }
            else
            {
                var modulus = Expression.Pow(z.AbsSquared.ToExpression(), Expression.Constant(r / 2));
                var phi = Arg(z);
                var rphi = Expression.Constant(r) * phi;
                principal = (modulus * Expression.Cos(rphi), modulus * Expression.Sin(rphi));
            }
        }
        // binom(r, k) z^(-k) z^r
        return Times(binomial * z.Pow(-k), principal);
    }

    private static Expression? Constant(AlgebraicNumber realValue) => realValue.IsZero ? null : realValue.ToExpression();

    /// <summary>$\arg z \in (0, \pi)$ for $\operatorname{Im} z &gt; 0$: $\pi/2 - \arctan(\operatorname{Re} z / \operatorname{Im} z)$.</summary>
    private static Expression Arg(AlgebraicNumber z)
    {
        var halfPi = Expression.Constant(new Rational(1, 2)) * Expression.Pi;
        if (z.Re.IsZero)
        {
            return halfPi;
        }

        return halfPi - Expression.Function("arctan", (z.Re / z.Im).ToExpression());
    }

    /// <summary>$\log\lambda$ for $k = 0$, else $(-1)^{k-1}/(k\lambda^k)$.</summary>
    private static (Expression? Re, Expression? Im) LogDerivative(AlgebraicNumber z, int k)
    {
        if (z.IsReal && z.RealSign <= 0)
        {
            throw new ArgumentException($"The eigenvalue {z.ToLatex()} lies on (-inf, 0]: there is no real principal logarithm.");
        }

        if (k > 0)
        {
            var value = new Rational(k % 2 == 1 ? 1 : -1, k) * z.Pow(-k);
            return (Constant(value.Re), Constant(value.Im));
        }
        if (z.IsReal)
        {
            return (z == AlgebraicNumber.One ? null : Expression.Log(z.ToExpression()), null);
        }

        var re = Expression.Constant(new Rational(1, 2)) * Expression.Log(z.AbsSquared.ToExpression());
        return (re, Arg(z));
    }
}
