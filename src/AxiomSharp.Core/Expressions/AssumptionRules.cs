#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Simplifications that hold only under assumptions about the symbols. They fire only where the known ranges
/// (declared domains, guards, ambient assumptions) prove the premise, and report it in the steps.
/// </summary>
internal static class AssumptionRules
{
    /// <summary>The rule for a function of an argument that is already simplified, or <c>null</c>.</summary>
    public static Expression? Function(string name, Expression argument) => name switch
    {
        "sqrt" => Root(argument, new Rational(1, 2), asFunction: true),
        "abs" => AbsOfKnownSign(argument),
        "ln" => LnOfExp(argument) ?? LnOfPower(argument),
        "exp" => ExpOfLn(argument),
        _ => null,
    };

    /// <summary>The rule for a power whose parts are already simplified, or <c>null</c>.</summary>
    public static Expression? Power(Expression @base, Expression exponent)
    {
        if (exponent is ConstantExpression { Value: var r } && !r.IsInteger && Root(@base, r, asFunction: false) is { } root)
        {
            return root;
        }
        // (a^u)^v = a^(uv) for a > 0 and real u
        if (@base is PowerExpression inner && inner.GetType() == typeof(PowerExpression) && !(inner.Exponent is ConstantExpression && exponent is ConstantExpression)
            && Assumptions.IsPositive(inner.Base) && Assumptions.IsReal(inner.Exponent))
        {
            Expression result = new PowerExpression(inner.Base, (inner.Exponent * exponent).Simplify());
            Steps.Add($"({@base})^({exponent}) = {result}: {inner.Base} > 0", rule: "assumption");
            return result;
        }
        return null;
    }

    // u = k s² for a polynomial u, for example a² + 2ab + b² = (a + b)²: every factor of s must contain a common variable v, then s = gcd(u, ∂u/∂v)
    private static (Rational Factor, Expression Root)? SquareOf(Expression u)
    {
        var names = u.GetVariables().Order(StringComparer.Ordinal).ToArray();
        if (names.Length is 0 or > 6)
        {
            return null;
        }

        var ring = new MultivariatePolynomialRing(names);
        if (MultivariateGcd.FromExpression(ring, u) is not { IsZero: false } p)
        {
            return null;
        }

        var (lead, k) = p.Terms[0];
        if (!k.IsPositive || Enumerable.Range(0, names.Length).Any(i => lead[i] % 2 != 0))
        {
            return null;
        }

        MultivariatePolynomial<Rational> Derivative(int v) => ring.Create(p.Terms.Where(t => t.Monomial[v] > 0).Select(t =>
            (new Monomial([.. Enumerable.Range(0, names.Length).Select(i => t.Monomial[i] - (i == v ? 1 : 0))]), t.Coefficient * t.Monomial[v])));
        for (int v = 0; v < names.Length; v++)
        {
            if (p.DegreeIn(v) == 0)
            {
                continue;
            }

            if (MultivariateGcd.Gcd(p, Derivative(v)) is not { } s || s.IsConstant || !(s * s * k).Equals(p))
            {
                continue;
            }

            var symbols = u.GetSymbols().Select(y => new VariableExpression(y)).DistinctBy(y => y.Name);
            return (k, symbols.Aggregate(s.ToExpression(), (e, y) => e.Substitute(y.Name, y)));
        }
        return null;
    }

    private static Expression PowerOf(Expression b, Rational e) => e.IsOne ? b : new PowerExpression(b, new ConstantExpression(e));

    // c ∏ bᵢ^eᵢ with integer powers of products taken apart; null for a division by zero
    private static (Rational Coefficient, List<(Expression Base, Rational Exponent)> Factors)? Factor(Expression e)
    {
        var coefficient = Rational.One;
        var factors = new List<(Expression Base, Rational Exponent)>();
        return Collect(e, 1) ? (coefficient, factors.FindAll(f => !f.Exponent.IsZero)) : null;

        bool Collect(Expression u, int power)
        {
            switch (u)
            {
                case ConstantExpression c:
                    if (c.Value.IsZero)
                    {
                        return false;
                    }

                    coefficient *= Rational.Power(c.Value, power);
                    return true;
                case NegateExpression n:
                    if (power % 2 != 0)
                    {
                        coefficient = -coefficient;
                    }

                    return Collect(n.Operand, power);
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                    return Collect(m.Left, power) && Collect(m.Right, power);
                case DivideExpression d when d.GetType() == typeof(DivideExpression):
                    return Collect(d.Left, power) && Collect(d.Right, -power);
                case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when p.GetType() == typeof(PowerExpression):
                    if (k.IsInteger && BigInteger.Abs(k.Numerator * power) <= 64)
                    {
                        return Collect(p.Base, (int)k.Numerator * power);
                    }

                    Put(p.Base, k * power);
                    return true;
                default:
                    Put(u, power);
                    return true;
            }
        }

        void Put(Expression b, Rational exponent)
        {
            int i = factors.FindIndex(f => f.Base.Equals(b));
            if (i < 0)
            {
                factors.Add((b, exponent));
            }
            else if (exponent.IsInteger && factors[i].Exponent.IsInteger)
            {
                factors[i] = (b, factors[i].Exponent + exponent);
            }
            else
            {
                factors.Add((b, exponent));
            }
        }
    }

