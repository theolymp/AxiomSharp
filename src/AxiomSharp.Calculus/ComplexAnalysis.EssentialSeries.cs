using System.Numerics;

namespace AxiomSharp.Calculus;

/// <summary>
/// Exact Laurent coefficients at $0$ of finite sums $P(z) + \sum_j Q_j(z)\,g_j(c_j z^{-k_j})$, where $P, Q_j$ are Laurent
/// polynomials in $z$ and $g_j \in \{\exp, \sin, \cos\}$: every coefficient is then a finite sum.
/// </summary>
internal static class EssentialSeries
{
    private const int MaxDegree = 40;

    private readonly record struct Factor(string Function, Rational Scale, int Order);

    private sealed record Term(int Power, Expression Coefficient, Factor? Factor);

    public static IReadOnlyList<Expression>? Coefficients(Expression f, string z, int minPower, int maxPower)
    {
        if (Parse(f, z) is not { } terms || terms.All(t => t.Factor is null))
        {
            return TwoSided(f, z, minPower, maxPower);
        }

        var result = new Expression[maxPower - minPower + 1];
        for (int j = minPower; j <= maxPower; j++)
        {
            Expression sum = Expression.Constant(Rational.Zero);
            foreach (var t in terms)
            {
                // z^m times a_n c^n z^{-nk} contributes to z^j for n = (m - j)/k
                if (t.Factor is not { } g)
                {
                    if (t.Power == j)
                    {
                        sum += t.Coefficient;
                    }

                    continue;
                }

                int difference = t.Power - j;
                if (difference < 0 || difference % g.Order != 0)
                {
                    continue;
                }

                var a = Taylor(g.Function, difference / g.Order);
                if (!a.IsZero)
                {
                    sum += t.Coefficient * Expression.Constant(a * Rational.Pow(g.Scale, difference / g.Order));
                }
            }

            result[j - minPower] = sum.Tidy();
            if (Steps.IsRecording && result[j - minPower] is not ConstantExpression { Value.IsZero: true })
            {
                Steps.AddFormula($"Coefficient of z^{{{j}}}", $"c_{{{j}}} = {result[j - minPower].ToLatex()}",
                    "Series of exp, sin and cos in c/z^k");
            }
        }

        return result;
    }

    // e^{az + b/z + c}: both halves of the exponent give infinite sums, c_j = lead^m sum (ab)^n / (n! (n+m)!) with m = |j|
    private static Expression[]? TwoSided(Expression f, string z, int minPower, int maxPower)
    {
        List<Expression> arguments = f switch
        {
            FunctionExpression { FunctionName: KnownFunctions.Exp } e => [e.Argument],
            MultiplyExpression { Left: FunctionExpression { FunctionName: KnownFunctions.Exp } l, Right: FunctionExpression { FunctionName: KnownFunctions.Exp } r } => [l.Argument, r.Argument],
            _ => [],
        };
        Rational a = Rational.Zero, b = Rational.Zero;
        Expression c = Expression.Constant(Rational.Zero);
        foreach (var argument in arguments)
        {
            if (Parse(argument.Tidy(), z) is not { } parts)
            {
                return null;
            }

            foreach (var t in parts)
            {
                if (t.Factor is not null || Math.Abs(t.Power) > 1)
                {
                    return null;
                }

                if (t.Power == 0)
                {
                    c += t.Coefficient;
                }
                else if (t.Coefficient.Tidy() is ConstantExpression { Value: var v })
                {
                    (a, b) = t.Power == 1 ? (a + v, b) : (a, b + v);
                }
                else
                {
                    return null;
                }
            }
        }

        if (a.IsZero || b.IsZero)
        {
            return null;
        }

        var product = a * b;
        var root = Expression.Sqrt(Expression.Constant(Rational.Abs(product))).Tidy();
        var bessel = product.IsPositive ? "besseli" : "besselj";
        var constant = Expression.Exp(c.Tidy()).Tidy();
        var result = new Expression[maxPower - minPower + 1];
        for (int j = minPower; j <= maxPower; j++)
        {
            int m = Math.Abs(j);
            var value = Expression.Function($"{bessel}[{m}]", (Expression.Constant(2) * root).Tidy());
            var scale = m == 0 ? Expression.Constant(Rational.One)
                : (Expression.Constant(Rational.Pow(j > 0 ? a : b, m)) / Expression.Pow(root, Expression.Constant(m))).Tidy();
            result[j - minPower] = (constant * scale * value).Tidy();
        }

        Steps.Add("exp(az + b/z) generates Bessel functions: the coefficient of z^j is a two-sided sum", null, "generating function of the Bessel functions");
        return result;
    }

