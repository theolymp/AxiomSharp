using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>
/// Inner product $\langle p, q\rangle = \int_a^b p(x)\,q(x)\,w(x)\,dx$ (or a weighted sum over points) on polynomials,
/// defined through the moments $\mu_k = \int_a^b x^k w(x)\,dx$: for $p = \sum_i p_i x^i$, $q = \sum_j q_j x^j$
/// it is $\langle p, q\rangle = \sum_{i,j} p_i q_j \mu_{i+j}$, so it is exact whenever the moments are.
/// The moments are stored as rational multiples $\mu_k = \kappa\, m_k$ of a common constant $\kappa$
/// (for example $\kappa = \pi$ for the Chebyshev weights and $\kappa = \sqrt{\pi}$ for $e^{-x^2}$); $\kappa$ cancels in
/// every ratio, so Gram-Schmidt, projections and expansion coefficients stay exact.
/// </summary>
public sealed class PolynomialInnerProduct : InnerProduct<Polynomial<Rational>>
{
    private readonly Func<int, Rational> _moment;
    private readonly List<Rational> _cache = [];

    private PolynomialInnerProduct(string description, Func<int, Rational> moment, Expression factor, Rational factorValue, int? maxDegree = null)
    {
        Description = description;
        _moment = moment;
        Factor = factor;
        FactorValue = factorValue;
        MaxDegree = maxDegree;
    }

    /// <summary>Human-readable description (interval and weight).</summary>
    public string Description { get; }

    /// <summary>The common constant $\kappa$ of the moments ($1$, $\pi$, $\sqrt{\pi}$, …).</summary>
    public Expression Factor { get; }

    /// <summary>Value of $\kappa$ (exact for $\kappa = 1$, otherwise accurate to the digits of the factory's context).</summary>
    public Rational FactorValue { get; }

    /// <summary>
    /// Largest degree for which the inner product is positive definite on polynomials of at most that degree
    /// (<c>null</c>: all degrees). A discrete inner product over $N$ points is definite up to degree $N - 1$.
    /// </summary>
    public int? MaxDegree { get; }

    /// <summary>Rational part $m_k = \mu_k / \kappa$ of the $k$-th moment.</summary>
    public Rational Moment(int k)
    {
        if (k < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(k));
        }

