using System.Globalization;
using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
namespace AxiomSharp.Calculus;

/// <summary>
/// Symbolic differentiation of <see cref="Expression"/> trees with the sum, product, quotient, power and chain rules
/// and the table of derivatives of the elementary and special functions. Results are tidied
/// (<see cref="ExpressionTidy"/>) and every rule application is reported through <see cref="Steps"/>.
/// </summary>
public static class SymbolicDifferentiation
{
    /// <summary>
    /// Differentiates an expression with respect to the variable named <paramref name="variable"/>.
    /// Implements the sum rule $(f \pm g)' = f' \pm g'$, the product rule $(fg)' = f'g + fg'$, the quotient rule
    /// $(f/g)' = (f'g - fg')/g^{2}$, the power rules $(f^{n})' = n f^{n-1} f'$, $(a^{g})' = a^{g}\ln a\, g'$,
    /// $(f^{g})' = f^{g}\bigl(g'\ln f + g f'/f\bigr)$ and the chain rule $\bigl(F(g(x))\bigr)' = F'(g(x))\,g'(x)$.
    /// The result is tidied (constants folded, $0$ and $1$ removed, polynomials in canonical form).
    /// </summary>
    /// <remarks>Unknown functions $h$ give the symbolic derivative <c>h'(u)·u'</c>. Inside <see cref="Steps.Capture{T}"/>
    /// one step is recorded per rule application (innermost first) and a final simplification step.</remarks>
    /// <summary>Derivative of <paramref name="expr"/> with respect to the variable <paramref name="variable"/>, see
    /// <see cref="Differentiate(Expression, string)"/>.</summary>
    public static Expression Differentiate(this Expression expr, VariableExpression variable)
    {
        ArgumentNullException.ThrowIfNull(expr);
        ArgumentNullException.ThrowIfNull(variable);
        if (SymbolScope.IndexedFamily.TryGetMember(variable, out var family, out var k) && IndexedOf(expr, family) is { Count: > 0 } nodes)
        {
            return DifferentiateByMember(expr, variable, nodes, k);
        }

        return SymbolIsolation.Run(expr, variable, DifferentiateByName);
    }

    // d f / d a_k when f contains symbolic members a[i] of the same family: each a[i] is replaced by a placeholder t,
    // and by the chain rule df/da_k = ∂f/∂a_k + Σ ∂f/∂t · δ_{i,k} (one Kronecker delta per index).
    private static Expression DifferentiateByMember(Expression expr, VariableExpression variable, List<IndexedExpression> nodes, ImmutableArray<Expression> k)
    {
        var placeholders = nodes.ToDictionary(n => n, n => new VariableExpression(Symbol.Create("t")));
        var replaced = ReplaceNodes(expr, placeholders);
        var result = SymbolIsolation.Run(replaced, variable, DifferentiateByName);
        foreach (var (node, t) in placeholders)
        {
            Expression delta = Expression.Constant(Rational.One);
            for (int j = 0; j < node.Indices.Length; j++)
            {
                delta *= new FunctionExpression(KnownFunctions.Kronecker, node.Indices[j] - k[j]);
            }

            result += SymbolIsolation.Run(replaced, t, DifferentiateByName) * delta;
        }
        var back = placeholders.ToDictionary(p => p.Value.Symbol, p => (Expression)p.Key);
        return result.ReplaceSymbols(back).Simplify();
    }

    private static List<IndexedExpression> IndexedOf(Expression e, SymbolScope.IndexedFamily family)
    {
        var found = new List<IndexedExpression>();
        void Walk(Expression x)
        {
            if (x is IndexedExpression ix && ReferenceEquals(ix.Family, family)) { if (!found.Contains(ix)) { found.Add(ix); } return; }
            foreach (var c in x.GetChildren())
            {
                Walk(c);
            }
        }
        Walk(e);
        return found;
    }

    private static Expression ReplaceNodes(Expression e, Dictionary<IndexedExpression, VariableExpression> map)
    {
        if (e is IndexedExpression ix && map.TryGetValue(ix, out var t))
        {
            return t;
        }

        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        var replaced = new Expression[children.Count];
        bool changed = false;
        for (int i = 0; i < children.Count; i++)
        {
            replaced[i] = ReplaceNodes(children[i], map);
            changed |= !ReferenceEquals(replaced[i], children[i]);
        }
        return changed ? e.WithChildren(replaced) : e;
    }

    /// <summary>Derivative with respect to a variable typed as <see cref="Expression"/> (e.g. from
    /// <c>Expression.Variable("x")</c>); throws <see cref="ArgumentException"/> if it is not a variable.</summary>
    public static Expression Differentiate(this Expression expr, Expression variable)
        => expr.Differentiate(FluentCalculus.V(variable));

    /// <summary>Derivative of <paramref name="expr"/> with respect to the variable named <paramref name="variable"/>.</summary>
    public static Expression Differentiate(this Expression expr, string variable)
    {
        ArgumentNullException.ThrowIfNull(expr);
        ArgumentException.ThrowIfNullOrWhiteSpace(variable);
        return SymbolIsolation.Run(expr, variable, DifferentiateByName);
    }

    private static Expression DifferentiateByName(Expression expr, string variable)
    {
        if (!Steps.IsRecording)
        {
            return D(expr, variable).Tidy();
        }

        Steps.AddFormula($"Differentiate with respect to {variable}", $"\\frac{{d}}{{d{variable}}}\\left[{expr.ToLatex()}\\right]");
        var result = D(expr, variable).Tidy();
        Steps.Add("Simplify the result", result, "simplification");
        return result;
    }

    private static Expression Zero => Expression.Constant(Rational.Zero);
    private static Expression One => Expression.Constant(Rational.One);

    private static void Record(string description, Expression node, Expression derivative, string variable, string rule)
    {
        if (!Steps.IsRecording)
        {
            return;
        }

        Steps.AddFormula(description,
            $"\\frac{{d}}{{d{variable}}}\\left[{node.ToLatex()}\\right] = {derivative.Tidy().ToLatex()}", rule);
    }

