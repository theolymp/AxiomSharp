namespace AxiomSharp.Physics;

/// <summary>
/// Symbolic helpers for <see cref="PhysicalFormula"/>: isolating an unknown that occurs once (inverting sums, products,
/// powers and functions) and eliminating radicals from an equation by isolating and raising to a power.
/// </summary>
internal static class EquationSolving
{
    private static bool Has(Expression e, string u) => e.GetVariables().Contains(u);

    private static Expression C(Rational r) => Expression.Constant(r);

    #region Isolation

    /// <summary>
    /// Solves $L = R$ for <paramref name="u"/> if it occurs exactly once: the outermost operation around it is undone on both
    /// sides until it stands alone. Even powers and periodic functions are inverted on the principal branch (non-negative
    /// root, $\arcsin$, $\arccos$, $\arctan$). Returns <c>null</c> if the unknown occurs more than once or inside an operation
    /// without an inverse.
    /// </summary>
    public static Expression? Isolate(Expression lhs, Expression rhs, string u)
    {
        bool l = Has(lhs, u), r = Has(rhs, u);
        if (l == r)
        {
            return null;
        }

        if (!l)
        {
            (lhs, rhs) = (rhs, lhs);
        }

        var notes = new List<(string Text, string Rule)>();
        while (true)
        {
            switch (lhs)
            {
                case VariableExpression v when v.Name == u:
                    foreach (var (text, rule) in notes)
                    {
                        Steps.Add(text, rule: rule);
                    }

                    return rhs;
                case AddExpression { Left: var a, Right: var b }:
                    if (Has(a, u) == Has(b, u))
                    {
                        return null;
                    }

                    (lhs, rhs) = Has(a, u) ? (a, rhs - b) : (b, rhs - a);
                    break;
                case SubtractExpression { Left: var a, Right: var b }:
                    if (Has(a, u) == Has(b, u))
                    {
                        return null;
                    }

                    (lhs, rhs) = Has(a, u) ? (a, rhs + b) : (b, a - rhs);
                    break;
                case MultiplyExpression { Left: var a, Right: var b }:
                    if (Has(a, u) == Has(b, u))
                    {
                        return null;
                    }

                    (lhs, rhs) = Has(a, u) ? (a, rhs / b) : (b, rhs / a);
                    break;
                case DivideExpression { Left: var a, Right: var b }:
                    if (Has(a, u) == Has(b, u))
                    {
                        return null;
                    }

                    (lhs, rhs) = Has(a, u) ? (a, rhs * b) : (b, a / rhs);
                    break;
                case NegateExpression { Operand: var a }:
                    (lhs, rhs) = (a, -rhs);
                    break;
                case PowerExpression { Base: var b, Exponent: ConstantExpression { Value: var k } } when Has(b, u) && !k.IsZero:
                    // b^k = rhs  =>  b = rhs^(1/k) (principal root for even k)
                    notes.Add(($"Raise both sides to the power 1/({k})", k.Denominator > 1 ? "undo the root" : "take the root"));
                    (lhs, rhs) = (b, k == -1 ? 1 / rhs : Expression.Pow(rhs, C(k.Reciprocal())));
                    break;
                case PowerExpression { Base: var b, Exponent: var x } when !Has(b, u) && Has(x, u):
                    // b^x = rhs  =>  x = ln(rhs) / ln(b)
                    notes.Add(("Take the logarithm of both sides", "undo the exponential"));
                    (lhs, rhs) = (x, Expression.Log(rhs) / Expression.Log(b));
                    break;
                case FunctionExpression f when Has(f.Argument, u) && Inverse(f.FunctionName, rhs) is { } inverted:
                    notes.Add(($"Apply the inverse function of {f.FunctionName} to both sides", "inverse function"));
                    (lhs, rhs) = (f.Argument, inverted);
                    break;
                default:
                    return null;
            }
        }
    }