        lock (_cache)
        {
            while (_cache.Count <= k)
            {
                _cache.Add(_moment(_cache.Count));
            }

            return _cache[k];
        }
    }

    /// <summary>Rational part $\langle p, q\rangle / \kappa = \sum_{i,j} p_i q_j m_{i+j}$; exact.</summary>
    public Rational RationalPart(Polynomial<Rational> p, Polynomial<Rational> q)
    {
        var sum = Rational.Zero;
        for (int i = 0; i <= p.Degree; i++)
        {
            if (p[i].IsZero)
            {
                continue;
            }

            for (int j = 0; j <= q.Degree; j++)
            {
                if (!q[j].IsZero)
                {
                    sum += p[i] * q[j] * Moment(i + j);
                }
            }
        }
        return sum;
    }

    /// <summary>$\langle p, q\rangle$ as a number: <see cref="RationalPart"/> times <see cref="FactorValue"/> (exact when $\kappa = 1$).</summary>
    public override Rational Compute(Polynomial<Rational> x, Polynomial<Rational> y) => RationalPart(x, y) * FactorValue;

    /// <summary>$\langle p, q\rangle$ exactly, as the expression $r\,\kappa$.</summary>
    public Expression ComputeExact(Polynomial<Rational> p, Polynomial<Rational> q) => Times(RationalPart(p, q));

    internal Expression Times(Rational r) =>
        Factor is ConstantExpression { Value.IsOne: true } || r.IsZero ? Expression.Constant(r) : (Expression.Constant(r) * Factor);

    private static Rational CentralBinomial(int m)
    {
        BigInteger c = BigInteger.One;
        for (int i = 1; i <= m; i++)
        {
            c = c * (m + i) / i;
        }

        return new Rational(c);
    }

    private static Rational Factorial(int n)
    {
        BigInteger f = BigInteger.One;
        for (int i = 2; i <= n; i++)
        {
            f *= i;
        }

        return new Rational(f);
    }

    /// <summary>$\int_{-1}^{1} p\,q\,dx$ (weight $1$): $\mu_k = \frac{2}{k+1}$ for even $k$, $0$ for odd $k$. Orthogonal polynomials: Legendre.</summary>
    public static PolynomialInnerProduct Legendre() =>
        new(@"\int_{-1}^{1} p\,q\,dx", k => k % 2 == 1 ? Rational.Zero : new Rational(2, k + 1), Expression.Constant(Rational.One), Rational.One);

    /// <summary>$\int_a^b p\,q\,dx$ (weight $1$): $\mu_k = \frac{b^{k+1} - a^{k+1}}{k+1}$.</summary>
    /// <exception cref="ArgumentException">$a \ge b$.</exception>
    public static PolynomialInnerProduct Interval(Rational a, Rational b)
    {
        if (a >= b)
        {
            throw new ArgumentException("The interval needs a < b.");
        }

        return new($@"\int_{{{LatexFormatter.Format(a)}}}^{{{LatexFormatter.Format(b)}}} p\,q\,dx",
            k => (Rational.Pow(b, k + 1) - Rational.Pow(a, k + 1)) / (k + 1), Expression.Constant(Rational.One), Rational.One);
    }

    /// <summary>
    /// $\int_{-1}^{1} p\,q\,\frac{dx}{\sqrt{1-x^2}}$: $\mu_{2m} = \pi \binom{2m}{m} 4^{-m}$, odd moments $0$ ($\kappa = \pi$).
    /// Orthogonal polynomials: Chebyshev polynomials of the first kind.
    /// </summary>
    public static PolynomialInnerProduct ChebyshevFirstKind(EvaluationContext? context = null) =>
        new(@"\int_{-1}^{1} p\,q\,\frac{dx}{\sqrt{1-x^2}}",
            k => k % 2 == 1 ? Rational.Zero : CentralBinomial(k / 2) / Rational.Pow(4, k / 2),
            Expression.Pi, RationalMath.Pi((context ?? EvaluationContext.Empty).Digits));

    /// <summary>
    /// $\int_{-1}^{1} p\,q\,\sqrt{1-x^2}\,dx$: $\mu_{2m} = \pi \binom{2m}{m} \big/ \bigl(4^{m}(2m+2)\bigr)$, odd moments $0$ ($\kappa = \pi$).
    /// Orthogonal polynomials: Chebyshev polynomials of the second kind.
    /// </summary>
    public static PolynomialInnerProduct ChebyshevSecondKind(EvaluationContext? context = null) =>
        new(@"\int_{-1}^{1} p\,q\,\sqrt{1-x^2}\,dx",
            k => k % 2 == 1 ? Rational.Zero : CentralBinomial(k / 2) / (Rational.Pow(4, k / 2) * (k + 2)),
            Expression.Pi, RationalMath.Pi((context ?? EvaluationContext.Empty).Digits));

    /// <summary>
    /// $\int_{-\infty}^{\infty} p\,q\,e^{-x^2}\,dx$: $\mu_{2m} = \sqrt{\pi}\,\frac{(2m)!}{4^m\,m!}$, odd moments $0$ ($\kappa = \sqrt{\pi}$).
    /// Orthogonal polynomials: Hermite polynomials.
    /// </summary>
    public static PolynomialInnerProduct Hermite(EvaluationContext? context = null)
    {
        int digits = (context ?? EvaluationContext.Empty).Digits;
        return new(@"\int_{-\infty}^{\infty} p\,q\,e^{-x^2}\,dx",
            k => k % 2 == 1 ? Rational.Zero : Factorial(k) / (Rational.Pow(4, k / 2) * Factorial(k / 2)),
            Expression.Sqrt(Expression.Pi), RationalMath.Sqrt(RationalMath.Pi(digits + 2), digits));
    }

    /// <summary>$\int_0^{\infty} p\,q\,e^{-x}\,dx$: $\mu_k = k!$. Orthogonal polynomials: Laguerre polynomials.</summary>
    public static PolynomialInnerProduct Laguerre() =>
        new(@"\int_0^{\infty} p\,q\,e^{-x}\,dx", Factorial, Expression.Constant(Rational.One), Rational.One);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static PolynomialInnerProduct Weighted(Expression weight, VariableExpression variable, Rational a, Rational b)
        => Weighted(weight, variable.Name, a, b);

    /// <summary>
    /// $\int_a^b p\,q\,w\,dx$ for a weight expression $w \ge 0$ in <paramref name="variable"/>; each moment
    /// $\int_a^b x^k w\,dx$ is integrated symbolically (exact when the antiderivative has rational values at $a$ and $b$,
    /// otherwise accurate to 30 digits).
    /// </summary>
    public static PolynomialInnerProduct Weighted(Expression weight, string variable, Rational a, Rational b)
    {
        if (a >= b)
        {
            throw new ArgumentException("The interval needs a < b.");
        }

        var x = Expression.Variable(variable);
        return new($@"\int_{{{LatexFormatter.Format(a)}}}^{{{LatexFormatter.Format(b)}}} p\,q\,{weight.ToLatex()}\,d{variable}",
            k => AxiomSharp.Formulas.Calculus.CalculusExtensions.DefiniteIntegral(
                k == 0 ? weight : Expression.Pow(x, Expression.Constant(new Rational(k))) * weight, variable, a, b),
            Expression.Constant(Rational.One), Rational.One);
    }

    /// <summary>
    /// Discrete inner product $\langle p, q\rangle = \sum_i w_i\,p(x_i)\,q(x_i)$ (all $w_i = 1$ when
    /// <paramref name="weights"/> is null): $\mu_k = \sum_i w_i x_i^k$. Projection onto polynomials of degree $\le d$ in this
    /// inner product is the least-squares fit to the data. Definite up to degree $N - 1$ for $N$ distinct points.
    /// </summary>
    public static PolynomialInnerProduct Discrete(IReadOnlyList<Rational> points, IReadOnlyList<Rational>? weights = null)
    {
        if (weights is not null && weights.Count != points.Count)
        {
            throw new ArgumentException("One weight per point is needed.");
        }

        var w = weights ?? [.. Enumerable.Repeat(Rational.One, points.Count)];
        var pts = points.ToArray();
        return new($@"\sum_{{i=1}}^{{{points.Count}}} w_i\,p(x_i)\,q(x_i)",
            k => { var s = Rational.Zero; for (int i = 0; i < pts.Length; i++) { s += w[i] * Rational.Pow(pts[i], k); } return s; },
            Expression.Constant(Rational.One), Rational.One, pts.Distinct().Count() - 1);
    }

    /// <summary>Inner product from rational moments $m_k$ and a common factor $\kappa$ (default $1$).</summary>
    public static PolynomialInnerProduct FromMoments(Func<int, Rational> moments, Expression? factor = null, Rational? factorValue = null, string description = "custom moments") =>
        new(description, moments, factor ?? Expression.Constant(Rational.One),
            factorValue ?? (factor is null ? Rational.One : factor.Evaluate(EvaluationContext.Empty)));
}

