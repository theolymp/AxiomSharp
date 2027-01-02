#nullable enable
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// The exact sum $\sum_{f(\alpha) = 0} g(\alpha, x)$ over all complex roots $\alpha$ of a square-free $f \in \mathbb{Q}[\alpha]$. It is the closed form of
/// results that need every root of a polynomial without usable radicals, for example
/// $\int \frac{dx}{x^4 + x + 1} = \sum_{\alpha^4 + \alpha + 1 = 0} \frac{\ln(x - \alpha)}{4\alpha^3 + 1}$.
/// </summary>
/// <remarks>
/// <para>The summand $g$ has real coefficients, so the terms of conjugate roots are conjugate and the sum is real for real variables. A real root contributes
/// with $\ln|u|$ for $\ln u$; for the other roots $\ln$ is the principal value, and $\ln(x - \alpha)$ is continuous on the whole real line.</para>
/// <para>In the summand, <see cref="Placeholder"/> stands for the root: a constant for differentiation and substitution. A summand that is a rational function of the
/// root alone is added up exactly by <see cref="Expression.Simplify"/> (a trace in $\mathbb{Q}[\alpha]/(f)$).</para>
/// </remarks>
public sealed record RootSumExpression : FunctionExpression
{
    private readonly RootSet? _roots;
    private readonly ImmutableArray<Expression> _letters;

    /// <summary>Creates the sum over the roots of $f$.</summary>
    /// <param name="coefficients">Ascending coefficients of the square-free $f$ (made monic).</param>
    /// <param name="term">The summand $g$ as a function of the root.</param>
    /// <exception cref="ArgumentException">$f$ has degree $\lt 1$ or a multiple root.</exception>
    public RootSumExpression(IReadOnlyList<Rational> coefficients, Func<Expression, Expression> term)
        : this(new RootSet(coefficients), (term ?? throw new ArgumentNullException(nameof(term)))(Placeholder)) { }

    /// <summary>
    /// Creates the sum over the roots of $f$ whose coefficients may contain letters, for example $\sum_{\alpha^5 + a\alpha + 1 = 0} \frac{e^{\alpha t}}{5\alpha^4 + a}$.
    /// The caller ensures that $f$ is square-free for the values of the letters; with numbers for all letters it is the sum over rational coefficients.
    /// </summary>
    /// <param name="coefficients">Ascending coefficients of $f$; the leading one must not vanish.</param>
    /// <param name="term">The summand $g$ as a function of the root.</param>
    public static Expression Of(IReadOnlyList<Expression> coefficients, Func<Expression, Expression> term)
    {
        ArgumentNullException.ThrowIfNull(coefficients);
        ArgumentNullException.ThrowIfNull(term);
        return Build([.. coefficients], term(Placeholder));
    }

    private static RootSumExpression Build(ImmutableArray<Expression> coefficients, Expression term)
    {
        if (coefficients.All(c => c is ConstantExpression))
        {
            return new(new RootSet([.. coefficients.Select(c => ((ConstantExpression)c).Value)]), term);
        }

        if (coefficients.Length < 2)
        {
            throw new ArgumentException("The polynomial must have degree at least 1.", nameof(coefficients));
        }

        return new(null, term, coefficients);
    }

    private RootSumExpression(RootSet? roots, Expression term, ImmutableArray<Expression> letters = default) : base("RootSum", term)
        => (_roots, _letters) = (roots, letters.IsDefault ? [] : letters);

    /// <summary>True if the coefficients of $f$ contain letters (see <see cref="Coefficients"/>).</summary>
    public bool IsParametric => _roots is null;

    /// <summary>The ascending coefficients of $f$ as expressions (monic if they are numbers).</summary>
    public ImmutableArray<Expression> Coefficients => _roots is null ? _letters : [.. _roots.Polynomial.Select(c => (Expression)new ConstantExpression(c))];

    /// <summary>The root in the summand.</summary>
    public static Expression Placeholder { get; } = new SummationRoot();

