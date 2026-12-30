using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    /// <summary>
    /// Laplace transform $\mathcal{L}\{f\}(s) = F(s) = \int_0^{\infty} e^{-st} f(t)\,dt$, its inverse for rational functions
    /// (exact partial fractions) and the solution of linear initial value problems with constant coefficients.
    /// </summary>
    /// <remarks>
    /// <para>Forward rules: linearity; table $1$, $t^{\nu}$ ($\nu \gt -1$), $e^{at}$, $\sin at$, $\cos at$, $\sinh at$, $\cosh at$,
    /// $\delta(t - a)$, $\ln at$, $\operatorname{erf} at$; Bessel functions $J_n at$, $I_n at$, functions of $a\sqrt t$, $e^{-c/t}$,
    /// Gaussians and non-integer powers times $\sin at$, $\cos at$, $\ln at$; division by $t$: $\mathcal{L}\{f/t\} = \int_s^\infty F(\sigma)\,d\sigma$;
    /// periodic functions through <see cref="Periodic"/>; first shifting theorem $\mathcal{L}\{e^{at}f\} = F(s-a)$; multiplication by $t^n$:
    /// $\mathcal{L}\{t^n f\} = (-1)^n F^{(n)}(s)$; second shifting theorem $\mathcal{L}\{u(t-a)f(t)\} = e^{-as}\mathcal{L}\{f(t+a)\}$;
    /// linear arguments $f(at + b)$ (time scaling) by the addition theorems; products and squares of $\sin$, $\cos$ by the
    /// product-to-sum identities and hyperbolic functions in products through $e^{\pm u}$.</para>
    /// <para>Coefficients may be symbolic (for example $\sin \omega t$ with a variable $\omega$).</para>
    /// </remarks>
    public static partial class Laplace
    {
        /// <summary>
        /// Computes $\mathcal{L}\{f\}(s)$ by the rules listed on <see cref="Laplace"/>. Terms no rule applies to stay as the
        /// unevaluated integral $\int_0^\infty e^{-st} f(t)\,dt$ (<see cref="ImproperIntegralExpression"/>).
        /// </summary>
        public static Expression Transform(Expression function, VariableExpression t, VariableExpression s)
            => SymbolIsolation.Distinct([function], [t, s], static (e, v) => TransformDistinct(e[0], v[0], v[1]), static (r, back) => back(r));

        private static Expression TransformDistinct(Expression function, VariableExpression t, VariableExpression s)
        {
            ArgumentNullException.ThrowIfNull(function);
            Steps.AddFormula("Laplace transform", $"\\mathcal{{L}}\\{{{function.ToLatex()}\\}} = \\int_0^\\infty e^{{-{s.Name}{t.Name}}}\\left({function.ToLatex()}\\right) d{t.Name}");
            var r = Forward(function.Tidy(), t.Name, s, 0);
            if (r is null)
            {
                Steps.Add("No transform rule applies; the integral stays unevaluated");
                return new ImproperIntegralExpression(Expression.Exp(-s * t) * function, t, Zero,
                    new FunctionExpression("infinity", One));
            }
            r = Normalize(r.Tidy(), s.Name);
            Steps.AddFormula("Result", $"\\mathcal{{L}}\\{{{function.ToLatex()}\\}} = {r.ToLatex()}");
            if (Steps.IsRecording && Growth(function.Tidy(), t.Name) is { Everywhere: false } growth)
            {
                Steps.AddFormula("Region of convergence", $"\\operatorname{{Re}} {s.Name} > {C(growth.Rate).ToLatex()}");
            }
            return r;
        }

        /// <summary>Computes $\mathcal{L}\{f\}$ with the variables given by name.</summary>
        public static Expression Transform(Expression function, string t, string s)
            => Transform(function, new VariableExpression(t), new VariableExpression(s));

        private static void Rule(string rule, Expression f, Expression F, string t)
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula(rule, $"\\mathcal{{L}}\\{{{f.ToLatex()}\\}} = {F.Tidy().ToLatex()}", rule);
            }
        }

        private static Expression? ForwardRules(Expression f, string t, VariableExpression s, int depth)
        {
            if (depth > 16)
            {
                return null;
            }

            if (!f.DependsOn(t))
            {
                var r0 = f / s;
                Rule("Table: constant", f, r0, t);
                return r0;
            }
            if (SpecialForm(f, t, s) is { } special)
            {
                return special;
            }
            if (IsFunction(f, out var complement, out var argument) && complement == "erfc"
                && Forward(Expression.Function("erf", argument), t, s, depth + 1) is { } erf)
            {
                var rest = (One / s - erf).Tidy();
                Rule("erfc = 1 - erf", f, rest, t);
                return rest;
            }
            switch (f)
            {
                case AddExpression a:
                    return Forward(a.Left, t, s, depth + 1) is { } l1 && Forward(a.Right, t, s, depth + 1) is { } r1 ? l1 + r1 : null;
                case SubtractExpression d:
                    return Forward(d.Left, t, s, depth + 1) is { } l2 && Forward(d.Right, t, s, depth + 1) is { } r2 ? l2 - r2 : null;
                case NegateExpression n:
                    return Forward(n.Operand, t, s, depth + 1) is { } o ? -o : null;
                case DivideExpression dv when dv.GetType() == typeof(DivideExpression) && IsPowerOfT(dv.Right, t, out var dn)
                                             && dn.IsInteger && dn.IsPositive && dn <= 4:
                    {
                        // f(t)/t^n: divide by t once and recurse on f(t)/t^{n-1}
                        var numerator = dn.IsOne ? dv.Left : (dv.Left / Expression.Pow(Expression.Variable(t), C(dn - 1))).Tidy();
                        return DivisionByT(numerator, t, s, depth);
                    }
            }

            if (Reciprocal(f, t) is var (factor, shift, power))
            {
                // ∫ e^{-st}/(t+c) dt = e^{cs} E₁(cs) = -e^{cs} Ei(-cs); higher powers by parts
                var c = C(shift);
                Expression r = -(Expression.Exp(c * s) * Expression.Function("Ei", -(c * s)));
                for (int m = 2; m <= power; m++)
                {
                    r = (C(Rational.Pow(shift, 1 - m)) - s * r) / C(m - 1);
                }

                var scaled = (C(factor) * r).Tidy();
                Rule("Table: L{1/(t+c)} = -e^{cs} Ei(-cs); by parts L{(t+c)^{-n}} = (c^{1-n} - s L{(t+c)^{1-n}})/(n-1)", f, scaled, t);
                return scaled;
            }

            // g(t)/(t + c): a factor (t + c)^{-1} for the rules below
            if (f is DivideExpression q && q.GetType() == typeof(DivideExpression) && q.Left.DependsOn(t)
                && Reciprocal(One / q.Right, t) is not null)
            {
                return Forward(q.Left * Expression.Pow(q.Right, C(-1)), t, s, depth + 1);
            }

            var factors = Factors(f, t);
            var constants = factors.Where(x => !x.DependsOn(t)).ToList();
            var others = factors.Where(x => x.DependsOn(t)).ToList();
            if (constants.Count > 0)
            {
                var k = Product(constants).Tidy();
                var inner = Forward(Product(others), t, s, depth + 1);
                if (inner is null)
                {
                    return null;
                }

                var r = k * inner;
                Rule("Linearity (constant factor)", f, r, t);
                return r;
            }

            // second shifting theorem and impulses
            for (int i = 0; i < others.Count; i++)
            {
                if (!IsFunction(others[i], out var name, out var arg) || !TryLinear(arg, t, out var a, out var b))
                {
                    continue;
                }

                var rest = Product(others.Where((_, j) => j != i));
                if (name is "heaviside" or "step")
                {
                    if (IsRational(a, out var av) && av.IsNegative)
                    {
                        // u(b - |a| t) = 1 - u(|a| t - b) for t ≥ 0 (up to a single point)
                        return Forward(rest - rest * Heaviside((-arg).Tidy()), t, s, depth + 1);
                    }
                    var tau = (-b / a).Tidy();
                    if (IsRational(tau, out var tv) && !tv.IsPositive)
                    {
                        var r = Forward(rest, t, s, depth + 1);
                        if (r is not null)
                        {
                            Rule("u(t - a) = 1 for t ≥ 0 when a ≤ 0", f, r, t);
                        }

                        return r;
                    }
                    // parts written in t - a become parts in t: (t + a) - a must not survive as a function argument
                    var marker = Expression.Variable("\u03c4shift");
                    var delayed = (Expression.Variable(t) - tau).Tidy();
                    var marked = FourierSeries.Replace(FourierSeries.Replace(rest, arg, a.IsOne ? marker : a * marker), delayed, marker);
                    var shifted = marked.Substitute(t, Expression.Variable(t) + tau)
                        .Substitute(marker.ToString()!, Expression.Variable(t)).Tidy();
                    var g = Forward(shifted, t, s, depth + 1);
                    if (g is null)
                    {
                        return null;
                    }

                    var res = Expression.Exp((-tau * s).Tidy()) * g;
                    Rule("Second shifting theorem: L{u(t-a) f(t)} = e^{-as} L{f(t+a)}", f, res, t);
                    return res;
                }
                if (name == "delta")
                {
                    var tau = (-b / a).Tidy();
                    if (IsRational(tau, out var tv) && tv.IsNegative)
                    {
                        return Zero;
                    }

                    var scale = IsRational(a, out var av2) ? C(1 / Rational.Abs(av2)) : One / a;
                    var res = scale * rest.Substitute(t, tau).Tidy() * Expression.Exp((-tau * s).Tidy());
                    Rule("Impulse: L{δ(t-a) f(t)} = f(a) e^{-as}", f, res, t);
                    return res;
                }
                if (DeltaDerivativeOrder(name) is int order and > 0)
                {
                    // ∫ δ^{(k)}(t - τ) g(t) dt = (-1)^k g^{(k)}(τ) with g = f e^{-st}; δ^{(k)}(a u) = δ^{(k)}(u)/(|a| a^k)
                    if (!IsRational(a, out var av3))
                    {
                        return null;
                    }

                    var tau = (-b / a).Tidy();
                    if (IsRational(tau, out var tv) && tv.IsNegative)
                    {
                        return Zero;
                    }

                    var g = rest * Expression.Exp((-s * Expression.Variable(t)).Tidy());
                    for (int k = 0; k < order; k++)
                    {
                        g = g.Differentiate(t);
                    }

                    var scale = (order % 2 == 0 ? 1 : -1) / (Rational.Abs(av3) * Rational.Pow(av3, order));
                    var res = (C(scale) * g.Substitute(t, tau)).Tidy();
                    Rule("Derivative of the impulse: L{δ^{(k)}(t-a) f(t)} = (-1)^k (d/dt)^k [f(t) e^{-st}] at t = a", f, res, t);
                    return res;
                }
            }

            // first shifting theorem
            var exps = new List<(Expression A, Expression B)>();
            var nonExp = new List<Expression>();
            foreach (var x in others)
            {
                if (IsFunction(x, out var name, out var arg) && name == "exp" && TryLinear(arg, t, out var a, out var b))
                {
                    exps.Add((a, b));
                }
                else
                {
                    nonExp.Add(x);
                }
            }
            if (exps.Count > 0)
            {
                var a = exps.Select(e => e.A).Aggregate((p, q) => p + q).Tidy();
                var b = exps.Select(e => e.B).Aggregate((p, q) => p + q).Tidy();
                var inner = Forward(Product(nonExp), t, s, depth + 1);
                if (inner is null)
                {
                    return null;
                }

                var shifted = inner.Substitute(s.Name, s - a).Tidy();
                var res = b.IsZero ? shifted : Expression.Exp(b) * shifted;
                Rule("First shifting theorem: L{e^{at} f(t)} = F(s - a)", f, res, t);
                return res;
            }

            // t^a with a letter: Γ(a + 1)/s^{a+1}, only for an exponent known to exceed -1
            if (others is [PowerExpression { Left: VariableExpression powerBase, Right: var exponent }] && powerBase.Name == t
                && !exponent.DependsOn(t) && !exponent.GetVariables().IsEmpty && Assumptions.IsPositive((exponent + One).Tidy()))
            {
                var res = Expression.Function("gamma", (exponent + One).Tidy()) / Expression.Pow(s, (exponent + One).Tidy());
                Rule("Table: L{t^a} = Γ(a+1)/s^{a+1} for a > -1", f, res, t);
                return res;
            }

            // powers of t
            for (int i = 0; i < others.Count; i++)
            {
                if (!IsPowerOfT(others[i], t, out var n))
                {
                    continue;
                }

                if (others.Count == 1)
                {
                    if (n.IsInteger && !n.IsNegative)
                    {
                        var res = C(Factorial((int)n.Numerator)) / (n.IsZero ? s : Expression.Pow(s, C(n + 1)));
                        Rule("Table: L{t^n} = n!/s^{n+1}", f, res, t);
                        return res;
                    }
                    if (n > Rational.NegativeOne)
                    {
                        var res = Gamma(n + 1) / Expression.Pow(s, C(n + 1));
                        Rule("Table: L{t^ν} = Γ(ν+1)/s^{ν+1}", f, res, t);
                        return res;
                    }
                    return null;
                }
                if (n == Rational.NegativeOne)
                {
                    return DivisionByT(Product(others.Where((_, j) => j != i)), t, s, depth);
                }

                if (!n.IsInteger || !n.IsPositive || n > 20)
                {
                    continue;
                }

                var rest = Product(others.Where((_, j) => j != i));
                var F = Forward(rest, t, s, depth + 1);
                if (F is null)
                {
                    return null;
                }

                var d = F;
                for (int k = 0; k < (int)n.Numerator; k++)
                {
                    d = Antiderivatives.Quiet(() => d.Differentiate(s.Name)).Tidy();
                }

                var r = (int)n.Numerator % 2 == 0 ? d : -d;
                Rule("Multiplication by t^n: L{t^n f(t)} = (-1)^n F^{(n)}(s)", f, r, t);
                return r;
            }

            // squares and products of trigonometric functions, hyperbolic functions in products
            for (int i = 0; i < others.Count; i++)
            {
                if (others[i] is PowerExpression { Right: ConstantExpression { Value: var e } } pw && e == 2
                    && IsFunction(pw.Left, out var fname, out var farg) && fname is "sin" or "cos" or "sinh" or "cosh")
                {
                    var half = C(new Rational(1, 2));
                    Expression reduced = fname switch
                    {
                        "sin" => half * (One - Expression.Cos(2 * farg)),
                        "cos" => half * (One + Expression.Cos(2 * farg)),
                        "sinh" => half * (new FunctionExpression(KnownFunctions.Cosh, 2 * farg) - One),
                        _ => half * (new FunctionExpression(KnownFunctions.Cosh, 2 * farg) + One),
                    };
                    var rest = Product(others.Where((_, j) => j != i));
                    Steps.AddFormula("Power reduction", $"{others[i].ToLatex()} = {reduced.Tidy().ToLatex()}");
                    return Forward(Distribute(reduced, rest), t, s, depth + 1);
                }
            }
            if (others.Count == 2 && LogTimesTrig(others[0], others[1], t, s) is { } logTrig)
            {
                Rule("ln t · sin bt, ln t · cos bt: real and imaginary part of L{e^{ibt} ln t} = -(γ + ln(s - ib))/(s - ib)", f, logTrig, t);
                return logTrig;
            }
            if (others.Count >= 2)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    if (!IsFunction(others[i], out var n1, out var a1))
                    {
                        continue;
                    }

                    if (HyperbolicAsExp(n1, a1) is { } asExp)
                    {
                        var rest = Product(others.Where((_, j) => j != i));
                        return Forward(Distribute(asExp, rest), t, s, depth + 1);
                    }
                    for (int j = i + 1; j < others.Count; j++)
                    {
                        if (!IsFunction(others[j], out var n2, out var a2))
                        {
                            continue;
                        }

                        if (ProductToSum(n1, a1, n2, a2) is not { } sum)
                        {
                            continue;
                        }

                        var rest = Product(others.Where((_, k) => k != i && k != j));
                        Steps.AddFormula("Product-to-sum identity", $"{(others[i] * others[j]).ToLatex()} = {sum.Tidy().ToLatex()}");
                        return Forward(Distribute(sum, rest), t, s, depth + 1);
                    }
                }
                return null;
            }

            // erf √(at): L = √a/(s√(s + a)) (from ∫_0^∞ e^{-st} erf √(at) dt by parts and the Gaussian integral)
            if (others.Count == 1 && IsFunction(others[0], out var efn, out var eu) && efn == "erf"
                && eu is PowerExpression { Right: ConstantExpression { Value: var rootExp } } sq && rootExp == new Rational(1, 2)
                && TryLinear(sq.Left, t, out var ea, out var eb) && eb.IsZero && IsRational(ea, out var erfRootA) && erfRootA.IsPositive)
            {
                var res = Expression.Sqrt(C(erfRootA)) / (s * Expression.Sqrt(s + C(erfRootA)));
                Rule("Table: L{erf √(at)} = √a/(s√(s+a))", f, res.Tidy(), t);
                return res.Tidy();
            }

            // Laguerre polynomials of a fixed degree are expanded
            if (others is [FunctionExpression { FunctionName: var laguerre, Argument: var x0 }] && laguerre.StartsWith("LaguerreL[", StringComparison.Ordinal)
                && int.TryParse(laguerre.AsSpan(10).TrimEnd(']'), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var degree) && degree <= 32)
            {
                var sum = One;
                var coefficient = Rational.One;
                for (int k = 1; k <= degree; k++)
                {
                    coefficient *= new Rational(k - 1 - degree, k * k);
                    sum += C(coefficient) * (k == 1 ? x0 : Expression.Pow(x0, C(k)));
                }

                Steps.AddFormula("Laguerre polynomial", $"{others[0].ToLatex()} = {sum.Tidy().ToLatex()}");
                return Forward(sum.Tidy(), t, s, depth + 1);
            }

            // J₀(at), I₀(at), Si(at) with a letter a: even or odd in a, so one formula for every real a
            if (others is [FunctionExpression { FunctionName: "besselj[0]" or "besseli[0]" or "BesselJ[0]" or "BesselI[0]" or KnownFunctions.Si } even]
                && TryLinear(even.Argument, t, out var rate, out var offset0) && offset0.IsZero && !rate.GetVariables().IsEmpty)
            {
                var square = (rate * rate).Tidy();
                var res = even.FunctionName switch
                {
                    "si" => Expression.Atan(rate / s) / s,
                    "besseli[0]" or "BesselI[0]" => One / Expression.Sqrt(s * s - square),
                    _ => One / Expression.Sqrt(s * s + square),
                };
                Rule("Table: L{J0(at)} = 1/√(s²+a²), L{I0(at)} = 1/√(s²-a²), L{Si(at)} = arctan(a/s)/s", f, res, t);
                return res;
            }

            // a single function of a linear argument
            if (IsFunction(others[0], out var fn, out var u) && TryLinear(u, t, out var ca, out var cb))
            {
                var T = Expression.Variable(t);
                if (!cb.IsZero && fn is "sin" or "cos" or "sinh" or "cosh")
                {
                    // addition theorems: sin(at+b) = sin(at)cos b + cos(at) sin b, ...
                    Expression expanded = fn switch
                    {
                        "sin" => Expression.Sin(ca * T) * Expression.Cos(cb) + Expression.Cos(ca * T) * Expression.Sin(cb),
                        "cos" => Expression.Cos(ca * T) * Expression.Cos(cb) - Expression.Sin(ca * T) * Expression.Sin(cb),
                        "sinh" => new FunctionExpression(KnownFunctions.Sinh, ca * T) * new FunctionExpression(KnownFunctions.Cosh, cb) + new FunctionExpression(KnownFunctions.Cosh, ca * T) * new FunctionExpression(KnownFunctions.Sinh, cb),
                        _ => new FunctionExpression(KnownFunctions.Cosh, ca * T) * new FunctionExpression(KnownFunctions.Cosh, cb) + new FunctionExpression(KnownFunctions.Sinh, ca * T) * new FunctionExpression(KnownFunctions.Sinh, cb),
                    };
                    Steps.AddFormula("Addition theorem", $"{others[0].ToLatex()} = {expanded.Tidy().ToLatex()}");
                    return Forward(expanded.Tidy(), t, s, depth + 1);
                }
                if (fn is "ln" or "log" && cb.IsZero && IsRational(ca, out var lnA) && lnA.IsPositive)
                {
                    // L{ln(a t)} = (ψ(1) - ln(s/a))/s with ψ(1) = -γ (Euler's constant)
                    var res0 = (EulerGammaNegated() - Expression.Function("ln", s / ca)) / s;
                    Rule("Table: L{ln(at)} = -(γ + ln(s/a))/s", f, res0, t);
                    return res0;
                }
                if (fn is "ln" or "log" && IsRational(ca, out var slope) && slope.IsPositive && IsRational(cb, out var offset) && offset.IsPositive)
                {
                    // ln(at+b) = ln a + ln(t+c) with c = b/a, and s L{ln(t+c)} = ln c + L{1/(t+c)}
                    var c = C(offset / slope);
                    var res0 = (Expression.Function("ln", cb) - Expression.Exp(c * s) * Expression.Function("Ei", -(c * s))) / s;
                    Rule("Table: L{ln(at+b)} = (ln b - e^{bs/a} Ei(-bs/a))/s", f, res0.Tidy(), t);
                    return res0;
                }
                if (fn == "erf" && cb.IsZero && IsRational(ca, out var erfA) && erfA.IsPositive)
                {
                    // L{erf(a t)} = e^{s²/(4a²)} erfc(s/(2a)) / s
                    var res0 = Expression.Exp(s * s / C(4 * erfA * erfA)) * Expression.Function("erfc", s / C(2 * erfA)) / s;
                    Rule("Table: L{erf(at)} = e^{s^2/(4a^2)} erfc(s/(2a))/s", f, res0, t);
                    return res0;
                }
                if (fn == "erf" && cb.IsZero && IsRational(ca, out var negA) && negA.IsNegative)
                {
                    return Forward(-Expression.Function("erf", (C(-negA) * T).Tidy()), t, s, depth + 1);
                }
                var a = ca;
                var a2 = (a * a).Tidy();
                Expression? res = fn switch
                {
                    "sin" => a / (s * s + a2),
                    "cos" => s / (s * s + a2),
                    "sinh" => a / (s * s - a2),
                    "cosh" => s / (s * s - a2),
                    _ => null
                };
                if (res is null)
                {
                    return null;
                }

                Rule(fn switch
                {
                    "sin" => "Table: L{sin at} = a/(s^2+a^2)",
                    "cos" => "Table: L{cos at} = s/(s^2+a^2)",
                    "sinh" => "Table: L{sinh at} = a/(s^2-a^2)",
                    _ => "Table: L{cosh at} = s/(s^2-a^2)",
                }, f, res, t);
                return res;
            }
            return null;
        }

        /// <summary>Writes $f = k/(t+c)^n$ with rational $k$, $c \gt 0$ and $1 \le n \le 8$.</summary>
        private static (Rational Scale, Rational Shift, int Order)? Reciprocal(Expression f, string t)
        {
            var (k, denominator) = f switch
            {
                DivideExpression d when d.GetType() == typeof(DivideExpression) && !d.Left.DependsOn(t) => (d.Left, d.Right),
                PowerExpression { Right: ConstantExpression { Value: var e } } when e.IsNegative => (One, Expression.Pow(((PowerExpression)f).Left, C(-e))),
                _ => (One, null),
            };
            var order = Rational.One;
            if (denominator is PowerExpression { Right: ConstantExpression { Value: var n } } p)
            {
                (denominator, order) = (p.Left, n);
            }

            if (denominator is null || !IsRational(k.Tidy(), out var scale) || !order.IsInteger || !order.IsPositive || order > 8
                || !TryLinear(denominator, t, out var a, out var b) || !IsRational(a, out var av) || !IsRational(b, out var bv)
                || av.IsZero || !(bv / av).IsPositive)
            {
                return null;
            }

            return (scale / Rational.Pow(av, (int)order.Numerator), bv / av, (int)order.Numerator);
        }

        /// <summary>$k\,e^{cs}\operatorname{Ei}(-cs) \mapsto -k/(t+c)$ for rational $c \gt 0$; <c>null</c> otherwise.</summary>
        private static Expression? InverseExponentialIntegral(Expression F, string s, VariableExpression t)
        {
            var factors = Factors(F, s);
            var others = factors.Where(x => x.DependsOn(s)).ToList();
            if (others.Count != 2 || !IsRational(Product(factors.Where(x => !x.DependsOn(s)).DefaultIfEmpty(One)).Tidy(), out var k))
            {
                return null;
            }

            Rational? Slope(string name)
            {
                foreach (var x in others)
                {
                    if (IsFunction(x, out var n, out var u) && n == name && TryLinear(u, s, out var a, out var b)
                        && IsRational(a, out var slope) && IsRational(b, out var offset) && offset.IsZero)
                    {
                        return slope;
                    }
                }

                return null;
            }

            return Slope("exp") is { } c && c.IsPositive && Slope("ei") == -c ? (C(-k) / (t + C(c))).Tidy() : null;
        }

        /// <summary>
        /// $\mathcal{L}\{\ln(at)\,\sin bt\}$ and $\mathcal{L}\{\ln(at)\cos bt\}$ ($a \gt 0$, $b \ne 0$ rational): with
        /// $\mathcal{L}\{e^{ibt}\ln t\} = -\frac{\gamma + \ln(s - ib)}{s - ib}$, $\ln(s - ib) = \frac12\ln(s^2 + b^2) - i\arctan\frac bs$ and
        /// $\frac{1}{s - ib} = \frac{s + ib}{s^2 + b^2}$ the imaginary and real parts are
        /// $\frac{s\arctan(b/s) - b\,(\gamma + \frac12\ln(s^2+b^2))}{s^2 + b^2}$ and
        /// $-\frac{s\,(\gamma + \frac12\ln(s^2+b^2)) + b\arctan(b/s)}{s^2 + b^2}$; $\ln(at) = \ln a + \ln t$ adds $\ln a$ times the
        /// transform of the trigonometric factor.
        /// </summary>
        private static Expression? LogTimesTrig(Expression f1, Expression f2, string t, VariableExpression s)
        {
            if (IsFunction(f2, out var n2, out _) && n2 is "ln" or "log")
            {
                (f1, f2) = (f2, f1);
            }

            if (!IsFunction(f1, out var n1, out var u1) || n1 is not ("ln" or "log"))
            {
                return null;
            }

            if (!IsFunction(f2, out var trig, out var u2) || trig is not ("sin" or "cos"))
            {
                return null;
            }

            if (!TryLinear(u1, t, out var ca, out var cb) || !cb.IsZero || !IsRational(ca, out var a) || !a.IsPositive)
            {
                return null;
            }

            if (!TryLinear(u2, t, out var cbb, out var cb2) || !cb2.IsZero || !IsRational(cbb, out var b) || b.IsZero)
            {
                return null;
            }

            var B = C(b);
            var den = s * s + C(b * b);
            var gammaPlusHalfLog = -EulerGammaNegated() + C(new Rational(1, 2)) * Expression.Function("ln", den);
            var atan = Expression.Atan(B / s);
            Expression res = trig == "sin"
                ? (s * atan - B * gammaPlusHalfLog) / den
                : -(s * gammaPlusHalfLog + B * atan) / den;
            if (!a.IsOne)
            {
                res = res + Expression.Function("ln", C(a)) * (trig == "sin" ? B / den : s / den);
            }

            return res.Tidy();
        }

        /// <summary>$-\gamma = \psi(1)$ (digamma function at 1).</summary>
        private static Expression EulerGammaNegated() => Expression.Function("digamma", One);

        /// <summary>
        /// Division by $t$: $\mathcal{L}\{f(t)/t\}(s) = \int_s^\infty F(\sigma)\,d\sigma$ when $f(t)/t$ has a finite limit at
        /// $0^+$; the integral is $\lim_{\sigma\to\infty} G(\sigma) - G(s)$ with an antiderivative $G$ of $F$.
        /// </summary>
        private static Expression? DivisionByT(Expression g, string t, VariableExpression s, int depth)
        {
            var quotient = (g / Expression.Variable(t)).Tidy();
            var atZero = Antiderivatives.Quiet(() => LimitAlgebra.Compute(quotient, t, Approach.Right(Rational.Zero)));
            if (!atZero.IsFinite)
            {
                return null;                    // e.g. cos(t)/t: the integral diverges at 0
            }

            var F = Forward(g.Tidy(), t, s, depth + 1);
            if (F is null)
            {
                return null;
            }

            F = Normalize(F.Tidy(), s.Name);
            var G = Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(F, s));
            if (G is null)
            {
                return null;
            }

            G = CombineLogarithms(G.Tidy());
            var limit = Antiderivatives.Quiet(() => LimitAlgebra.Compute(G, s.Name, Approach.Infinity(1)));
            if (!limit.IsFinite)
            {
                return null;
            }

            var res = (limit.Value! - G).Tidy();
            Rule("Division by t: L{f(t)/t} = ∫_s^∞ F(σ) dσ", (g / Expression.Variable(t)).Tidy(), res, t);
            return res;
        }

        /// <summary>Writes $\sum_k c_k \ln u_k$ with integer $c_k$ as one logarithm $\ln\prod u_k^{c_k}$, so that limits of the
        /// form $\infty - \infty$ become limits of a single quotient.</summary>
        private static Expression CombineLogarithms(Expression e)
        {
            var logs = new List<(Rational Coefficient, Expression Argument)>();
            Expression rest = Zero;
            void Walk(Expression x, Rational sign)
            {
                switch (x)
                {
                    case AddExpression a: Walk(a.Left, sign); Walk(a.Right, sign); return;
                    case SubtractExpression d: Walk(d.Left, sign); Walk(d.Right, -sign); return;
                    case NegateExpression n: Walk(n.Operand, -sign); return;
                    case FunctionExpression { FunctionName: KnownFunctions.Ln } l: logs.Add((sign, l.Argument)); return;
                    case MultiplyExpression { Left: ConstantExpression c, Right: FunctionExpression { FunctionName: KnownFunctions.Ln } l2 }:
                        logs.Add((sign * c.Value, l2.Argument)); return;
                    case MultiplyExpression { Left: FunctionExpression { FunctionName: KnownFunctions.Ln } l3, Right: ConstantExpression c3 }:
                        logs.Add((sign * c3.Value, l3.Argument)); return;
                    case DivideExpression { Left: FunctionExpression { FunctionName: KnownFunctions.Ln } l4, Right: ConstantExpression c4 } when !c4.Value.IsZero:
                        logs.Add((sign / c4.Value, l4.Argument)); return;
                    case MultiplyExpression { Left: ConstantExpression k, Right: AddExpression or SubtractExpression } m: Walk(m.Right, sign * k.Value); return;
                    case DivideExpression { Left: AddExpression or SubtractExpression, Right: ConstantExpression q } d when !q.Value.IsZero:
                        Walk(d.Left, sign / q.Value); return;
                    default: rest += sign.IsOne ? x : C(sign) * x; return;
                }
            }
            Walk(e, Rational.One);
            if (logs.Count < 2)
            {
                return e;
            }

            Expression product = One;
            foreach (var (c, u) in logs)
            {
                var magnitude = u is FunctionExpression { FunctionName: KnownFunctions.Abs } ? u : Expression.Abs(u);
                product *= c.IsOne ? magnitude : Expression.Pow(magnitude, C(c));
            }
            return (rest + Expression.Function("ln", product)).Tidy();
        }

        /// <summary>
        /// Laplace transform of the $T$-periodic extension of $f$ (given on one period $0 \le t \lt T$):
        /// $\mathcal{L}\{f\}(s) = \frac{1}{1 - e^{-sT}}\int_0^T e^{-st} f(t)\,dt$.
        /// </summary>
        /// <remarks>
        /// The integral over one period is the transform of the window $f(t)\,\bigl(1 - u(t - T)\bigr)$, computed with the second
        /// shifting theorem; pieces inside the period are written with unit steps, e.g. a square wave
        /// $1 - u(t - 1)$ with $T = 2$. Returns the unevaluated integral if the window has no transform.
        /// </remarks>
        public static Expression Periodic(Expression onePeriod, VariableExpression t, VariableExpression s, Expression period)
            => SymbolIsolation.Distinct([onePeriod, period], [t, s], static (e, v) => PeriodicDistinct(e[0], v[0], v[1], e[1]), static (r, back) => back(r));

        private static Expression PeriodicDistinct(Expression onePeriod, VariableExpression t, VariableExpression s, Expression period)
        {
            ArgumentNullException.ThrowIfNull(onePeriod);
            ArgumentNullException.ThrowIfNull(period);
            if (period.DependsOn(t.Name) || LimitAlgebra.Approximate(period) is not { IsPositive: true })
            {
                throw new ArgumentException("The period must be a positive constant.", nameof(period));
            }

            var window = (onePeriod - onePeriod * Heaviside((t - period).Tidy())).Tidy();
            Steps.AddFormula("Periodic function", $"\\mathcal{{L}}\\{{f\\}} = \\frac{{1}}{{1 - e^{{-{s.Name}T}}}}\\int_0^{{T}} e^{{-{s.Name}{t.Name}}} f({t.Name})\\,d{t.Name},\\quad T = {period.ToLatex()}", "periodic function");
            var F = Forward(window, t.Name, s, 0);
            if (F is null)
            {
                Steps.Add("No transform rule applies to one period; the integral stays unevaluated");
                return new ImproperIntegralExpression(Expression.Exp(-s * t) * onePeriod, t, Zero, period) / (One - Expression.Exp((-s * period).Tidy()));
            }
            var r = (F.Tidy() / (One - Expression.Exp((-s * period).Tidy()))).Tidy();
            Steps.AddFormula("Result", $"\\mathcal{{L}}\\{{f\\}} = {r.ToLatex()}");
            return r;
        }

        private static Expression Distribute(Expression sum, Expression factor)
        {
            if (factor.IsOne)
            {
                return sum.Tidy();
            }

            return sum switch
            {
                AddExpression a => Distribute(a.Left, factor) + Distribute(a.Right, factor),
                SubtractExpression d => Distribute(d.Left, factor) - Distribute(d.Right, factor),
                MultiplyExpression { Left: ConstantExpression } m => m.Left * Distribute(m.Right, factor),
                _ => sum * factor
            };
        }

        private static bool IsPowerOfT(Expression e, string t, out Rational n)
        {
            n = Rational.Zero;
            if (e is VariableExpression v && v.Name == t) { n = Rational.One; return true; }
            if (e is PowerExpression { Left: VariableExpression b, Right: ConstantExpression { Value: var k } } && b.Name == t) { n = k; return true; }
            return false;
        }

        /// <summary>
        /// Inverse transform $f = \mathcal{L}^{-1}\{F\}$. $F$ must be a sum of terms $e^{-a s}R(s)$ with rational functions $R$
        /// (rational coefficients, or coefficients in a field $\mathbb{Q}(\sqrt d)$: then $R = R_1 + \sqrt d\,R_2$ after rationalising
        /// with the conjugate denominator, and both parts are inverted) and delays $a \ge 0$. Each $R$ is decomposed exactly into partial fractions; the term of a
        /// pole $s_0$ of order $m$ is the residue of $F(s)e^{st}$:
        /// $e^{s_0 t}\sum_{k=0}^{m-1} g_{m-1-k}\,\frac{t^{k}}{k!}$ with the Taylor coefficients $g_j$ of $(s-s_0)^m R(s)$ at $s_0$.
        /// Complex conjugate poles $\alpha \pm i\beta$ combine to $e^{\alpha t}(\dots\cos\beta t + \dots\sin\beta t)$; a delay gives
        /// $u(t-a)\,f(t-a)$. A simple irreducible cubic factor $q$ of the denominator is split off exactly (Bezout identity) and
        /// contributes $\sum_\rho r(\rho)e^{\rho t}$ over its roots in Cardano or trigonometric form, $r = N(q')^{-1} \bmod q$.
        /// Anything else is returned as the symbolic function <c>InverseLaplace(F)</c>.
        /// </summary>
        public static Expression InverseTransform(Expression function, VariableExpression s, VariableExpression t)
            => SymbolIsolation.Distinct([function], [s, t], static (e, v) => InverseTransformDistinct(e[0], v[0], v[1]), static (r, back) => back(r));

        private static Expression InverseTransformDistinct(Expression function, VariableExpression s, VariableExpression t)
        {
            ArgumentNullException.ThrowIfNull(function);
            Steps.AddFormula("Inverse Laplace transform", $"\\mathcal{{L}}^{{-1}}\\left\\{{{function.ToLatex()}\\right\\}}");
            var r = Inverse(function, s.Name, t);
            if (r is null)
            {
                Steps.Add("F(s) is not a sum of rational functions with supported poles; the inverse stays symbolic");
                return new FunctionExpression("InverseLaplace", function);
            }
            Steps.AddFormula("Result", $"\\mathcal{{L}}^{{-1}}\\left\\{{{function.ToLatex()}\\right\\}} = {r.ToLatex()}");
            return r;
        }

        /// <summary>Inverse transform with the variables given by name.</summary>
        public static Expression InverseTransform(Expression function, string s, string t)
            => InverseTransform(function, new VariableExpression(s), new VariableExpression(t));

        internal static Expression? Inverse(Expression F, string s, VariableExpression t)
        {
            if (InverseExponentialIntegral(F, s, t) is { } reciprocal)
            {
                return reciprocal;
            }

            var cases = InverseAll(F, s, t);
            if (cases is { Count: > 1 })
            {
                Steps.Add($"The form depends on the signs of the parameters ({cases.Count} cases): use InverseCases or give the letters a domain");
            }

            if (cases is not [var only])
            {
                return null;
            }

            if (!only.Requirements.IsEmpty)
            {
                Steps.Add($"Valid for {string.Join(", ", only.Requirements.Select(r => r.Condition))}");
            }

            return only.Value;
        }

        private static IReadOnlyList<ParameterCase<Expression>>? InverseAll(Expression F, string s, VariableExpression t)
        {
            var groups = SplitByExponential(F, s);
            IReadOnlyList<ParameterCase<Expression>>? total = null;
            foreach (var (kappa, part) in groups)
            {
                var delay = (-kappa).Tidy();
                if (IsRational(delay, out var dv) ? dv.IsNegative : Assumptions.IsNegative(delay))
                {
                    return null;   // e^{+as}: not a transform of a causal function
                }

                IReadOnlyList<ParameterCase<Expression>>? g;
                using (Steps.Section(delay.IsZero ? "Invert the rational part" : $"Invert the part with the factor e^{{-{delay.ToLatex()} s}}"))
                {
                    if (RationalFunctions.TryParse(part, s, out var num, out var den))
                    {
                        g = Single(InverseRational(num, den, s, t));
                    }
                    else if (QuadraticFieldFunctions.TrySplit(part, s, out var n1, out var n2, out var nd, out var radical))
                    {
                        // F = R₁ + √d R₂ with rational R₁, R₂: invert both (linearity)
                        var g1 = InverseRational(n1, nd, s, t);
                        var g2 = n2.IsZero ? Zero : InverseRational(n2, nd, s, t);
                        g = g1 is null || g2 is null ? null : Single((g1 + radical * g2).Tidy());
                    }
                    else
                    {
                        g = SpecialInverse(part, s, t) is { } pair ? Single(pair) : InverseParametric(part, s, t);
                    }
                }
                if (g is null)
                {
                    return null;
                }

                if (!delay.IsZero)
                {
                    g = [.. g.Select(c => c with { Value = Heaviside(t - delay) * c.Value.Substitute(t.Name, t - delay) })];
                    Steps.AddFormula("Second shifting theorem", $"\\mathcal{{L}}^{{-1}}\\{{e^{{-as}}G(s)\\}} = u(t-a)\\,g(t-a) = {g[0].Value.ToLatex()}");
                }
                total = total is null ? g : ParameterRules.Combine(total, g, static (a, b) => a + b);
            }
            return total ?? Single(Zero);

            static IReadOnlyList<ParameterCase<Expression>>? Single(Expression? e) => e is null ? null : [new(e, [])];
        }

        /// <summary>$\mathcal{L}^{-1}\{P/Q\}$ by exact partial fractions (see <see cref="InverseTransform(Expression, VariableExpression, VariableExpression)"/>).</summary>
        internal static Expression? InverseRational(Polynomial<Rational> num, Polynomial<Rational> den, string s, Expression t)
        {
            (num, den) = RationalFunctions.Reduce(num, den);
            if (num.IsZero)
            {
                return Zero;
            }

            var (q, r) = num.DivRem(den);
            var all = new List<(Rational, Rational, Rational, Expression?)>();
            // polynomial part Σ c_k s^k ↦ Σ c_k δ^{(k)}(t), since L{δ^{(k)}} = s^k
            for (int k = 0; k <= q.Degree; k++)
            {
                if (!q[k].IsZero)
                {
                    all.Add((q[k], Rational.Zero, Rational.One, DeltaDerivative(t, k)));
                }
            }

            if (!q.IsZero && Steps.IsRecording)
            {
                Steps.AddFormula("Polynomial part: s^k ↦ δ^{(k)}(t)",
                    $"{q.ToExpression(Expression.Variable(s)).ToLatex()} \\;\\longmapsto\\; {Combination(all).ToLatex()}");
            }

            if (r.IsZero)
            {
                return Combination(all);
            }

            if (SplitCubicFactors(r, den, higher: true) is not { } split)
            {
                return null;
            }

            Expression? cubicTerms = null;
            foreach (var part in split.Cubics)
            {
                // residue of N(s)e^{st}/q(s)^m at a root ρ: e^{ρt} Σ_l a_{-l}(ρ) t^{l-1}/(l-1)!; a pair σ ± iω gives
                // 2e^{σt}(Re a cos ωt - Im a sin ωt) for each power of t
                if (part.IsRootSum)
                {
                    var sum = part.RootSum((rho, l) => (l == 1 ? C(1) : l == 2 ? t : Expression.Pow(t, C(l - 1)) / C(Factorial(l - 1))) * Expression.Exp(rho * t));
                    Steps.AddFormula("Sum over the roots of the irreducible factor: residues of F(s)e^{st}", sum.ToLatex(), "residue");
                    cubicTerms = cubicTerms is null ? sum : cubicTerms + sum;
                    continue;
                }
                Expression term = Zero;
                for (int l = 1; l <= part.Multiplicity; l++)
                {
                    var a = part.PrincipalPart[l - 1];
                    if (a.IsZero)
                    {
                        continue;
                    }

                    Expression tk = l == 1 ? C(1) : l == 2 ? t : Expression.Pow(t, C(l - 1)) / C(Factorial(l - 1));
                    var piece = CubicResidueSum(part.WithResidue(a), rho => (tk * Expression.Exp((rho * t).Tidy())).Tidy(),
                        (sigma, omega) => ((tk * Expression.Exp((sigma * t).Tidy()) * Expression.Cos((omega * t).Tidy())).Tidy(),
                            (tk * Expression.Exp((sigma * t).Tidy()) * Expression.Sin((omega * t).Tidy())).Tidy()));
                    term = term.IsZero ? piece : term + piece;
                }
                if (Steps.IsRecording)
                {
                    Steps.AddFormula("Roots of the irreducible cubic factor: residues of F(s)e^{st}", term.ToLatex(), "residue");
                }

                cubicTerms = cubicTerms is null ? term : cubicTerms + term;
            }
            (r, den) = (split.Num, split.Den);
            if (r.IsZero)
            {
                return WithCubic(Combination(all), cubicTerms);
            }

            var poles = Poles(r, den, s);
            if (poles is null)
            {
                return null;
            }

            foreach (var p in poles)
            {
                if (p.Pole.ImaginarySign < 0)
                {
                    continue;
                }

                int m = p.Order;
                // residue of R(s) e^{st}: e^{s0 t} Σ_k g_{m-1-k} t^k / k!
                var T = (Expression)t;
                var growth = p.Pole.RealSign == 0 ? null : Expression.Exp(SurdTimes(p.Pole.A, p.Pole.B, p.Pole.D, T));
                var terms = new List<(Rational, Rational, Rational, Expression?)>();
                for (int k = 0; k < m; k++)
                {
                    var g = p.Taylor[m - 1 - k];
                    var f = 1 / Factorial(k);
                    var tk = k == 0 ? null : k == 1 ? T : Expression.Pow(T, C(k));
                    if (p.Pole.IsReal)
                    {
                        terms.Add((f * g.A, f * g.B, g.D, Basis(tk, growth)));
                    }
                    else
                    {
                        var beta = SurdTimes(p.Pole.C, p.Pole.E, p.Pole.D, T);
                        terms.Add((2 * f * g.A, 2 * f * g.B, g.D, Basis(tk, growth, Expression.Cos(beta))));
                        terms.Add((-2 * f * g.C, -2 * f * g.E, g.D, Basis(tk, growth, Expression.Sin(beta))));
                    }
                }
                Expression term = Combination(terms);
                if (Steps.IsRecording)
                {
                    Steps.AddFormula(p.Pole.IsReal ? $"Pole s = {p.Pole.ToLatex()}: residue of F(s)e^{{st}}"
                            : $"Conjugate poles s = {p.Pole.ToLatex()} and its conjugate: 2 Re of the residue of F(s)e^{{st}}",
                        term.ToLatex(), "residue");
                }

                all.AddRange(terms);
            }
            return WithCubic(Combination(all), cubicTerms);
        }

        #region Rules as functions of F(s)

        /// <summary>
        /// Differentiation theorem $\mathcal{L}\{f^{(n)}\} = s^{n}F(s) - \sum_{k=0}^{n-1} s^{\,n-1-k} f^{(k)}(0)$ with the initial
        /// values $f(0), f'(0), \dots, f^{(n-1)}(0)$ (missing values are taken as 0).
        /// </summary>
        public static Expression OfDerivative(Expression transform, VariableExpression s, int order, params Expression[] initialValues)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(order);
            Expression r = order == 0 ? transform : Expression.Pow(s, C(order)) * transform;
            for (int k = 0; k < order; k++)
            {
                var v = k < initialValues.Length ? initialValues[k] : Zero;
                if (v.IsZero)
                {
                    continue;
                }

                int p = order - 1 - k;
                r = r - (p == 0 ? v : v * Expression.Pow(s, C(p)));
            }
            r = r.Tidy();
            Steps.AddFormula($"Differentiation theorem (order {order})", r.ToLatex(), "differentiation theorem");
            return r;
        }

        /// <summary>Integration theorem $\mathcal{L}\{\int_0^t f(\tau)\,d\tau\} = F(s)/s$.</summary>
        public static Expression OfIntegral(Expression transform, VariableExpression s) => (transform / s).Tidy();

        /// <summary>Second shifting theorem $\mathcal{L}\{u(t-a)f(t-a)\} = e^{-as}F(s)$ for $a \ge 0$.</summary>
        public static Expression TimeShift(Expression transform, VariableExpression s, Expression delay)
            => (Expression.Exp((-delay * s).Tidy()) * transform).Tidy();

        /// <summary>First shifting theorem $\mathcal{L}\{e^{at}f(t)\} = F(s - a)$.</summary>
        public static Expression FrequencyShift(Expression transform, VariableExpression s, Expression a)
            => transform.Substitute(s, s - a).Tidy();

        /// <summary>Similarity theorem $\mathcal{L}\{f(at)\} = \frac1a F\!\left(\frac sa\right)$ for $a \gt 0$.</summary>
        public static Expression TimeScaling(Expression transform, VariableExpression s, Expression a)
            => (transform.Substitute(s, s / a) / a).Tidy();

        /// <summary>
        /// Convolution $(f * g)(t) = \int_0^t f(\tau)\,g(t-\tau)\,d\tau$ computed with the convolution theorem
        /// $\mathcal{L}\{f * g\} = F(s)\,G(s)$ and the exact inverse transform.
        /// </summary>
        public static Expression Convolution(Expression f, Expression g, VariableExpression t)
            => SymbolIsolation.Distinct([f, g], [t], static (e, v) => ConvolutionDistinct(e[0], e[1], v[0]), static (r, back) => back(r));

        private static Expression ConvolutionDistinct(Expression f, Expression g, VariableExpression t)
        {
            var s = new VariableExpression(t.Name == "s" ? "p" : "s");
            using (Steps.Section("Convolution theorem: L{f * g} = F(s) G(s)"))
            {
                var F = Transform(f, t, s);
                var G = Transform(g, t, s);
                return InverseTransform((F * G).Tidy(), s, t);
            }
        }

        #endregion

        #region Initial value problems

        /// <summary>
        /// Solves $a_n y^{(n)} + \dots + a_1 y' + a_0 y = f(t)$, $y(0) = y_0, \dots, y^{(n-1)}(0) = y_{n-1}$ with the Laplace
        /// transform: transform both sides with the differentiation theorem, solve the algebraic equation
        /// $P(s)Y(s) = F(s) + I(s)$ ($P(s) = \sum a_k s^k$, $I(s) = \sum_k a_k \sum_{j\lt k} s^{k-1-j} y_j$), decompose $Y$ into
        /// partial fractions and invert. The solution is checked by substituting it into the equation and the initial values.
        /// </summary>
        /// <param name="coefficients">$a_0, a_1, \dots, a_n$ (coefficient of $y^{(k)}$ at index $k$, $a_n \ne 0$).</param>
        /// <param name="rightHandSide">$f(t)$ (it must have a Laplace transform that is a sum of terms $e^{-as}R(s)$).</param>
        /// <param name="initialValues">$y(0), y'(0), \dots, y^{(n-1)}(0)$.</param>
        /// <param name="t">Time variable.</param>
        /// <param name="s">Variable of the transform (default <c>s</c>).</param>
        /// <exception cref="NotSupportedException">If $Y(s)$ cannot be inverted exactly.</exception>
        public static LaplaceSolution SolveInitialValueProblem(IReadOnlyList<Rational> coefficients, Expression rightHandSide,
            IReadOnlyList<Rational> initialValues, VariableExpression t, VariableExpression? s = null)
        {
            ArgumentNullException.ThrowIfNull(coefficients);
            ArgumentNullException.ThrowIfNull(rightHandSide);
            ArgumentNullException.ThrowIfNull(initialValues);
            int n = coefficients.Count - 1;
            if (n < 1 || coefficients[n].IsZero)
            {
                throw new ArgumentException("The highest coefficient must be non-zero and the order at least 1.", nameof(coefficients));
            }

            if (initialValues.Count != n)
            {
                throw new ArgumentException($"An equation of order {n} needs {n} initial values.", nameof(initialValues));
            }

            s ??= new VariableExpression("s");
            var S = Expression.Variable(s.Name);

            var P = Polynomial.Of(coefficients);
            var initial = Polynomial.Of();
            for (int k = 1; k <= n; k++)
            {
                for (int j = 0; j < k; j++)
                {
                    initial += coefficients[k] * Polynomial.Monomial(initialValues[j], k - 1 - j);
                }
            }

            if (Steps.IsRecording)
            {
                var lhs = string.Join(" + ", Enumerable.Range(0, n + 1).Reverse().Where(k => !coefficients[k].IsZero)
                    .Select(k => $"{(coefficients[k].IsOne ? "" : LatexFormatter.Format(coefficients[k]))}y{new string('\'', k)}"));
                Steps.AddFormula("Initial value problem", $"{lhs} = {rightHandSide.ToLatex()},\\quad "
                    + string.Join(",\\ ", Enumerable.Range(0, n).Select(j => $"y{new string('\'', j)}(0) = {LatexFormatter.Format(initialValues[j])}")));
                Steps.AddFormula("Differentiation theorem", $"\\mathcal{{L}}\\{{y^{{(k)}}\\}} = s^k Y(s) - \\sum_{{j=0}}^{{k-1}} s^{{k-1-j}} y^{{(j)}}(0)", "differentiation theorem");
            }

            Expression F;
            using (Steps.Section("Transform the right-hand side"))
            {
                F = Transform(rightHandSide, t, s);
            }

            if (F is ImproperIntegralExpression)
            {
                throw new NotSupportedException("The right-hand side has no tabulated Laplace transform.");
            }

            var Pexpr = P.ToExpression(S);
            var Iexpr = initial.ToExpression(S);
            Steps.AddFormula("Transformed equation", $"\\left({Pexpr.ToLatex()}\\right) Y(s) = {F.ToLatex()}" + (initial.IsZero ? "" : $" + {Iexpr.ToLatex()}"), "transform");
            var Y = (initial.IsZero ? F / Pexpr : (F + Iexpr) / Pexpr);
            if (Steps.IsRecording)
            {
                var shown = RationalFunctions.TryParse(Y, s.Name, out var yn, out var yd)
                    ? $"\\frac{{{yn.ToExpression(S).ToLatex()}}}{{{yd.ToExpression(S).ToLatex()}}}" : Y.ToLatex();
                Steps.AddFormula("Solve for Y(s)", $"Y(s) = {shown}", "algebraic equation");
            }

            Expression? y;
            using (Steps.Section("Invert Y(s)"))
            {
                y = Inverse(Y, s.Name, t);
            }

            if (y is null)
            {
                throw new NotSupportedException("Y(s) could not be inverted exactly (unsupported poles or right-hand side).");
            }

            var verified = Antiderivatives.Quiet(() => Verify(coefficients, rightHandSide, initialValues, y, t.Name));
            Steps.AddFormula(verified ? "Solution (check: it satisfies the equation and the initial values)" : "Solution (the numerical check failed)",
                $"y(t) = {y.ToLatex()}");
            return new LaplaceSolution(y, Y, Pexpr, verified);
        }

        /// <summary>Substitutes $y$ into the equation at several points $t \gt 0$ and checks the initial values (30 digits).</summary>
        internal static bool Verify(IReadOnlyList<Rational> a, Expression f, IReadOnlyList<Rational> init, Expression y, string t)
        {
            var tol = new Rational(1, System.Numerics.BigInteger.Pow(10, 15));
            var derivs = new List<Expression> { y };
            for (int k = 1; k < a.Count; k++)
            {
                derivs.Add(derivs[^1].Differentiate(t));
            }

            var ctx0 = EvaluationContext.Empty.WithDigits(30).With(t, Rational.Zero);
            for (int j = 0; j < init.Count; j++)
            {
                try
                {
                    if (Rational.Abs(derivs[j].Evaluate(ctx0) - init[j]) > tol)
                    {
                        return false;
                    }
                }
                catch (ArithmeticException) { return false; }
            }
            Expression residual = Zero;
            for (int k = 0; k < a.Count; k++)
            {
                if (!a[k].IsZero)
                {
                    residual = residual + C(a[k]) * derivs[k];
                }
            }

            residual = residual - f;
            int ok = 0;
            foreach (var p in new[] { new Rational(3, 10), new Rational(7, 10), new Rational(13, 10), new Rational(21, 10), new Rational(29, 10), new Rational(41, 10) })
            {
                try
                {
                    var ctx = EvaluationContext.Empty.WithDigits(30).With(t, p);
                    var scale = 1 + Rational.Abs(f.Evaluate(ctx)) + Rational.Abs(y.Evaluate(ctx));
                    if (Rational.Abs(residual.Evaluate(ctx)) > tol * scale)
                    {
                        return false;
                    }

                    ok++;
                }
                catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException) { }
            }
            return ok >= 3;
        }

        #endregion
    }
}

/// <summary>Result of <see cref="Transforms.Laplace.SolveInitialValueProblem"/>.</summary>
/// <param name="Solution">$y(t)$.</param>
/// <param name="Transform">$Y(s) = (F(s) + I(s))/P(s)$.</param>
/// <param name="CharacteristicPolynomial">$P(s) = \sum a_k s^k$.</param>
/// <param name="Verified">True if substituting $y$ into the equation and the initial values succeeded.</param>
public sealed record LaplaceSolution(Expression Solution, Expression Transform, Expression CharacteristicPolynomial, bool Verified);
