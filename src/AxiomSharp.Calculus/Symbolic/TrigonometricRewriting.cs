using System.Numerics;
using AxiomSharp.Core.Optimization;

namespace AxiomSharp.Calculus;

/// <summary>
/// Rewriting of trigonometric expressions: angles of sums and multiples into functions of the single angles
/// (<see cref="TrigExpand"/>), products and powers into functions of sums of angles (<see cref="TrigReduce"/>), and the
/// shortest of the equivalent forms (<see cref="TrigSimplify"/>).
/// </summary>
/// <remarks>
/// <para>Both directions are identities for all real angles. Expanding uses
/// $\sin(a+b) = \sin a\cos b + \cos a\sin b$ and $\cos(a+b) = \cos a\cos b - \sin a\sin b$, with $n\,u$ for an integer
/// $n$ read as $u + u + \dots + u$; $\tan$, $\cot$, $\sec$ and $\csc$ become quotients of $\sin$ and $\cos$ first.
/// Reducing uses the product-to-sum formulas
/// $\sin a\sin b = \tfrac12(\cos(a-b) - \cos(a+b))$, $\cos a\cos b = \tfrac12(\cos(a-b) + \cos(a+b))$ and
/// $\sin a\cos b = \tfrac12(\sin(a+b) + \sin(a-b))$ until every term holds at most one $\sin$ or $\cos$.</para>
/// <para>A trigonometric polynomial written as a sum of $\sin(k u)$ and $\cos(k u)$ is unique, so expanding and then
/// reducing decides identities like $\sin 2x = 2\sin x\cos x$: the difference becomes $0$.</para>
/// </remarks>
public static class TrigonometricRewriting
{
    private static readonly Expression One = Expression.Constant(Rational.One);
    private static readonly Expression Half = Expression.Constant(new Rational(1, 2));

    /// <summary>
    /// Writes $\sin$, $\cos$, $\tan$, $\cot$, $\sec$ and $\csc$ of sums and integer multiples as polynomials in
    /// $\sin$ and $\cos$ of the single angles: $\sin 2x \to 2\sin x\cos x$, $\cos(x+y) \to \cos x\cos y - \sin x\sin y$.
    /// </summary>
    public static Expression TrigExpand(this Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return Collect(Map(expression, ExpandFunction));
    }

    /// <summary>
    /// Writes products and powers of $\sin$ and $\cos$ as sums of single $\sin$ and $\cos$ of sums of angles:
    /// $\sin^2 x \to \tfrac12 - \tfrac12\cos 2x$, $\sin x\cos x \to \tfrac12\sin 2x$.
    /// </summary>
    public static Expression TrigReduce(this Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var expanded = Map(expression, RatioFunction).Expand();
        var terms = new List<Expression>();
        Terms(expanded, false, terms);
        var reduced = terms.Count == 0 ? Expression.Constant(Rational.Zero) : terms.Select(ReduceTerm).Aggregate((a, b) => a + b);
        return Collect(reduced);
    }