    private static Expression D(Expression expr, string x)
    {
        if (!expr.DependsOn(x) && expr is not DefiniteIntegral and not IndefiniteIntegral)
        {
            return Zero;
        }

        switch (expr)
        {
            case ConstantExpression:
                return Zero;
            case VariableExpression v:
                return v.Name == x ? One : Zero;
            case AddExpression or SubtractExpression or MultiplyExpression:
                return Spine((BinaryExpression)expr, x);
            case NegateExpression neg:
                return -D(neg.Operand, x);
            case DivideExpression div:
                return Quotient(div, x);
            case PowerExpression pow:
                return Power(pow, x);
            case MultiArgFunctionExpression ell when EllipticPartials(ell) is { } partials:
                {
                    // chain rule over the arguments: d/dx f(a1, ..., an) = sum_i (∂f/∂a_i) a_i'
                    Expression? r = null;
                    for (int i = 0; i < partials.Length; i++)
                    {
                        if (!ell.Args[i].DependsOn(x))
                        {
                            continue;
                        }

                        var term = partials[i] * D(ell.Args[i], x);
                        r = r is null ? term : r + term;
                    }
                    r = (r ?? Zero).Tidy();
                    Record(ell.FunctionName == KnownFunctions.Atan2 ? "Derivative of atan2" : "Derivative of the elliptic integral", ell, r, x,
                        ell.FunctionName == KnownFunctions.Atan2 ? "chain rule" : "elliptic integral rule");
                    return r;
                }
            case MultiArgFunctionExpression several when ArgumentPartials(several) is { } partials:
                {
                    Expression? r = null;
                    for (int i = 0; i < partials.Length; i++)
                    {
                        if (!several.Args[i].DependsOn(x))
                        {
                            continue;
                        }

                        var partial = partials[i] ?? throw new NotSupportedException(
                            $"No derivative rule for argument {i + 1} (a parameter or order) of '{several.FunctionName}'.");
                        var term = partial * D(several.Args[i], x);
                        r = r is null ? term : r + term;
                    }
                    r = (r ?? Zero).Tidy();
                    Record($"Derivative of {several.FunctionName}", several, r, x, "chain rule");
                    return r;
                }
            case MultiArgFunctionExpression mf:
                return new FunctionExpression("d/d" + x, mf);
            case Core.Solving.RootSumExpression sum:
                {
                    if (sum.IsParametric && sum.Coefficients.Any(c => c.DependsOn(x)))
                    {
                        throw new NotSupportedException("The roots of the sum depend on the variable.");
                    }

                    var r = sum.WithTerm(D(sum.Term, x).Tidy());
                    Record("Differentiate the sum over the roots term by term", expr, r, x, "sum rule");
                    return r;
                }
            case FunctionExpression func:
                return Chain(func, x);
            case IndefiniteIntegral ii when ii.Variable.Name == x:
                Record("Fundamental theorem of calculus", expr, ii.Integrand, x, "fundamental theorem");
                return ii.Integrand;
            default:
                // other node types (for example definite integrals with variable bounds) stay symbolic
                return expr.GetVariables().Contains(x) ? new FunctionExpression("d/d" + x, expr) : Zero;
        }
    }

    // Sum, difference and product rule along the left spine in a loop, innermost first (long chains must not recurse per operand).
    private static Expression Spine(BinaryExpression expr, string x)
    {
        var spine = new Stack<BinaryExpression>();
        Expression node = expr;
        while (node is AddExpression or SubtractExpression or MultiplyExpression && node.DependsOn(x))
        {
            spine.Push((BinaryExpression)node);
            node = ((BinaryExpression)node).Left;
        }

        var result = D(node, x);
        while (spine.TryPop(out var parent))
        {
            if (parent is MultiplyExpression product)
            {
                result = Product(product, result, x);
                continue;
            }

            bool add = parent is AddExpression;
            result = add ? result + D(parent.Right, x) : result - D(parent.Right, x);
            Record(add ? "Sum rule" : "Difference rule", parent, result, x, "sum rule");
        }

        return result;
    }

    // df is the derivative of the left factor (zero if that factor does not depend on x).
    private static Expression Product(MultiplyExpression m, Expression df, string x)
    {
        var f = m.Left;
        var g = m.Right;
        if (!f.DependsOn(x))
        {
            var r = f * D(g, x);
            Record("Constant factor rule", m, r, x, "constant factor rule");
            return r;
        }
        if (!g.DependsOn(x))
        {
            var r = df * g;
            Record("Constant factor rule", m, r, x, "constant factor rule");
            return r;
        }
        var result = df * g + f * D(g, x);
        Record("Product rule (fg)' = f'g + fg'", m, result, x, "product rule");
        return result;
    }

    private static Expression Quotient(DivideExpression d, string x)
    {
        var f = d.Left;
        var g = d.Right;
        if (!g.DependsOn(x))
        {
            var r = D(f, x) / g;
            Record("Constant divisor", d, r, x, "constant factor rule");
            return r;
        }
        if (!f.DependsOn(x))
        {
            // (c/g)' = -c g'/g²
            var r = -(f * D(g, x)) / Expression.Pow(g, 2);
            Record("Reciprocal rule (c/g)' = -c g'/g^2", d, r, x, "quotient rule");
            return r;
        }
        var result = (D(f, x) * g - f * D(g, x)) / Expression.Pow(g, 2);
        Record("Quotient rule (f/g)' = (f'g - fg')/g^2", d, result, x, "quotient rule");
        return result;
    }

    private static Expression Power(PowerExpression p, string x)
    {
        var f = p.Base;
        var g = p.Exponent;
        if (!g.DependsOn(x))
        {
            var inner = D(f, x);
            var result = g * Expression.Pow(f, (g - One).Tidy()) * inner;
            Record(f is VariableExpression ? "Power rule (x^n)' = n x^(n-1)" : "Power rule with chain rule (u^n)' = n u^(n-1) u'",
                p, result, x, "power rule");
            return result;
        }
        if (!f.DependsOn(x))
        {
            var result = Expression.Pow(f, g) * Expression.Ln(f) * D(g, x);
            Record("Exponential rule (a^g)' = a^g ln(a) g'", p, result, x, "exponential rule");
            return result;
        }
        var general = Expression.Pow(f, g) * (D(g, x) * Expression.Ln(f) + g * D(f, x) / f);
        Record("Logarithmic differentiation (f^g)' = f^g (g' ln f + g f'/f)", p, general, x, "general power rule");
        return general;
    }