    /// <summary>The monic polynomial $f$ (ascending coefficients).</summary>
    /// <exception cref="InvalidOperationException">The coefficients contain letters.</exception>
    public ImmutableArray<Rational> Polynomial => _roots?.Polynomial ?? throw new InvalidOperationException("The polynomial has letters in its coefficients.");

    /// <summary>The summand $g$, in which <see cref="Placeholder"/> is the root.</summary>
    public Expression Term => Argument;

    /// <summary>The summand for a given value of the root.</summary>
    public Expression TermAt(Expression root) => Replace(Term, root);

    /// <summary>The sum over the same roots of another summand, for example of the derivative of <see cref="Term"/>.</summary>
    public RootSumExpression WithTerm(Expression term) => new(_roots, term, _letters);

    private static Expression Replace(Expression e, Expression root)
    {
        if (e is SummationRoot)
        {
            return root;
        }

        if (e is RootSumExpression)
        {
            return e;         // an inner sum has its own root
        }

        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        var replaced = children.Select(c => Replace(c, root)).ToArray();
        return replaced.Zip(children).All(p => ReferenceEquals(p.First, p.Second)) ? e : e.WithChildren(replaced);
    }

    /// <summary>The value for real variables, to <c>context.Digits</c> digits.</summary>
    /// <exception cref="NotSupportedException">The summand contains a function of a non-real argument other than $\exp$, $\ln$, $\sqrt{\;}$, $\sin$, $\cos$, $\tan$, $\sinh$, $\cosh$, $\tanh$, $\psi$ and its derivatives.</exception>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (_roots is null)
        {
            return Build([.. _letters.Select(c => (Expression)new ConstantExpression(c.Evaluate(variables)))], Term).Evaluate(variables);
        }