    /// <summary>
    /// Takes the factors of a known sign out of a root: $(u\,v)^{p/q} = u^{p/q}\,v^{p/q}$ for $u \ge 0$ and any $v$. A base $b$ with an even exponent
    /// counts as $-b$ for $b \le 0$ and as $|b|$ for real $b$, so $\sqrt{4x^2y} = 2|x|\sqrt y$. Only whole powers leave the root.
    /// </summary>
    private static Expression? Root(Expression argument, Rational r, bool asFunction)
    {
        if (r.Denominator > 64 || BigInteger.Abs(r.Numerator) > 64 || Factor(argument) is not var (coefficient, factors))
        {
            return null;
        }

        int p = (int)r.Numerator, q = (int)r.Denominator;
        Expression? over = null, under = null, inside = null, insideUnder = null;
        var reasons = new List<string>();

        static void Append(ref Expression? numerator, ref Expression? denominator, Expression b, Rational e)
        {
            if (e.IsZero)
            {
                return;
            }

            var factor = PowerOf(b, Rational.Abs(e));
            if (e.IsPositive)
            {
                numerator = numerator is null ? factor : numerator * factor;
            }
            else
            {
                denominator = denominator is null ? factor : denominator * factor;
            }
        }

        if (q % 2 == 0)
        {
            for (int i = 0; i < factors.Count; i++)
            {
                if (factors[i] is { Base: AddExpression or SubtractExpression } f && f.Exponent.IsInteger && SquareOf(f.Base) is var (k, s) && Assumptions.IsReal(s))
                {
                    factors[i] = (s, 2 * f.Exponent);
                    coefficient *= Rational.Power(k, (int)f.Exponent.Numerator);
                }
            }
        }

        foreach (var (b, e) in factors)
        {
            int n = e.IsInteger ? (int)e.Numerator : 0, t = n / q;
            if (t == 0) { Append(ref inside, ref insideUnder, b, e); continue; }
            bool even = n % 2 == 0, modulus = false;
            var u = b;
            if (Assumptions.IsNonNegative(b))
            {
                reasons.Add($"{b} ≥ 0");
            }
            else if (even && Assumptions.IsNonPositive(b)) { u = -b; reasons.Add($"{b} ≤ 0"); }
            else if (even && Assumptions.IsReal(b)) { modulus = true; reasons.Add($"{b} is real"); }
            else { Append(ref inside, ref insideUnder, b, e); continue; }
            if (modulus && (n - q * t) % 2 != 0)
            {
                t -= Math.Sign(t);   // an even power has to stay inside
            }

            Append(ref over, ref under, modulus && p * t % 2 != 0 ? new FunctionExpression(KnownFunctions.Abs, b) : u, p * t);
            int rest = n - q * t;
            Append(ref inside, ref insideUnder, rest % 2 == 0 ? b : u, rest);
        }

        Expression result;
        if (over is null && under is null)
        {
            // (b^e)^r = b^(e r) for b ≥ 0
            if (asFunction || !coefficient.IsOne || factors is not [var (single, exponent)] || exponent.IsOne || !Assumptions.IsNonNegative(single))
            {
                return null;
            }

            reasons.Add($"{single} ≥ 0");
            result = PowerOf(single, exponent * r);
        }
        else
        {
            Expression outer = over ?? new ConstantExpression(Rational.One);
            if (coefficient.IsPositive && (coefficient.IsOne ? Rational.One : Simplification.LikeTerms.ExactPower(coefficient, r)) is { } c)
            {
                if (!c.IsOne)
                {
                    outer = new ConstantExpression(c) * outer;
                }
            }
            else
            {
                inside = inside is null ? new ConstantExpression(coefficient) : new ConstantExpression(coefficient) * inside;
            }

            if (inside is not null || insideUnder is not null)
            {
                var rest = inside ?? new ConstantExpression(Rational.One);
                if (insideUnder is not null)
                {
                    rest /= insideUnder;
                }

                outer *= asFunction ? new FunctionExpression(KnownFunctions.Sqrt, rest) : PowerOf(rest, r);
            }
            result = (under is null ? outer : outer / under).Simplify();
        }
        Steps.Add($"{(asFunction ? $"sqrt({argument})" : $"({argument})^({r})")} = {result}: {string.Join(", ", reasons.Distinct())}", rule: "assumption");
        return result;
    }