    private static Rational Taylor(string function, int n)
    {
        bool present = function switch { "sin" => n % 2 == 1, "cos" => n % 2 == 0, _ => true };
        if (!present)
        {
            return Rational.Zero;
        }

        BigInteger factorial = 1;
        for (int i = 2; i <= n; i++)
        {
            factorial *= i;
        }

        return new Rational(function != "exp" && n / 2 % 2 == 1 ? -1 : 1, factorial);
    }

    private static List<Term>? Parse(Expression e, string z)
    {
        if (!e.DependsOn(z))
        {
            return [new Term(0, e, null)];
        }

        switch (e)
        {
            case VariableExpression:
                return [new Term(1, Expression.Constant(Rational.One), null)];
            case NegateExpression n:
                return Parse(n.Operand, z) is { } inner ? Negate(inner) : null;
            case AddExpression a:
                return Parse(a.Left, z) is { } l && Parse(a.Right, z) is { } r ? [.. l, .. r] : null;
            case SubtractExpression s:
                return Parse(s.Left, z) is { } sl && Parse(s.Right, z) is { } sr ? [.. sl, .. Negate(sr)] : null;
            case MultiplyExpression m:
                return Parse(m.Left, z) is { } ml && Parse(m.Right, z) is { } mr ? Product(ml, mr) : null;
            case DivideExpression d:
                return Parse(d.Left, z) is { } num && Parse(d.Right, z) is [{ Factor: null } den] && Invert(den) is { } inverse
                    ? Product(num, [inverse])
                    : null;
            case PowerExpression p when p.Exponent is ConstantExpression { Value: var v } && v.IsInteger && Rational.Abs(v) <= MaxDegree:
                {
                    if (Parse(p.Base, z) is not { } b)
                    {
                        return null;
                    }

                    var exponent = (int)v.Numerator;
                    if (exponent < 0)
                    {
                        if (b is not [{ Factor: null } single] || Invert(single) is not { } reciprocal)
                        {
                            return null;
                        }

                        b = [reciprocal];
                        exponent = -exponent;
                    }

                    List<Term>? power = [new Term(0, Expression.Constant(Rational.One), null)];
                    for (int i = 0; i < exponent && power is not null; i++)
                    {
                        power = Product(power, b);
                    }

                    return power;
                }

            case FunctionExpression g when g.GetType() == typeof(FunctionExpression):
                {
                    var name = g.FunctionName.ToLowerInvariant();
                    if (name is not ("exp" or "sin" or "cos")
                        || Parse(g.Argument, z) is not [{ Factor: null, Power: < 0 and >= -MaxDegree } u]
                        || u.Coefficient.Tidy() is not ConstantExpression { Value: var c } || c.IsZero)
                    {
                        return null;
                    }

                    return [new Term(0, Expression.Constant(Rational.One), new Factor(name, c, -u.Power))];
                }

            default:
                return null;
        }
    }

    private static List<Term> Negate(List<Term> terms) => [.. terms.Select(t => t with { Coefficient = -t.Coefficient })];

    private static Term? Invert(Term t)
        => t.Coefficient.Tidy() is var c && c is ConstantExpression { Value.IsZero: true }
            ? null
            : new Term(-t.Power, (Expression.Constant(Rational.One) / c).Tidy(), null);

    // products of two transcendental factors are not Laurent polynomials times one function
    private static List<Term>? Product(List<Term> left, List<Term> right)
    {
        var result = new List<Term>();
        foreach (var a in left)
        {
            foreach (var b in right)
            {
                if ((a.Factor is not null && b.Factor is not null) || Math.Abs(a.Power + b.Power) > MaxDegree || result.Count > 400)
                {
                    return null;
                }

                result.Add(new Term(a.Power + b.Power, (a.Coefficient * b.Coefficient).Tidy(), a.Factor ?? b.Factor));
            }
        }

        return result;
    }
}
