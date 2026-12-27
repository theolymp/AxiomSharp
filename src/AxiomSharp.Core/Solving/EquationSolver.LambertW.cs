using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

// constants of the form q e^t with a rational q, decided without evaluating anything
internal static class ExponentialForm
{
    public static (Rational Factor, Expression Exponent)? Split(Expression e)
    {
        switch (e)
        {
            case ConstantExpression c: return (c.Value, Expression.Constant(Rational.Zero));
            case FunctionExpression { FunctionName: "e", Argument: ConstantExpression { Value.IsOne: true } }: return (Rational.One, Expression.Constant(Rational.One));
            case FunctionExpression { FunctionName: "exp" } f: return (Rational.One, f.Argument);
            case PowerExpression { Left: FunctionExpression { FunctionName: "e" } } p: return (Rational.One, p.Right);
            case PowerExpression { Right: ConstantExpression { Value: var n } } p when n.IsInteger && Rational.Abs(n) <= 64:
                return Split(p.Left) is var (b, s) && (!b.IsZero || n.IsPositive) ? (Rational.Pow(b, (int)n.Numerator), s * Expression.Constant(n)) : null;
            case NegateExpression n: return Split(n.Operand) is var (q, t) ? (-q, t) : null;
            case MultiplyExpression m: return Split(m.Left) is var (a, u) && Split(m.Right) is var (b2, v) ? (a * b2, u + v) : null;
            case DivideExpression d: return Split(d.Left) is var (x, y) && Split(d.Right) is var (z, w) && !z.IsZero ? (x / z, y - w) : null;
            default: return null;
        }
    }
}

public partial class EquationSolver
{
    private enum LambertKind { Power, Logarithm, SelfPower }

    // coefficient * x^Degree * e^(Rate x), times ln x or x^x
    private sealed record LambertTerm(Expression Coefficient, int Degree, Expression Rate, LambertKind Kind);

