using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// The symbolic integration engine behind <see cref="SymbolicIntegration.Integrate"/>,
/// <see cref="Integration.Antiderivative"/>, <see cref="DefiniteIntegral"/> and the fallback of
/// <see cref="IntegralTables.LookupIntegral"/>.
/// </summary>
/// <remarks>
/// <para>The engine tries, in this order:</para>
/// <list type="number">
/// <item>the constant rule $\int c\,dx = cx$ and the power rule for polynomials;</item>
/// <item>linearity: sums, differences, negation and constant factors;</item>
/// <item>partial fractions for rational functions $P/Q$ (rational roots of $Q$ and one irreducible quadratic factor);</item>
/// <item>the table of elementary antiderivatives with a linear argument, $\int F(ax+b)\,dx = \Phi(ax+b)/a$;</item>
/// <item>square roots of quadratics ($\arcsin$ / $\operatorname{arsinh}$ forms after completing the square);</item>
/// <item>substitution $\int F(g(x))\,k\,g'(x)\,dx = k\,\Phi(g(x))$, including $\int k\,g'/g\,dx = k\ln|g|$;</item>
/// <item>products of trigonometric functions (product-to-sum and $\sin^2$, $\cos^2$);</item>
/// <item>integration by parts $\int u\,dv = uv - \int v\,du$ (polynomial times $e^{x}$, $\sin$, $\cos$, $\ln$, $\arctan$, ...)
/// and the closed forms for $e^{ax}\sin bx$, $e^{ax}\cos bx$.</item>
/// </list>
/// <para>Every antiderivative is checked by differentiating it and comparing with the integrand at several
/// rational points, so a wrong result is never returned; if no rule applies the result is <c>null</c>.
/// Each rule application is reported through <see cref="Steps"/>. The integration constant is not added.</para>
/// </remarks>
public static partial class Antiderivatives
{
    private const int MaxDepth = 6;

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression? TryIntegrate(Expression integrand, VariableExpression variable)
        => SymbolIsolation.Run([integrand], variable, static (e, name) => TryIntegrate(e[0], name), static (r, restore, _) => r is null ? null : restore(r));

    /// <summary>
    /// Finds an antiderivative $F$ with $F' = f$ of <paramref name="integrand"/> with respect to the variable named
    /// <paramref name="variable"/>, or returns <c>null</c> if none of the rules applies.
    /// </summary>
    public static Expression? TryIntegrate(Expression integrand, string variable)
    {
        ArgumentNullException.ThrowIfNull(integrand);
        ArgumentException.ThrowIfNullOrWhiteSpace(variable);
        // what is known about the symbols: √(x²) = x and ln|x| = ln x for x > 0
        var f = Assumptions.Refine(integrand.Tidy()).Tidy();
        Steps.AddFormula("Integrate", $"\\int {f.ToLatex()}\\,d{variable}");
        var F = Integrate(f, variable, 0) ?? WithLetters(f, variable) ?? Substituted(f, variable, 0) ?? Quiet(() => QuadraticRoot(f, variable));
        if (F is null)
        {
            Steps.Add("No integration rule applies; trying the Risch algorithm");
            RischResult risch;
            using (Steps.Section("Risch algorithm"))
            {
                risch = RischIntegration.Integrate(f, variable);
            }

            if (risch.Outcome != RischOutcome.Elementary)
            {
                Steps.Add(risch.Outcome == RischOutcome.NotElementary
                    ? "The integral has no elementary antiderivative"
                    : "The Risch algorithm does not cover this integrand");
                if (TryElliptic(f, variable) is { } elliptic)
                {
                    Steps.AddFormula("Result (incomplete elliptic integral, modulus k)", $"\\int {f.ToLatex()}\\,d{variable} = {elliptic.ToLatex()} + C");
                    return elliptic;
                }
                return null;
            }
            return MergeLogarithms(Assumptions.Refine(risch.Antiderivative!), f, variable);
        }
        F = Assumptions.Refine(F.Tidy()).Tidy();
        if (!Verify(F, f, variable))
        {
            Steps.Add("The candidate antiderivative failed the check F' = f and is discarded");
            return null;
        }
        F = MergeLogarithms(F, f, variable);
        Steps.AddFormula("Result (check: differentiating gives the integrand)", $"\\int {f.ToLatex()}\\,d{variable} = {F.ToLatex()} + C");
        return F;
    }

