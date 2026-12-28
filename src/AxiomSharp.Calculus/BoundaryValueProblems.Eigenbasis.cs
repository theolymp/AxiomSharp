namespace AxiomSharp.Calculus;

/// <summary>
/// The first eigenpairs of a Sturm–Liouville problem with eigenfunctions of norm one in $L^2_w$, the expansion coefficients
/// $c_n = \int_a^b f\,y_n\,w\,dx$ and the partial sum $\sum_n c_n y_n$ of a function.
/// </summary>
public sealed class SturmLiouvilleBasis
{
    private readonly Func<Expression, int, Expression> _coefficient;

    internal SturmLiouvilleBasis(IReadOnlyList<Eigenpair> pairs, Expression weight, Expression from, Expression to,
        Func<Expression, int, Expression> coefficient)
    {
        (Pairs, Weight, From, To, _coefficient) = (pairs, weight, from, to, coefficient);
    }

    /// <summary>The eigenpairs in increasing order; $\int_a^b y_n^2\,w\,dx = 1$.</summary>
    public IReadOnlyList<Eigenpair> Pairs { get; }

    /// <summary>The weight $w(x)$.</summary>
    public Expression Weight { get; }

    /// <summary>The left end $a$.</summary>
    public Expression From { get; }

    /// <summary>The right end $b$.</summary>
    public Expression To { get; }

    /// <summary>
    /// $c_n = \int_a^b f\,y_n\,w\,dx$ for each of the <see cref="Pairs"/>, exact; an integral without a closed form stays an
    /// unevaluated definite integral.
    /// </summary>
    public IReadOnlyList<Expression> Coefficients(Expression f)
        => Enumerable.Range(0, Pairs.Count).Select(i => _coefficient(f, i)).ToList();