/// <summary>
/// The space of real polynomials with a <see cref="PolynomialInnerProduct"/> (a pre-Hilbert space; its finite-dimensional
/// subspaces $\mathcal{P}_n$ of polynomials of degree $\le n$ are Hilbert spaces). Gram-Schmidt on $1, x, x^2, \dots$ gives the
/// monic orthogonal polynomials of the weight, projections give best approximations in the mean-square sense; all exact.
/// </summary>
public sealed class PolynomialHilbertSpace : HilbertSpace<Polynomial<Rational>>
{
    private readonly PolynomialInnerProduct _inner;

    /// <summary>Creates the space for <paramref name="innerProduct"/>; <paramref name="variable"/> names $x$ in expressions.</summary>
    public PolynomialHilbertSpace(PolynomialInnerProduct innerProduct, string variable = "x")
    {
        _inner = innerProduct;
        Variable = variable;
    }

    /// <summary>The variable used when converting expressions.</summary>
    public string Variable { get; }

    /// <inheritdoc/>
    public override InnerProduct<Polynomial<Rational>> InnerProduct => _inner;

    /// <summary>The inner product with its moments.</summary>
    public PolynomialInnerProduct Weight => _inner;

    /// <inheritdoc/>
    public override Polynomial<Rational> Zero => Polynomial.Of();

    /// <inheritdoc/>
    public override Polynomial<Rational> Add(Polynomial<Rational> x, Polynomial<Rational> y) => x + y;

    /// <inheritdoc/>
    public override Polynomial<Rational> Scale(Rational scalar, Polynomial<Rational> vector) => scalar * vector;

    /// <inheritdoc/>
    protected override Rational RatioInner(Polynomial<Rational> x, Polynomial<Rational> y) => _inner.RationalPart(x, y);

    /// <summary>$\|p\|^2 = \langle p, p\rangle$ exactly (as $r\,\kappa$).</summary>
    public Expression NormSquared(Polynomial<Rational> p) => _inner.ComputeExact(p, p);