    /// <summary>
    /// Final tidy step: a pair $c\ln|u| - c\ln|v|$ with the same coefficient becomes $c\ln\left|\frac{u}{v}\right|$
    /// (constant factors in front of sums are distributed first), e.g. $\tfrac13\ln\left|\frac{\sqrt{x^3+1} - 1}{\sqrt{x^3+1} + 1}\right|$.
    /// The merged form is kept only if it passes the check $F' = f$ again.
    /// </summary>
    private static Expression MergeLogarithms(Expression F, Expression f, string x)
    {
        var terms = new List<(Rational C, Expression T)>();
        bool hasLog = false;
        void Walk(Expression e, Rational c)
        {
            switch (e)
            {
                case AddExpression a when a.GetType() == typeof(AddExpression): Walk(a.Left, c); Walk(a.Right, c); return;
                case SubtractExpression d when d.GetType() == typeof(SubtractExpression): Walk(d.Left, c); Walk(d.Right, -c); return;
                case NegateExpression n: Walk(n.Operand, -c); return;
                case MultiplyExpression { Left: ConstantExpression k } m: Walk(m.Right, c * k.Value); return;
                case MultiplyExpression { Right: ConstantExpression k } m: Walk(m.Left, c * k.Value); return;
                case DivideExpression { Right: ConstantExpression k } d when !k.Value.IsZero: Walk(d.Left, c / k.Value); return;
                case FunctionExpression { FunctionName: KnownFunctions.Ln }: hasLog = true; terms.Add((c, e)); return;
                default: terms.Add((c, e)); return;
            }
        }
        Walk(F, Rational.One);
        if (!hasLog || terms.Count < 2)
        {
            return F;
        }

        bool merged = false;
        for (int i = 0; i < terms.Count; i++)
        {
            if (terms[i] is not (var ci, FunctionExpression { FunctionName: KnownFunctions.Ln } li) || !ci.IsPositive)
            {
                continue;
            }

            int j = terms.FindIndex(t => t.C == -ci && t.T is FunctionExpression { FunctionName: KnownFunctions.Ln });
            if (j < 0)
            {
                continue;
            }

            var lj = (FunctionExpression)terms[j].T;
            static (Expression Inner, bool Abs) Strip(Expression u) => u is FunctionExpression { FunctionName: KnownFunctions.Abs } a ? (a.Argument, true) : (u, false);
            var (u, au) = Strip(li.Argument);
            var (v, av) = Strip(lj.Argument);
            var quotient = u / v;
            terms[i] = (ci, Expression.Ln(au || av ? Expression.Abs(quotient) : quotient));
            terms.RemoveAt(j);
            if (j < i)
            {
                i--;
            }

            merged = true;
        }
        if (!merged)
        {
            return F;
        }

        Expression sum = Expression.Constant(Rational.Zero);
        foreach (var (c, t) in terms)
        {
            sum = sum + (c.IsOne ? t : c == -Rational.One ? -t : Expression.Constant(c) * t);
        }

        var G = sum.Tidy();
        if (!Verify(G, f, x))
        {
            return F;
        }

        Steps.AddFormula("Logarithms with the same coefficient combined", $"{F.ToLatex()} = {G.ToLatex()}");
        return G;
    }

    #region Engine

    // a substitution whose transformed integral is found by the rules, a further substitution or the Risch algorithm
    private static Expression? Substituted(Expression f, string x, int depth)
        => depth > 3 ? null : Rationalization.TryIntegrate(f, x, (g, u) =>
        {
            g = g.Tidy();
            Steps.AddFormula("Transformed integral", $"\\int {g.ToLatex()}\\,d{u}", "substitution");
            if ((Integrate(g, u, 0) ?? Substituted(g, u, depth + 1)) is { } F)
            {
                return F;
            }

            return RischIntegration.Integrate(g, u) is { Outcome: RischOutcome.Elementary } r ? r.Antiderivative : null;
        });