    /// <summary>$|a| = a$ for $a \ge 0$, $-a$ for $a \le 0$; a factor of known sign leaves the bars: $|x\,y| = x\,|y|$ for $x \ge 0$.</summary>
    public static Expression? AbsOfKnownSign(Expression argument)
    {
        if (Assumptions.IsNonNegative(argument))
        {
            Steps.Add($"|{argument}| = {argument}: {argument} ≥ 0", rule: "assumption");
            return argument;
        }
        if (Assumptions.IsNonPositive(argument))
        {
            Steps.Add($"|{argument}| = {-argument}: {argument} ≤ 0", rule: "assumption");
            return -argument;
        }
        if (argument is not (MultiplyExpression or DivideExpression or NegateExpression) || Factor(argument) is not var (coefficient, factors))
        {
            return null;
        }

        Expression? known = null, knownUnder = null, open = null, openUnder = null;
        foreach (var (b, e) in factors)
        {
            var factor = PowerOf(b, Rational.Abs(e));
            bool negative = false;
            if (Assumptions.IsNonNegative(factor) || (negative = Assumptions.IsNonPositive(factor)))
            {
                if (negative)
                {
                    factor = -factor;
                }

                if (e.IsPositive)
                {
                    known = known is null ? factor : known * factor;
                }
                else
                {
                    knownUnder = knownUnder is null ? factor : knownUnder * factor;
                }
            }
            else if (e.IsPositive)
            {
                open = open is null ? factor : open * factor;
            }
            else
            {
                openUnder = openUnder is null ? factor : openUnder * factor;
            }
        }
        if (known is null && knownUnder is null)
        {
            return null;
        }

        Expression one = new ConstantExpression(Rational.One), rest = open ?? one;
        if (openUnder is not null)
        {
            rest /= openUnder;
        }

        var result = new ConstantExpression(Rational.Abs(coefficient)) * (known ?? one) * new FunctionExpression(KnownFunctions.Abs, rest);
        if (knownUnder is not null)
        {
            result /= knownUnder;
        }

        result = result.Simplify();
        Steps.Add($"|{argument}| = {result}: factors of known sign", rule: "assumption");
        return result;
    }

    /// <summary>$\ln a^k = k \ln a$ for $a &gt; 0$ and real $k$.</summary>
    public static Expression? LnOfPower(Expression argument)
    {
        if (argument is PowerExpression p && p.GetType() == typeof(PowerExpression) && Assumptions.IsPositive(p.Base) && Assumptions.IsReal(p.Exponent))
        {
            var result = (p.Exponent * new FunctionExpression(KnownFunctions.Ln, p.Base)).Simplify();
            Steps.Add($"ln({argument}) = {result}: {p.Base} > 0", rule: "assumption");
            return result;
        }
        return null;
    }

    /// <summary>$\ln e^a = a$ for real $a$.</summary>
    public static Expression? LnOfExp(Expression argument)
    {
        if (argument is FunctionExpression { FunctionName: KnownFunctions.Exp } e && Assumptions.IsReal(e.Argument))
        {
            Steps.Add($"ln({argument}) = {e.Argument}: {e.Argument} is real", rule: "assumption");
            return e.Argument;
        }
        return null;
    }

    /// <summary>$e^{\ln a} = a$ and $e^{k \ln a} = a^k$ for $a &gt; 0$.</summary>
    public static Expression? ExpOfLn(Expression argument)
    {
        var (k, ln) = argument switch
        {
            FunctionExpression { FunctionName: KnownFunctions.Ln } l => (null, l),
            MultiplyExpression { Right: FunctionExpression { FunctionName: KnownFunctions.Ln } l } m => (m.Left, l),
            MultiplyExpression { Left: FunctionExpression { FunctionName: KnownFunctions.Ln } l } m => (m.Right, l),
            NegateExpression { Operand: FunctionExpression { FunctionName: KnownFunctions.Ln } l } => ((Expression?)new ConstantExpression(Rational.NegativeOne), l),
            _ => (null, null),
        };
        if (ln is null || !Assumptions.IsPositive(ln.Argument))
        {
            return null;
        }

        var result = k is null ? ln.Argument : new PowerExpression(ln.Argument, k);
        Steps.Add($"exp({argument}) = {result}: {ln.Argument} > 0", rule: "assumption");
        return result;
    }

    /// <summary>Applies the rules of this class to every function and power of an expression and leaves the rest as it is.</summary>
    internal sealed class Refiner : ExpressionRewriter
    {
        public override Expression VisitPower(PowerExpression expression)
            => base.VisitPower(expression) is var e && e is PowerExpression p && p.GetType() == typeof(PowerExpression) ? Power(p.Base, p.Exponent) ?? e : e;

        public override Expression VisitFunction(FunctionExpression expression)
            => base.VisitFunction(expression) is var e && e is FunctionExpression f && f.GetType() == typeof(FunctionExpression) ? Function(f.FunctionName.ToLowerInvariant(), f.Argument) ?? e : e;
    }
}