    /// <summary>
    /// The partial derivatives of the beta, Bessel, polygamma and hypergeometric functions in each argument, <c>null</c> for an
    /// argument without a rule (an order or parameter); <c>null</c> for any other function. With $B = B(a, b)$:
    /// $B_a = B(\psi(a) - \psi(a + b))$; ${}_1F_1' = \frac{a}{c}\,{}_1F_1(a + 1; c + 1; x)$ and
    /// ${}_2F_1' = \frac{ab}{c}\,{}_2F_1(a + 1, b + 1; c + 1; x)$ (differentiate the series term by term).
    /// </summary>
    private static Expression?[]? ArgumentPartials(MultiArgFunctionExpression f)
    {
        var a = f.Args;
        switch (f.FunctionName.ToLowerInvariant(), a.Length)
        {
            case ("beta", 2):
                {
                    var sum = Fn.Digamma(a[0] + a[1]);
                    return [f * (Fn.Digamma(a[0]) - sum), f * (Fn.Digamma(a[1]) - sum)];
                }
            case ("besselj", 2): return [null, BesselDerivative('j', a[0], a[1])];
            case ("bessely", 2): return [null, BesselDerivative('y', a[0], a[1])];
            case ("besseli", 2): return [null, BesselDerivative('i', a[0], a[1])];
            case ("besselk", 2): return [null, BesselDerivative('k', a[0], a[1])];
            case ("polygamma", 2): return [null, Fn.Polygamma((a[0] + One).Tidy(), a[1])];
            case ("hypergeometric1f1", 3):
                return [null, null, a[0] / a[1] * Fn.Hypergeometric1F1((a[0] + One).Tidy(), (a[1] + One).Tidy(), a[2])];
            case ("hypergeometric2f1", 4):
                return [null, null, null,
                    a[0] * a[1] / a[2] * Fn.Hypergeometric2F1((a[0] + One).Tidy(), (a[1] + One).Tidy(), (a[2] + One).Tidy(), a[3])];
            default:
                return null;
        }
    }

    // J' = (J_{n-1} - J_{n+1})/2 (also Y), I' = (I_{n-1} + I_{n+1})/2, K' = -(K_{n-1} + K_{n+1})/2; J0' = -J1, Y0' = -Y1, I0' = I1, K0' = -K1
    private static Expression BesselDerivative(char kind, Expression order, Expression u)
    {
        Expression Of(Expression n) => kind switch
        {
            'j' => Fn.BesselJ(n, u),
            'y' => Fn.BesselY(n, u),
            'i' => Fn.BesselI(n, u),
            _ => Fn.BesselK(n, u),
        };
        if (order is ConstantExpression { Value.IsZero: true })
        {
            return kind == 'i' ? Of(One) : -Of(One);
        }

        var below = Of((order - One).Tidy());
        var above = Of((order + One).Tidy());
        return kind switch
        {
            'i' => (below + above) / 2,
            'k' => -((below + above) / 2),
            _ => (below - above) / 2,
        };
    }

    // "besselj3" -> ('j', 3)
    private static bool IsBesselName(string name, out char kind, out int order)
    {
        kind = name.Length > 7 ? name[6] : ' ';
        order = 0;
        return name.StartsWith("bessel", StringComparison.Ordinal) && kind is 'j' or 'y' or 'i' or 'k'
            && int.TryParse(name.AsSpan(7).Trim("[]"), NumberStyles.None, CultureInfo.InvariantCulture, out order);
    }

    /// <summary>
    /// The partial derivatives of an incomplete elliptic integral $F(\varphi, k)$, $E(\varphi, k)$ or $\Pi(n; \varphi, k)$ in each
    /// argument (in argument order), or <c>null</c> for any other function. With $s = \sin\varphi$, $c = \cos\varphi$ and
    /// $\Delta = \sqrt{1 - k^2 s^2}$:
    /// <list type="bullet">
    /// <item><description>Amplitude (fundamental theorem): $F_\varphi = 1/\Delta$, $E_\varphi = \Delta$, $\Pi_\varphi = 1/((1 - ns^2)\Delta)$.</description></item>
    /// <item><description>$E_k = \int_0^\varphi -k\sin^2 t/\Delta\,dt$ and $\sin^2 t = (1 - \Delta^2)/k^2$ give $E_k = (E - F)/k$.</description></item>
    /// <item><description>$F_k = \int_0^\varphi k\sin^2 t/\Delta^3\,dt = \frac1k\int_0^\varphi(\Delta^{-3} - \Delta^{-1})\,dt$ with
    /// $\sin^2 t = (1 - \Delta^2)/k^2$. The reduction $\int_0^\varphi\Delta^{-3}dt = \frac{E}{1 - k^2} - \frac{k^2 s c}{(1 - k^2)\Delta}$
    /// follows by differentiating the right side, so $F_k = \frac{E}{k(1 - k^2)} - \frac Fk - \frac{k s c}{(1 - k^2)\Delta}$.</description></item>
    /// <item><description>$\Pi_n = \int_0^\varphi \sin^2 t/((1 - n\sin^2 t)^2\Delta)\,dt$ and $\Pi_k = \int_0^\varphi k\sin^2 t/((1 - n\sin^2 t)\Delta^3)\,dt$
    /// are reduced to $F$, $E$, $\Pi$ plus the boundary term of $\frac{d}{dt}\bigl(\sin t\cos t\,\Delta/(1 - n\sin^2 t)\bigr)$ (resp. of
    /// $\sin t\cos t/\Delta$), which gives the closed forms below. All formulas are checked against central differences in the tests.</description></item>
    /// </list>
    /// </summary>
    private static Expression[]? EllipticPartials(MultiArgFunctionExpression f)
    {
        var name = f.FunctionName.ToLowerInvariant();
        Expression Sq(Expression e) => Expression.Pow(e, 2);
        // ∂atan2(y, x)/∂y = x/(x² + y²), ∂atan2(y, x)/∂x = -y/(x² + y²), away from the origin and the branch cut
        if (name == "atan2" && f.Args.Length == 2)
        {
            var (v, u) = (f.Args[0], f.Args[1]);
            var norm = Sq(u) + Sq(v);
            return [u / norm, -(v / norm)];
        }
        if (name is "ellipticf" or "elliptice" && f.Args.Length == 2)
        {
            var phi = f.Args[0]; var k = f.Args[1];
            var sin = phi is FunctionExpression { FunctionName: "arcsin" or KnownFunctions.Asin } inv ? inv.Argument : Expression.Sin(phi); // sin(arcsin u) = u
            var cos = phi is FunctionExpression { FunctionName: "arcsin" or KnownFunctions.Asin } inv2 ? Expression.Sqrt(One - Sq(inv2.Argument)) : Expression.Cos(phi);
            var root = Expression.Sqrt(One - Sq(k) * Sq(sin));
            var F = new MultiArgFunctionExpression("EllipticF", [phi, k]);
            var E = new MultiArgFunctionExpression("EllipticE", [phi, k]);
            return name == "ellipticf"
                ? [One / root, E / (k * (One - Sq(k))) - F / k - k * sin * cos / ((One - Sq(k)) * root)]
                : [root, (E - F) / k];
        }
        if (name == "ellipticpi" && f.Args.Length == 3)
        {
            var n = f.Args[0]; var phi = f.Args[1]; var k = f.Args[2];
            var sin = phi is FunctionExpression { FunctionName: "arcsin" or KnownFunctions.Asin } inv ? inv.Argument : Expression.Sin(phi);
            var cos = phi is FunctionExpression { FunctionName: "arcsin" or KnownFunctions.Asin } inv2 ? Expression.Sqrt(One - Sq(inv2.Argument)) : Expression.Cos(phi);
            var root = Expression.Sqrt(One - Sq(k) * Sq(sin));
            var F = new MultiArgFunctionExpression("EllipticF", [phi, k]);
            var E = new MultiArgFunctionExpression("EllipticE", [phi, k]);
            var Pi = new MultiArgFunctionExpression("EllipticPi", [n, phi, k]);
            var k2 = Sq(k);
            // sin 2φ = 2 s c
            var dn = (E + (k2 - n) * F / n + (Sq(n) - k2) * Pi / n - n * root * (2 * sin * cos) / (2 * (One - n * Sq(sin))))
                     / (2 * (k2 - n) * (n - One));
            var dk = k / (n - k2) * (E / (k2 - One) + Pi - k2 * sin * cos / ((k2 - One) * root));
            return [dn, One / ((One - n * Sq(sin)) * root), dk];
        }
        return null;
    }