    /// <summary>
    /// Equations that reduce to $w e^w = u$: $(a x + b)e^{kx} = c$, $x \ln x = c$, $a^x = b x + d$ and $x^x = c$ for $x \gt 0$,
    /// with numbers or exact constants as parameters. There is no real $w$ for $u \lt -1/e$, exactly one for $u = -1/e$ or
    /// $u \ge 0$, and two ($W_0$, $W_{-1}$) in between. <c>null</c>: not of these forms, or the case could not be decided.
    /// </summary>
    private static SolutionResult? SolveLambertW(Expression f, string variable)
    {
        if (!f.GetVariables().SetEquals([variable]) || LambertTerms(f, variable) is not { } terms)
        {
            return null;
        }

        var zero = Expression.Constant(Rational.Zero);
        var one = Expression.Constant(Rational.One);
        var grouped = new List<LambertTerm>();
        foreach (var t in terms)
        {
            int i = grouped.FindIndex(g => g.Degree == t.Degree && g.Kind == t.Kind && (g.Rate - t.Rate).Simplify().IsZero);
            if (i < 0)
            {
                grouped.Add(t);
            }
            else
            {
                grouped[i] = grouped[i] with { Coefficient = grouped[i].Coefficient + t.Coefficient };
            }
        }

        grouped = [.. grouped.Select(g => g with { Coefficient = g.Coefficient.Simplify(), Rate = g.Rate.Simplify() }).Where(g => !g.Coefficient.IsZero)];
        var constant = grouped.FirstOrDefault(g => g is { Degree: 0, Kind: LambertKind.Power } && g.Rate.IsZero)?.Coefficient ?? zero;
        var rest = grouped.Where(g => !(g is { Degree: 0, Kind: LambertKind.Power } && g.Rate.IsZero)).ToList();
        Expression k;
        Expression t0 = zero;
        Func<Expression, Expression> back;
        Func<Expression, Expression> forward;
        string form;
        if (rest is [{ Kind: LambertKind.Logarithm, Degree: 1 } log] && log.Rate.IsZero)
        {
            k = (-constant / log.Coefficient).Simplify();
            back = w => Expression.Exp(w);
            forward = root => Expression.Log(root);
            form = $"{variable} ln {variable} = {k}: w = ln {variable}";
        }
        else if (rest is [{ Kind: LambertKind.SelfPower, Degree: 0 } self] && self.Rate.IsZero)
        {
            var c = (-constant / self.Coefficient).Simplify();
            if (SignOfConstant(c) is not > 0)
            {
                return null;
            }

            k = ExponentialForm.Split(c) is var (q, exponent) && q.IsOne ? exponent.Simplify() : Expression.Log(c).Simplify();
            back = w => Expression.Exp(w);
            forward = root => Expression.Log(root);
            form = $"{variable}^{variable} = {c} with {variable} > 0: {variable} ln {variable} = {k}, w = ln {variable}";
        }
        else if (rest.All(g => g.Kind == LambertKind.Power) && rest.Count is 1 or 2
                 && rest.FirstOrDefault(g => g.Degree == 1 && !g.Rate.IsZero) is { } lead && rest.All(g => g.Rate.Equals(lead.Rate)))
        {
            var (a, s) = (lead.Coefficient, lead.Rate);
            var b = rest.FirstOrDefault(g => g.Degree == 0)?.Coefficient ?? zero;
            k = (-constant * s / a).Simplify();
            t0 = (s * b / a).Simplify();
            back = w => w / s - b / a;
            forward = root => s * (root + b / a);
            form = $"({a} {variable} + {b}) e^({s} {variable}) = {(-constant).Simplify()}: w = {s} ({variable} + {(b / a).Simplify()})";
        }
        else if (rest.Count == 2 && rest.FirstOrDefault(g => g.Degree == 1 && g.Rate.IsZero) is { } linear
                 && rest.FirstOrDefault(g => g.Degree == 0 && !g.Rate.IsZero) is { } power)
        {
            var (alpha, beta, s) = (power.Coefficient, linear.Coefficient, power.Rate);
            k = (s * alpha / beta).Simplify();
            t0 = (-s * constant / beta).Simplify();
            back = w => -w / s - constant / beta;
            forward = root => -s * (root + constant / beta);
            form = $"{alpha} e^({s} {variable}) + {beta} {variable} + {constant} = 0: w = -{s} ({variable} + {(constant / beta).Simplify()})";
        }
        else
        {
            return null;
        }

        if (SignOfConstant(k) is not { } sign)
        {
            return null;
        }

        bool selfPower = rest is [{ Kind: LambertKind.SelfPower }];
        var u = t0.IsZero ? k : (k * Expression.Exp(t0)).Simplify();

        // u against -1/e: equality is shown symbolically, the two inequalities with certified enclosures
        bool tangent = sign < 0 && ExponentialForm.Split(k) is var (factor, shift) && factor == -Rational.One
                       && (shift + t0 + one).Simplify().IsZero;
        var branches = new List<Expression>();
        if (tangent)
        {
            branches.Add(Expression.Constant(-Rational.One));
        }
        else if (sign >= 0)
        {
            branches.Add(Expression.LambertW(u).Simplify());
        }
        else
        {
            if (SignOfConstant(k * Expression.Exp(t0 + one) + one) is not { } side || side == 0)
            {
                return null;
            }

            if (side > 0)
            {
                branches.Add(Expression.LambertWm1(u).Simplify());
                branches.Add(Expression.LambertW(u).Simplify());
            }
        }

        var steps = new List<string>
        {
            form,
            $"w e^w = u with u = {u}",
            branches.Count switch
            {
                0 => selfPower ? $"u < -1/e: there is no solution with {variable} > 0" : "u < -1/e: there is no real solution",
                2 => "-1/e < u < 0: two real branches, W_0 and W_-1",
                _ => tangent ? "u = -1/e: the two branches meet at w = -1" : "u >= 0: only the branch W_0",
            },
        };

        var solutions = branches.Select(w => back(w).Simplify()).ToList();
        ImmutableArray<RealRoot> certified = [];
        if (solutions.Count > 0)
        {
            try
            {
                using (Steps.Suppress())
                {
                    certified = CertifiedRoots.Find(f, variable).Roots;
                }
            }
            catch (Exception e) when (e is NotSupportedException or ArgumentException or ArithmeticException) { }
        }

        var values = new List<Rational>();
        for (int i = 0; i < solutions.Count; i++)
        {
            Rational value;
            try { value = solutions[i].Evaluate(40); }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException) { return null; }

            var near = (Rational.Abs(value) > 1 ? Rational.Abs(value) : Rational.One) / new Rational(BigInteger.Pow(10, 10));
            // of two close roots, the lower branch has w < -1 and the principal one w > -1
            int side = i == 0 ? -1 : 1;
            if (certified.FirstOrDefault(r => r.Exact is { } x && Rational.Abs(r.Value - value) < near
                    && (solutions.Count < 2 || SignOfConstant(forward(x) + one) == side)) is { Exact: { } exact })
            {
                solutions[i] = exact;
            }

            values.Add(value);
        }

        solutions = [.. solutions.Zip(values).OrderBy(p => p.Second).Select(p => p.First)];
        steps.AddRange(solutions.Select(s => $"{variable} = {s}"));
        foreach (var s in steps)
        {
            Steps.Add(s, rule: "Lambert W");
        }

