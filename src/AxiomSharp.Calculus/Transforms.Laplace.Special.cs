using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    public static partial class Laplace
    {
        /// <summary>
        /// Table of the forms $c\,t^{\nu}g(t)$ with a special function $g$ that the general rules do not reach: Bessel functions,
        /// $\sin$, $\cos$, $\sinh$, $\cosh$, $J_0$, $I_0$ of $a\sqrt t$, $\operatorname{erf}(k/\sqrt t)$, $e^{-c/t}$, $e^{-pt^2+qt+r}$ (letters in $p$, $q$, $r$ only when $p$ is known to be positive),
        /// non-integer powers times $\sin at$, $\cos at$ or $\ln at$, and $\ln^2 at$. Returns <c>null</c> for everything else.
        /// </summary>
        private static Expression? SpecialForm(Expression f, string t, VariableExpression s)
        {
            Expression coefficient = One;
            Expression? core = null;
            var nu = Rational.Zero;
            if (!Split(f, Rational.One) || core is null)
            {
                return null;
            }

            if (Table(core, nu, t, s) is not { } entry)
            {
                return null;
            }

            var result = coefficient.IsOne ? entry.Transform : (coefficient * entry.Transform).Tidy();
            Rule(entry.Rule, f, result, t);
            return result;

            bool Split(Expression x, Rational e)
            {
                if (!x.DependsOn(t))
                {
                    coefficient = (e.IsOne ? coefficient * x : coefficient * Expression.Pow(x, C(e))).Tidy();
                    return true;
                }

                switch (x)
                {
                    case MultiplyExpression m:
                        return Split(m.Left, e) && Split(m.Right, e);
                    case DivideExpression d when d.GetType() == typeof(DivideExpression):
                        return Split(d.Left, e) && Split(d.Right, -e);
                    case NegateExpression n when e.IsInteger:
                        coefficient = (-coefficient).Tidy();
                        return Split(n.Operand, e);
                    case VariableExpression v when v.Name == t:
                        nu += e;
                        return true;
                    case PowerExpression { Left: VariableExpression b, Right: ConstantExpression k } when b.Name == t:
                        nu += e * k.Value;
                        return true;
                }

                if (IsFunction(x, out var name, out var arg) && name == "sqrt" && arg is VariableExpression av && av.Name == t)
                {
                    nu += e / 2;
                    return true;
                }

                if (core is not null || !e.IsOne)
                {
                    return false;
                }

                core = x;
                return true;
            }
        }

        /// <summary>Writes $u = \pm\sqrt q\,t^{\nu}$ with a positive rational $q$.</summary>
        private static bool TryMonomial(Expression u, string t, out int sign, out Rational q, out Rational nu)
        {
            var sg = 1;
            var square = Rational.One;
            var power = Rational.Zero;
            var ok = Walk(u, Rational.One);
            (sign, q, nu) = (sg, square, power);
            return ok;

            // accumulates u^e; the square of every constant factor must stay rational
            bool Walk(Expression x, Rational e)
            {
                switch (x)
                {
                    case MultiplyExpression m:
                        return Walk(m.Left, e) && Walk(m.Right, e);
                    case DivideExpression d when d.GetType() == typeof(DivideExpression):
                        return Walk(d.Left, e) && Walk(d.Right, -e);
                    case NegateExpression n when e.IsInteger:
                        sg = e.Numerator.IsEven ? sg : -sg;
                        return Walk(n.Operand, e);
                    case VariableExpression v when v.Name == t:
                        power += e;
                        return true;
                    case PowerExpression { Left: VariableExpression b, Right: ConstantExpression k } when b.Name == t:
                        power += e * k.Value;
                        return true;
                    case PowerExpression { Right: ConstantExpression { Value: var exponent } } p:
                        // a root hides the sign of its base, so a base with a minus sign is not accepted
                        var before = sg;
                        sg = 1;
                        var positive = Walk(p.Left, e * exponent) && (sg == 1 || exponent.IsInteger);
                        sg *= before;
                        return positive;
                    case ConstantExpression { Value: var c }:
                        var twice = 2 * e;
                        if (c.IsZero || !twice.IsInteger || (c.IsNegative && !e.IsInteger))
                        {
                            return false;
                        }

                        if (c.IsNegative && !e.Numerator.IsEven)
                        {
                            sg = -sg;
                        }

                        square *= Rational.Pow(Rational.Abs(c), (int)twice.Numerator);
                        return true;
                }

                return IsFunction(x, out var name, out var arg) && name == "sqrt" && Walk(arg, e / 2);
            }
        }

        private static (Expression Transform, string Rule)? Table(Expression core, Rational nu, string t, VariableExpression s)
        {
            var half = new Rational(1, 2);
            var pi = Expression.Pi;
            if (core is PowerExpression { Right: ConstantExpression { Value: var two } } squared && two == 2 && nu.IsZero
                && IsFunction(squared.Left, out var lnName, out var lnArg) && lnName is "ln" or "log"
                && TryMonomial(lnArg, t, out var ls, out var lq, out var ln) && ls > 0 && ln.IsOne)
            {
                // ∫ e^{-st} ln² t dt = Γ''(z)/s^z … at z = 1: ((γ + ln s)² + π²/6)/s; ln(at) replaces s by s/a
                var shifted = -EulerGammaNegated() + Expression.Function("ln", s / Root(lq));
                return (((Expression.Pow(shifted, C(2)) + Expression.Pow(pi, C(2)) / C(6)) / s).Tidy(),
                    "Table: L{ln^2(at)} = ((γ + ln(s/a))^2 + π^2/6)/s");
            }

            if (!IsFunction(core, out var name, out var arg))
            {
                return null;
            }

            if (name == "exp")
            {
                if (nu.IsZero && Polynomial.TryFrom(arg, t, out var p) && p.Degree == 2 && p[2].IsNegative)
                {
                    var a = -p[2];
                    var shift = (s - C(p[1])).Tidy();
                    var gauss = Expression.Sqrt(pi) / (C(2) * Root(a)) * Expression.Exp(Expression.Pow(shift, C(2)) / C(4 * a))
                        * Expression.Function("erfc", shift / (C(2) * Root(a)));
                    return ((p[0].IsZero ? gauss : Expression.Exp(C(p[0])) * gauss).Tidy(),
                        "Table: L{e^{-pt^2+qt}} = √(π/(4p)) e^{(s-q)^2/(4p)} erfc((s-q)/(2√p))");
                }

                // e^{-pt^2+qt+r} with letters: only for a p proven positive, the integral diverges for p < 0
                if (nu.IsZero && arg.GetVariables().Any(v => v != t) && Quadratic(arg, t) is var (lead, linear, constant)
                    && Assumptions.IsPositive(lead))
                {
                    var root2 = Expression.Sqrt(lead);
                    var shift = (s - linear).Tidy();
                    var gauss = Expression.Sqrt(pi) / (C(2) * root2) * Expression.Exp(Expression.Pow(shift, C(2)) / (C(4) * lead))
                        * Expression.Function("erfc", shift / (C(2) * root2));
                    return ((constant.IsZero ? gauss : Expression.Exp(constant) * gauss).Tidy(),
                        "Table: L{e^{-pt^2+qt}} = √(π/(4p)) e^{(s-q)^2/(4p)} erfc((s-q)/(2√p)) for p > 0");
                }

                if (TryMonomial(arg, t, out var es, out var eq, out var en) && es < 0 && en == Rational.NegativeOne)
                {
                    var decay = Expression.Exp((-C(2) * Expression.Sqrt((Root(eq) * s).Tidy())).Tidy());
                    if (nu == -half)
                    {
                        return ((Expression.Sqrt(pi / s) * decay).Tidy(), "Table: L{e^{-c/t}/√t} = √(π/s) e^{-2√(cs)}");
                    }

                    if (nu == new Rational(-3, 2))
                    {
                        return ((Expression.Sqrt(pi / Root(eq)) * decay).Tidy(), "Table: L{e^{-c/t} t^{-3/2}} = √(π/c) e^{-2√(cs)}");
                    }
                }

                return null;
            }

            // |sin at| and |cos at| have the period π/a: L{f} = ∫₀^{π/a} e^{-st} f dt / (1 - e^{-sπ/a})
            if (name == "abs" && nu.IsZero && IsFunction(arg, out var inner, out var angleOf) && inner is "sin" or "cos"
                && TryMonomial(angleOf, t, out _, out var aq, out var ap) && ap.IsOne)
            {
                var a = Root(aq);
                var half0 = pi * s / (C(2) * a);
                var numerator = inner == "sin" ? a / Expression.Function("tanh", half0) : s + a / Expression.Function("sinh", half0);
                return ((numerator / (s * s + C(aq))).Tidy(), inner == "sin"
                    ? "Table: L{|sin at|} = a coth(πs/(2a))/(s^2+a^2)"
                    : "Table: L{|cos at|} = (s + a/sinh(πs/(2a)))/(s^2+a^2)");
            }

            if (name == "sign" && nu.IsZero && IsFunction(arg, out var wave, out var phase) && wave == "sin"
                && TryMonomial(phase, t, out var ws, out var wq, out var wp) && wp.IsOne)
            {
                var square = Expression.Function("tanh", pi * s / (C(2) * Root(wq))) / s;
                return ((ws < 0 ? -square : square).Tidy(), "Table: L{sign(sin at)} = tanh(πs/(2a))/s");
            }

            if (!TryMonomial(arg, t, out var sign, out var q, out var power))
            {
                return null;
            }

            var root = Root(q);
            if (nu.IsZero && power.IsOne)
            {
                switch (name)
                {
                    case "floor" when sign > 0:
                        // ⌊at⌋ = Σ_{k≥1} u(t - k/a)
                        return ((One / (s * (Expression.Exp(s / root) - One))).Tidy(), "Table: L{⌊at⌋} = 1/(s (e^{s/a} - 1))");
                    case "si":
                        var si = Expression.Atan(root / s) / s;
                        return ((sign < 0 ? -si : si).Tidy(), "Table: L{Si(at)} = arctan(a/s)/s");
                    case "ci" when sign > 0:
                        return ((-Expression.Function("ln", (s * s + C(q)) / C(q)) / (C(2) * s)).Tidy(),
                            "Table: L{Ci(at)} = -ln(1 + s^2/a^2)/(2s)");
                    case "ei" when sign < 0:
                        return ((-Expression.Function("ln", (s + root) / root) / s).Tidy(), "Table: L{Ei(-at)} = -ln(1 + s/a)/s");
                }
            }

            if (name == "erf" && nu.IsZero && power == -half && sign > 0)
            {
                return (((One - Expression.Exp((-C(2) * root * Expression.Sqrt(s)).Tidy())) / s).Tidy(),
                    "Table: L{erf(k/√t)} = (1 - e^{-2k√s})/s");
            }

            if (BesselOrder(name) is var (kind, order))
            {
                // J_n(-x) = (-1)^n J_n(x), the same for I_n
                var parity = sign < 0 && order % 2 != 0 ? -One : One;
                var oscillating = kind == 'j';
                if (power.IsOne)
                {
                    var w = Expression.Sqrt(oscillating ? s * s + C(q) : s * s - C(q));
                    var difference = oscillating ? w - s : s - w;
                    Expression powers = order == 0 ? One : Expression.Pow(difference / root, C(order));
                    if (nu.IsZero)
                    {
                        return ((parity * powers / w).Tidy(), oscillating
                            ? "Table: L{J_n(at)} = (√(s^2+a^2) - s)^n/(a^n √(s^2+a^2))"
                            : "Table: L{I_n(at)} = (s - √(s^2-a^2))^n/(a^n √(s^2-a^2))");
                    }

                    if (nu == Rational.NegativeOne && order >= 1)
                    {
                        return ((parity * powers / C(order)).Tidy(), oscillating
                            ? "Table: L{J_n(at)/t} = (√(s^2+a^2) - s)^n/(n a^n)"
                            : "Table: L{I_n(at)/t} = (s - √(s^2-a^2))^n/(n a^n)");
                    }
                }

                if (power == half && order == 0 && nu.IsZero)
                {
                    var exponent = C(oscillating ? -q / 4 : q / 4) / s;
                    return ((Expression.Exp(exponent) / s).Tidy(), oscillating
                        ? "Table: L{J_0(a√t)} = e^{-a^2/(4s)}/s"
                        : "Table: L{I_0(a√t)} = e^{a^2/(4s)}/s");
                }

                return null;
            }

            if (name is "sin" or "cos" or "sinh" or "cosh" && power == half)
            {
                var circular = name is "sin" or "cos";
                var exp = Expression.Exp(C(circular ? -q / 4 : q / 4) / s);
                var odd = name is "sin" or "sinh";
                var parity = odd && sign < 0 ? -One : One;
                if (odd && nu.IsZero)
                {
                    return ((parity * root * Expression.Sqrt(pi) * exp / (C(2) * Expression.Pow(s, C(new Rational(3, 2))))).Tidy(),
                        $"Table: L{{{name}(a√t)}} = a √π e^{{∓a^2/(4s)}}/(2 s^{{3/2}})");
                }

                if (name == "sin" && nu == Rational.NegativeOne)
                {
                    return ((parity * pi * Expression.Function("erf", root / (C(2) * Expression.Sqrt(s)))).Tidy(),
                        "Table: L{sin(a√t)/t} = π erf(a/(2√s))");
                }

                // the circular functions lead to erfi with e^{-a²/(4s)}, the hyperbolic ones to erf with e^{a²/(4s)}
                var error = Expression.Function(circular ? "erfi" : "erf", root / (C(2) * Expression.Sqrt(s)));
                if (odd && nu == -half)
                {
                    return ((parity * Expression.Sqrt(pi / s) * exp * error).Tidy(),
                        $"Table: L{{{name}(a√t)/√t}} = √(π/s) e^{{∓a^2/(4s)}} erf(i)(a/(2√s))");
                }

                if (!odd && nu.IsZero)
                {
                    var tail = root * Expression.Sqrt(pi) * exp * error / (C(2) * Expression.Pow(s, C(new Rational(3, 2))));
                    return ((circular ? One / s - tail : One / s + tail).Tidy(),
                        $"Table: L{{{name}(a√t)}} = 1/s ∓ a √π e^{{∓a^2/(4s)}} erf(i)(a/(2√s))/(2 s^{{3/2}})");
                }

                if (!odd && nu == -half)
                {
                    return ((Expression.Sqrt(pi / s) * exp).Tidy(), $"Table: L{{{name}(a√t)/√t}} = √(π/s) e^{{∓a^2/(4s)}}");
                }

                return null;
            }

            if (name is "sin" or "cos" && power.IsOne && !nu.IsInteger
                && (nu > Rational.NegativeOne || (name == "sin" && nu == new Rational(-3, 2))))
            {
                // ∫ t^ν e^{-(s - ia)t} dt = Γ(ν+1) (s - ia)^{-(ν+1)} with s - ia = √(s²+a²) e^{-i arctan(a/s)}
                var z = nu + 1;
                var gamma = z.IsNegative ? -C(2) * Expression.Sqrt(pi) : Gamma(z);
                var angle = C(z) * Expression.Atan(root / s);
                var parity = name == "sin" && sign < 0 ? -One : One;
                var trig = name == "sin" ? Expression.Sin(angle) : Expression.Cos(angle);
                return ((parity * gamma * trig * Expression.Pow(s * s + C(q), C(-z / 2))).Tidy(),
                    $"Table: L{{t^ν {name} at}} = Γ(ν+1) {name}((ν+1) arctan(a/s))/(s^2+a^2)^{{(ν+1)/2}}");
            }

            if (name is "ln" or "log" && power.IsOne && sign > 0 && !nu.IsInteger && nu > Rational.NegativeOne)
            {
                var value = Gamma(nu + 1) * (Expression.Function("digamma", C(nu + 1)) - Expression.Function("ln", s / root))
                    / Expression.Pow(s, C(nu + 1));
                return (value.Tidy(), "Table: L{t^ν ln(at)} = Γ(ν+1) (ψ(ν+1) - ln(s/a))/s^{ν+1}");
            }

            return null;
        }

        /// <summary>$u = -pt^2 + qt + r$ with $p$, $q$, $r$ free of $t$, or <c>null</c>.</summary>
        private static (Expression P, Expression Q, Expression R)? Quadratic(Expression u, string t)
        {
            using (Steps.Suppress())
            {
                var first = u.Differentiate(t).Tidy();
                var second = first.Differentiate(t).Tidy();
                if (second.DependsOn(t))
                {
                    return null;
                }

                var zero = Expression.Constant(Rational.Zero);
                return ((second / C(-2)).Tidy(), first.Substitute(t, zero).Tidy(), u.Substitute(t, zero).Tidy());
            }
        }

        private static Expression Root(Rational q) => Expression.Sqrt(C(q)).Tidy();

        /// <summary>Kind (<c>j</c> or <c>i</c>) and order of <c>BesselJ[n]</c>, <c>BesselI[n]</c>, <c>besselj0</c>, …</summary>
        private static (char Kind, int Order)? BesselOrder(string name)
            => name.Length > 7 && name.StartsWith("bessel", StringComparison.Ordinal) && name[6] is 'j' or 'i'
               && int.TryParse(name.AsSpan(7).Trim("[]"), System.Globalization.NumberStyles.None,
                   System.Globalization.CultureInfo.InvariantCulture, out var order)
                ? (name[6], order)
                : null;
    }
}