    private static Expression Chain(FunctionExpression func, string x)
    {
        var u = func.Argument;
        var outer = OuterDerivative(func.Name, u);
        var du = D(u, x);
        var result = du.Tidy() is ConstantExpression { Value.IsOne: true } ? outer : outer * du;
        if (u is VariableExpression)
        {
            Record($"Derivative of {func.Name}", func, result, x, "table of derivatives");
        }
        else
        {
            Record($"Chain rule: {func.Name}'(u) u'", func, result, x, "chain rule");
        }

        return result;
    }

    /// <summary>
    /// The derivative $F'(u)$ of the elementary or special function named <paramref name="name"/> at <paramref name="u"/>
    /// (for example <c>sin</c> gives $\cos u$), or <c>null</c> if the function is not in the table of derivatives.
    /// </summary>
    public static Expression? FunctionDerivative(string name, Expression u)
    {
        var d = OuterDerivative(name, u);
        return d is FunctionExpression f && f.FunctionName == name + "'" ? null : d;
    }

    /// <summary>The derivative $F'(u)$ of the outer function <paramref name="name"/> at the inner expression <paramref name="u"/>.</summary>
    internal static Expression OuterDerivative(string name, Expression u)
    {
        var one = One;
        Expression Sq(Expression e) => Expression.Pow(e, 2);
        return name.ToLowerInvariant() switch
        {
            "sin" => Expression.Cos(u),
            "cos" => -Expression.Sin(u),
            "tan" => one / Sq(Expression.Cos(u)),
            "cot" => -(one / Sq(Expression.Sin(u))),
            "sec" => Expression.Sec(u) * Expression.Tan(u),
            "csc" => -(Expression.Csc(u) * Expression.Cot(u)),
            "asin" or "arcsin" => one / Expression.Sqrt(one - Sq(u)),
            "acos" or "arccos" => -(one / Expression.Sqrt(one - Sq(u))),
            "atan" or "arctan" => one / (one + Sq(u)),
            var li when li.StartsWith("polylog", StringComparison.Ordinal) && int.TryParse(li.AsSpan(7), out var order) && order >= 2
                => Expression.PolyLog(order - 1, u) / u,
            var li when Expression.IsFractionalPolyLog(li, out var fraction) => Expression.PolyLog(fraction - 1, u) / u,
            "lambertw" or "lambertwm" => Expression.Exp(-new FunctionExpression(name.ToLowerInvariant(), u)) / (one + new FunctionExpression(name.ToLowerInvariant(), u)),
            "acot" or "arccot" => -(one / (one + Sq(u))),
            "asec" or "arcsec" => one / (Expression.Abs(u) * Expression.Sqrt(Sq(u) - one)),
            "acsc" or "arccsc" => -(one / (Expression.Abs(u) * Expression.Sqrt(Sq(u) - one))),
            "arsech" or "asech" or "arcsech" => -(one / (u * Expression.Sqrt(one - Sq(u)))),
            "arcsch" or "acsch" or "arccsch" => -(one / (Expression.Abs(u) * Expression.Sqrt(Sq(u) + one))),
            "sinh" => Expression.Cosh(u),
            "cosh" => Expression.Sinh(u),
            "tanh" => one / Sq(Expression.Cosh(u)),
            "coth" => -(one / Sq(Expression.Sinh(u))),
            "sech" => -(Expression.Sech(u) * Expression.Tanh(u)),
            "csch" => -(Expression.Csch(u) * Expression.Coth(u)),
            "asinh" or "arsinh" or "arcsinh" => one / Expression.Sqrt(Sq(u) + one),
            "acosh" or "arcosh" or "arccosh" => one / Expression.Sqrt(Sq(u) - one),
            "atanh" or "artanh" or "arctanh" => one / (one - Sq(u)),
            "acoth" or "arcoth" or "arccoth" => one / (one - Sq(u)),
            "exp" => Expression.Exp(u),
            "ln" or "log" => one / u,
            "log10" or "lg" => one / (u * Expression.Ln(Expression.Constant(10))),
            "log2" or "ld" or "lb" => one / (u * Expression.Ln(Expression.Constant(2))),
            "sqrt" => one / (2 * Expression.Sqrt(u)),
            "cbrt" => one / (3 * Expression.Pow(u, Expression.Constant(new Rational(2, 3)))),
            "abs" => new FunctionExpression("sgn", u),
            "sign" or "sgn" or "signum" or "round" or "floor" or "ceil" or "ceiling" => Expression.Constant(Rational.Zero),
            "gamma" => Expression.Gamma(u) * Expression.Digamma(u),
            "lngamma" or "ln_gamma" or "loggamma" => Expression.Digamma(u),
            "elliptick" => new FunctionExpression(KnownFunctions.EllipticE, u) / (u * (one - Sq(u))) - new FunctionExpression(KnownFunctions.EllipticK, u) / u,
            "elliptice" => (new FunctionExpression(KnownFunctions.EllipticE, u) - new FunctionExpression(KnownFunctions.EllipticK, u)) / u,
            "erf" => 2 / Expression.Sqrt(Expression.Pi) * Expression.Exp(-Sq(u)),
            "erfc" => -(2 / Expression.Sqrt(Expression.Pi)) * Expression.Exp(-Sq(u)),
            "erfi" => 2 / Expression.Sqrt(Expression.Pi) * Expression.Exp(Sq(u)),
            "ei" => Expression.Exp(u) / u,
            var b when IsBesselName(b, out var kind, out var order) => BesselDerivative(kind, Expression.Constant(order), u),
            "si" => Expression.Sin(u) / u,
            "ci" => Expression.Cos(u) / u,
            "cin" => (one - Expression.Cos(u)) / u,
            KnownFunctions.Li => one / Expression.Ln(u),
            "inverseerf" => Expression.Sqrt(Expression.Pi) / 2 * Expression.Exp(Sq(new FunctionExpression(KnownFunctions.InverseErf, u))),
            "digamma" or "psi" => Fn.Polygamma(1, u),
            var p when p.StartsWith("polygamma", StringComparison.Ordinal)
                && int.TryParse(p.AsSpan(9), NumberStyles.None, CultureInfo.InvariantCulture, out var m) => Fn.Polygamma(m + 1, u),
            "factorial" => Fn.Gamma(u + one) * Fn.Digamma(u + one),
            "frac" => one,
            "pi" or "e" => Expression.Constant(Rational.Zero),
            "heaviside" or "step" => new FunctionExpression(KnownFunctions.Delta, u),
            "rect" => new FunctionExpression(KnownFunctions.Delta, u + new Rational(1, 2)) - new FunctionExpression(KnownFunctions.Delta, u - new Rational(1, 2)),
            _ => new FunctionExpression($"{name}'", u)
        };
    }
}