        return new SolutionResult([.. solutions], "Lambert W function", true, [.. steps]) { IsComplete = !selfPower };   // x^x = c may also hold for negative integers x
    }

    // the sign of a constant, or null if it is not proved within 200 digits
    private static int? SignOfConstant(Expression c)
    {
        var simplified = c.Simplify();
        if (simplified is ConstantExpression { Value: var q })
        {
            return q.Numerator.Sign;
        }

        try { return simplified.ToReal().TrySign(200, out var sign) ? sign : null; }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException or ArgumentException or InvalidOperationException) { return null; }
    }

    // f as a sum of terms, or null if some part is not of this shape
    private static List<LambertTerm>? LambertTerms(Expression e, string x)
    {
        var zero = Expression.Constant(Rational.Zero);
        var one = Expression.Constant(Rational.One);
        List<LambertTerm> Single(Expression c, int degree, Expression rate, LambertKind kind = LambertKind.Power) => [new(c, degree, rate, kind)];
        if (!e.GetVariables().Contains(x))
        {
            return Single(e, 0, zero);
        }

        // rate x + offset, or null
        (Expression Rate, Expression Offset)? Linear(Expression g)
            => PolynomialSolver.Coefficients(g, x) is { } c && c.Keys.All(d => d is 0 or 1) && c.TryGetValue(1, out var rate)
                ? (rate, c.GetValueOrDefault(0, zero)) : null;

        switch (e)
        {
            case VariableExpression: return Single(one, 1, zero);
            case AddExpression a:
                return LambertTerms(a.Left, x) is { } al && LambertTerms(a.Right, x) is { } ar ? [.. al, .. ar] : null;
            case SubtractExpression s:
                return LambertTerms(s.Left, x) is { } sl && LambertTerms(s.Right, x) is { } sr
                    ? [.. sl, .. sr.Select(t => t with { Coefficient = -t.Coefficient })] : null;
            case NegateExpression n:
                return LambertTerms(n.Operand, x)?.Select(t => t with { Coefficient = -t.Coefficient }).ToList();
            case MultiplyExpression m:
                {
                    if (LambertTerms(m.Left, x) is not { } left || LambertTerms(m.Right, x) is not { } right || left.Count * right.Count > 16)
                    {
                        return null;
                    }

                    var product = new List<LambertTerm>();
                    foreach (var p in left)
                    {
                        foreach (var q in right)
                        {
                            var kind = p.Kind == LambertKind.Power ? q.Kind : p.Kind;
                            int degree = p.Degree + q.Degree;
                            var rate = p.Rate + q.Rate;
                            if (degree > 1 || p.Kind != LambertKind.Power && q.Kind != LambertKind.Power
                                || kind == LambertKind.SelfPower && (degree != 0 || !rate.Simplify().IsZero))
                            {
                                return null;
                            }

                            product.Add(new(p.Coefficient * q.Coefficient, degree, rate, kind));
                        }
                    }

                    return product;
                }
            case DivideExpression d:
                {
                    if (LambertTerms(d.Left, x) is not { } numerator
                        || LambertTerms(d.Right, x) is not [{ Degree: 0, Kind: LambertKind.Power } below]
                        || SignOfConstant(below.Coefficient) is null or 0)
                    {
                        return null;
                    }

                    return [.. numerator.Select(t => t with { Coefficient = t.Coefficient / below.Coefficient, Rate = t.Rate - below.Rate })];
                }
            case FunctionExpression { FunctionName: "exp" } f:
                return Linear(f.Argument) is var (fr, fo) ? Single(Expression.Exp(fo), 0, fr) : null;
            case FunctionExpression { FunctionName: "ln" or "log", Argument: VariableExpression }:
                return Single(one, 0, zero, LambertKind.Logarithm);
            case PowerExpression { Left: VariableExpression, Right: VariableExpression }:
                return Single(one, 0, zero, LambertKind.SelfPower);
            case PowerExpression p when !p.Left.GetVariables().Contains(x):
                {
                    if (Linear(p.Right) is not var (rate, offset))
                    {
                        return null;
                    }

                    if (p.Left is FunctionExpression { FunctionName: "e" })
                    {
                        return Single(Expression.Exp(offset), 0, rate);
                    }

                    return SignOfConstant(p.Left) is > 0 && SignOfConstant(p.Left - one) is not (null or 0)
                        ? Single(Expression.Pow(p.Left, offset), 0, rate * Expression.Log(p.Left)) : null;
                }
            default: return null;
        }
    }
}
