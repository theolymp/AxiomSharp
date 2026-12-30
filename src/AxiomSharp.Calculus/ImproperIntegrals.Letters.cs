using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ImproperIntegrals
{
    private static Expression C(Rational v) => Expression.Constant(v);

    /// <summary>
    /// $\int_a^b f\,dx$ with bounds that may contain letters (<c>null</c> for $-\infty$ or $\infty$), for example
    /// $\int_a^\infty e^{-x}dx = e^{-a}$ or $\int_0^a \frac{dx}{\sqrt x} = 2\sqrt a$ for $a \gt 0$.
    /// </summary>
    /// <remarks>
    /// The interval must be proven non-empty ($b - a \gt 0$ from domains or assumptions). The integrand and an antiderivative $F$ must
    /// be proven continuous inside it; at a bound $c$ with letters the one-sided limit is $\lim_{t \to 0^+} F(c \pm t)$. Bounds
    /// without letters behave as in <see cref="Evaluate(Expression, Expression, Rational?, Rational?)"/>.
    /// </remarks>
    public static ImproperIntegralResult EvaluateBetween(Expression f, Expression variable, Expression? lower, Expression? upper)
    {
        ArgumentNullException.ThrowIfNull(f);
        Rational? Number(Expression? e) => e?.Simplify() is ConstantExpression c ? c.Value : null;
        if ((lower is null || Number(lower) is not null) && (upper is null || Number(upper) is not null))
        {
            return Evaluate(f, variable, Number(lower), Number(upper));
        }

        var x = VariableNames.Of(variable);
        if (lower?.DependsOn(x) == true || upper?.DependsOn(x) == true)
        {
            throw new ArgumentException("A bound contains the variable of integration.");
        }

        Steps.AddFormula("Improper integral", $"\\int_{{{lower?.ToLatex() ?? "-\\infty"}}}^{{{upper?.ToLatex() ?? "\\infty"}}} {f.Tidy().ToLatex()}\\,d{x}");
        return WithLetters(f.Tidy(), x, lower?.Simplify(), upper?.Simplify());
    }

    // integrands with further letters: their signs come from domains, guards and assumptions
    private static ImproperIntegralResult WithLetters(Expression f, string x, Rational? a, Rational? b) =>
        WithLetters(f, x, a is { } l ? C(l) : null, b is { } u ? C(u) : null);

    private static ImproperIntegralResult WithLetters(Expression f, string x, Expression? a, Expression? b)
    {
        ImproperIntegralResult Open(string reason) => new(Convergence.Undecided, null, null, reason);
        f = Assumptions.Refine(f).Tidy();
        if (a is not null && b is not null && !Assumptions.IsPositive((b - a).Simplify()))
        {
            return Open($"the order of the bounds, {b.ToLatex()} > {a.ToLatex()}, is not known");
        }

        Rational? Number(Expression? e) => e is ConstantExpression c ? c.Value : null;
        if ((a is null || a is ConstantExpression) && (b is null || b is ConstantExpression) && Known(f, x, Number(a), Number(b)) is { } known)
        {
            return known;
        }

        if (!Continuous(f, x, a, b))
        {
            return Open("the integrand is not proven continuous inside the interval: the signs of the letters may be missing");
        }

        var requirements = System.Collections.Immutable.ImmutableArray<Requirement>.Empty;
        Expression? F = null;
        if (Antiderivatives.Quiet(() => Antiderivatives.Parametric(f, x)) is [var only])
        {
            (F, requirements) = (only.Value, only.Requirements);
        }

        F ??= Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(f, x));
        if (F is null)
        {
            return Open("no antiderivative was found");
        }

        F = Assumptions.Refine(F).Tidy();
        Steps.AddFormula("Antiderivative", $"F({x}) = {F.ToLatex()}", "antiderivative");
        if (!Continuous(F, x, a, b))
        {
            return Open("the antiderivative is not proven continuous inside the interval");
        }

        var ends = new Expression[2];
        const string near = "__end";                                   // x = a + t or x = b - t with t → 0⁺ at a bound with letters
        foreach (var (k, bound, side) in new[] { (0, a, -1), (1, b, 1) })
        {
            Expression? sign = null;
            var (G, at, approach) = bound switch
            {
                null => (F, x, Approach.Infinity(side)),
                ConstantExpression c => (F, x, side < 0 ? Approach.Right(c.Value) : Approach.Left(c.Value)),
                _ => (F.Substitute(x, (bound - side * Expression.Variable(near)).Tidy()).Tidy(), near, Approach.Right(Rational.Zero)),
            };
            var limit = Antiderivatives.Quiet(() => LimitAlgebra.ComputeWithLetters(G, at, approach, out sign));
            if (limit.Kind is LimitKind.PlusInfinity or LimitKind.MinusInfinity or LimitKind.Oscillates)
            {
                return new(Convergence.Divergent, null, null, limit.IsInfinite ? "infinite limit of the antiderivative" : "the antiderivative oscillates") { Requirements = requirements };
            }

            if (!limit.IsFinite)
            {
                return Open(sign is null ? "a limit of the antiderivative is not known" : $"the sign of {sign} is not known");
            }

            ends[k] = limit.Value!;
            Steps.AddFormula("Limit of the antiderivative", $"\\lim_{{{x} \\to {(bound is null or ConstantExpression ? EndLatex(Number(bound), side) : bound.ToLatex() + (side > 0 ? "^-" : "^+"))}}} F({x}) = {limit.Value!.ToLatex()}", "fundamental theorem");
        }
        var value = Assumptions.Refine((ends[1] - ends[0]).Simplify()).Simplify().Tidy();
        Steps.AddFormula("Value", $"\\int = {value.ToLatex()}");
        return new(Convergence.Convergent, value, null, "finite limits of the antiderivative") { Requirements = requirements };
    }

    /// <summary>
    /// Integrals without elementary antiderivative: $\int_0^\infty x^n e^{-Ax^2}dx = \frac{\Gamma(\frac{n+1}{2})}{2A^{(n+1)/2}}$,
    /// $\int_{-\infty}^\infty e^{-Ax^2+Bx+C}dx = \sqrt{\frac\pi A}\,e^{C+B^2/(4A)}$ and $\int_0^\infty\frac{\sin kx}{x}dx = \frac\pi2$ for $A, k \gt 0$.
    /// </summary>
    private static ImproperIntegralResult? Known(Expression f, string x, Rational? a, Rational? b)
    {
        if (b is not null || a is { IsZero: false })
        {
            return null;
        }

        bool whole = a is null;
        Expression constant = C(1), under = C(1);
        FunctionExpression? special = null;
        int n = 0;
        bool Collect(Expression e, int sign)
        {
            switch (e)
            {
                case var _ when !e.DependsOn(x):
                    if (sign > 0)
                    {
                        constant *= e;
                    }
                    else
                    {
                        under *= e;
                    }

                    return true;
                case NegateExpression m: constant = -constant; return Collect(m.Operand, sign);
                case MultiplyExpression m: return Collect(m.Left, sign) && Collect(m.Right, sign);
                case DivideExpression d: return Collect(d.Left, sign) && Collect(d.Right, -sign);
                case VariableExpression: n += sign; return true;
                case PowerExpression { Base: VariableExpression, Exponent: ConstantExpression { Value: { IsInteger: true } k } } when Rational.Abs(k) < 50: n += sign * (int)k.Numerator; return true;
                case FunctionExpression { FunctionName: KnownFunctions.Exp or KnownFunctions.Sin } g when special is null && sign > 0: special = g; return true;
                default: return false;
            }
        }
        if (!Collect(f, 1) || special is null)
        {
            return null;
        }

        Expression At0(Expression e) => e.Substitute(x, C(0)).Simplify();
        var slope = Antiderivatives.Quiet(() => special.Argument.Differentiate(x).Simplify());
        ImproperIntegralResult Found(Expression value, string rule)
        {
            value = Assumptions.Refine((constant / under * value).Simplify()).Tidy();
            Steps.AddFormula($"Value ({rule})", $"\\int = {value.ToLatex()}", rule);
            return new(Convergence.Convergent, value, value.GetVariables().Count == 0 ? LimitAlgebra.Approximate(value) : null, rule);
        }
        if (special.FunctionName == KnownFunctions.Sin)
        {
            return n == -1 && !slope.DependsOn(x) && At0(special.Argument).IsZero && (Assumptions.IsPositive(slope) ? 1 : Assumptions.IsNegative(slope) ? -1 : 0) is var s and not 0
                ? Found(C(new Rational(s, whole ? 1 : 2)) * Expression.Pi, "Dirichlet integral") : null;
        }

        var second = Antiderivatives.Quiet(() => slope.Differentiate(x).Simplify());
        if (second.DependsOn(x) || second.IsZero || n < 0)
        {
            return null;
        }

        var A = (-second / C(2)).Simplify();
        if (!Assumptions.IsPositive(A))
        {
            return null;
        }

        var (B, c) = (At0(slope), At0(special.Argument));
        var shift = Expression.Exp((c + B * B / (C(4) * A)).Simplify());
        if (whole && n == 0)
        {
            return Found(Expression.Sqrt(Expression.Pi / A) * shift, "Gaussian integral");
        }

        if (!B.IsZero)
        {
            return null;
        }

        if (whole && n % 2 == 1)
        {
            return Found(C(0), "odd integrand");
        }
        // Γ(m + 1) = m! for n = 2m + 1, Γ(m + 1/2) = √π (2m-1)!!/2^m for n = 2m
        var gamma = n % 2 == 1 ? C(Enumerable.Range(1, n / 2).Aggregate(Rational.One, (p, k) => p * k))
            : C(Enumerable.Range(1, n / 2).Aggregate(Rational.One, (p, k) => p * (2 * k - 1) / 2)) * Expression.Sqrt(Expression.Pi);
        int half = n / 2;                                                // ⌊n/2⌋, so (n + 1)/2 = half + 1 for odd n
        var size = n % 2 == 1 ? Expression.Pow(A, half + 1) : Expression.Pow(A, half) * Expression.Sqrt(A);
        return Found(gamma / ((whole ? C(1) : C(2)) * size) * Expression.Exp(c), "Gaussian integral");
    }

    /// <summary>Whether the expression is proven real and continuous in the open interval, with everything that is known about the letters.</summary>
    private static bool Continuous(Expression e, string x, Expression? a, Expression? b)
    {
        // x = a + z, x = b - z or x = z with a symbol z whose domain is the interval
        // (with letters in both bounds x = a + (b - a) z/(1 + z) for z > 0)
        bool numbers = a is ConstantExpression && b is ConstantExpression;
        var z = new SymbolScope().Variable("z", (a, b) switch
        {
            (null, null) => Domain.Reals,
            ({ } l, { } u) when numbers => Domain.Open(C(0), (u - l).Simplify()),
            _ => Domain.PositiveReals,
        });
        Expression place = (a, b) switch
        {
            ({ } l, { } u) when !numbers => (l + (u - l).Simplify() * z / (1 + z)).Tidy(),
            ({ } low, _) => (low + z).Tidy(),
            (null, { } high) => (high - z).Tidy(),
            _ => z,
        };
        return Holds(e.Substitute(x, place).Tidy());

        bool NonZero(Expression u) => u switch
        {
            MultiplyExpression m => NonZero(m.Left) && NonZero(m.Right),
            DivideExpression d => NonZero(d.Left),
            NegateExpression n => NonZero(n.Operand),
            PowerExpression { Exponent: ConstantExpression { Value.IsPositive: true } } p => NonZero(p.Base),
            FunctionExpression { FunctionName: KnownFunctions.Abs } f => NonZero(f.Argument),
            _ => Assumptions.IsNonZero(u) || Definite(u) || (u.Simplify() is var s && !s.Equals(u) && Assumptions.IsNonZero(s)),
        };
        bool Positive(Expression u) => Assumptions.IsPositive(u) || Assumptions.IsPositive(u.Simplify()) || (u is FunctionExpression { FunctionName: KnownFunctions.Abs } or PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true, Numerator.IsEven: true } } } && NonZero(u))
            || (Definite(u) && Assumptions.IsPositive(u.Substitute(z.Name, C(0)).Simplify()));
        // A z² + B z + C with 4AC > B²
        bool Definite(Expression u)
        {
            if (!u.DependsOn(z.Name))
            {
                return false;
            }

            var d1 = u.Differentiate(z).Simplify();
            var d2 = d1.Differentiate(z).Simplify();
            if (!PolynomialSystems.Normal(d2.Differentiate(z)).IsZero)
            {
                return false;
            }

            Expression At0(Expression v) => v.Substitute(z.Name, C(0));
            var gap = PolynomialSystems.Normal(C(2) * At0(d2) * At0(u) - At0(d1) * At0(d1));
            return Assumptions.IsPositive(gap) || Assumptions.IsPositive(gap.Simplify());
        }
        bool Holds(Expression u) => u switch
        {
            ConstantExpression or VariableExpression => true,
            AddExpression s => Holds(s.Left) && Holds(s.Right),
            SubtractExpression s => Holds(s.Left) && Holds(s.Right),
            MultiplyExpression m => Holds(m.Left) && Holds(m.Right),
            NegateExpression n => Holds(n.Operand),
            DivideExpression d => Holds(d.Left) && Holds(d.Right) && (!d.Right.DependsOn(z.Name) || NonZero(d.Right)),
            PowerExpression p when !p.DependsOn(z.Name) => true,
            PowerExpression { Exponent: ConstantExpression { Value: var k } } p => Holds(p.Base) && (k.IsInteger ? !k.IsNegative || NonZero(p.Base)
                : Positive(p.Base) || (k.IsPositive && Assumptions.IsNonNegative(p.Base))),
            PowerExpression p => Holds(p.Base) && Holds(p.Exponent) && Positive(p.Base),
            FunctionExpression f when !f.DependsOn(z.Name) => true,
            FunctionExpression { FunctionName: KnownFunctions.Exp or KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Sinh or KnownFunctions.Cosh or KnownFunctions.Tanh or KnownFunctions.Atan or "arctan" or KnownFunctions.Abs } f => Holds(f.Argument),
            FunctionExpression { FunctionName: KnownFunctions.Ln } f => Holds(f.Argument) && Positive(f.Argument),
            FunctionExpression { FunctionName: KnownFunctions.Sqrt } f => Holds(f.Argument) && (Positive(f.Argument) || Assumptions.IsNonNegative(f.Argument)),
            _ => false,
        };
    }
}