/// <summary>
/// Higher order derivatives.
/// </summary>
public static class HigherDerivatives
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression NthDerivative(Expression expr, VariableExpression variable, int n)
        => SymbolIsolation.Run(expr, variable, (e__, n__) => NthDerivative(e__, n__, n));

    /// <summary>
    /// Computes the $n$-th derivative $f^{(n)}$ by repeated differentiation; $n = 0$ returns the expression unchanged.
    /// </summary>
    public static Expression NthDerivative(Expression expr, string variable, int n)
    {
        if (n < 0)
        {
            throw new ArgumentException("Order must be non-negative", nameof(n));
        }

        if (n == 0)
        {
            return expr;
        }

        var result = expr;
        for (int i = 0; i < n; i++)
        {
            result = result.Differentiate(variable);
        }
        return result;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression LeibnizRule(Expression f, Expression g, VariableExpression variable, int n)
        => SymbolIsolation.Run([f, g], variable, (e, name) => LeibnizRule(e[0], e[1], name, n), static (r, restore, _) => restore(r));

    /// <summary>
    /// Leibniz rule for the $n$-th derivative of a product, $(fg)^{(n)} = \sum_{k=0}^{n} \binom{n}{k} f^{(k)} g^{(n-k)}$.
    /// </summary>
    public static Expression LeibnizRule(Expression f, Expression g, string variable, int n)
    {
        var sum = Expression.Constant(Rational.Zero);

        for (int k = 0; k <= n; k++)
        {
            var binomialCoeff = BinomialCoefficient(n, k);
            var fDerivative = NthDerivative(f, variable, k);
            var gDerivative = NthDerivative(g, variable, n - k);

            sum = sum + Expression.Constant(binomialCoeff) * fDerivative * gDerivative;
        }

        return sum;
    }

    /// <summary>
    /// Common higher derivatives
    /// </summary>
    public static class CommonDerivatives
    {
        /// <summary>$n$-th derivative $\dfrac{d^{n}}{dx^{n}} e^{x} = e^{x}$.</summary>
        public static Expression ExponentialNth(Expression x, int n)
        {
            // (e^x)^(n) = e^x
            return Expression.Exp(x);
        }

        /// <summary>$n$-th derivative $\dfrac{d^{n}}{dx^{n}} \sin x = \sin\bigl(x + n\pi/2\bigr)$; $\pi$ appears as the symbol <c>π</c>.</summary>
        public static Expression SineNth(Expression x, int n)
        {
            // (sin(x))^(n) = sin(x + nπ/2)
            var pi = Expression.Symbol("π");
            var phase = Expression.Constant(new Rational(n)) * pi / Expression.Constant(new Rational(2));
            return Expression.Sin(x + phase);
        }

        /// <summary>$n$-th derivative $\dfrac{d^{n}}{dx^{n}} \cos x = \cos\bigl(x + n\pi/2\bigr)$; $\pi$ appears as the symbol <c>π</c>.</summary>
        public static Expression CosineNth(Expression x, int n)
        {
            // (cos(x))^(n) = cos(x + nπ/2)
            var pi = Expression.Symbol("π");
            var phase = Expression.Constant(new Rational(n)) * pi / Expression.Constant(new Rational(2));
            return Expression.Cos(x + phase);
        }

        /// <summary>$n$-th derivative $\dfrac{d^{n}}{dx^{n}} x^{m} = m(m-1)\cdots(m-n+1)\,x^{m-n}$.</summary>
        public static Expression PowerNth(Expression x, Rational m, int n)
        {
            // (x^m)^(n) = m!/(m-n)! * x^(m-n) for m ≥ n integer
            if (n > m && m.IsInteger)
            {
                return Expression.Constant(Rational.Zero);
            }

            var coefficient = Rational.One;
            for (int i = 0; i < n; i++)
            {
                coefficient *= (m - new Rational(i));
            }

            return Expression.Constant(coefficient) * Expression.Power(x, Expression.Constant(m - new Rational(n)));
        }
    }

    private static Rational BinomialCoefficient(int n, int k)
    {
        if (k > n || k < 0)
        {
            return Rational.Zero;
        }

        var result = Rational.One;
        for (int i = 0; i < k; i++)
        {
            result *= new Rational(n - i);
            result /= new Rational(i + 1);
        }
        return result;
    }
}