    /// <summary>The inverse $f^{-1}(y)$ of a built-in function (principal branch), or <c>null</c>.</summary>
    private static Expression? Inverse(string name, Expression y) => name switch
    {
        "exp" => Expression.Log(y),
        "ln" or "log" => Expression.Exp(y),
        "log10" or "lg" => Expression.Pow(C(10), y),
        "log2" or "ld" or "lb" => Expression.Pow(C(2), y),
        "sqrt" => Expression.Pow(y, C(2)),
        "cbrt" => Expression.Pow(y, C(3)),
        "sin" => Expression.Function("arcsin", y),
        "cos" => Expression.Function("arccos", y),
        "tan" => Expression.Function("arctan", y),
        "arcsin" or "asin" => Expression.Sin(y),
        "arccos" or "acos" => Expression.Cos(y),
        "arctan" or "atan" => Expression.Tan(y),
        "sinh" => Expression.Function("arsinh", y),
        "cosh" => Expression.Function("arcosh", y),
        "tanh" => Expression.Function("artanh", y),
        "arsinh" or "asinh" or "arcsinh" => Expression.Function("sinh", y),
        "arcosh" or "acosh" or "arccosh" => Expression.Function("cosh", y),
        "artanh" or "atanh" or "arctanh" => Expression.Function("tanh", y),
        _ => null,
    };

    /// <summary>Simplifies <paramref name="e"/> if the simplifier succeeds, otherwise returns it unchanged.</summary>
    public static Expression TrySimplify(Expression e)
    {
        try { return e.Simplify(); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException) { return e; }
    }

    #endregion

    #region Radical elimination

    /// <summary>A radical $y = B^{1/n}$ in the unknown.</summary>
    private sealed record Radical(Expression Base, int Index);

    /// <summary>
    /// Removes every radical $B(u)^{p/n}$ from $E(u) = 0$. The chosen radical $y = B^{1/n}$ (one that does not occur inside
    /// another radical) is treated as a new unknown: $E$ becomes a quotient $N(y)/D(y)$ whose coefficients are free of $y$,
    /// $N$ is reduced modulo $y^n = B$ to $\sum_{k &lt; n} c_k y^k$, and $y$ is eliminated with the norm
    /// $c_0^2 - c_1^2 B$ ($n = 2$, i.e. isolate $c_1 y = -c_0$ and square), $c_0^3 + c_1^3 B + c_2^3 B^2 - 3c_0c_1c_2B$ ($n = 3$)
    /// or $(-c_0)^n - c_1^n B$ (a single term in $y$). Every solution of $E = 0$ is a zero of the result, which may have
    /// additional (spurious) zeros, so the caller checks every candidate against the original equation. Returns <c>null</c>
    /// if a radical cannot be removed this way or the unknown also occurs inside a transcendental function.
    /// </summary>
    public static Expression? EliminateRadicals(Expression e, string u, int maxSteps = 8)
    {
        for (int step = 0; step < maxSteps; step++)
        {
            if (!IsAlgebraic(e, u))
            {
                return null;
            }

            var radicals = new List<Radical>();
            CollectRadicals(e, u, radicals);
            if (radicals.Count == 0)
            {
                return e;
            }
            // a radical that does not occur inside the base of another one
            var r = radicals.FirstOrDefault(c => radicals.All(o => o == c || !ContainsRadical(o.Base, c)));
            if (r is null)
            {
                return null;
            }

            if (Decompose(e, r) is not var (num, _))
            {
                return null;
            }

            var c = Reduce(num, r);
            Expression? next;
            if (c.Skip(1).All(x => x is null))
            {
                next = c[0] ?? C(Rational.Zero);
            }
            else if (r.Index == 2)
            {
                next = Sub(Mul(c[0], c[0]), Mul(Mul(c[1], c[1]), r.Base));
            }
            else if (r.Index == 3)
            {
                next = Sub(Add(Add(Pow(c[0], 3), Mul(Pow(c[1], 3), r.Base)), Mul(Pow(c[2], 3), Pow(r.Base, 2))),
                    Mul(Mul(Mul(Mul(c[0], c[1]), c[2]), r.Base), C(3)));
            }
            else if (c.Skip(2).All(x => x is null))
            {
                next = Sub(Pow(Neg(c[0]), r.Index), Mul(Pow(c[1], r.Index), r.Base));
            }
            else
            {
                return null;
            }

            next ??= C(Rational.Zero);
            if (Steps.IsRecording)
            {
                Steps.AddFormula(
                    $"Isolate the radical and raise both sides to the power {r.Index} (y = ({r.Base})^(1/{r.Index}), y^{r.Index} = {r.Base})",
                    $"{next.ToLatex()} = 0", rule: "eliminate a radical");
            }

            e = next;
        }
        return null;
    }