        var context = EvaluationContext.For(variables);
        int digits = context.Digits + 10;
        var inner = context.WithDigits(digits);
        var sum = Rational.Zero;
        foreach (var root in _roots.Values(digits + 5))
        {
            if (root.Im.IsNegative)
            {
                continue;           // counted with its conjugate
            }

            var value = Value(Term, root, inner, digits).Re;
            sum += root.Im.IsZero ? value : 2 * value;
        }
        return RationalMath.Round(sum, context.Digits);
    }

    internal override Ball EvaluateBall(in BallState state)
        => _roots is null ? base.EvaluateBall(state)
            : new Ball(Evaluate(state.Variables), BallEvaluator.Target(state.Digits), BallFlags.Opaque);

    /// <summary>
    /// <paramref name="function"/> as a complex function of <paramref name="variable"/> with principal branches ($\ln(-1) = i\pi$,
    /// $\sqrt{-4} = 2i$), to about <paramref name="digits"/> digits; other variables and constants come from <paramref name="context"/>.
    /// </summary>
    internal static Func<ComplexOf<Rational>, ComplexOf<Rational>> ComplexFunction(Expression function, string variable, EvaluationContext context, int digits)
    {
        var marked = function.Substitute(variable, Placeholder);
        var inner = context.WithDigits(digits);
        return z => Value(marked, z, inner, digits, principal: true);
    }

    private static ComplexOf<Rational> Value(Expression e, ComplexOf<Rational> root, EvaluationContext context, int digits, bool principal = false)
    {
        ComplexOf<Rational> Of(Expression u) => Value(u, root, context, digits, principal);
        ComplexOf<Rational> Rounded(ComplexOf<Rational> z) => new(Round(z.Re), Round(z.Im));
        Rational Round(Rational r) => r.IsInteger ? r : RationalMath.Round(r, digits + 20);

        switch (e)
        {
            case SummationRoot: return root;
            case RootSumExpression inner: return new(inner.Evaluate(context), Rational.Zero);
            case AddExpression a: return Of(a.Left) + Of(a.Right);
            case SubtractExpression s: return Of(s.Left) - Of(s.Right);
            case NegateExpression n: return -Of(n.Operand);
            case MultiplyExpression m: return Rounded(Of(m.Left) * Of(m.Right));
            case DivideExpression d:
                {
                    var divisor = Of(d.Right);
                    if (divisor.Re.IsZero && divisor.Im.IsZero)
                    {
                        throw new DivideByZeroException("Cannot divide by zero.");
                    }

                    return Rounded(Of(d.Left) / divisor);
                }
            case PowerExpression p:
                {
                    var (b, x) = (Of(p.Base), Of(p.Exponent));
                    if (x.Im.IsZero && x.Re.IsInteger && BigInteger.Abs(x.Re.Numerator) <= 100_000)
                    {
                        int n = (int)x.Re.Numerator;
                        var (result, square) = (ComplexOf<Rational>.One, b);
                        for (int k = Math.Abs(n); k > 0; k >>= 1)
                        {
                            if ((k & 1) == 1)
                            {
                                result = Significant(result * square, digits + 20);
                            }

                            if (k > 1)
                            {
                                square = Significant(square * square, digits + 20);
                            }
                        }
                        if (n >= 0)
                        {
                            return result;
                        }

                        if (result.Re.IsZero && result.Im.IsZero)
                        {
                            throw new DivideByZeroException("Cannot divide by zero.");
                        }

                        return ComplexOf<Rational>.One / result;
                    }
                    if (b.Re.IsZero && b.Im.IsZero)
                    {
                        return x.Re.IsPositive ? b : throw new DivideByZeroException("Cannot divide by zero.");
                    }

                    if (b.Im.IsZero && x.Im.IsZero && b.Re.IsPositive)
                    {
                        return new(RationalMath.Pow(b.Re, x.Re, digits), Rational.Zero);
                    }

                    var l = new ComplexOf<Rational>(RationalMath.Ln(b.Re * b.Re + b.Im * b.Im, digits) / 2, Arg(b, digits));
                    return Exp(Rounded(x * l), digits);
                }
            case FunctionExpression f when f.GetType() == typeof(FunctionExpression):
                {
                    var u = Of(f.Argument);
                    var name = f.FunctionName.ToLowerInvariant();
                    if (name is "ln" or "log")
                    {
                        // real antiderivative convention ln|u| unless the principal branch is asked for
                        if (u.Im.IsZero && !(principal && u.Re.IsNegative))
                        {
                            return new(RationalMath.Ln(Rational.Abs(u.Re), digits), Rational.Zero);
                        }

                        return new(RationalMath.Ln(u.Re * u.Re + u.Im * u.Im, digits) / 2, Arg(u, digits));
                    }
                    if (name is "digamma" or "psi")
                    {
                        return Digamma(u, digits);
                    }

                    if (name is "lngamma")
                    {
                        return LogGamma(u, digits);
                    }

                    if (name.StartsWith("polygamma", StringComparison.Ordinal) && int.TryParse(name.AsSpan(9), out int order) && order >= 1)
                    {
                        return Polygamma(order, u, digits);
                    }

                    if (u.Im.IsZero && !(principal && OutsideRealDomain(name, u.Re)))
                    {
                        return new(context.CallFunction(f.FunctionName, u.Re), Rational.Zero);
                    }

                    switch (name)
                    {
                        case "exp": return Exp(u, digits);
                        case "sin" or "cos":
                            {
                                // e^{iu} = p, e^{-iu} = q: cos u = (p + q)/2, sin u = (p - q)/(2i)
                                var p = Exp(new(-u.Im, u.Re), digits);
                                var q = Exp(new(u.Im, -u.Re), digits);
                                return name == "cos" ? new((p.Re + q.Re) / 2, (p.Im + q.Im) / 2) : new((p.Im - q.Im) / 2, (q.Re - p.Re) / 2);
                            }
                        case "sinh" or "cosh" or "tanh":
                            {
                                var p = Exp(u, digits);
                                var q = Exp(-u, digits);
                                ComplexOf<Rational> sinh = new((p.Re - q.Re) / 2, (p.Im - q.Im) / 2), cosh = new((p.Re + q.Re) / 2, (p.Im + q.Im) / 2);
                                return name == "sinh" ? sinh : name == "cosh" ? cosh : Rounded(sinh / cosh);
                            }
                        case "tan":
                            {
                                var p = Exp(new(-u.Im, u.Re), digits);
                                var q = Exp(new(u.Im, -u.Re), digits);
                                // (p - q) / (i (p + q))
                                return Rounded((p - q) / (ComplexOf<Rational>.I * (p + q)));
                            }
                        case "sqrt":
                            return Exp(new(RationalMath.Ln(u.Re * u.Re + u.Im * u.Im, digits) / 4, Arg(u, digits) / 2), digits);
                        case "cot" or "sec" or "csc" or "coth" or "sech" or "csch":
                            {
                                var inner = name switch { "cot" => "tan", "sec" => "cos", "csc" => "sin", "coth" => "tanh", "sech" => "cosh", _ => "sinh" };
                                var value = Of(new FunctionExpression(inner, f.Argument));
                                return value.Re.IsZero && value.Im.IsZero ? throw new DivideByZeroException("Cannot divide by zero.") : Rounded(ComplexOf<Rational>.One / value);
                            }
                        case "log10" or "lg" or "log2" or "ld" or "lb":
                            {
                                var l = Ln(u, digits + 5);
                                var scale = RationalMath.Ln(name is "log10" or "lg" ? 10 : 2, digits + 5);
                                return Rounded(new(l.Re / scale, l.Im / scale));
                            }
                        case var _ when Inverse(name, u, digits) is { } inverse: return inverse;
                        default: throw new NotSupportedException($"'{f.FunctionName}' of a non-real number in a sum over roots cannot be evaluated.");
                    }
                }
            default: return new(e.Evaluate(context), Rational.Zero);
        }
    }

    // the real functions that are not defined (or not real) at this argument, so that the principal complex branch is meant
    private static bool OutsideRealDomain(string name, Rational x) => name switch
    {
        "sqrt" or "log10" or "lg" or "log2" or "ld" or "lb" => x.IsNegative,
        "asin" or "arcsin" or "acos" or "arccos" => Rational.Abs(x) > 1,
        "acosh" or "arcosh" or "arccosh" => x < 1,
        "atanh" or "artanh" or "arctanh" => Rational.Abs(x) > 1,
        _ => false,
    };

    private static ComplexOf<Rational> Ln(ComplexOf<Rational> z, int digits) =>
        z.Re.IsZero && z.Im.IsZero
            ? throw new DivideByZeroException("The logarithm has a singularity at zero.")
            : new(RationalMath.Ln(z.Re * z.Re + z.Im * z.Im, digits) / 2, Arg(z, digits));

    // principal branches of the inverse trigonometric and area functions through ln and √
    private static ComplexOf<Rational>? Inverse(string name, ComplexOf<Rational> u, int digits)
    {
        int work = digits + 10;
        var one = ComplexOf<Rational>.One;
        var i = ComplexOf<Rational>.I;
        ComplexOf<Rational> Rounded(ComplexOf<Rational> z) => new(RationalMath.Round(z.Re, work), RationalMath.Round(z.Im, work));
        ComplexOf<Rational> Sqrt(ComplexOf<Rational> z)
        {
            if (z.Re.IsZero && z.Im.IsZero)
            {
                return z;
            }

            var l = Ln(z, work);
            return Rounded(Exp(new(l.Re / 2, l.Im / 2), work));
        }

        ComplexOf<Rational> Half(ComplexOf<Rational> z) => new(z.Re / 2, z.Im / 2);
        // arctan z = (i/2)(ln(1 - iz) - ln(1 + iz))
        ComplexOf<Rational> Atan() => Half(i * (Ln(one - i * u, work) - Ln(one + i * u, work)));
        ComplexOf<Rational>? result = name switch
        {
            "asin" or "arcsin" => -i * Ln(i * u + Sqrt(one - u * u), work),
            "acos" or "arccos" => -i * Ln(u + i * Sqrt(one - u * u), work),
            "atan" or "arctan" => Atan(),
            "acot" or "arccot" => new ComplexOf<Rational>(RationalMath.Pi(work) / 2) - Atan(),
            "asinh" or "arsinh" or "arcsinh" => Ln(u + Sqrt(u * u + one), work),
            "acosh" or "arcosh" or "arccosh" => Ln(u + Rounded(Sqrt(u + one) * Sqrt(u - one)), work),
            "atanh" or "artanh" or "arctanh" => Half(Ln(one + u, work) - Ln(one - u, work)),
            _ => null,
        };
        return result is { } r ? Rounded(r) : null;
    }

    // ψ(z) = ψ(z + N) - Σ 1/(z + k) and ψ(w) = ln w - 1/(2w) - Σ B_2k/(2k w^2k) for a large real part of w
    private static ComplexOf<Rational> Digamma(ComplexOf<Rational> z, int digits)
    {
        if (z.Im.IsZero && z.Re.IsInteger && !z.Re.IsPositive)
        {
            throw new DivideByZeroException("The digamma function has a pole there.");
        }

        int work = digits + 10;
        ComplexOf<Rational> Rounded(ComplexOf<Rational> v) => new(RationalMath.Round(v.Re, work), RationalMath.Round(v.Im, work));
        var one = ComplexOf<Rational>.One;
        var sum = ComplexOf<Rational>.Zero;
        for (; z.Re < work; z += one)
        {
            sum -= Rounded(one / z);
        }

        sum += new ComplexOf<Rational>(RationalMath.Ln(z.Re * z.Re + z.Im * z.Im, work) / 2, Arg(z, work)) - one / (z + z);
        var inverse = Rounded(one / Rounded(z * z));
        var power = inverse;
        var limit = Rational.Pow(10, -work);
        for (int k = 1; k <= 4 * work; k++)
        {
            var factor = -(Bernoulli(2 * k) / (2 * k));
            var term = new ComplexOf<Rational>(factor * power.Re, factor * power.Im);
            sum += Rounded(term);
            if (Rational.Abs(term.Re) + Rational.Abs(term.Im) < limit)
            {
                break;
            }

            power = new(RationalMath.Round(power.Re * inverse.Re - power.Im * inverse.Im, 4 * work), RationalMath.Round(power.Re * inverse.Im + power.Im * inverse.Re, 4 * work));
        }
        return Rounded(sum);
    }

    // ln Γ(z) = ln Γ(z + N) - Σ ln(z + k) and ln Γ(w) = (w - 1/2) ln w - w + ln(2π)/2 + Σ B_2k/(2k (2k-1) w^(2k-1)) for a large real
    // part of w. A real z gives ln|Γ(z)|; otherwise the branch is the conjugate-symmetric one, so exp of a sum over conjugate roots is exact.
    private static ComplexOf<Rational> LogGamma(ComplexOf<Rational> z, int digits)
    {
        if (z.Im.IsZero && z.Re.IsInteger && !z.Re.IsPositive)
        {
            throw new DivideByZeroException("The gamma function has a pole there.");
        }

        int work = digits + 10;
        ComplexOf<Rational> Rounded(ComplexOf<Rational> v) => new(RationalMath.Round(v.Re, work), RationalMath.Round(v.Im, work));
        ComplexOf<Rational> Log(ComplexOf<Rational> v) => v.Im.IsZero
            ? new(RationalMath.Ln(Rational.Abs(v.Re), work), Rational.Zero)
            : new(RationalMath.Ln(v.Re * v.Re + v.Im * v.Im, work) / 2, Arg(v, work));
        var one = ComplexOf<Rational>.One;
        var sum = ComplexOf<Rational>.Zero;
        for (; z.Re < work; z += one)
        {
            sum -= Rounded(Log(z));
        }

        var log = Log(z);
        sum += Rounded(new ComplexOf<Rational>(
            (z.Re - Rational.Half) * log.Re - z.Im * log.Im - z.Re + RationalMath.Ln(2 * RationalMath.Pi(work), work) / 2,
            (z.Re - Rational.Half) * log.Im + z.Im * log.Re - z.Im));
        var inverse = Rounded(one / z);
        var square = Rounded(inverse * inverse);
        var power = inverse;
        var limit = Rational.Pow(10, -work);
        for (int k = 1; k <= 4 * work; k++)
        {
            var factor = Bernoulli(2 * k) / (2 * k * (2 * k - 1));
            var term = Rounded(new ComplexOf<Rational>(factor * power.Re, factor * power.Im));
            sum += term;
            if (Rational.Abs(term.Re) + Rational.Abs(term.Im) < limit)
            {
                break;
            }

            power = new(RationalMath.Round(power.Re * square.Re - power.Im * square.Im, 4 * work), RationalMath.Round(power.Re * square.Im + power.Im * square.Re, 4 * work));
        }

        return Rounded(sum);
    }

    // ψ^(m)(z) = (-1)^(m+1) m! ζ(m+1, z) with ζ(s, z) = Σ_{k<N} (z+k)^-s + w^(1-s)/(s-1) + w^-s/2 + Σ_j B_2j (s)_(2j-1)/(2j)! w^(-s-2j+1), w = z + N
    private static ComplexOf<Rational> Polygamma(int m, ComplexOf<Rational> z, int digits)
    {
        if (z.Im.IsZero && z.Re.IsInteger && !z.Re.IsPositive)
        {
            throw new DivideByZeroException("The polygamma function has a pole there.");
        }

        int work = digits + 10, s = m + 1;
        ComplexOf<Rational> Rounded(ComplexOf<Rational> v) => new(RationalMath.Round(v.Re, work), RationalMath.Round(v.Im, work));
        ComplexOf<Rational> Power(ComplexOf<Rational> v, int k) { var r = ComplexOf<Rational>.One; for (int i = 0; i < k; i++) { r = Rounded(r * v); } return r; }
        var one = ComplexOf<Rational>.One;
        var sum = ComplexOf<Rational>.Zero;
        for (; z.Re < work; z += one)
        {
            sum += Rounded(one / Power(z, s));
        }

        var inverse = Rounded(one / z);
        var power = Power(inverse, s - 1);                                    // w^(1-s)
        sum += Rounded(new ComplexOf<Rational>(power.Re / (s - 1), power.Im / (s - 1)));
        power = Rounded(power * inverse);                                     // w^-s
        sum += new ComplexOf<Rational>(power.Re / 2, power.Im / 2);
        var square = Rounded(inverse * inverse);
        power = Rounded(power * inverse);                                     // w^(-s-1)
        var limit = Rational.Pow(10, -work);
        Rational rising = s, factorial = 2;                                   // (s)_(2j-1), (2j)!
        for (int j = 1; j <= 4 * work; j++)
        {
            var factor = Bernoulli(2 * j) * rising / factorial;
            var term = Rounded(new ComplexOf<Rational>(factor * power.Re, factor * power.Im));
            sum += term;
            if (Rational.Abs(term.Re) + Rational.Abs(term.Im) < limit)
            {
                break;
            }

            rising *= (s + 2 * j - 1) * (s + 2 * j);
            factorial *= (2 * j + 1) * (2 * j + 2);
            power = Rounded(power * square);
        }
        Rational sign = m % 2 == 1 ? 1 : -1, scale = sign;
        for (int i = 2; i <= m; i++)
        {
            scale *= i;
        }

        return Rounded(new ComplexOf<Rational>(scale * sum.Re, scale * sum.Im));
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Rational> Numbers = new();

    // B_m = -1/(m + 1) Σ_{j<m} (m+1 choose j) B_j
    private static Rational Bernoulli(int m) => Numbers.GetOrAdd(m, static m =>
    {
        if (m == 0)
        {
            return Rational.One;
        }

        if (m > 1 && m % 2 == 1)
        {
            return Rational.Zero;
        }

        var (sum, binomial) = (Rational.Zero, BigInteger.One);
        for (int j = 0; j < m; j++)
        {
            sum += binomial * Bernoulli(j);
            binomial = binomial * (m + 1 - j) / (j + 1);
        }
        return -sum / (m + 1);
    });

    // relative rounding: powers of small numbers keep their leading digits
    private static ComplexOf<Rational> Significant(ComplexOf<Rational> z, int digits)
    {
        var size = Rational.Abs(z.Re) + Rational.Abs(z.Im);
        if (size.IsZero)
        {
            return z;
        }

        int lead = (int)(((long)size.Denominator.GetBitLength() - (long)size.Numerator.GetBitLength()) * 30103 / 100000);
        int places = Math.Max(0, digits + lead + 1);
        return new(RationalMath.Round(z.Re, places), RationalMath.Round(z.Im, places));
    }

    private static ComplexOf<Rational> Exp(ComplexOf<Rational> z, int digits)
    {
        var r = RationalMath.Exp(z.Re, digits);
        return z.Im.IsZero ? new(r, Rational.Zero) : new(r * RationalMath.Cos(z.Im, digits), r * RationalMath.Sin(z.Im, digits));
    }

    // the argument in (-π, π]
    private static Rational Arg(ComplexOf<Rational> z, int digits)
    {
        if (z.Im.IsZero)
        {
            return z.Re.IsNegative ? RationalMath.Pi(digits) : Rational.Zero;
        }

        var half = RationalMath.Pi(digits) / 2;
        return (z.Im.IsPositive ? half : -half) - RationalMath.Atan(z.Re / z.Im, digits);
    }

    /// <summary>
    /// $\sum_{f(\alpha) = 0} \frac{p(\alpha)}{q(\alpha)}$ exactly, or <c>null</c> if $q$ vanishes at a root of $f$.
    /// </summary>
    public static Rational? Sum(IReadOnlyList<Rational> coefficients, Polynomial<Rational> p, Polynomial<Rational> q)
    {
        var f = global::AxiomSharp.Core.Algebra.Polynomial.Of([.. coefficients]).MakeMonic();
        var (g, s, _) = PolyMath.ExtendedGcd(q.DivRem(f).Remainder, f);
        if (g.Degree != 0)
        {
            return null;
        }

        var r = (Rational.One / g[0] * (p * s)).DivRem(f).Remainder;
        // Newton's identities for the power sums of the roots
        int n = f.Degree;
        var power = new Rational[n];
        power[0] = n;
        for (int k = 1; k < n; k++)
        {
            var sum = -k * f[n - k];
            for (int i = 1; i < k; i++)
            {
                sum -= f[n - i] * power[k - i];
            }

            power[k] = sum;
        }
        var total = Rational.Zero;
        for (int k = 0; k <= r.Degree; k++)
        {
            total += r[k] * power[k];
        }

        return total;
    }

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var term = Term.Simplify();
        if (term.IsZero)
        {
            return term;
        }

        if (_roots is null)
        {
            ImmutableArray<Expression> letters = [.. _letters.Select(c => c.Simplify())];
            return letters.All(c => c is ConstantExpression) ? Build(letters, term).Simplify() : Build(letters, term);
        }
        if (term.GetSymbols().Count == 0 && Quotient(term) is var (p, q) && Sum(Polynomial, p, q) is { } value)
        {
            return Expression.Constant(value);
        }

        return ReferenceEquals(term, Term) ? this : WithTerm(term);
    }

    // a rational function of the root alone
    private static (Polynomial<Rational> P, Polynomial<Rational> Q)? Quotient(Expression e)
    {
        var one = global::AxiomSharp.Core.Algebra.Polynomial.Of(Rational.One);
        switch (e)
        {
            case SummationRoot: return (global::AxiomSharp.Core.Algebra.Polynomial.X, one);
            case ConstantExpression c: return (global::AxiomSharp.Core.Algebra.Polynomial.Of(c.Value), one);
            case NegateExpression n: return Quotient(n.Operand) is var (p, q) ? (-p, q) : null;
            case AddExpression a: return Quotient(a.Left) is var (p1, q1) && Quotient(a.Right) is var (p2, q2) ? (p1 * q2 + p2 * q1, q1 * q2) : null;
            case SubtractExpression s: return Quotient(s.Left) is var (p3, q3) && Quotient(s.Right) is var (p4, q4) ? (p3 * q4 - p4 * q3, q3 * q4) : null;
            case MultiplyExpression m: return Quotient(m.Left) is var (p5, q5) && Quotient(m.Right) is var (p6, q6) ? (p5 * p6, q5 * q6) : null;
            case DivideExpression d: return Quotient(d.Left) is var (p7, q7) && Quotient(d.Right) is var (p8, q8) ? (p7 * q8, q7 * p8) : null;
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } w when k.IsInteger && BigInteger.Abs(k.Numerator) <= 64:
                return Quotient(w.Base) is var (p9, q9) ? k.IsNegative ? (q9.Pow((int)-k.Numerator), p9.Pow((int)-k.Numerator)) : (p9.Pow((int)k.Numerator), q9.Pow((int)k.Numerator)) : null;
            default: return null;
        }
    }

    /// <inheritdoc/>
    public override IReadOnlyList<Expression> GetChildren() => _roots is null ? [Term, .. _letters] : [Term];

    /// <inheritdoc/>
    public override Expression WithChildren(IReadOnlyList<Expression> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        if (_roots is null && children.Count == _letters.Length + 1)
        {
            return Build([.. children.Skip(1)], children[0]);
        }

        return children.Count == 1 ? WithTerm(children[0]) : throw new ArgumentException("Expected one child.", nameof(children));
    }

    /// <summary>Same polynomial and summand.</summary>
    public bool Equals(RootSumExpression? other) => other is not null && Coefficients.SequenceEqual(other.Coefficients) && Term.Equals(other.Term);

    /// <inheritdoc/>
    public override int GetHashCode() => Coefficients.Aggregate(Term.GetHashCode(), (h, c) => HashCode.Combine(h, c));

    /// <summary>E.g. <c>RootSum(α^4 + α + 1 = 0, ln(x - α))</c>.</summary>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"RootSum({Condition.ToString(format, formatProvider)} = 0, {Term.ToString(format, formatProvider)})";

    /// <summary>$f(\alpha)$ as an expression in <see cref="Placeholder"/>.</summary>
    internal Expression Condition => _roots is not null ? global::AxiomSharp.Core.Algebra.Polynomial.Of([.. Polynomial]).ToExpression(Placeholder)
        : Enumerable.Range(0, _letters.Length).Reverse().Where(k => !_letters[k].IsZero)
            .Select(k => k == 0 ? _letters[0] : _letters[k] is ConstantExpression { Value.IsOne: true } ? RootPower(k) : _letters[k] * RootPower(k))
            .Aggregate((a, b) => a + b);

    private static Expression RootPower(int k) => k == 1 ? Placeholder : Expression.Pow(Placeholder, k);

    /// <summary>The root in a summand: an opaque constant.</summary>
    internal sealed record SummationRoot() : FunctionExpression("α", new ConstantExpression(Rational.Zero))
    {
        public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
            => throw new NotSupportedException("The root of a RootSumExpression has a value only inside its sum.");

        public override IReadOnlyList<Expression> GetChildren() => [];

        public override Expression WithChildren(IReadOnlyList<Expression> children) => this;

        protected override Expression SimplifyInternal() => this;

        public override string ToString(string? format, IFormatProvider? formatProvider) => "α";
    }

    // the polynomial with its numerical roots, shared by all sums derived from one
    private sealed class RootSet
    {
        private (int Digits, ComplexOf<Rational>[] Values)? _cache;

        public RootSet(IReadOnlyList<Rational> coefficients)
        {
            ArgumentNullException.ThrowIfNull(coefficients);
            var f = global::AxiomSharp.Core.Algebra.Polynomial.Of([.. coefficients]);
            if (f.Degree < 1)
            {
                throw new ArgumentException("The polynomial must have degree at least 1.", nameof(coefficients));
            }

            if (PolyMath.Gcd(f, f.Derivative()).Degree > 0)
            {
                throw new ArgumentException("The polynomial must be square-free.", nameof(coefficients));
            }

            Polynomial = [.. f.MakeMonic().Coefficients];
        }

        public ImmutableArray<Rational> Polynomial { get; }

        public ComplexOf<Rational>[] Values(int digits)
        {
            if (_cache is { } c && c.Digits >= digits)
            {
                return c.Values;
            }

            ComplexOf<Rational>[] values = [.. PolynomialRoots.NumericRoots(global::AxiomSharp.Core.Algebra.Polynomial.Of([.. Polynomial]), digits).Select(r => r.Center)];
            _cache = (digits, values);
            return values;
        }
    }
}