/// <summary>
/// Stationary points and extrema of functions of one variable.
/// </summary>
/// <remarks>
/// The critical points are the real solutions of $f'(x) = 0$. For a polynomial $f'$ the rational roots are found exactly
/// (rational root theorem) and the remaining real roots by bisection to 30 digits; for other functions sign changes of
/// $f'$ are searched on $[-10, 10]$ (or the given interval) and refined by bisection. A critical point $x_0$ is a
/// minimum if $f''(x_0) \gt 0$, a maximum if $f''(x_0) \lt 0$; if $f''(x_0) = 0$ the first non-vanishing higher
/// derivative decides (even order: extremum, odd order: saddle/inflection point).
/// </remarks>
public static class ExtremaFinder
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static List<Expression> FindCriticalPoints(Expression f, VariableExpression variable)
        => SymbolIsolation.Run([f], variable, (e, name) => FindCriticalPoints(e[0], name), static (r, _, _) => r);

    /// <summary>Critical points $f'(x) = 0$ (as constant expressions, sorted), searched on $[-10, 10]$ for non-polynomials.</summary>
    public static List<Expression> FindCriticalPoints(Expression f, string variable)
        => FindCriticalPoints(f, variable, -10, 10);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static List<Expression> FindCriticalPoints(Expression f, VariableExpression variable, Rational a, Rational b)
        => SymbolIsolation.Run([f], variable, (e, name) => FindCriticalPoints(e[0], name, a, b), static (r, _, _) => r);

    /// <summary>Critical points $f'(x) = 0$ in $[a, b]$ (as constant expressions, sorted).</summary>
    public static List<Expression> FindCriticalPoints(Expression f, string variable, Rational a, Rational b)
    {
        var derivative = f.Differentiate(variable);
        Steps.Add("Solve f'(x) = 0", derivative, "necessary condition");
        var roots = RealRoots.Find(derivative, variable, a, b);
        foreach (var r in roots)
        {
            Steps.AddValue("Critical point", "x_0", r, approximate: !IsShort(r));
        }

        return roots.Select(r => (Expression)Expression.Constant(r)).ToList();
    }

    private static bool IsShort(Rational r) => r.Denominator.GetBitLength() < 64;

    /// <summary>Classifies the critical points of <paramref name="f"/> (variable inferred: the only variable of $f$).</summary>
    public static List<ExtremumInfo> ClassifyExtrema(Expression f, List<Expression> criticalPoints)
    {
        var vars = f.GetVariables();
        if (vars.Count != 1)
        {
            throw new ArgumentException("Use the overload with the variable name for functions of several variables.", nameof(f));
        }

        return ClassifyExtrema(f, vars.First(), criticalPoints);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static List<ExtremumInfo> ClassifyExtrema(Expression f, VariableExpression variable, List<Expression> criticalPoints)
        => SymbolIsolation.Distinct(f, variable, (e, name) => ClassifyExtrema(e, name, criticalPoints));

    /// <summary>Classifies critical points by the higher-derivative test (see <see cref="ExtremaFinder"/>).</summary>
    public static List<ExtremumInfo> ClassifyExtrema(Expression f, string variable, List<Expression> criticalPoints)
    {
        var results = new List<ExtremumInfo>();
        foreach (var point in criticalPoints)
        {
            var x0 = point.Evaluate(EvaluationContext.Empty);
            var type = Classify(f, variable, x0, out var order);
            var value = f.Evaluate(EvaluationContext.Of((variable, x0)));
            Steps.AddFormula($"Classify x = {LatexFormatter.Format(x0)} by f^({order})", $"f({LatexFormatter.Format(x0)}) = {LatexFormatter.Format(value)}: \\text{{{type}}}", "higher-derivative test");
            results.Add(new ExtremumInfo
            {
                Point = point,
                Type = type,
                Value = f.Substitute(Expression.Variable(variable), point).Simplify() is ConstantExpression { IsApproximate: false } exact
                ? exact
                : ConstantExpression.Approximately(value)
            });
        }
        return results;
    }

    private static ExtremumType Classify(Expression f, string x, Rational x0, out int order)
    {
        var d = f.Differentiate(x);
        var tolerance = new Rational(1, BigInteger.Pow(10, 20));
        for (order = 2; order <= 8; order++)
        {
            d = d.Differentiate(x);
            var v = d.Evaluate(EvaluationContext.Of((x, x0)));
            if (Rational.Abs(v) <= tolerance)
            {
                continue;
            }

            if (order % 2 == 1)
            {
                return ExtremumType.SaddlePoint;
            }

            return v.IsPositive ? ExtremumType.LocalMinimum : ExtremumType.LocalMaximum;
        }
        return ExtremumType.Unknown;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static (Expression min, Expression max) FindGlobalExtrema(Expression f, VariableExpression variable, Expression a, Expression b)
        => SymbolIsolation.Distinct([f, a, b], [variable], static (e, v) => FindGlobalExtrema(e[0], v[0].Name, e[1], e[2]), static (r, back) => (back(r.min), back(r.max)));

    /// <summary>
    /// Global minimum and maximum of $f$ on $[a, b]$: the smallest and largest value among the critical points inside the
    /// interval and the end points. Returns the <b>points</b> $(x_{\min}, x_{\max})$ as constant expressions.
    /// </summary>
    public static (Expression min, Expression max) FindGlobalExtrema(Expression f, string variable, Expression a, Expression b)
    {
        var lo = a.Evaluate(EvaluationContext.Empty);
        var hi = b.Evaluate(EvaluationContext.Empty);
        var candidates = new List<Rational> { lo, hi };
        candidates.AddRange(FindCriticalPoints(f, variable, lo, hi).Select(p => p.Evaluate(EvaluationContext.Empty)));
        var values = candidates.Select(c => (x: c, y: f.Evaluate(EvaluationContext.Of((variable, c))))).ToList();
        var min = values.MinBy(v => v.y);
        var max = values.MaxBy(v => v.y);
        Steps.AddValue("Global minimum at", "x_{\\min}", min.x);
        Steps.AddValue("Global maximum at", "x_{\\max}", max.x);
        return (Expression.Constant(min.x), Expression.Constant(max.x));
    }
}

/// <summary>Real roots of an expression in one variable: proved by <see cref="CertifiedRoots"/>; where a proof fails, sign changes are added.</summary>
internal static class RealRoots
{
    private const int Digits = 30;

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>

    public static List<Rational> Find(Expression g, VariableExpression x, Rational a, Rational b)

        => SymbolIsolation.Run([g], x, (e, name) => Find(e[0], name, a, b), static (r, _, _) => r);


    public static List<Rational> Find(Expression g, string x, Rational a, Rational b)
    {
        var roots = new List<Rational>();
        if (a > b)
        {
            return roots;
        }

        if (g.GetVariables().Count <= 1)
        {
            try
            {
                var proved = Antiderivatives.Quiet(() => CertifiedRoots.Find(g, Expression.Variable(x), a, b));
                roots.AddRange(proved.Roots.Select(r => r.Value));
                if (proved.IsComplete)
                {
                    return roots;
                }
            }
            catch (Exception e) when (e is NotSupportedException or ArgumentException) { }
        }

        if (Polynomial.TryFrom(g, x, out var p))
        {
            if (p.IsZero)
            {
                return roots;
            }

            var (rational, rest) = p.RationalRootsWithMultiplicity();
            roots.AddRange(rational.Select(r => r.Root).Where(r => r >= a && r <= b));
            if (rest.Degree >= 1)
            {
                // Cauchy bound for the remaining roots
                var bound = 1 + rest.Coefficients.Take(rest.Degree).Select(c => Rational.Abs(c / rest.LeadingCoefficient)).DefaultIfEmpty(Rational.Zero).Max();
                var lo = Rational.Max(a, -bound);
                var hi = Rational.Min(b, bound);
                roots.AddRange(Scan(t => rest.Evaluate(t), lo, hi, 400));
            }
        }
        else
        {
            var f = g.Compile(Expression.Variable(x));
            Rational? F(Rational t)
            {
                try { return f.Invoke(t); }
                catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException) { return null; }
            }
            var known = roots.ToList();
            roots.AddRange(Scan(t => F(t), a, b, 2000).Where(r => !known.Any(k => Rational.Abs(k - r) < new Rational(1, 1_000_000_000))));
        }
        roots.Sort();
        return roots.Distinct().ToList();
    }

    private static IEnumerable<Rational> Scan(Func<Rational, Rational?> f, Rational a, Rational b, int n)
    {
        if (a >= b)
        {
            yield break;
        }

        var h = (b - a) / n;
        var t0 = a;
        var v0 = f(t0);
        for (int i = 1; i <= n; i++)
        {
            var t1 = a + i * h;
            var v1 = f(t1);
            if (v0 is { } y0 && v1 is { } y1)
            {
                if (y0.IsZero)
                {
                    yield return t0;
                }
                else if (y0.Numerator.Sign != y1.Numerator.Sign && !y1.IsZero)
                {
                    var r = Bisect(f, t0, t1, y0);
                    if (r is { } root)
                    {
                        yield return root;
                    }
                }
                if (i == n && y1.IsZero)
                {
                    yield return t1;
                }
            }
            t0 = t1;
            v0 = v1;
        }
    }

    private static Rational? Bisect(Func<Rational, Rational?> f, Rational lo, Rational hi, Rational flo)
    {
        var eps = new Rational(1, BigInteger.Pow(10, Digits));
        for (int i = 0; i < 200 && hi - lo > eps; i++)
        {
            var mid = RationalMath.Round((lo + hi) / 2, Digits + 5);
            if (f(mid) is not { } fm)
            {
                return null;
            }

            if (fm.IsZero)
            {
                return mid;
            }

            if (fm.Numerator.Sign == flo.Numerator.Sign) { lo = mid; flo = fm; }
            else
            {
                hi = mid;
            }
        }
        // a pole also changes sign: reject if |f| is large at the midpoint
        var m = RationalMath.Round((lo + hi) / 2, Digits);
        return f(m) is { } v && Rational.Abs(v) < 1 ? m : null;
    }
}