    /// <summary>True if <paramref name="u"/> enters only through rational operations and constant rational powers.</summary>
    private static bool IsAlgebraic(Expression e, string u)
    {
        if (!Has(e, u))
        {
            return true;
        }

        return e switch
        {
            VariableExpression => true,
            PowerExpression { Exponent: ConstantExpression } p => IsAlgebraic(p.Base, u),
            PowerExpression => false,
            FunctionExpression { FunctionName: KnownFunctions.Sqrt or KnownFunctions.Cbrt } f => IsAlgebraic(f.Argument, u),
            FunctionExpression => false,
            _ => e.GetChildren().All(c => IsAlgebraic(c, u)),
        };
    }

    private static Radical? AsRadical(Expression e, string u) => e switch
    {
        PowerExpression { Base: var b, Exponent: ConstantExpression { Value: var k } } when !k.IsInteger && Has(b, u) && k.Denominator <= 12
            => new Radical(b, (int)k.Denominator),
        FunctionExpression { FunctionName: KnownFunctions.Sqrt, Argument: var a } when Has(a, u) => new Radical(a, 2),
        FunctionExpression { FunctionName: KnownFunctions.Cbrt, Argument: var a } when Has(a, u) => new Radical(a, 3),
        _ => null,
    };

    private static void CollectRadicals(Expression e, string u, List<Radical> list)
    {
        if (!Has(e, u))
        {
            return;
        }

        if (AsRadical(e, u) is { } r && !list.Contains(r))
        {
            list.Add(r);
        }

        foreach (var c in e.GetChildren())
        {
            CollectRadicals(c, u, list);
        }
    }

    /// <summary>The power $m$ with $e = y^m$ for the radical $y$, or <c>null</c> if <paramref name="e"/> is not a power of it.</summary>
    private static int? RadicalPower(Expression e, Radical r)
    {
        switch (e)
        {
            case PowerExpression { Base: var b, Exponent: ConstantExpression { Value: var k } } when b == r.Base && !k.IsInteger:
                var m = k * r.Index;
                return m.IsInteger && BigInteger.Abs(m.Numerator) <= 64 ? (int)m.Numerator : null;
            case FunctionExpression { FunctionName: KnownFunctions.Sqrt, Argument: var a } when a == r.Base && r.Index == 2:
                return 1;
            case FunctionExpression { FunctionName: KnownFunctions.Cbrt, Argument: var a } when a == r.Base && r.Index == 3:
                return 1;
            default:
                return null;
        }
    }

    private static bool ContainsRadical(Expression e, Radical r)
        => RadicalPower(e, r) is not null || e.GetChildren().Any(c => ContainsRadical(c, r));