    /// <summary>
    /// The monic orthogonal polynomials $\pi_0 = 1, \pi_1, \dots, \pi_n$ of the weight: Gram-Schmidt applied to
    /// $1, x, \dots, x^n$. Each $\pi_k$ has leading coefficient $1$ and is orthogonal to all polynomials of lower degree.
    /// </summary>
    /// <exception cref="ArgumentException">$n$ exceeds <see cref="PolynomialInnerProduct.MaxDegree"/>.</exception>
    public ImmutableArray<Polynomial<Rational>> OrthogonalPolynomials(int n)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        if (_inner.MaxDegree is int max && n > max)
        {
            throw new ArgumentException($"The inner product is only definite up to degree {max}.");
        }

        using (Steps.Section($"Gram-Schmidt on 1, x, ..., x^{n} with {_inner.Description}"))
        {
            var result = GramSchmidtOrthogonal(Enumerable.Range(0, n + 1).Select(k => Polynomial.Monomial(1, k)));
            if (Steps.IsRecording)
            {
                for (int k = 0; k < result.Length; k++)
                {
                    Steps.AddFormula($"Monic orthogonal polynomial of degree {k}", $@"\pi_{{{k}}}(x) = {result[k].ToLatex(Variable)}");
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Best approximation of $f$ by polynomials of degree $\le n$: the orthogonal projection onto $\mathcal{P}_n$, from the
    /// normal equations $\sum_j \mu_{i+j} c_j = \langle f, x^i\rangle$ (exact). For a discrete inner product this is the
    /// least-squares polynomial fit.
    /// </summary>
    public ProjectionResult<Polynomial<Rational>> BestApproximation(Polynomial<Rational> f, int n)
    {
        if (_inner.MaxDegree is int max && n > max)
        {
            throw new ArgumentException($"The inner product is only definite up to degree {max}.");
        }

        return ProjectOntoSpan(f, [.. Enumerable.Range(0, n + 1).Select(k => Polynomial.Monomial(1, k))]);
    }

    /// <summary><see cref="BestApproximation(Polynomial{Rational}, int)"/> for a polynomial expression in <see cref="Variable"/>.</summary>
    public ProjectionResult<Polynomial<Rational>> BestApproximation(Expression f, int n, EvaluationContext? context = null) =>
        BestApproximation(Polynomial<Rational>.FromExpression(f, Variable, context), n);

    /// <summary>
    /// Expansion $f = \sum_k c_k \pi_k$ in the monic orthogonal polynomials up to degree $n$:
    /// $c_k = \langle f, \pi_k\rangle / \langle \pi_k, \pi_k\rangle$. For $\deg f \le n$ the expansion reproduces $f$ exactly.
    /// </summary>
    public (ImmutableArray<Polynomial<Rational>> Basis, ImmutableArray<Rational> Coefficients) Expand(Polynomial<Rational> f, int n)
    {
        var basis = OrthogonalPolynomials(n);
        return (basis, FourierCoefficients(f, basis));
    }
}

/// <summary>
/// Classical orthogonal polynomials in their standard normalisation, from their three-term recurrences (exact).
/// Up to a constant factor they are the monic orthogonal polynomials of the inner products of
/// <see cref="PolynomialInnerProduct"/> (Legendre: weight $1$ on $[-1,1]$; Chebyshev: $(1-x^2)^{\mp1/2}$; Hermite:
/// $e^{-x^2}$ on $\mathbb{R}$; Laguerre: $e^{-x}$ on $[0,\infty)$).
/// </summary>
public static class OrthogonalPolynomials
{
    private static readonly Polynomial<Rational> X = Polynomial.Monomial(1, 1);

    private static Polynomial<Rational> Recurrence(int n, Polynomial<Rational> p0, Polynomial<Rational> p1, Func<int, Polynomial<Rational>, Polynomial<Rational>, Polynomial<Rational>> next)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        if (n == 0)
        {
            return p0;
        }

        var (a, b) = (p0, p1);
        for (int k = 1; k < n; k++)
        {
            (a, b) = (b, next(k, b, a));
        }

        return b;
    }

    /// <summary>Legendre $P_n$: $P_0 = 1$, $P_1 = x$, $(k+1)P_{k+1} = (2k+1)\,x P_k - k P_{k-1}$; $P_n(1) = 1$.</summary>
    public static Polynomial<Rational> Legendre(int n) =>
        Recurrence(n, Polynomial.Of(1), X, (k, pk, pkm1) => new Rational(1, k + 1) * (new Rational(2 * k + 1) * (X * pk) - new Rational(k) * pkm1));

    /// <summary>Chebyshev $T_n$: $T_0 = 1$, $T_1 = x$, $T_{k+1} = 2x T_k - T_{k-1}$; $T_n(\cos t) = \cos nt$.</summary>
    public static Polynomial<Rational> ChebyshevT(int n) =>
        Recurrence(n, Polynomial.Of(1), X, (_, pk, pkm1) => new Rational(2) * (X * pk) - pkm1);

    /// <summary>Chebyshev $U_n$: $U_0 = 1$, $U_1 = 2x$, $U_{k+1} = 2x U_k - U_{k-1}$; $U_n(\cos t) = \frac{\sin (n+1)t}{\sin t}$.</summary>
    public static Polynomial<Rational> ChebyshevU(int n) =>
        Recurrence(n, Polynomial.Of(1), new Rational(2) * X, (_, pk, pkm1) => new Rational(2) * (X * pk) - pkm1);

    /// <summary>Hermite $H_n$ (weight $e^{-x^2}$): $H_0 = 1$, $H_1 = 2x$, $H_{k+1} = 2x H_k - 2k H_{k-1}$.</summary>
    public static Polynomial<Rational> Hermite(int n) =>
        Recurrence(n, Polynomial.Of(1), new Rational(2) * X, (k, pk, pkm1) => new Rational(2) * (X * pk) - new Rational(2 * k) * pkm1);

    /// <summary>Laguerre $L_n$: $L_0 = 1$, $L_1 = 1 - x$, $(k+1)L_{k+1} = (2k+1-x)L_k - k L_{k-1}$; $L_n(0) = 1$.</summary>
    public static Polynomial<Rational> Laguerre(int n) =>
        Recurrence(n, Polynomial.Of(1), Polynomial.Of(1) - X,
            (k, pk, pkm1) => new Rational(1, k + 1) * ((Polynomial.Of(new Rational(2 * k + 1), Rational.NegativeOne) * pk) - new Rational(k) * pkm1));
}

/// <summary>
/// $L^2$ inner product of expressions $\langle f, g\rangle = \int_a^b f(x)\,g(x)\,w(x)\,dx$, computed with a symbolic
/// antiderivative $F$ of $f g w$ as $F(b) - F(a)$. The bounds may be expressions such as $\pi$; the value is exact when
/// $F(b) - F(a)$ is rational (always for polynomials with rational bounds, which are integrated coefficient-wise) and
/// otherwise accurate to <c>context.Digits</c>. A bound may be <see cref="PositiveInfinity"/> or <see cref="NegativeInfinity"/>:
/// the improper integral then uses $\lim_{x\to\pm\infty} F(x)$, computed symbolically (<see cref="ArgumentException"/> if the
/// limit is not finite, i.e. the integral diverges).
/// </summary>
public sealed class ExpressionInnerProduct : InnerProduct<Expression>
{
    /// <summary>The bound $+\infty$ (the symbol <c>∞</c>).</summary>
    public static Expression PositiveInfinity { get; } = Expression.Variable("∞");

    /// <summary>The bound $-\infty$.</summary>
    public static Expression NegativeInfinity { get; } = Expression.Constant(Rational.NegativeOne) * PositiveInfinity;

    /// <summary>Creates the inner product on $[a, b]$ with weight $w$ (default $1$).</summary>
    public ExpressionInnerProduct(string variable, Expression lower, Expression upper, Expression? weight = null, EvaluationContext? context = null)
    {
        Variable = variable;
        Lower = lower;
        Upper = upper;
        Weight = weight ?? Expression.Constant(Rational.One);
        Context = context ?? EvaluationContext.Empty;
    }

    /// <summary>Integration variable.</summary>
    public string Variable { get; }

    /// <summary>Lower bound $a$.</summary>
    public Expression Lower { get; }

    /// <summary>Upper bound $b$.</summary>
    public Expression Upper { get; }

    /// <summary>Weight $w$.</summary>
    public Expression Weight { get; }

    /// <summary>Context for the evaluation of the bounds and the antiderivative (digits, values of other variables).</summary>
    public EvaluationContext Context { get; }

    /// <summary>$\langle f, g\rangle$ as the expression $F(b) - F(a)$ (simplified).</summary>
    /// <exception cref="NotSupportedException">No antiderivative of $f g w$ was found.</exception>
    public Expression ComputeExact(Expression f, Expression g)
    {
        if (TryPolynomial(f, g, out var value))
        {
            return Expression.Constant(value);
        }

        var integrand = (f * g * Weight).Simplify();
        var F = AxiomSharp.Calculus.Antiderivatives.TryIntegrate(integrand, Variable)
            ?? throw new NotSupportedException($"No antiderivative of {integrand} with respect to {Variable} was found.");
        return (At(F, Upper) - At(F, Lower)).Simplify();
    }

    private static int InfinitySign(Expression bound) =>
        bound.Equals(PositiveInfinity) ? 1 : bound.Equals(NegativeInfinity) ? -1 : 0;

    private Expression At(Expression antiderivative, Expression bound)
    {
        var sign = InfinitySign(bound);
        if (sign == 0)
        {
            return antiderivative.Substitute(Variable, bound);
        }

        var limit = AxiomSharp.Calculus.Limits.LimitAtInfinity(antiderivative, Variable, sign);
        if (!limit.IsFinite)
        {
            throw new ArgumentException($"The improper integral diverges: the antiderivative {antiderivative} has no finite limit at {(sign > 0 ? "+" : "-")}infinity.");
        }

        Steps.Add($"lim F({Variable}) for {Variable} -> {(sign > 0 ? "+" : "-")}infinity = {limit}", rule: "improper integral");
        return limit.Symbolic ?? Expression.Constant(limit.Value!.Value);
    }

    /// <inheritdoc/>
    public override Rational Compute(Expression x, Expression y)
    {
        if (TryPolynomial(x, y, out var value))
        {
            return value;
        }

        var v = ComputeExact(x, y).Evaluate(Context);
        // values below the working accuracy are rounding noise of exact zeros such as sin(k pi)
        return Rational.Abs(v) < new Rational(1, BigInteger.Pow(10, Context.Digits - 2)) ? Rational.Zero : RationalMath.Round(v, Context.Digits);
    }

    private bool TryPolynomial(Expression f, Expression g, out Rational value)
    {
        value = Rational.Zero;
        if (Lower is not ConstantExpression { Value: var a } || Upper is not ConstantExpression { Value: var b })
        {
            return false;
        }

        if (!Polynomial<Rational>.TryFromExpression(f, Variable, out var p, Context) || !Polynomial<Rational>.TryFromExpression(g, Variable, out var q, Context)
            || !Polynomial<Rational>.TryFromExpression(Weight, Variable, out var w, Context))
        {
            return false;
        }

        var prod = p * q * w;
        for (int k = 0; k <= prod.Degree; k++)
        {
            value += prod[k] * (Rational.Pow(b, k + 1) - Rational.Pow(a, k + 1)) / (k + 1);
        }

        return true;
    }
}

/// <summary>
/// The function space $L^2_w(a, b)$ restricted to expressions: vectors are expressions in one variable, the inner product
/// is <see cref="ExpressionInnerProduct"/>. Gram-Schmidt, projections onto finite-dimensional subspaces (best
/// approximation in the mean-square sense) and Fourier coefficients with respect to orthogonal systems (for example
/// $\sin kx$, $\cos kx$ on $[-\pi, \pi]$) come from <see cref="HilbertSpace{T}"/>.
/// </summary>
public sealed class FunctionHilbertSpace : HilbertSpace<Expression>
{
    private readonly ExpressionInnerProduct _inner;

    /// <summary>Creates $L^2_w(a, b)$ in <paramref name="variable"/>.</summary>
    public FunctionHilbertSpace(string variable, Expression lower, Expression upper, Expression? weight = null, EvaluationContext? context = null)
        => _inner = new ExpressionInnerProduct(variable, lower, upper, weight, context);

    /// <summary>Creates $L^2(a, b)$ with rational bounds.</summary>
    public FunctionHilbertSpace(string variable, Rational lower, Rational upper, Expression? weight = null, EvaluationContext? context = null)
        : this(variable, Expression.Constant(lower), Expression.Constant(upper), weight, context) { }

    /// <inheritdoc/>
    public override InnerProduct<Expression> InnerProduct => _inner;

    /// <summary>The inner product with its bounds and weight.</summary>
    public ExpressionInnerProduct Integral => _inner;

    /// <inheritdoc/>
    public override Expression Zero => Expression.Constant(Rational.Zero);

    /// <inheritdoc/>
    public override Expression Add(Expression x, Expression y) => (x + y).Simplify();

    /// <inheritdoc/>
    public override Expression Scale(Rational scalar, Expression vector) => (Expression.Constant(scalar) * vector).Simplify();
}