/// <summary>Kind of a stationary point.</summary>
public enum ExtremumType
{
    /// <summary>Local minimum.</summary>
    LocalMinimum,
    /// <summary>Local maximum.</summary>
    LocalMaximum,
    /// <summary>Saddle point.</summary>
    SaddlePoint,
    /// <summary>Not classified.</summary>
    Unknown
}

/// <summary>A stationary point together with its classification.</summary>
public class ExtremumInfo
{
    /// <summary>Abscissa $x_0$ of the stationary point.</summary>
    public Expression Point { get; set; } = Expression.Constant(Rational.Zero);
    /// <summary>Classification of the point.</summary>
    public ExtremumType Type { get; set; }
    /// <summary>Function value at the point.</summary>
    public Expression Value { get; set; } = Expression.Constant(Rational.Zero);
    /// <summary>The abscissa as an exact real number with its approximation (set by <see cref="CurveAnalysis"/>).</summary>
    public RealValue? X { get; set; }
    /// <summary>The function value as an exact real number with its approximation (set by <see cref="CurveAnalysis"/>).</summary>
    public RealValue? Y { get; set; }
    /// <summary>Order of the derivative that decided the type ($1$: sign change of $f'$, $k \ge 2$: first non-vanishing
    /// derivative $f^{(k)}(x_0)$; set by <see cref="CurveAnalysis"/>).</summary>
    public int DerivativeOrder { get; set; }
}