    /// <summary>The partial sum $\sum c_n y_n$ over the <see cref="Pairs"/>.</summary>
    public Expression Expansion(Expression f)
    {
        Expression sum = Expression.Constant(Rational.Zero);
        var c = Coefficients(f);
        for (int i = 0; i < c.Count; i++)
        {
            sum += c[i] * Pairs[i].Eigenfunction;
        }

        return sum.Tidy();
    }
}

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// The orthonormal eigenfunctions of $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[0, L]$ (constants $p, r \gt 0$, $q$) with Dirichlet
    /// or Neumann ends: $\sqrt{2/(rL)}\,\sin k_n x$ or $\sqrt{2/(rL)}\,\cos k_n x$, and $1/\sqrt{rL}$ for $\lambda = -q/r$ with two
    /// Neumann ends. The weight is $r$.
    /// </summary>
    public static SturmLiouvilleBasis SturmLiouvilleBasis(Expression x, Expression length, BoundaryCondition left, BoundaryCondition right,
        int count = 5, Rational? p = null, Rational? q = null, Rational? r = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        Rational weight = r ?? Rational.One, stiffness = p ?? Rational.One;
        if (!weight.IsPositive || !stiffness.IsPositive)
        {
            throw new ArgumentException("p and r must be positive.");
        }

        var xn = VariableNames.Of(x);
        var raw = SturmLiouville(x, length, left, right, count, C(stiffness), C(q ?? Rational.Zero), C(weight));
        var pairs = raw.Select(e =>
        {
            var square = e.Eigenfunction is ConstantExpression ? C(Rational.One) / (C(weight) * length) : C(new Rational(2)) / (C(weight) * length);
            return e with { Eigenfunction = (Expression.Sqrt(square.Tidy()) * e.Eigenfunction).Tidy() };
        }).ToList();
        return new SturmLiouvilleBasis(pairs, C(weight), C(Rational.Zero), length,
            (f, i) => Moment((C(weight) * f * pairs[i].Eigenfunction).Tidy(), xn, length));
    }

    /// <summary>
    /// The orthonormal eigenfunctions of the Cauchy–Euler problem $x^2y'' + \alpha x y' + (c + \lambda)\,y = 0$ on $[a, b]$ with
    /// $0 \lt a \lt b$, that is $-(x^{\alpha}y')' - c\,x^{\alpha-2}y = \lambda\,x^{\alpha-2}y$ with the weight $x^{\alpha-2}$.
    /// </summary>
    /// <remarks>
    /// With $t = \ln(x/a)$, $L = \ln(b/a)$, $h = (\alpha - 1)/2$ and $y = e^{-ht}v$ the equation is
    /// $v'' + (c + \lambda - h^2)v = 0$. Two Dirichlet ends give $v = \sin k_nt$, $k_n = n\pi/L$, $\lambda_n = k_n^2 + h^2 - c$.
    /// Two Neumann ends give $v' = hv$ at both ends: $v = k_n\cos k_nt + h\sin k_nt$ with the same $\lambda_n$, and the constant
    /// $y$ with $\lambda_0 = -c$. One end of each kind has closed eigenvalues only for $\alpha = 1$
    /// ($k_n = (2n-1)\pi/(2L)$); otherwise they solve a transcendental equation and the problem is refused.
    /// </remarks>
    /// <exception cref="NotSupportedException">Mixed ends with $\alpha \ne 1$.</exception>
    public static SturmLiouvilleBasis SturmLiouvilleCauchyEuler(Expression x, Rational from, Rational to, BoundaryCondition left,
        BoundaryCondition right, Rational? alpha = null, Rational? c = null, int count = 5)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (!from.IsPositive || to <= from)
        {
            throw new ArgumentException("The interval needs 0 < a < b.");
        }

        Rational a1 = alpha ?? Rational.One, shift = c ?? Rational.Zero;
        var h = (a1 - 1) / 2;
        if (left != right && !h.IsZero)
        {
            throw new NotSupportedException("With one Dirichlet and one Neumann end the eigenvalues have a closed form only for alpha = 1; pass digits for enclosed eigenvalues.");
        }

        var xn = VariableNames.Of(x);
        var length = Expression.Ln(C(to / from));
        var t = Expression.Ln((x / C(from)).Tidy());
        var time = Expression.Variable(xn + "_t");
        Expression Power(Rational e) => e.IsZero ? C(Rational.One) : Expression.Pow(x / C(from), C(e));
        // x^(α-2) dx = a^(α-1) e^(2ht) dt
        Expression scale = a1.IsOne ? C(Rational.One) : Expression.Pow(C(from), C(a1 - 1));
        bool sine = left == BoundaryCondition.Dirichlet, half = left != right;
        int first = !half && !sine ? 0 : 1;
        var pairs = new List<Eigenpair>();
        var parts = new List<(Expression V, Expression Norm)>();
        for (int n = first; pairs.Count < count; n++)
        {
            Expression lambda, v, y, norm;
            if (n == 0)
            {
                // the constant eigenfunction, v = e^(ht)
                lambda = C(-shift);
                v = h.IsZero ? C(Rational.One) : Expression.Exp(C(h) * time);
                var square = h.IsZero ? length : ((Expression.Pow(C(to / from), C(2 * h)) - C(Rational.One)) / C(2 * h)).Tidy();
                norm = Expression.Sqrt((scale * square).Tidy()).Tidy();
                y = (C(Rational.One) / norm).Tidy();
            }
            else
            {
                var k = (C(half ? new Rational(2 * n - 1, 2) : n) * Expression.Pi / length).Tidy();
                lambda = (k * k + C(h * h - shift)).Tidy();
                var square = sine || h.IsZero ? length / C(new Rational(2)) : (k * k + C(h * h)) * length / C(new Rational(2));
                norm = Expression.Sqrt((scale * square).Tidy()).Tidy();
                Expression In(Expression at) => sine ? Expression.Sin((k * at).Tidy())
                    : h.IsZero ? Expression.Cos((k * at).Tidy())
                    : k * Expression.Cos((k * at).Tidy()) + C(h) * Expression.Sin((k * at).Tidy());
                v = In(time);
                y = (Power(-h) * In(t) / norm).Tidy();
            }
            pairs.Add(new Eigenpair(n, lambda, y));
            parts.Add((v, norm));
        }
        Steps.AddFormula("Cauchy–Euler eigenvalues", string.Join(", ", pairs.Select(e => $"\\lambda_{{{e.Index}}} = {e.Eigenvalue.ToLatex()}")), "t = ln(x/a)");

        Expression Coefficient(Expression f, int i)
        {
            var (v, norm) = parts[i];
            var argument = C(from) * Expression.Exp(time);
            var inT = f.Substitute(xn, argument).Tidy();
            var growth = h.IsZero ? C(Rational.One) : Expression.Exp(C(h) * time);
            var integral = Moment((inT * growth * v).Tidy(), time.Name, length);
            return (scale * integral / norm).Tidy();
        }

        return new SturmLiouvilleBasis(pairs, Expression.Pow(x, C(a1 - 2)).Tidy(), C(from), C(to), Coefficient);
    }
}