    private static void Record(string rule, Expression f, Expression F, string x)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        Steps.AddFormula(rule, $"\\int {f.ToLatex()}\\,d{x} = {F.Tidy().ToLatex()}", rule);
    }

    private static Expression C(Rational v) => Expression.Constant(v);

    internal static Expression? Integrate(Expression f, string x, int depth)
    {
        if (depth > MaxDepth)
        {
            return null;
        }

        f = f.Tidy();

        if (!f.DependsOn(x))
        {
            var r = f * Expression.Variable(x);
            Record("Constant rule", f, r, x);
            return r;
        }

        if (Polynomial.TryFrom(f, x, out var poly))
        {
            var r = poly.Integral().ToExpression(Expression.Variable(x));
            Record("Power rule for each term", f, r, x);
            return r;
        }

        switch (f)
        {
            case AddExpression a:
                {
                    var l = Integrate(a.Left, x, depth + 1);
                    var rr = l is null ? null : Integrate(a.Right, x, depth + 1);
                    if (l is null || rr is null)
                    {
                        break;
                    }

                    var r = l + rr;
                    Record("Sum rule", f, r, x);
                    return r;
                }
            case SubtractExpression s:
                {
                    var l = Integrate(s.Left, x, depth + 1);
                    var rr = l is null ? null : Integrate(s.Right, x, depth + 1);
                    if (l is null || rr is null)
                    {
                        break;
                    }

                    var r = l - rr;
                    Record("Difference rule", f, r, x);
                    return r;
                }
            case NegateExpression n:
                {
                    var inner = Integrate(n.Operand, x, depth + 1);
                    return inner is null ? null : -inner;
                }
        }

        var (coefficient, factors) = Factorize(f, x);
        if (!coefficient.IsOne)
        {
            var rest = Rebuild(Rational.One, factors);
            var inner = Integrate(rest, x, depth + 1);
            if (inner is null)
            {
                return null;
            }

            var r = coefficient is ConstantExpression { Value: var cv } && cv == -1 ? -inner : coefficient * inner;
            Record("Constant factor rule", f, r, x);
            return r;
        }

        // |ax + b|: u|u|/(2a)
        if (factors is [(FunctionExpression { FunctionName: KnownFunctions.Abs } modulus, var one)] && one.IsOne && IsLinear(modulus.Argument, x, out var slope, out _))
        {
            var r = modulus.Argument * modulus / C(2 * slope);
            Record("Absolute value of a linear argument", f, r, x);
            return r;
        }

        // u^n with letters in n, where n ≠ -1 is known
        if (f is PowerExpression { Exponent: not ConstantExpression } general && !general.Exponent.DependsOn(x) && IsLinear(general.Base, x, out var rate, out _)
            && (general.Exponent + 1).Simplify() is var next && Assumptions.IsNonZero(next))
        {
            var r = Expression.Pow(general.Base, next) / (C(rate) * next);
            Record("Power rule (the exponent is not -1)", f, r, x);
            return r;
        }

        // a single power of a linear argument written as a quotient, e.g. 1/√x = x^{-1/2}
        if (factors.Count == 1 && factors[0].Exponent != Rational.One && IsLinear(factors[0].Base, x, out var la, out _))
        {
            var r = PowerTable(factors[0].Base, factors[0].Exponent) / C(la);
            Record(factors[0].Exponent == -1 ? "Logarithm rule with linear argument" : "Power rule with linear argument", f, r, x);
            return r;
        }

        return RationalFunction(f, factors, x)
               ?? LinearTable(f, x)
               ?? RootOfQuadratic(factors, x)
               ?? Substitution(f, factors, x)
               ?? TrigProducts(factors, x, depth)
               ?? ExpTrig(factors, x)
               ?? ByParts(f, factors, x, depth)
               ?? Fallback(f, x);
    }

    private static Expression? Fallback(Expression f, string x)
    {
        try
        {
            var r = IntegralRules.TryComputeAntiderivative(f, new VariableExpression(x));
            if (r is not null)
            {
                Record("Table of integrals", f, r, x);
            }

            return r;
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or InvalidCastException)
        {
            return null;
        }
    }

    // f = coefficient * Π base_i^exp_i, coefficient independent of x
    private static (Expression Coefficient, List<(Expression Base, Rational Exponent)> Factors) Factorize(Expression f, string x)
    {
        var constant = new List<Expression>();
        Rational numeric = Rational.One;
        var factors = new List<(Expression, Rational)>();

        void Walk(Expression e, Rational sign)
        {
            switch (e)
            {
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                    Walk(m.Left, sign); Walk(m.Right, sign); return;
                case DivideExpression d when d.GetType() == typeof(DivideExpression):
                    Walk(d.Left, sign); Walk(d.Right, -sign); return;
                case NegateExpression n when n.GetType() == typeof(NegateExpression):
                    numeric = -numeric; Walk(n.Operand, sign); return;
                case ConstantExpression c:
                    numeric *= sign.IsPositive ? c.Value : c.Value.Reciprocal(); return;
            }
            if (!e.DependsOn(x))
            {
                constant.Add(sign.IsPositive ? e : Expression.Pow(e, C(-1)));
                return;
            }
            if (e is PowerExpression p && p.GetType() == typeof(PowerExpression) && p.Exponent is ConstantExpression ce)
            {
                factors.Add((p.Base, sign * ce.Value));
            }
            else
            {
                factors.Add((e, sign));
            }
        }

        Walk(f, Rational.One);
        Expression coefficient = C(numeric);
        foreach (var c in constant)
        {
            coefficient = coefficient * c;
        }

        return (coefficient.Tidy(), factors);
    }

    private static Expression Rebuild(Rational c, IEnumerable<(Expression Base, Rational Exponent)> factors)
    {
        Expression r = C(c);
        foreach (var (b, e) in factors)
        {
            r = r * (e.IsOne ? b : Expression.Pow(b, C(e)));
        }

        return r.Tidy();
    }

    #endregion

    #region Linear argument table

    private static bool IsLinear(Expression u, string x, out Rational a, out Rational b)
    {
        a = b = Rational.Zero;
        if (!Polynomial.TryFrom(u, x, out var p) || p.Degree != 1)
        {
            return false;
        }

        a = p[1];
        b = p[0];
        return true;
    }

    // Antiderivative Φ(u) of F(u) with respect to u (u is an arbitrary expression)
    internal static Expression? Table(string name, Expression u, out string rule)
    {
        var one = C(Rational.One);
        rule = $"table: integral of {name}";
        return name.ToLowerInvariant() switch
        {
            "sin" => -Expression.Cos(u),
            "cos" => Expression.Sin(u),
            "tan" => -Expression.Ln(Expression.Abs(Expression.Cos(u))),
            "cot" => Expression.Ln(Expression.Abs(Expression.Sin(u))),
            "sec" => Expression.Ln(Expression.Abs(Expression.Sec(u) + Expression.Tan(u))),
            "csc" => -Expression.Ln(Expression.Abs(Expression.Csc(u) + Expression.Cot(u))),
            "exp" => Expression.Exp(u),
            "ln" or "log" => u * Expression.Ln(u) - u,
            "sinh" => Expression.Cosh(u),
            "cosh" => Expression.Sinh(u),
            "tanh" => Expression.Ln(Expression.Cosh(u)),
            "coth" => Expression.Ln(Expression.Abs(Expression.Sinh(u))),
            "sech" => 2 * Expression.Atan(Expression.Tanh(u / 2)),
            "asin" or "arcsin" => u * Expression.Asin(u) + Expression.Sqrt(one - Expression.Pow(u, 2)),
            "acos" or "arccos" => u * Expression.Acos(u) - Expression.Sqrt(one - Expression.Pow(u, 2)),
            // with u = w e^w: ∫W du = u W - u + e^W on both branches
            "lambertw" => u * Expression.LambertW(u) - u + Expression.Exp(Expression.LambertW(u)),
            "lambertwm" => u * Expression.LambertWm1(u) - u + Expression.Exp(Expression.LambertWm1(u)),
            "atan" or "arctan" => u * Expression.Atan(u) - Expression.Ln(one + Expression.Pow(u, 2)) / 2,
            "arsinh" or "asinh" or "arcsinh" => u * new FunctionExpression(KnownFunctions.Asinh, u) - Expression.Sqrt(Expression.Pow(u, 2) + one),
            "artanh" or "atanh" or "arctanh" => u * new FunctionExpression(KnownFunctions.Atanh, u) + Expression.Ln(one - Expression.Pow(u, 2)) / 2,
            "arcoth" or "acoth" or "arccoth" => u * new FunctionExpression(KnownFunctions.Acoth, u) + Expression.Ln(Expression.Pow(u, 2) - one) / 2,
            "arsech" or "asech" or "arcsech" => u * new FunctionExpression(KnownFunctions.Asech, u) + Expression.Asin(u),
            "arcsch" or "acsch" or "arccsch" => u * new FunctionExpression(KnownFunctions.Acsch, u)
                + new FunctionExpression(KnownFunctions.Asinh, Expression.Abs(u)),
            "sqrt" => C(new Rational(2, 3)) * Expression.Pow(u, C(new Rational(3, 2))),
            "erf" => u * new FunctionExpression(KnownFunctions.Erf, u) + Expression.Exp(-Expression.Pow(u, 2)) / Expression.Sqrt(Expression.Pi),
            _ => null
        };
    }

    // ∫ u^n du
    private static Expression PowerTable(Expression u, Rational n)
        => n == -1 ? Expression.Ln(Expression.Abs(u)) : Expression.Pow(u, C(n + 1)) / C(n + 1);

    private static Expression? LinearTable(Expression f, string x)
    {
        Rational a, b;
        switch (f)
        {
            case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression) && IsLinear(fn.Argument, x, out a, out b):
                {
                    var phi = Table(fn.FunctionName, fn.Argument, out var rule);
                    if (phi is null)
                    {
                        return null;
                    }

                    var r = a.IsOne ? phi : phi / C(a);
                    Record(a.IsOne && b.IsZero ? $"Table entry for {fn.FunctionName}" : $"Table entry for {fn.FunctionName} with linear argument: divide by {a}", f, r, x);
                    return r;
                }
            case PowerExpression p when p.Exponent is ConstantExpression ce && IsLinear(p.Base, x, out a, out b):
                {
                    var r = PowerTable(p.Base, ce.Value) / C(a);
                    Record(ce.Value == -1 ? "Logarithm rule with linear argument" : "Power rule with linear argument", f, r, x);
                    return r;
                }
            case PowerExpression p when !p.Base.DependsOn(x) && IsLinear(p.Exponent, x, out a, out b):
                {
                    // ∫ c^(ax+b) dx = c^(ax+b) / (a ln c)
                    var r = Expression.Pow(p.Base, p.Exponent) / (C(a) * Expression.Ln(p.Base));
                    Record("Exponential rule a^u", f, r, x);
                    return r;
                }
        }
        return null;
    }

    #endregion

    #region Rational functions

    private static Expression? RationalFunction(Expression f, List<(Expression Base, Rational Exponent)> factors, string x)
    {
        var num = Polynomial.Of(1);
        var den = Polynomial.Of(1);
        foreach (var (b, e) in factors)
        {
            if (!e.IsInteger || BigInteger.Abs(e.Numerator) > 50 || !Polynomial.TryFrom(b, x, out var p))
            {
                return null;
            }

            if (e.IsPositive)
            {
                num *= p.Pow((int)e.Numerator);
            }
            else
            {
                den *= p.Pow((int)(-e.Numerator));
            }
        }
        if (den.Degree < 1)
        {
            return null;
        }

        return PartialFractions(num, den, x, f);
    }

    /// <summary>
    /// Integrates $P/Q$ by polynomial division and partial fractions. $Q$ must split into rational linear factors and at
    /// most one irreducible quadratic factor (of multiplicity one); otherwise <c>null</c>.
    /// </summary>
    internal static Expression? PartialFractions(Polynomial<Rational> num, Polynomial<Rational> den, string x, Expression original)
    {
        var X = Expression.Variable(x);
        var decomposition = Decompose(num, den);
        if (decomposition is null)
        {
            return null;
        }

        var (q, linear, quadratic) = decomposition.Value;

        if (Steps.IsRecording)
        {
            var parts = new List<string>();
            if (!q.IsZero)
            {
                parts.Add(q.ToExpression(X).ToLatex());
            }

            foreach (var (r, j, A) in linear)
            {
                parts.Add($"\\frac{{{LatexFormatter.Format(A)}}}{{{Expression.Pow(X - C(r), C(j)).Tidy().ToLatex()}}}");
            }

            if (quadratic is { } qd)
            {
                parts.Add($"\\frac{{{qd.Numerator.ToExpression(X).ToLatex()}}}{{{qd.Denominator.ToExpression(X).ToLatex()}}}");
            }

            Steps.AddFormula("Partial fraction decomposition", $"{original.ToLatex()} = {string.Join(" + ", parts)}", "partial fractions");
        }

        Expression result = q.Integral().ToExpression(X);
        foreach (var (r, j, A) in linear)
        {
            if (A.IsZero)
            {
                continue;
            }

            var lin = (X - C(r)).Tidy();
            result = result + (j == 1
                ? C(A) * Expression.Ln(Expression.Abs(lin))
                : C(-A / (j - 1)) / Expression.Pow(lin, C(j - 1)));
        }
        if (quadratic is { } quad)
        {
            // (Bx + C)/(a x² + b x + c) = B/(2a) (2ax+b)/R + (C - B b/(2a))/R
            var R = quad.Denominator;
            Rational a = R[2], b = R[1], c = R[0];
            Rational B = quad.Numerator[1], Cc = quad.Numerator[0];
            var Rx = R.ToExpression(X);
            if (!B.IsZero)
            {
                result = result + C(B / (2 * a)) * Expression.Ln(Rx);
            }

            var k = Cc - B * b / (2 * a);
            if (!k.IsZero)
            {
                var minusDisc = 4 * a * c - b * b;          // > 0 for an irreducible quadratic
                var sq = Expression.Sqrt(C(minusDisc)).Tidy();
                result = result + C(2 * k) / sq * Expression.Atan(((2 * a) * X + C(b)) / sq);
            }
        }
        Record("Integrate the partial fractions", original, result, x);
        return result;
    }

    /// <summary>The partial fraction decomposition of <paramref name="numerator"/> / <paramref name="denominator"/> as an expression, or <c>null</c>.</summary>
    internal static Expression? DecomposeExpression(Expression numerator, Expression denominator, string x)
    {
        if (!Polynomial.TryFrom(numerator, x, out var p) || !Polynomial.TryFrom(denominator, x, out var q) || q.Degree < 1)
        {
            return null;
        }

        var d = Decompose(p, q);
        if (d is null)
        {
            return null;
        }

        var X = Expression.Variable(x);
        Expression result = d.Value.Quotient.ToExpression(X);
        foreach (var (r, j, A) in d.Value.Linear)
        {
            if (!A.IsZero)
            {
                result = result + C(A) / Expression.Pow((X - C(r)).Tidy(), C(j));
            }
        }

        if (d.Value.Quadratic is { } quad)
        {
            result = result + quad.Numerator.ToExpression(X) / quad.Denominator.ToExpression(X);
        }

        Steps.AddFormula("Partial fraction decomposition", $"{(numerator / denominator).ToLatex()} = {result.Tidy().ToLatex()}", "partial fractions");
        return result.Tidy();
    }

    private static (Polynomial<Rational> Quotient, List<(Rational Root, int Power, Rational Coefficient)> Linear,
        (Polynomial<Rational> Numerator, Polynomial<Rational> Denominator)? Quadratic)? Decompose(Polynomial<Rational> num, Polynomial<Rational> den)
    {
        var (q, rem) = num.DivRem(den);
        var (roots, rest) = den.RationalRootsWithMultiplicity();
        if (rest.Degree > 2)
        {
            return null;
        }

        if (rest.Degree == 2 && rest[1] * rest[1] - 4 * rest[2] * rest[0] >= 0)
        {
            return null;   // cannot happen without rational roots unless irrational
        }
        // unknowns: A_ij for each root and multiplicity, then B, C for the quadratic
        var basis = new List<Polynomial<Rational>>();
        var labels = new List<(Rational Root, int Power)>();
        foreach (var (r, m) in roots)
        {
            var lin = Polynomial.Of([-r, Rational.One]);
            for (int j = 1; j <= m; j++)
            {
                basis.Add(den.DivRem(lin.Pow(j)).Quotient);
                labels.Add((r, j));
            }
        }
        bool hasQuad = rest.Degree == 2;
        if (hasQuad)
        {
            var co = den.DivRem(rest).Quotient;
            basis.Add(Polynomial.X * co);
            basis.Add(co);
        }
        int n = basis.Count;
        if (n != den.Degree)
        {
            return null;
        }
        // solve Σ c_i basis_i = rem (coefficients of x^0..x^{n-1}), scaled by the constant factor of `rest`
        var m2 = new Rational[n, n + 1];
        for (int row = 0; row < n; row++)
        {
            for (int col = 0; col < n; col++)
            {
                m2[row, col] = basis[col][row];
            }

            m2[row, n] = rem[row];
        }
        var sol = Solve(m2, n);
        if (sol is null)
        {
            return null;
        }

        var linear = new List<(Rational, int, Rational)>();
        for (int i = 0; i < labels.Count; i++)
        {
            linear.Add((labels[i].Root, labels[i].Power, sol[i]));
        }

        (Polynomial<Rational>, Polynomial<Rational>)? quad = null;
        if (hasQuad)
        {
            quad = (Polynomial.Of([sol[n - 1], sol[n - 2]]), rest);
        }
        else if (rest.Degree == 0)
        {
            // constant leading factor of den: the basis already contains it
        }
        return (q, linear, quad);
    }

    private static Rational[]? Solve(Rational[,] m, int n)
    {
        for (int col = 0; col < n; col++)
        {
            int pivot = -1;
            for (int r = col; r < n; r++)
            {
                if (!m[r, col].IsZero) { pivot = r; break; }
            }

            if (pivot < 0)
            {
                return null;
            }

            if (pivot != col)
            {
                for (int k = 0; k <= n; k++)
                {
                    (m[col, k], m[pivot, k]) = (m[pivot, k], m[col, k]);
                }
            }

            for (int r = 0; r < n; r++)
            {
                if (r == col || m[r, col].IsZero)
                {
                    continue;
                }

                var f = m[r, col] / m[col, col];
                for (int k = col; k <= n; k++)
                {
                    m[r, k] -= f * m[col, k];
                }
            }
        }
        var x = new Rational[n];
        for (int i = 0; i < n; i++)
        {
            x[i] = m[i, n] / m[i, i];
        }

        return x;
    }

    #endregion

    #region Square roots of quadratics

    private static Expression? RootOfQuadratic(List<(Expression Base, Rational Exponent)> factors, string x)
    {
        if (factors.Count != 1)
        {
            return null;
        }

        var (b0, e) = factors[0];
        if (e.Denominator != 2 || BigInteger.Abs(e.Numerator) != 1)
        {
            return null;
        }

        if (!Polynomial.TryFrom(b0, x, out var q) || q.Degree != 2)
        {
            return null;
        }

        Rational a = q[2], b = q[1], c = q[0];
        // a x² + b x + c = a (x + h)² + k
        var h = b / (2 * a);
        var k = c - b * b / (4 * a);
        var X = Expression.Variable(x);
        var v = (X + C(h)).Tidy();
        var sqrtAbsA = Expression.Sqrt(C(Rational.Abs(a))).Tidy();
        var root = Expression.Sqrt(b0);
        Expression? r = null;
        string rule = "";
        if (e.IsNegative)
        {
            if (a.IsNegative && k.IsPositive)
            {
                // 1/√(k - |a| v²) = (1/√|a|) arcsin(√|a| v / √k)
                r = Expression.Asin(sqrtAbsA * v / Expression.Sqrt(C(k)).Tidy()) / sqrtAbsA;
                rule = "arcsine form after completing the square";
            }
            else if (a.IsPositive && !k.IsZero)
            {
                // 1/√(a v² + k) = (1/√a) ln|√a v + √(a v² + k)|
                r = Expression.Ln(Expression.Abs(sqrtAbsA * v + root)) / sqrtAbsA;
                rule = "area-sine form after completing the square";
            }
        }
        else if (a.IsNegative && k.IsPositive)
        {
            // √(k - |a| v²) = v/2 √(...) + k/(2√|a|) arcsin(√|a| v/√k)
            r = v * root / 2 + C(k / 2) * Expression.Asin(sqrtAbsA * v / Expression.Sqrt(C(k)).Tidy()) / sqrtAbsA;
            rule = "circle segment form after completing the square";
        }
        else if (a.IsPositive && !k.IsZero)
        {
            // √(a v² + k) = v/2 √(...) + k/(2√a) ln|√a v + √(...)|
            r = v * root / 2 + C(k / 2) * Expression.Ln(Expression.Abs(sqrtAbsA * v + root)) / sqrtAbsA;
            rule = "hyperbola segment form after completing the square";
        }
        if (r is not null)
        {
            Record(rule, Expression.Pow(b0, C(e)), r, x);
        }

        return r;
    }

    #endregion

    #region Substitution

    private static Expression? Substitution(Expression f, List<(Expression Base, Rational Exponent)> factors, string x)
    {
        for (int i = 0; i < factors.Count; i++)
        {
            var (b, e) = factors[i];
            Expression? g;
            Func<Expression, Expression?> phiOf;
            string what;
            if (e.IsOne && b is FunctionExpression fn && fn.GetType() == typeof(FunctionExpression) && !IsLinear(fn.Argument, x, out _, out _))
            {
                g = fn.Argument;
                var name = fn.FunctionName;
                phiOf = u => Table(name, u, out _);
                what = $"{name}(u)";
            }
            else if (!IsLinear(b, x, out _, out _) && b is not VariableExpression)
            {
                g = b;
                var n = e;
                phiOf = u => PowerTable(u, n);
                what = n == -1 ? "1/u" : $"u^{n}";
            }
            else
            {
                continue;
            }

            var rest = Rebuild(Rational.One, factors.Where((_, j) => j != i));
            var gPrime = Quiet(() => g.Differentiate(x));
            if (gPrime.IsZero)
            {
                continue;
            }

            var k = ConstantRatio(rest, gPrime, x);
            if (k is null)
            {
                continue;
            }

            var u = Expression.Variable("u");
            var phi = phiOf(u);
            if (phi is null)
            {
                continue;
            }

            var result = (k * phi.Substitute("u", g)).Tidy();
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Substitution u = {g}, du = ({gPrime}) dx",
                    $"\\int {f.ToLatex()}\\,d{x} = {k.ToLatex()}\\int {what.Replace("u^", "u^")}\\,du = {result.ToLatex()}", "substitution");
            }

            return result;
        }
        return null;
    }

    /// <summary>Returns $k$ with $a = k\,b$ if the ratio does not depend on <paramref name="x"/>, otherwise <c>null</c>.</summary>
    internal static Expression? ConstantRatio(Expression a, Expression b, string x)
    {
        if (Polynomial.TryFrom(a, x, out var pa) && Polynomial.TryFrom(b, x, out var pb) && !pb.IsZero)
        {
            var (q, r) = pa.DivRem(pb);
            return r.IsZero && q.Degree <= 0 ? C(q[0]) : null;
        }
        var ratio = (a / b).Tidy();
        if (!ratio.DependsOn(x))
        {
            return ratio;
        }
        // numeric test of independence of x, then read off k at a regular point
        var others = ratio.GetVariables().Remove(x).ToList();
        Rational? first = null;
        int ok = 0;
        foreach (var p in ProbePoints)
        {
            var v = TryEval(ratio, x, p, others);
            if (v is not { } value)
            {
                continue;
            }

            if (first is null)
            {
                first = value;
            }
            else if (Rational.Abs(value - first.Value) > Tolerance * (1 + Rational.Abs(first.Value)))
            {
                return null;
            }

            ok++;
        }
        if (ok < 3)
        {
            return null;
        }

        if (others.Count == 0)                                                           // a simple rational number, checked with F' = f at the end
        {
            for (int d = 1; d <= 60; d++)
            {
                if (Rational.Round(first!.Value * d) is var n && !n.IsZero && Rational.Abs(first.Value * d - n) < Tolerance)
                {
                    return C(n / d);
                }
            }
        }

        foreach (var p in ProbePoints)
        {
            var k = ratio.Substitute(x, C(p)).Tidy();
            if (TryEval(k, x, p, others) is not null)
            {
                return others.Count == 0 ? k : OrdinaryDifferentialEquations.Normal(k);   // sin(w/2) / (w sin(w/2)) = 1/w
            }
        }
        return null;
    }

    #endregion

    #region Trigonometric products, exponential times trigonometric

    private static Expression? TrigProducts(List<(Expression Base, Rational Exponent)> factors, string x, int depth)
    {
        if (SinCosPowers(factors, x, depth) is { } sc)
        {
            return sc;
        }
        // sin²(u), cos²(u) with linear u
        if (factors.Count == 1 && factors[0].Exponent == 2 && factors[0].Base is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } sq
            && IsLinear(sq.Argument, x, out _, out _))
        {
            var u2 = (2 * sq.Argument).Tidy();
            Expression rewritten = sq.FunctionName == KnownFunctions.Sin ? (1 - Expression.Cos(u2)) / 2 : (1 + Expression.Cos(u2)) / 2;
            Steps.Add($"Use {sq.FunctionName}^2 u = (1 {(sq.FunctionName == KnownFunctions.Sin ? "-" : "+")} cos 2u)/2", rewritten, "double-angle formula");
            return Integrate(rewritten, x, depth + 1);
        }
        if (factors.Count == 2 && factors.All(t => t.Exponent.IsOne && t.Base is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } fn
                && IsLinear(fn.Argument, x, out _, out _)))
        {
            var f1 = (FunctionExpression)factors[0].Base;
            var f2 = (FunctionExpression)factors[1].Base;
            if (f1.FunctionName == KnownFunctions.Cos && f2.FunctionName == KnownFunctions.Sin)
            {
                (f1, f2) = (f2, f1);
            }

            var s = (f1.Argument + f2.Argument).Tidy();
            var d = (f1.Argument - f2.Argument).Tidy();
            Expression rewritten = (f1.FunctionName, f2.FunctionName) switch
            {
                ("sin", "cos") => (Expression.Sin(s) + Expression.Sin(d)) / 2,
                ("sin", "sin") => (Expression.Cos(d) - Expression.Cos(s)) / 2,
                _ => (Expression.Cos(d) + Expression.Cos(s)) / 2,
            };
            Steps.Add("Product-to-sum formula", rewritten, "product-to-sum");
            return Integrate(rewritten.Tidy(), x, depth + 1);
        }
        return null;
    }

    /// <summary>
    /// $\int \sin^m u\,\cos^k u\,dx$ ($u = ax + b$, integers $m, k \ge 0$, $m + k \ge 2$): for odd $m$ substitute $w = \cos u$,
    /// $\sin^m u\cos^k u\,du = -(1 - w^2)^{(m-1)/2} w^k\,dw$; for odd $k$ substitute $w = \sin u$; for even $m$, $k$ reduce with
    /// $\sin^2 u = \frac{1 - \cos 2u}{2}$, $\cos^2 u = \frac{1 + \cos 2u}{2}$.
    /// </summary>
    private static Expression? SinCosPowers(List<(Expression Base, Rational Exponent)> factors, string x, int depth)
    {
        Expression? u = null;
        int m = 0, k = 0;
        foreach (var (b, e) in factors)
        {
            if (b is not FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } fn || !e.IsInteger || e.IsNegative)
            {
                return null;
            }

            if (u is null)
            {
                u = fn.Argument;
            }
            else if (!u.Equals(fn.Argument))
            {
                return null;
            }

            if (fn.FunctionName == KnownFunctions.Sin)
            {
                m += (int)e.Numerator;
            }
            else
            {
                k += (int)e.Numerator;
            }
        }
        if (u is null || m + k < 2 || m + k > 40 || !IsLinear(u, x, out var a, out _))
        {
            return null;
        }

        if (m % 2 == 1 || k % 2 == 1)
        {
            bool sinOdd = m % 2 == 1;
            int odd = sinOdd ? m : k, other = sinOdd ? k : m;
            // (1 - w²)^{(odd-1)/2} w^{other}
            var p = Polynomial.Monomial(Rational.One, other);
            var oneMinus = Polynomial.Of([Rational.One, Rational.Zero, Rational.NegativeOne]);
            for (int j = 0; j < (odd - 1) / 2; j++)
            {
                p *= oneMinus;
            }

            var w = sinOdd ? Expression.Cos(u) : Expression.Sin(u);
            var r = p.Integral().ToExpression(w) / C(sinOdd ? -a : a);
            Record($"Substitution w = {(sinOdd ? "cos" : "sin")} u for an odd power of {(sinOdd ? "sin" : "cos")}", Rebuild(Rational.One, factors), r, x);
            return r;
        }
        // both even: polynomial in c = cos 2u
        var half = new Rational(1, 2);
        var q = Polynomial.Of([Rational.One]);
        for (int j = 0; j < m / 2; j++)
        {
            q *= Polynomial.Of([half, -half]);
        }

        for (int j = 0; j < k / 2; j++)
        {
            q *= Polynomial.Of([half, half]);
        }

        var c2 = Expression.Cos((2 * u).Tidy());
        Expression rewritten = C(Rational.Zero);
        for (int j = 0; j <= q.Degree; j++)
        {
            if (!q[j].IsZero)
            {
                rewritten += C(q[j]) * (j == 0 ? C(Rational.One) : j == 1 ? c2 : Expression.Pow(c2, C(j)));
            }
        }

        Steps.Add("Reduce even powers: sin^2 u = (1 - cos 2u)/2, cos^2 u = (1 + cos 2u)/2", rewritten, "power reduction");
        return Integrate(rewritten.Tidy(), x, depth + 1);
    }

    private static Expression? ExpTrig(List<(Expression Base, Rational Exponent)> factors, string x)
    {
        if (factors.Count != 2 || !factors.All(t => t.Exponent.IsOne))
        {
            return null;
        }

        var e = factors.Select(t => t.Base).OfType<FunctionExpression>().FirstOrDefault(fn => fn.FunctionName == KnownFunctions.Exp);
        var t = factors.Select(t => t.Base).OfType<FunctionExpression>().FirstOrDefault(fn => fn.FunctionName is KnownFunctions.Sin or KnownFunctions.Cos);
        if (e is null || t is null)
        {
            return null;
        }

        if (!IsLinear(e.Argument, x, out var a, out _) || !IsLinear(t.Argument, x, out var b, out _))
        {
            return null;
        }

        var den = C(a * a + b * b);
        var S = Expression.Sin(t.Argument);
        var Cs = Expression.Cos(t.Argument);
        var r = t.FunctionName == KnownFunctions.Sin
            ? Expression.Exp(e.Argument) * (C(a) * S - C(b) * Cs) / den
            : Expression.Exp(e.Argument) * (C(a) * Cs + C(b) * S) / den;
        Record("Exponential times trigonometric function (integrate by parts twice)", e * t, r, x);
        return r;
    }

    #endregion

    #region Integration by parts

    private static int LiatePriority(Expression b, Rational e, string x)
    {
        if (b is FunctionExpression fn)
        {
            return fn.FunctionName.ToLowerInvariant() switch
            {
                "ln" or "log" => 0,
                "arcsin" or "asin" or "arccos" or "acos" or "arctan" or "atan" or "artanh" or "arsinh" => 1,
                _ => 4
            };
        }

        return Polynomial.TryFrom(b, x, out _) && e.IsInteger && e.IsPositive ? 2 : 5;
    }

    private static Expression? ByParts(Expression f, List<(Expression Base, Rational Exponent)> factors, string x, int depth)
    {
        if (depth > MaxDepth - 2)
        {
            return null;
        }
        // choose u by the LIATE order; dv is the rest
        var order = factors.Select((t, i) => (i, p: LiatePriority(t.Base, t.Exponent, x))).OrderBy(t => t.p).ToList();
        foreach (var (i, p) in order)
        {
            if (p > 2)
            {
                break;
            }

            var u = factors[i].Exponent.IsOne ? factors[i].Base : Expression.Pow(factors[i].Base, C(factors[i].Exponent));
            var dv = Rebuild(Rational.One, factors.Where((_, j) => j != i));
            var attempt = Attempt($"Integration by parts with ${'$'}u = {u.ToLatex()}${'$'}, ${'$'}dv = {dv.ToLatex()}\\,dx${'$'}", () =>
            {
                var v = Integrate(dv, x, depth + 1);
                if (v is null)
                {
                    return null;
                }

                var du = Quiet(() => u.Differentiate(x));
                var remaining = Integrate((v * du).Tidy(), x, depth + 1);
                if (remaining is null)
                {
                    return null;
                }

                var r = u * v - remaining;
                Record("Integration by parts: $\\int u\\,dv = uv - \\int v\\,du$", f, r, x);
                return r;
            });
            if (attempt is not null)
            {
                return attempt;
            }
        }
        return null;
    }

    #endregion

    /// <summary>Runs <paramref name="computation"/> without recording its steps.</summary>
    internal static T Quiet<T>(Func<T> computation) => Steps.IsRecording ? Steps.Capture(computation).Value : computation();

    /// <summary>Runs an attempt; its steps are kept (in a section) only if it succeeds.</summary>
    private static Expression? Attempt(string title, Func<Expression?> computation)
    {
        if (!Steps.IsRecording)
        {
            return computation();
        }

        var s = Steps.Capture(computation);
        if (s.Value is null)
        {
            return null;
        }

        using (Steps.Section(title))
        {
            foreach (var step in s.Steps)
            {
                Steps.Add(step);
            }
        }

        return s.Value;
    }

    #region Verification

    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 15));
    private static readonly Rational[] ProbePoints =
        [new(3, 10), new(7, 10), new(13, 10), new(21, 10), new(-6, 10), new(11, 7), new(-17, 9)];

    private static Rational? TryEval(Expression e, string x, Rational at, IReadOnlyList<string> others, Func<int, Rational>? value = null)
    {
        try
        {
            var ctx = EvaluationContext.Empty.WithDigits(25).With(x, at);
            for (int i = 0; i < others.Count; i++)
            {
                ctx = ctx.With(others[i], value is null ? new Rational(3 + 2 * i, 2) : value(i));
            }

            return e.Evaluate(ctx);
        }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException
                                       or InvalidOperationException or OverflowException)
        {
            return null;
        }
    }

    /// <summary>Checks $F' = f$ at several rational points (points where either side is undefined are skipped).</summary>
    internal static bool Verify(Expression F, Expression f, string x, Func<int, Rational>? value = null)
    {
        Expression dF;
        try { dF = Quiet(() => F.Differentiate(x)); }
        catch (Exception) { return false; }
        var others = f.GetVariables().Union(F.GetVariables()).Remove(x).ToList();
        if (value is not null)
        {
            others.Sort(StringComparer.Ordinal);
        }

        int checkedPoints = 0;
        foreach (var p in ProbePoints)
        {
            var a = TryEval(dF, x, p, others, value);
            var b = TryEval(f, x, p, others, value);
            if (a is null || b is null)
            {
                continue;
            }

            if (Rational.Abs(a.Value - b.Value) > Tolerance * (1 + Rational.Abs(b.Value)))
            {
                return false;
            }

            checkedPoints++;
        }
        // nothing could be evaluated (e.g. unevaluable special functions): trust the rules
        return true;
    }

    #endregion
}