/// <summary>
/// Taylor series expansion
/// </summary>
public static class TaylorSeries
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression Expand(Expression f, VariableExpression variable, Expression center, int order)
        => SymbolIsolation.Run([f, center], variable, (e, name) => Expand(e[0], name, e[1], order), static (r, restore, _) => restore(r));

    /// <summary>
    /// Taylor polynomial $T_n(x) = \sum_{k=0}^{n} \frac{f^{(k)}(x_0)}{k!}(x - x_0)^{k}$ of order <paramref name="order"/> about
    /// <paramref name="center"/>. The derivatives are computed symbolically and evaluated at $x_0$ by substitution, so the
    /// coefficients are exact (for example $\sin 0 = 0$, $e^{0} = 1$) or symbolic constants such as $\sin 1$.
    /// </summary>
    /// <remarks>Inside <see cref="Steps.Capture{T}"/> one step per coefficient $f^{(k)}(x_0)/k!$ is recorded.</remarks>
    public static Expression Expand(Expression f, string variable, Expression center, int order)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        var h = (Expression.Variable(variable) - center).Tidy();
        Expression series = Expression.Constant(Rational.Zero);
        var factorial = Rational.One;
        var derivative = f;
        Steps.AddFormula("Taylor polynomial", $"T_{{{order}}}({variable}) = \\sum_{{k=0}}^{{{order}}} \\frac{{f^{{(k)}}({center.ToLatex()})}}{{k!}}\\left({h.ToLatex()}\\right)^{{k}}");
        for (int n = 0; n <= order; n++)
        {
            if (n > 0)
            {
                factorial *= n;
                derivative = Antiderivatives.Quiet(() => derivative.Differentiate(variable));
            }
            var value = derivative.Substitute(variable, center).Tidy();
            var coefficient = (value / Expression.Constant(factorial)).Tidy();
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"Coefficient of order {n}", $"\\frac{{f^{{({n})}}({center.ToLatex()})}}{{{n}!}} = {coefficient.ToLatex()}", "Taylor coefficient");
            }

            if (coefficient.IsZero)
            {
                continue;
            }

            series = series + coefficient * Expression.Pow(h, Expression.Constant(n));
        }
        var result = series.Tidy();
        Steps.Add("Taylor polynomial", result);
        return result;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Rational[] Coefficients(Expression f, VariableExpression variable, Rational center, int order, EvaluationContext? context = null)
        => SymbolIsolation.Distinct(f, variable, (e, name) => Coefficients(e, name, center, order, context));

    /// <summary>
    /// The Taylor coefficients $a_k = f^{(k)}(x_0)/k!$, $k = 0, \dots, n$, as numbers: exact where they are rational,
    /// otherwise accurate to the digits of <paramref name="context"/>.
    /// </summary>
    public static Rational[] Coefficients(Expression f, string variable, Rational center, int order, EvaluationContext? context = null)
    {
        var ctx = (context ?? EvaluationContext.Empty).With(variable, center);
        var result = new Rational[order + 1];
        var derivative = f;
        var factorial = Rational.One;
        for (int n = 0; n <= order; n++)
        {
            if (n > 0)
            {
                factorial *= n;
                derivative = derivative.Differentiate(variable);
            }
            result[n] = derivative.Evaluate(ctx) / factorial;
            Steps.AddValue($"Coefficient of order {n}", $"a_{{{n}}}", result[n]);
        }
        return result;
    }
    /// <summary>
    /// Maclaurin series ($x_0 = 0$) of the standard functions as exact rational partial sums.
    /// </summary>
    public static class MaclaurinSeries
    {
        /// <summary>Partial sum $\sum_{k=0}^{N-1} x^{k}/k!$ of $e^{x}$ with $N$ = <paramref name="terms"/>.</summary>
        public static Expression Exponential(Expression x, int terms)
        {
            // e^x = 1 + x + x²/2! + x³/3! + ...
            var series = Expression.Constant(Rational.Zero);
            var factorial = Rational.One;

            for (int n = 0; n < terms; n++)
            {
                if (n > 0)
                {
                    factorial *= new Rational(n);
                }

                var term = Expression.Power(x, Expression.Constant(new Rational(n))) / Expression.Constant(factorial);
                series = series + term;
            }

            return series;
        }

        /// <summary>Partial sum $\sum_{k=0}^{N-1} (-1)^{k} x^{2k+1}/(2k+1)!$ of $\sin x$ with $N$ = <paramref name="terms"/>.</summary>
        public static Expression Sine(Expression x, int terms)
        {
            // sin(x) = x - x³/3! + x⁵/5! - x⁷/7! + ...
            var series = Expression.Constant(Rational.Zero);

            for (int n = 0; n < terms; n++)
            {
                var k = 2 * n + 1;
                var factorial = Rational.One;
                for (int i = 1; i <= k; i++)
                {
                    factorial *= new Rational(i);
                }

                var sign = (n % 2 == 0) ? Rational.One : new Rational(-1);
                var term = Expression.Constant(sign) * Expression.Power(x, Expression.Constant(new Rational(k))) / Expression.Constant(factorial);
                series = series + term;
            }

            return series;
        }

        /// <summary>Partial sum $\sum_{k=0}^{N-1} (-1)^{k} x^{2k}/(2k)!$ of $\cos x$ with $N$ = <paramref name="terms"/>.</summary>
        public static Expression Cosine(Expression x, int terms)
        {
            // cos(x) = 1 - x²/2! + x⁴/4! - x⁶/6! + ...
            var series = Expression.Constant(Rational.Zero);

            for (int n = 0; n < terms; n++)
            {
                var k = 2 * n;
                var factorial = Rational.One;
                if (k > 0)
                {
                    for (int i = 1; i <= k; i++)
                    {
                        factorial *= new Rational(i);
                    }
                }

                var sign = (n % 2 == 0) ? Rational.One : new Rational(-1);
                var term = Expression.Constant(sign) * Expression.Power(x, Expression.Constant(new Rational(k))) / Expression.Constant(factorial);
                series = series + term;
            }

            return series;
        }

        /// <summary>Partial sum $\sum_{k=1}^{N} (-1)^{k+1} x^{k}/k$ of $\ln(1 + x)$, valid for $-1 \lt x \le 1$.</summary>
        public static Expression Logarithm(Expression x, int terms)
        {
            // ln(1+x) = x - x²/2 + x³/3 - x⁴/4 + ... for |x| < 1
            var series = Expression.Constant(Rational.Zero);

            for (int n = 1; n <= terms; n++)
            {
                var sign = (n % 2 == 1) ? Rational.One : new Rational(-1);
                var term = Expression.Constant(sign) * Expression.Power(x, Expression.Constant(new Rational(n))) / Expression.Constant(new Rational(n));
                series = series + term;
            }

            return series;
        }

        /// <summary>Partial sum of the binomial series $(1 + x)^{\alpha} = \sum_{k} \binom{\alpha}{k} x^{k}$ with $N$ = <paramref name="terms"/> terms, valid for $|x| \lt 1$.</summary>
        public static Expression Binomial(Expression x, Rational alpha, int terms)
        {
            // (1+x)^α = 1 + αx + α(α-1)/2! x² + α(α-1)(α-2)/3! x³ + ...
            var series = Expression.Constant(Rational.One); // First term
            var coefficient = alpha;

            for (int n = 1; n < terms; n++)
            {
                var factorial = Rational.One;
                for (int i = 1; i <= n; i++)
                {
                    factorial *= new Rational(i);
                }

                var term = Expression.Constant(coefficient / factorial) * Expression.Power(x, Expression.Constant(new Rational(n)));
                series = series + term;

                coefficient *= (alpha - new Rational(n));
            }

            return series;
        }
    }
}