    /// <summary>Writes <paramref name="e"/> as $N(y)/D(y)$ with coefficients free of the radical $y$ (null entries are zero).</summary>
    private static (Expression?[] Num, Expression?[] Den)? Decompose(Expression e, Radical r)
    {
        if (RadicalPower(e, r) is int m)
        {
            return m >= 0 ? (Monomial(m), [One]) : ([One], Monomial(-m));
        }

        if (!ContainsRadical(e, r))
        {
            return ([e], [One]);
        }

        switch (e)
        {
            case NegateExpression { Operand: var a }:
                return Decompose(a, r) is var (na, da) ? (PNeg(na), da) : null;
            case AddExpression or SubtractExpression:
                {
                    var c = e.GetChildren();
                    if (Decompose(c[0], r) is not var (a, b) || Decompose(c[1], r) is not var (p, q))
                    {
                        return null;
                    }

                    var right = PMul(p, b);
                    return (PAdd(PMul(a, q), e is AddExpression ? right : PNeg(right)), PMul(b, q));
                }
            case MultiplyExpression:
                {
                    var c = e.GetChildren();
                    return Decompose(c[0], r) is var (a, b) && Decompose(c[1], r) is var (p, q) ? (PMul(a, p), PMul(b, q)) : null;
                }
            case DivideExpression:
                {
                    var c = e.GetChildren();
                    return Decompose(c[0], r) is var (a, b) && Decompose(c[1], r) is var (p, q) ? (PMul(a, q), PMul(b, p)) : null;
                }
            case PowerExpression { Base: var b0, Exponent: ConstantExpression { Value: { IsInteger: true } k } } when BigInteger.Abs(k.Numerator) <= 16:
                {
                    if (Decompose(b0, r) is not var (a, b))
                    {
                        return null;
                    }

                    Expression?[] n = [One], d = [One];
                    for (int j = 0; j < (int)BigInteger.Abs(k.Numerator); j++) { n = PMul(n, a); d = PMul(d, b); }
                    return k.Numerator.Sign >= 0 ? (n, d) : (d, n);
                }
            default:
                return null;
        }
    }

    /// <summary>Reduces $\sum_k a_k y^k$ modulo $y^n = B$ to degree below $n$.</summary>
    private static Expression?[] Reduce(Expression?[] a, Radical r)
    {
        var c = (Expression?[])a.Clone();
        for (int k = c.Length - 1; k >= r.Index; k--)
        {
            if (c[k] is null)
            {
                continue;
            }

            c[k - r.Index] = Add(c[k - r.Index], Mul(c[k], r.Base));
            c[k] = null;
        }
        var result = new Expression?[r.Index];
        for (int k = 0; k < Math.Min(c.Length, r.Index); k++)
        {
            result[k] = c[k];
        }

        return result;
    }

    private static readonly Expression One = C(Rational.One);

    private static Expression?[] Monomial(int m)
    {
        var p = new Expression?[m + 1];
        p[m] = One;
        return p;
    }

    private static Expression?[] PNeg(Expression?[] a) => [.. a.Select(Neg)];

    private static Expression?[] PAdd(Expression?[] a, Expression?[] b)
    {
        var r = new Expression?[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = Add(i < a.Length ? a[i] : null, i < b.Length ? b[i] : null);
        }

        return r;
    }

    private static Expression?[] PMul(Expression?[] a, Expression?[] b)
    {
        var r = new Expression?[a.Length + b.Length - 1];
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] is not null)
            {
                for (int j = 0; j < b.Length; j++)
                {
                    r[i + j] = Add(r[i + j], Mul(a[i], b[j]));
                }
            }
        }

        return r;
    }

    // Expression arithmetic with null as zero and folding of rational constants.
    private static Expression? Add(Expression? a, Expression? b)
    {
        if (a is null)
        {
            return b;
        }

        if (b is null)
        {
            return a;
        }

        if (a is ConstantExpression { Value: var x } && b is ConstantExpression { Value: var y })
        {
            return (x + y).IsZero ? null : C(x + y);
        }

        return a + b;
    }

    private static Expression? Sub(Expression? a, Expression? b) => Add(a, Neg(b));

    private static Expression? Neg(Expression? a) => a switch
    {
        null => null,
        ConstantExpression { Value: var x } => C(-x),
        NegateExpression { Operand: var o } => o,
        _ => -a,
    };

    private static Expression? Mul(Expression? a, Expression? b)
    {
        if (a is null || b is null)
        {
            return null;
        }

        if (a is ConstantExpression { Value: var x })
        {
            if (b is ConstantExpression { Value: var y })
            {
                return C(x * y);
            }

            if (x.IsOne)
            {
                return b;
            }
        }
        if (b is ConstantExpression { Value.IsOne: true })
        {
            return a;
        }

        return a * b;
    }

    private static Expression? Pow(Expression? a, int k)
    {
        Expression? r = One;
        for (int i = 0; i < k; i++)
        {
            r = Mul(r, a);
        }

        return r;
    }

    #endregion
}