    /// <summary>
    /// The shortest of several equivalent forms: the expression itself, its expanded and its reduced form, and the
    /// normal form modulo $\sin^2 u + \cos^2 u = 1$. Identities come out as constants:
    /// $\sin 2x - 2\sin x\cos x \to 0$, $\cos^4 x - \sin^4 x \to \cos 2x$, $\tan x\cos x \to \sin x$.
    /// </summary>
    public static Expression TrigSimplify(this Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var candidates = new List<Expression> { expression.Tidy() };
        void Try(Func<Expression> make)
        {
            try { candidates.Add(make()); }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or DivideByZeroException or OverflowException) { }
        }
        Expression? expanded = null;
        Try(() => expanded = expression.TrigExpand());
        Try(() => TrigRationalNormalizer.Normalize(expression));
        if (expanded is not null)
        {
            Try(() => TrigRationalNormalizer.Normalize(expanded));
            Try(() => TrigRationalNormalizer.Normalize(expanded, eliminateSine: true));
            Try(() => expanded.TrigReduce());
        }
        Try(() => expression.TrigReduce());
        return candidates.MinBy(Size)!;
    }

    // expanded, like terms collected
    private static Expression Collect(Expression e) => e.Expand().Simplify().Expand().Tidy();

    private static int Size(Expression e) => ParallelExpressionProcessor.EstimateComplexity(e);

    // ---------------------------------------------------------------- expansion

    private static Expression Map(Expression e, Func<FunctionExpression, Expression> f) => e switch
    {
        FunctionExpression fn => f(fn with { Argument = Map(fn.Argument, f) }),
        AddExpression a => Map(a.Left, f) + Map(a.Right, f),
        SubtractExpression s => Map(s.Left, f) - Map(s.Right, f),
        MultiplyExpression m => Map(m.Left, f) * Map(m.Right, f),
        DivideExpression d => Map(d.Left, f) / Map(d.Right, f),
        PowerExpression p => new PowerExpression(Map(p.Base, f), Map(p.Exponent, f)),
        NegateExpression n => -Map(n.Operand, f),
        _ => e,
    };

    // tan, cot, sec, csc as quotients of sin and cos of the same angle
    private static Expression RatioFunction(FunctionExpression f) => f.FunctionName switch
    {
        "tan" => Expression.Sin(f.Argument) / Expression.Cos(f.Argument),
        "cot" => Expression.Cos(f.Argument) / Expression.Sin(f.Argument),
        "sec" => One / Expression.Cos(f.Argument),
        "csc" => One / Expression.Sin(f.Argument),
        _ => f,
    };

    private static Expression ExpandFunction(FunctionExpression f)
    {
        if (f.FunctionName is not (KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc))
        {
            return f;
        }

        var (s, c) = SinCos(f.Argument);
        return f.FunctionName switch
        {
            "sin" => s,
            "cos" => c,
            "tan" => s / c,
            "cot" => c / s,
            "sec" => One / c,
            _ => One / s,
        };
    }

    // sin and cos of an angle as polynomials in sin and cos of its parts
    private static (Expression Sin, Expression Cos) SinCos(Expression angle)
    {
        var parts = new List<Expression>();
        Terms(angle, false, parts);
        if (parts.Count == 0)
        {
            return (Expression.Constant(Rational.Zero), One);
        }

        (Expression S, Expression C)? total = null;
        foreach (var part in parts)
        {
            var next = SinCosOfTerm(part);
            total = total is not { } t ? next : (t.S * next.Cos + t.C * next.Sin, t.C * next.Cos - t.S * next.Sin);
        }
        return (total!.Value.S, total.Value.C);
    }

    private static (Expression Sin, Expression Cos) SinCosOfTerm(Expression term)
    {
        var (k, rest) = IntegerFactor(term);
        if (rest is null)
        {
            return (Expression.Sin(term), Expression.Cos(term));   // a constant angle stays as it is
        }

        var (s1, c1) = (Expression.Sin(rest), Expression.Cos(rest));
        var n = (int)BigInteger.Abs(k);
        Expression s = s1, c = c1;
        for (var i = 1; i < n; i++)
        {
            (s, c) = (s * c1 + c * s1, c * c1 - s * s1);
        }

        return k.Sign < 0 ? (-s, c) : (s, c);
    }

    // term = k * rest with an integer k, |k| at most 12 (larger multiples stay as one angle)
    private static (BigInteger K, Expression? Angle) IntegerFactor(Expression term)
    {
        switch (term)
        {
            case ConstantExpression:
                return (BigInteger.One, null);
            case NegateExpression n:
                var (k, r) = IntegerFactor(n.Operand);
                return r is null ? (k, null) : (-k, r);
            case MultiplyExpression { Left: ConstantExpression { Value: var v } } m
                when v.Denominator.IsOne && BigInteger.Abs(v.Numerator) is var a && a >= 1 && a <= 12:
                return (v.Numerator, m.Right);
            default:
                return (BigInteger.One, term);
        }
    }

    // the summands of a sum (with their signs)
    private static void Terms(Expression e, bool negate, List<Expression> into)
    {
        switch (e)
        {
            case AddExpression a: Terms(a.Left, negate, into); Terms(a.Right, negate, into); break;
            case SubtractExpression s: Terms(s.Left, negate, into); Terms(s.Right, !negate, into); break;
            case NegateExpression n: Terms(n.Operand, !negate, into); break;
            case ConstantExpression { Value.IsZero: true }: break;
            default: into.Add(negate ? -e : e); break;
        }
    }

    // ---------------------------------------------------------------- reduction

    private static Expression ReduceTerm(Expression term)
    {
        var factors = new List<Expression>();
        Expression coefficient = One;
        Factors(term, factors, ref coefficient);
        if (factors.Count < 2 || factors.Any(f => f is not FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos }))
        {
            // nothing to combine, or the term holds sin/cos together with something else (a quotient, say)
            var trig = factors.Where(f => f is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos }).ToList();
            if (trig.Count < 2)
            {
                return term;
            }

            var other = factors.Where(f => f is not FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos }).Aggregate(coefficient, (a, b) => a * b);
            return other * Combine(trig);
        }
        return coefficient * Combine(factors);
    }

    // a product of sin and cos factors as a sum of single sin and cos (a polynomial in them of degree 1)
    private static Expression Combine(List<Expression> factors)
    {
        var sum = new List<(Expression Coefficient, Expression? Function)> { (One, null) };
        foreach (var factor in factors)
        {
            var f = (FunctionExpression)factor;
            var next = new List<(Expression, Expression?)>();
            foreach (var (c, g) in sum)
            {
                if (g is null) { next.Add((c, f)); continue; }
                foreach (var (c2, h) in Product((FunctionExpression)g, f))
                {
                    next.Add((c * c2, h));
                }
            }
            sum = next;
        }
        return sum.Select(t => t.Function is null ? t.Coefficient : t.Coefficient * t.Function).Aggregate((a, b) => a + b);
    }

    // product-to-sum for two factors; the results are single sin/cos (or constants) with sign-normalized angles
    private static IEnumerable<(Expression, Expression?)> Product(FunctionExpression g, FunctionExpression f)
    {
        var (a, b) = (g.Argument, f.Argument);
        var plus = (a + b).Expand().Tidy();
        var minus = (a - b).Expand().Tidy();
        switch (g.FunctionName, f.FunctionName)
        {
            case ("sin", "sin"):
                yield return Signed(Half, "cos", minus);
                yield return Signed(-Half, "cos", plus);
                break;
            case ("cos", "cos"):
                yield return Signed(Half, "cos", minus);
                yield return Signed(Half, "cos", plus);
                break;
            case ("sin", "cos"):
                yield return Signed(Half, "sin", plus);
                yield return Signed(Half, "sin", minus);
                break;
            default: // cos a sin b = (sin(a+b) - sin(a-b))/2
                yield return Signed(Half, "sin", plus);
                yield return Signed(-Half, "sin", minus);
                break;
        }
    }

    // c * fn(angle) with sin(-u) = -sin u, cos(-u) = cos u, sin 0 = 0, cos 0 = 1
    private static (Expression, Expression?) Signed(Expression c, string fn, Expression angle)
    {
        if (angle is ConstantExpression { Value.IsZero: true })
        {
            return fn == "cos" ? (c, null) : (Expression.Constant(Rational.Zero), null);
        }

        if (IsNegative(angle))
        {
            angle = (-angle).Expand().Tidy();
            if (fn == "sin")
            {
                c = -c;
            }
        }
        return (c, new FunctionExpression(fn, angle));
    }

    private static bool IsNegative(Expression e) => e switch
    {
        NegateExpression => true,
        ConstantExpression { Value: var v } => v.Numerator.Sign < 0,
        MultiplyExpression { Left: ConstantExpression { Value: var v } } => v.Numerator.Sign < 0,
        AddExpression a => IsNegative(a.Left),
        SubtractExpression s => IsNegative(s.Left),
        _ => false,
    };

    private static void Factors(Expression e, List<Expression> into, ref Expression coefficient)
    {
        switch (e)
        {
            case MultiplyExpression m: Factors(m.Left, into, ref coefficient); Factors(m.Right, into, ref coefficient); break;
            case NegateExpression n: coefficient = -coefficient; Factors(n.Operand, into, ref coefficient); break;
            case ConstantExpression: coefficient = coefficient * e; break;
            case PowerExpression { Base: FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } b, Exponent: ConstantExpression { Value: var k } }
                when k.Denominator.IsOne && k.Numerator >= 1 && k.Numerator <= 32:
                for (var i = 0; i < (int)k.Numerator; i++)
                {
                    into.Add(b);
                }

                break;
            default: into.Add(e); break;
        }
    }
}
