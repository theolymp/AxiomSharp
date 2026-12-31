using System.Numerics;

namespace AxiomSharp.Calculus;

/// <summary>
/// Exact Laurent coefficients at $0$ of finite sums $P(z) + \sum_j Q_j(z)\,g_j(c_j z^{-k_j})$, where $P, Q_j$ are Laurent
/// polynomials in $z$ and $g_j \in \{\exp, \sin, \cos\}$: every coefficient is then a finite sum. The argument may also be
/// $a + c z^{-k}$ (addition theorems), and $\exp(c z^{-k})$ may be divided by a linear $1 - z/p$: then the coefficient is
/// $p^{-i}$ times the rest of the exponential series of $c/p^k$.
/// </summary>
internal static class EssentialSeries
{
    private const int MaxDegree = 40;

    private readonly record struct Factor(string Function, Rational Scale, int Order);

    // Coefficient z^Power Factor / (1 - z/Pole)
    private sealed record Term(int Power, Expression Coefficient, Factor? Factor, Rational? Pole = null);

    public static IReadOnlyList<Expression>? Coefficients(Expression f, string z, int minPower, int maxPower)
    {
        if (Parse(f, z) is not { } terms || terms.All(t => t.Factor is null)
            || terms.Any(t => t.Pole is not null && t.Factor is { Function: not "exp" }))
        {
            return TwoSided(f, z, minPower, maxPower);
        }

        var result = new Expression[maxPower - minPower + 1];
        for (int j = minPower; j <= maxPower; j++)
        {
            Expression sum = Expression.Constant(Rational.Zero);
            foreach (var t in terms)
            {
                if (t.Pole is { } p)
                {
                    sum += t.Coefficient * GeometricCoefficient(t.Factor, p, j - t.Power);
                    continue;
                }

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

    // the coefficient of z^i in g(c/z^k) / (1 - z/p): the sum of c^n/n! p^{-(nk + i)} over all n >= 0 with nk + i >= 0
    private static Expression GeometricCoefficient(Factor? factor, Rational p, int i)
    {
        var scale = Expression.Constant(Rational.Pow(p, -i));
        if (factor is not { } g)
        {
            return i >= 0 ? scale : Expression.Constant(Rational.Zero);
        }

        var argument = g.Scale * Rational.Pow(p, -g.Order);
        Expression rest = Expression.Exp(Expression.Constant(argument));
        // the first terms of the exponential series belong to negative powers of 1/(1 - z/p)
        for (int n = 0; i < 0 && n * g.Order < -i; n++)
        {
            rest -= Expression.Constant(Taylor("exp", n) * Rational.Pow(argument, n));
        }

        return scale * rest;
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
                return Parse(d.Left, z) is { } num && Parse(d.Right, z) is { } den && Reciprocal(den) is { } inverse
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
                        if (Reciprocal(b) is not { } reciprocal)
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
                    return name is "exp" or "sin" or "cos" && Parse(g.Argument, z) is { } argument ? Transcendental(name, argument) : null;
                }

            default:
                return null;
        }
    }

    // exp, sin or cos of a + c z^-k, separated by the addition theorems
    private static List<Term>? Transcendental(string name, List<Term> argument)
    {
        if (argument.Any(t => t.Factor is not null || t.Pole is not null || t.Power > 0 || t.Power < -MaxDegree))
        {
            return null;
        }

        Expression Sum(int power) => argument.Where(t => t.Power == power)
            .Aggregate((Expression)Expression.Constant(Rational.Zero), (s, t) => s + t.Coefficient).Simplify();

        var poles = argument.Select(t => t.Power).Where(m => m < 0).Distinct().Where(m => Sum(m) is not ConstantExpression { Value.IsZero: true }).ToList();
        if (poles is not [var power] || Sum(power) is not ConstantExpression { Value: var c })
        {
            return null;
        }

        var a = Sum(0);
        var factor = new Factor(name, c, -power);
        var one = Expression.Constant(Rational.One);
        if (a is ConstantExpression { Value.IsZero: true })
        {
            return [new Term(0, one, factor)];
        }

        Expression Of(string function) => Expression.Function(function, a).Tidy();
        return name switch
        {
            "exp" => [new Term(0, Of("exp"), factor)],
            "sin" => [new Term(0, Of("sin"), factor with { Function = "cos" }), new Term(0, Of("cos"), factor)],
            _ => [new Term(0, Of("cos"), factor), new Term(0, (-Of("sin")).Tidy(), factor with { Function = "sin" })],
        };
    }

    // 1/t for a single power of z, or 1/(u + v z) = (1/u) / (1 - z/p) with the pole p = -u/v
    private static Term? Reciprocal(List<Term> terms)
    {
        if (terms.Any(t => t.Factor is not null || t.Pole is not null))
        {
            return null;
        }

        if (terms is [var single])
        {
            return Invert(single);
        }

        var parts = terms.GroupBy(t => t.Power)
            .Select(g => (Power: g.Key, Sum: g.Aggregate((Expression)Expression.Constant(Rational.Zero), (s, t) => s + t.Coefficient).Simplify()))
            .Where(g => g.Sum is not ConstantExpression { Value.IsZero: true })
            .OrderBy(g => g.Power)
            .ToList();
        if (parts is [var only])
        {
            return Invert(new Term(only.Power, only.Sum, null));
        }

        return parts is [{ Power: 0, Sum: ConstantExpression { Value: var u } }, { Power: 1, Sum: ConstantExpression { Value: var v } }]
            ? new Term(0, Expression.Constant(Rational.One / u), null, -u / v)
            : null;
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
                if ((a.Factor is not null && b.Factor is not null) || (a.Pole is not null && b.Pole is not null) || Math.Abs(a.Power + b.Power) > MaxDegree || result.Count > 400)
                {
                    return null;
                }

                result.Add(new Term(a.Power + b.Power, (a.Coefficient * b.Coefficient).Tidy(), a.Factor ?? b.Factor, a.Pole ?? b.Pole));
            }
        }

        return result;
    }
}
