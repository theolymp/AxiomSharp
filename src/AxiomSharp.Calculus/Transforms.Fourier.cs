using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    /// <summary>
    /// Fourier transform $\mathcal{F}\{f\}(\omega) = F(\omega) = \int_{-\infty}^{\infty} f(t)\,e^{-i\omega t}\,dt$ with the inverse
    /// $f(t) = \frac{1}{2\pi}\int_{-\infty}^{\infty} F(\omega)\,e^{i\omega t}\,d\omega$. Results are complex: <see cref="ComplexExpression"/>.
    /// </summary>
    /// <remarks>
    /// <para>Table: $\delta(t) \mapsto 1$, $1 \mapsto 2\pi\delta(\omega)$, $e^{-a|t|} \mapsto \frac{2a}{a^2+\omega^2}$,
    /// $e^{-at^2} \mapsto \sqrt{\pi/a}\,e^{-\omega^2/(4a)}$, $\operatorname{rect}(t) \mapsto \frac{2\sin(\omega/2)}{\omega}$,
    /// $\frac{1}{t^2+a^2} \mapsto \frac{\pi}{a}e^{-a|\omega|}$, $u(t)e^{-at} \mapsto \frac{1}{a+i\omega}$,
    /// $u(t) \mapsto \pi\delta(\omega) + \frac{1}{i\omega}$, $\operatorname{sgn} t \mapsto \frac{2}{i\omega}$ ($a \gt 0$).</para>
    /// <para>Rules: linearity; linear arguments $f(at+b) \mapsto \frac{1}{|a|}e^{i\omega b/a}F(\omega/a)$ (shift and scaling);
    /// modulation $f(t)\cos\omega_0 t \mapsto \frac12[F(\omega-\omega_0) + F(\omega+\omega_0)]$ (and $\sin$);
    /// multiplication by $t$: $t f(t) \mapsto i F'(\omega)$; impulses $\delta(t - t_0)g(t) \mapsto g(t_0)e^{-i\omega t_0}$.
    /// Rational functions without real poles are transformed by the residue theorem, symbolically in $\omega$.
    /// The inverse transform uses the duality $\mathcal{F}\{F(t)\}(\omega) = 2\pi f(-\omega)$.</para>
    /// </remarks>
    public static partial class Fourier
    {
        private static readonly Expression TwoPi = 2 * Expression.Pi;

        /// <summary>
        /// Computes $\mathcal{F}\{f\}(\omega)$. Without an applicable rule the result is the pair of unevaluated integrals
        /// $\int f(t)\cos\omega t\,dt$ and $-\int f(t)\sin\omega t\,dt$.
        /// </summary>
        public static ComplexExpression Transform(Expression function, VariableExpression t, VariableExpression omega)
            => SymbolIsolation.Distinct([function], [t, omega], static (e, v) => TransformDistinct(e[0], v[0], v[1]), static (r, back) => new(back(r.Real), back(r.Imaginary)));

        private static ComplexExpression TransformDistinct(Expression function, VariableExpression t, VariableExpression omega)
        {
            ArgumentNullException.ThrowIfNull(function);
            Steps.AddFormula("Fourier transform", $"\\mathcal{{F}}\\{{{function.ToLatex()}\\}} = \\int_{{-\\infty}}^{{\\infty}} \\left({function.ToLatex()}\\right) e^{{-i{omega.ToLatex()} {t.Name}}}\\,d{t.Name}");
            var r = Forward(function.Tidy(), t.Name, omega, 0);
            if (r is null)
            {
                Steps.Add("No transform rule applies; the integrals stay unevaluated");
                var inf = new FunctionExpression("infinity", One);
                var ninf = new FunctionExpression("neg_infinity", One);
                return new ComplexExpression(
                    new ImproperIntegralExpression(function * Expression.Cos(omega * t), t, ninf, inf),
                    -new ImproperIntegralExpression(function * Expression.Sin(omega * t), t, ninf, inf));
            }
            r = r.Tidy();
            Steps.AddFormula("Result", $"\\mathcal{{F}}\\{{{function.ToLatex()}\\}} = {r.ToLatex()}");
            return r;
        }

        /// <summary>Fourier transform of a complex function $f = u + iv$: $\mathcal{F}\{u\} + i\,\mathcal{F}\{v\}$.</summary>
        public static ComplexExpression Transform(ComplexExpression function, VariableExpression t, VariableExpression omega)
        {
            ArgumentNullException.ThrowIfNull(function);
            var re = Transform(function.Real, t, omega);
            if (function.Imaginary.Tidy().IsZero)
            {
                return re;
            }

            return (re + Transform(function.Imaginary, t, omega).TimesI()).Tidy();
        }

        /// <summary>Fourier transform with the variables given by name.</summary>
        public static ComplexExpression Transform(Expression function, string t, string omega)
            => Transform(function, new VariableExpression(t), new VariableExpression(omega));

        /// <summary>
        /// Inverse transform by duality: $f(t) = \frac{1}{2\pi}\,\mathcal{F}\{F(\tau)\}(-t)$, where $F(\tau)$ is $F$ with $\omega$
        /// renamed to the time variable.
        /// </summary>
        public static ComplexExpression InverseTransform(ComplexExpression transform, VariableExpression omega, VariableExpression t)
            => SymbolIsolation.Distinct([transform.Real, transform.Imaginary], [omega, t], static (e, v) => InverseTransformDistinct(new ComplexExpression(e[0], e[1]), v[0], v[1]), static (r, back) => new(back(r.Real), back(r.Imaginary)));

        private static ComplexExpression InverseTransformDistinct(ComplexExpression transform, VariableExpression omega, VariableExpression t)
        {
            ArgumentNullException.ThrowIfNull(transform);
            Steps.AddFormula("Inverse by duality", "\\mathcal{F}^{-1}\\{F\\}(t) = \\frac{1}{2\\pi}\\,\\mathcal{F}\\{F(\\tau)\\}(-t)", "duality");
            var w = new VariableExpression(t.Name == "w" ? "v" : "w");
            var asTime = transform.Substitute(omega.Name, t);
            var G = Transform(asTime, t, w);
            var back = G.Substitute(w.Name, -(Expression)t);
            var r = (C(new Rational(1)) / TwoPi * back).Tidy();
            Steps.AddFormula("Result", $"\\mathcal{{F}}^{{-1}}\\{{{transform.ToLatex()}\\}} = {r.ToLatex()}");
            return r;
        }

        /// <summary>Inverse transform of a real-valued $F(\omega)$.</summary>
        public static ComplexExpression InverseTransform(Expression transform, VariableExpression omega, VariableExpression t)
            => InverseTransform(ComplexExpression.FromReal(transform), omega, t);

        private static bool HasTrig(Expression e, string t) => e switch
        {
            FunctionExpression g when g.FunctionName is KnownFunctions.Sin or KnownFunctions.Cos => g.Argument.DependsOn(t),
            PowerExpression p => HasTrig(p.Left, t),
            MultiplyExpression m => HasTrig(m.Left, t) || HasTrig(m.Right, t),
            AddExpression a => HasTrig(a.Left, t) || HasTrig(a.Right, t),
            SubtractExpression d => HasTrig(d.Left, t) || HasTrig(d.Right, t),
            NegateExpression n => HasTrig(n.Operand, t),
            _ => false,
        };

        private static bool IsAbsoluteOf(Expression e, string t)
            => IsFunction(e, out var name, out var argument) && name == "abs" && argument is VariableExpression v && v.Name == t;

        /// <summary>Replaces $|t|^k$ (integer $1 \le k \le 11$) by $t^k$ or $t^k\operatorname{sgn}t$; <c>null</c> if nothing changes.</summary>
        private static Expression? UnfoldAbsolute(Expression f, string t)
        {
            var found = false;
            var T = Expression.Variable(t);
            Expression Walk(Expression e)
            {
                if (IsAbsoluteOf(e, t))
                {
                    found = true;
                    return T * Expression.Sign(T);
                }

                return e switch
                {
                    PowerExpression { Left: var b, Right: ConstantExpression { Value: var k } } when IsAbsoluteOf(b, t) && k.IsInteger && k.IsPositive && k <= 11
                        => Unfold((int)k.Numerator),
                    MultiplyExpression m => Walk(m.Left) * Walk(m.Right),
                    DivideExpression d when !d.Right.DependsOn(t) => Walk(d.Left) / d.Right,
                    AddExpression a => Walk(a.Left) + Walk(a.Right),
                    SubtractExpression s => Walk(s.Left) - Walk(s.Right),
                    NegateExpression n => -Walk(n.Operand),
                    _ => e,
                };
            }

            Expression Unfold(int k)
            {
                found = true;
                Expression power = k == 1 ? T : Expression.Pow(T, C(new Rational(k)));
                return k % 2 == 0 ? power : power * Expression.Sign(T);
            }

            var result = Walk(f);
            return found ? result : null;
        }

        /// <summary>Whether <paramref name="u"/> is $-a|t|$ with a rational $a \gt 0$.</summary>
        private static bool TryAbsoluteDecay(Expression u, string t, out Rational a)
        {
            a = Rational.Zero;
            var factors = Factors(u, t);
            if (factors.Count(x => IsAbsoluteOf(x, t)) != 1)
            {
                return false;
            }

            var constant = Product(factors.Where(x => !IsAbsoluteOf(x, t))).Tidy();
            if (!IsRational(constant, out var c) || !c.IsNegative)
            {
                return false;
            }

            a = -c;
            return true;
        }

        private static void Rule(string rule, Expression f, ComplexExpression F)
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula(rule, $"\\mathcal{{F}}\\{{{f.ToLatex()}\\}} = {F.Tidy().ToLatex()}", rule);
            }
        }

        private static ComplexExpression Real(Expression e) => ComplexExpression.FromReal(e);

        /// <summary>$e^{-i\omega\tau} = \cos\omega\tau - i\sin\omega\tau$.</summary>
        private static ComplexExpression Phase(Expression omega, Expression tau)
        {
            if (tau.IsZero)
            {
                return Real(One);
            }

            var arg = (omega * tau).Tidy();
            return new ComplexExpression(Expression.Cos(arg), -Expression.Sin(arg));
        }

        private static Expression AbsValue(Expression a) => IsRational(a, out var v) ? C(Rational.Abs(v)) : Expression.Abs(a);

        /// <summary>
        /// $\operatorname{sech}(at+b)$, $\tanh(at+b)$, $1/|at+b|$ and $\ln|at+b|$, possibly with a constant numerator; <c>null</c>
        /// for every other term.
        /// </summary>
        private static ComplexExpression? SpecialPair(Expression f, string t, VariableExpression omega)
        {
            var (factor, core) = f switch
            {
                DivideExpression d when !d.Left.DependsOn(t) && IsFunction(d.Right, out var n, out var u) && n is "cosh" or "abs"
                    => (d.Left, Expression.Function(n == "cosh" ? "sech" : "reciprocal_abs", u)),
                DivideExpression d when !d.Left.DependsOn(t) && IsFunction(d.Right, out var n, out var u) && n == "sinh"
                    => (d.Left, Expression.Function("csch", u)),
                DivideExpression { Right: PowerExpression { Exponent: ConstantExpression { Value: var two } } p } d
                    when two == 2 && !d.Left.DependsOn(t) && IsFunction(p.Base, out var n, out var u) && n == "cosh"
                    => (d.Left, Expression.Function("sech2", u)),
                // sgn(u)/u = 1/|u|
                DivideExpression d when IsFunction(d.Left, out var n, out var u) && n is "sign" or "sgn" && u.Equals(d.Right)
                    => (One, Expression.Function("reciprocal_abs", u)),
                _ => (One, f),
            };
            if (!IsFunction(core, out var name, out var argument) || name is not ("sech" or "sech2" or "csch" or "tanh" or "reciprocal_abs" or "ln" or "log"))
            {
                return null;
            }

            if (name is "ln" or "log")
            {
                // ln(u^2) = 2 ln|u|
                if (argument is PowerExpression { Exponent: ConstantExpression { Value: var square } } p && square == 2)
                {
                    (factor, argument) = ((factor * 2).Tidy(), p.Base);
                }
                else if (!(IsFunction(argument, out var abs, out argument) && abs == "abs"))
                {
                    return null;
                }
            }

            if (!TryLinear(argument, t, out var a, out var b) || a.IsZero)
            {
                return null;
            }

            Expression w = omega;
            var shift = (-b / a).Tidy();
            var digamma = Expression.Function("digamma", One);      // -γ, Euler's constant
            ComplexExpression result;
            string rule;
            switch (name)
            {
                case "sech":
                    result = Linear(Real(Expression.Pi / Expression.Function("cosh", Expression.Pi * w / 2)), w, omega.Name, a, b);
                    rule = "Table: F{sech t} = π sech(πω/2)";
                    break;
                case "sech2":
                    result = Linear(Real(Expression.Pi * w / Expression.Function("sinh", Expression.Pi * w / 2)), w, omega.Name, a, b);
                    rule = "Table: F{sech² t} = πω csch(πω/2)";
                    break;
                case "csch":
                    result = Linear(new ComplexExpression(Zero, -(Expression.Pi * Expression.Tanh(Expression.Pi * w / 2))),
                        w, omega.Name, a, b);
                    rule = "Table (principal value): F{csch t} = -iπ tanh(πω/2)";
                    break;
                case "tanh":
                    result = Linear(new ComplexExpression(Zero, -(Expression.Pi / Expression.Function("sinh", Expression.Pi * w / 2))),
                        w, omega.Name, a, b);
                    rule = "Table (principal value): F{tanh t} = -iπ csch(πω/2)";
                    break;
                case "reciprocal_abs":
                    // fp 1/|t| pairs with φ as ∫_{|t|<1} (φ - φ(0))/|t| + ∫_{|t|>1} φ/|t|
                    result = Phase(w, shift) * Real(C(new Rational(-2)) * Expression.Function("ln", Expression.Abs(w)) + C(new Rational(2)) * digamma);
                    result = (One / AbsValue(a)).Tidy() * result;
                    rule = "Table (finite part): F{1/|t|} = -2 ln|ω| - 2γ";
                    break;
                default:
                    // the impulse sits at ω = 0, where every phase is 1
                    var scale = IsRational(a, out var v) && Rational.Abs(v).IsOne ? Zero : Expression.Function("ln", AbsValue(a));
                    result = Phase(w, shift) * Real(-(Expression.Pi / Expression.Abs(w)))
                             + Real((C(new Rational(2)) * Expression.Pi * (digamma + scale) * Delta(w)).Tidy());
                    rule = "Table (finite part): F{ln|t|} = -π/|ω| - 2πγ δ(ω)";
                    break;
            }

            if (!factor.IsOne)
            {
                result = factor * result;
            }

            Rule(rule, f, result);
            return result;
        }

        /// <summary>$g(at + b) \mapsto \frac{1}{|a|}e^{i\omega b/a}G(\omega/a)$ for a transform $G$ of $g(u)$ given in the variable $\omega$.</summary>
        private static ComplexExpression Linear(ComplexExpression G, Expression omega, string omegaName, Expression a, Expression b)
        {
            var scaled = a.IsOne ? G : G.Substitute(omegaName, (omega / a).Tidy());
            var factor = a.IsOne ? One : One / AbsValue(a);
            var shifted = Phase(omega, (-b / a).Tidy()) * scaled;
            return factor.IsOne ? shifted : factor * shifted;
        }

        private static ComplexExpression? Forward(Expression f, string t, VariableExpression omega, int depth)
        {
            if (depth > 16)
            {
                return null;
            }

            Expression w = omega;
            if (!f.DependsOn(t))
            {
                var r0 = Real(f * TwoPi * Delta(w));
                Rule("Table: F{1} = 2π δ(ω)", f, r0);
                return r0;
            }
            switch (f)
            {
                case AddExpression a:
                    return Forward(a.Left, t, omega, depth + 1) is { } l1 && Forward(a.Right, t, omega, depth + 1) is { } r1 ? l1 + r1 : null;
                case SubtractExpression d:
                    return Forward(d.Left, t, omega, depth + 1) is { } l2 && Forward(d.Right, t, omega, depth + 1) is { } r2 ? l2 - r2 : null;
                case NegateExpression n:
                    return Forward(n.Operand, t, omega, depth + 1) is { } o ? C(Rational.NegativeOne) * o : null;
            }

            // the Lorentzian 1/((t - τ)² + c²) as a whole
            if (RationalFunctions.TryParse(f, t, out var rn, out var rd) && rd.Degree == 2 && rn.Degree == 0 && !rn.IsZero)
            {
                // rd = t² + βt + γ (monic) = (t + β/2)² + c²
                var tau = -rd[1] / 2;
                var c2 = rd[0] - rd[1] * rd[1] / 4;
                if (c2.IsPositive)
                {
                    var c = AlgebraicRoots.IsSquare(c2, out var cr) ? C(cr) : Expression.Sqrt(C(c2));
                    var G = Real(C(rn[0]) * Expression.Pi / c * Expression.Exp(-(c * Expression.Abs(w))));
                    var res = Phase(w, C(tau)) * G;
                    Rule("Table: F{1/(t²+a²)} = (π/a) e^{-a|ω|}", f, res);
                    return res;
                }
            }

            if (SpecialPair(f, t, omega) is { } special)
            {
                return special;
            }

            // |t|^k = t^k sgn(t)^k
            if (UnfoldAbsolute(f, t) is { } unfolded)
            {
                Rule("|t| = t sgn t", f, Real(unfolded));
                return Forward(unfolded, t, omega, depth + 1);
            }

            // P/Q with deg P ≥ deg Q: polynomial part plus a proper remainder
            if (RationalFunctions.TryParse(f, t, out var pn, out var pd) && pd.Degree >= 1 && pn.Degree >= pd.Degree)
            {
                var (quotient, remainder) = pn.DivRem(pd);
                var T0 = Expression.Variable(t);
                var whole = Forward(quotient.ToExpression(T0).Tidy(), t, omega, depth + 1);
                var proper = remainder.IsZero ? Real(Zero)
                    : Forward((remainder.ToExpression(T0) / pd.ToExpression(T0)).Tidy(), t, omega, depth + 1);
                return whole is null || proper is null ? null : whole + proper;
            }

            // sin, cos over a polynomial: modulation of the rational function, term by term
            if (f is DivideExpression { Left: var top, Right: var bottom } && top.DependsOn(t) && HasTrig(top, t)
                && RationalFunctions.TryParse(bottom, t, out var bn, out var bd) && bd.Degree == 0 && bn.Degree >= 1)
            {
                ComplexExpression? total = Real(Zero);
                foreach (var summand in FourierSeriesResult.Summands(top.TrigReduce().Tidy()))
                {
                    var part = Forward(summand * (One / bottom), t, omega, depth + 1);
                    total = part is null || total is null ? null : total + part;
                }

                return total;
            }

            // any other rational function without real poles: residues, symbolically in ω
            if (RationalFunctions.TryParse(f, t, out var qn, out var qd) && qd.Degree >= 1
                && RationalTransform(qn, qd, t, w) is { } rational)
            {
                Rule("Residue theorem for a rational function", f, rational);
                return rational;
            }

            // rational with parameters: only if the assumptions leave one case
            if (f.GetVariables().Any(v => v != t) && Antiderivatives.Quiet(() => Cases(f, t, w)) is [{ Requirements.IsEmpty: true } only])
            {
                Rule("Residue theorem for a rational function with parameters", f, only.Value);
                return only.Value;
            }

            if (GaussianOverQuadratic(f, t, w) is { } damped)
            {
                Rule("Convolution: F{e^{-at²}/(t²+b²)} = (π/(2b)) e^{ab²} [e^{-bω} erfc(b√a - ω/(2√a)) + e^{bω} erfc(b√a + ω/(2√a))]", f, damped);
                return damped;
            }

            var factors = Factors(f, t);
            var constants = factors.Where(x => !x.DependsOn(t)).ToList();
            var others = factors.Where(x => x.DependsOn(t)).ToList();
            if (constants.Count > 0)
            {
                var inner = Forward(Product(others), t, omega, depth + 1);
                if (inner is null)
                {
                    return null;
                }

                var r = Product(constants).Tidy() * inner;
                Rule("Linearity (constant factor)", f, r);
                return r;
            }

            // sgn(t) e^{-a|t|}
            if (others.Count == 2 && others.FindIndex(x => IsFunction(x, out var n0, out var a0) && n0 is "sign" or "sgn" && a0 is VariableExpression u && u.Name == t) is var si && si >= 0
                && IsFunction(others[1 - si], out var en0, out var exponent) && en0 == "exp" && TryAbsoluteDecay(exponent, t, out var rate))
            {
                var res = new ComplexExpression(Zero, (C(new Rational(-2)) * w / (C(rate * rate) + w * w)).Tidy());
                Rule("Table: F{sgn t e^{-a|t|}} = -2iω/(a² + ω²)", f, res);
                return res;
            }

            // impulses
            for (int i = 0; i < others.Count; i++)
            {
                if (!IsFunction(others[i], out var name, out var arg) || name != "delta" || !TryLinear(arg, t, out var a, out var b))
                {
                    continue;
                }

                var tau = (-b / a).Tidy();
                var rest = Product(others.Where((_, j) => j != i)).Substitute(t, tau).Tidy();
                var res = (rest / AbsValue(a)).Tidy() * Phase(w, tau);
                Rule("Impulse: F{δ(t - t₀) g(t)} = g(t₀) e^{-iωt₀}", f, res);
                return res;
            }

            // modulation by cos / sin
            for (int i = 0; i < others.Count; i++)
            {
                if (!IsFunction(others[i], out var name, out var arg) || name is not ("sin" or "cos") || !TryLinear(arg, t, out var a, out var b))
                {
                    continue;
                }

                var rest = Product(others.Where((_, j) => j != i));
                var T = Expression.Variable(t);
                if (!b.IsZero)
                {
                    Expression expanded = name == "sin"
                        ? Expression.Sin(a * T) * Expression.Cos(b) + Expression.Cos(a * T) * Expression.Sin(b)
                        : Expression.Cos(a * T) * Expression.Cos(b) - Expression.Sin(a * T) * Expression.Sin(b);
                    return Forward((expanded * rest).Tidy(), t, omega, depth + 1);
                }
                var G = Forward(rest, t, omega, depth + 1);
                if (G is null)
                {
                    return null;
                }

                var minus = G.Substitute(omega.Name, (w - a).Tidy());
                var plus = G.Substitute(omega.Name, (w + a).Tidy());
                var half = C(new Rational(1, 2));
                ComplexExpression res;
                if (name == "cos")
                {
                    res = half * (minus + plus);
                }
                else
                {
                    var diff = minus - plus;          // divided by 2i: (Re + i Im)/(2i) = Im/2 - i Re/2
                    res = new ComplexExpression(half * diff.Imaginary, -(half * diff.Real));
                }
                Rule(name == "cos" ? "Modulation: F{f(t) cos ω₀t} = ½[F(ω-ω₀) + F(ω+ω₀)]" : "Modulation: F{f(t) sin ω₀t} = [F(ω-ω₀) - F(ω+ω₀)]/(2i)", f, res);
                return res;
            }

            // multiplication by t^k
            for (int i = 0; i < others.Count; i++)
            {
                int k;
                if (others[i] is VariableExpression v && v.Name == t)
                {
                    k = 1;
                }
                else if (others[i] is PowerExpression { Left: VariableExpression b2, Right: ConstantExpression { Value: var e } } && b2.Name == t && e.IsInteger && e.IsPositive && e <= 12)
                {
                    k = (int)e.Numerator;
                }
                else
                {
                    continue;
                }

                var rest = Product(others.Where((_, j) => j != i));
                var G = Forward(rest, t, omega, depth + 1);
                if (G is null)
                {
                    return null;
                }

                for (int j = 0; j < k; j++)
                {
                    var cur = G;
                    var dRe = Antiderivatives.Quiet(() => cur.Real.Differentiate(omega.Name)).Tidy();
                    var dIm = Antiderivatives.Quiet(() => cur.Imaginary.Differentiate(omega.Name)).Tidy();
                    G = new ComplexExpression(-dIm, dRe);   // i G'
                }
                Rule("Multiplication by t: F{t f(t)} = i F'(ω)", f, G);
                return G;
            }

            // one-sided functions u(t - τ) g(t)
            for (int i = 0; i < others.Count; i++)
            {
                if (!IsFunction(others[i], out var name, out var arg) || name is not ("heaviside" or "step") || !TryLinear(arg, t, out var a, out var b))
                {
                    continue;
                }

                if (!IsRational(a, out var av) || !av.IsPositive)
                {
                    return null;
                }

                var tau = (-b / a).Tidy();
                var rest = Product(others.Where((_, j) => j != i));
                if (!tau.IsZero)
                {
                    var shifted = Heaviside(Expression.Variable(t)) * rest.Substitute(t, Expression.Variable(t) + tau).Tidy();
                    var G = Forward(shifted, t, omega, depth + 1);
                    if (G is null)
                    {
                        return null;
                    }

                    var res = Phase(w, tau) * G;
                    Rule("Time shift: F{f(t - t₀)} = e^{-iωt₀} F(ω)", f, res);
                    return res;
                }
                if (rest.IsOne)
                {
                    var res = new ComplexExpression(Expression.Pi * Delta(w), -(One / w));
                    Rule("Table: F{u(t)} = π δ(ω) + 1/(iω)", f, res);
                    return res;
                }
                if (IsFunction(rest, out var en, out var earg) && en == "exp" && TryLinear(earg, t, out var ea, out var eb)
                    && IsBelowZero(ea))
                {
                    // ∫₀^∞ e^{(α - iω)t} dt = 1/(iω - α) = (-α - iω)/(α² + ω²)
                    var den = ((ea * ea).Tidy() + w * w);
                    var G = new ComplexExpression((-ea).Tidy() / den, -(w / den));
                    var res = eb.IsZero ? G : Expression.Exp(eb) * G;
                    Rule("Table: F{u(t) e^{-at}} = 1/(a + iω)", f, res);
                    return res;
                }
                return null;
            }

            if (others.Count != 1)
            {
                return null;
            }

            var g = others[0];
            if (!IsFunction(g, out var fn, out var u))
            {
                return null;
            }

            if (fn == "exp")
            {
                // Gaussian e^{c₂t² + c₁t + c₀} with c₂ < 0; letters need a domain that proves the sign
                var slope = Antiderivatives.Quiet(() => u.Differentiate(t)).Tidy();
                var curvature = Antiderivatives.Quiet(() => slope.Differentiate(t)).Tidy();
                if (!curvature.DependsOn(t) && IsBelowZero(curvature))
                {
                    var c = (-curvature / 2).Tidy();
                    var c1 = slope.Substitute(t, Zero).Tidy();
                    var t0 = (c1 / (2 * c)).Tidy();
                    var k = (u.Substitute(t, Zero) + c1 * c1 / (4 * c)).Tidy();
                    var gauss = Expression.Sqrt((Expression.Pi / c).Tidy()) * Expression.Exp((-(w * w) / (4 * c)).Tidy());
                    var G = Phase(w, t0) * Real(k.IsZero ? gauss : Expression.Exp(k) * gauss);
                    Rule("Table: F{e^{-at²}} = √(π/a) e^{-ω²/(4a)}", f, G);
                    return G;
                }
                // e^{-c|a t + b|}
                if (AbsTimes(u, t, out var kk, out var v) && TryLinear(v, t, out var va, out var vb) && IsBelowZero(kk))
                {
                    var c = (-kk).Tidy();
                    var G = Real(2 * c / (c * c + w * w));
                    var res = Linear(G, w, omega.Name, va, vb);
                    Rule("Table: F{e^{-a|t|}} = 2a/(a² + ω²)", f, res);
                    return res;
                }
                return null;
            }
            if (!TryLinear(u, t, out var la, out var lb))
            {
                return null;
            }

            ComplexExpression? canonical = fn switch
            {
                "rect" => Real(2 * Expression.Sin(w / 2) / w),
                "sign" or "sgn" => new ComplexExpression(Zero, -(2 / w)),
                "heaviside" or "step" => null,
                _ => null
            };
            if (canonical is null)
            {
                return null;
            }

            var result = Linear(canonical, w, omega.Name, la, lb);
            Rule(fn == "rect" ? "Table: F{rect t} = 2 sin(ω/2)/ω" : "Table: F{sgn t} = 2/(iω)", f, result);
            return result;
        }

        private static bool IsBelowZero(Expression e)
            => IsRational(e, out var v) ? v.IsNegative : Assumptions.IsNegative(e);

        /// <summary>
        /// $\mathcal{F}\{K e^{-at^2}/(t^2+b^2)\}$ with rational $a, b^2 \gt 0$: the convolution of $e^{-\omega^2/(4a)}$ with
        /// $e^{-b|\omega|}$, completed to squares on each side of the kink.
        /// </summary>
        private static ComplexExpression? GaussianOverQuadratic(Expression f, string t, Expression w)
        {
            if (f is not DivideExpression { Left: var top, Right: var bottom } || f.GetType() != typeof(DivideExpression)
                || !Polynomial.TryFrom(bottom, t, out var q) || q.Degree != 2 || !q[1].IsZero || !(q[0] / q[2]).IsPositive)
            {
                return null;
            }

            var factors = Factors(top, t);
            var moving = factors.Where(x => x.DependsOn(t)).ToList();
            if (moving is not [FunctionExpression { FunctionName: KnownFunctions.Exp } e]
                || !Polynomial.TryFrom(e.Argument, t, out var g) || g.Degree != 2 || !g[1].IsZero || !g[2].IsNegative)
            {
                return null;
            }

            var (a, b2) = (-g[2], q[0] / q[2]);
            var k = Product(factors.Where(x => !x.DependsOn(t))) * Expression.Exp(C(g[0])) / C(q[2]);
            var b = AlgebraicRoots.IsSquare(b2, out var br) ? C(br) : Expression.Sqrt(C(b2));
            var root = AlgebraicRoots.IsSquare(a, out var ar) ? C(ar) : Expression.Sqrt(C(a));
            var shift = w / (2 * root);
            var sum = Expression.Exp(-b * w) * Expression.Erfc(b * root - shift) + Expression.Exp(b * w) * Expression.Erfc(b * root + shift);
            return Real((k * Expression.Pi / (2 * b) * Expression.Exp(C(a * b2)) * sum).Tidy());
        }

        /// <summary>Reads $u = k\,|v|$ with $k$ free of the variable.</summary>
        private static bool AbsTimes(Expression u, string t, out Expression k, out Expression v)
        {
            k = One;
            v = Zero;
            switch (u)
            {
                case FunctionExpression { FunctionName: KnownFunctions.Abs } a: v = a.Argument; return true;
                case NegateExpression n when AbsTimes(n.Operand, t, out var k1, out v): k = (-k1).Tidy(); return true;
                case MultiplyExpression m when !m.Left.GetVariables().Contains(t) && AbsTimes(m.Right, t, out var k2, out v): k = (m.Left * k2).Tidy(); return true;
                case MultiplyExpression m when !m.Right.GetVariables().Contains(t) && AbsTimes(m.Left, t, out var k3, out v): k = (m.Right * k3).Tidy(); return true;
            }
            return false;
        }

        #region Rules as functions of F(ω)

        /// <summary>Differentiation theorem $\mathcal{F}\{f^{(n)}\} = (i\omega)^n F(\omega)$.</summary>
        public static ComplexExpression OfDerivative(ComplexExpression transform, VariableExpression omega, int order)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(order);
            Expression wn = order == 0 ? One : order == 1 ? omega : Expression.Pow(omega, C(order));
            var r = wn * transform;
            for (int k = 0; k < order % 4; k++)
            {
                r = r.TimesI();
            }

            return r.Tidy();
        }

        /// <summary>Time shift $\mathcal{F}\{f(t - t_0)\} = e^{-i\omega t_0}F(\omega)$.</summary>
        public static ComplexExpression TimeShift(ComplexExpression transform, VariableExpression omega, Expression t0)
            => (Phase(omega, t0) * transform).Tidy();

        /// <summary>Frequency shift $\mathcal{F}\{e^{i\omega_0 t}f(t)\} = F(\omega - \omega_0)$.</summary>
        public static ComplexExpression FrequencyShift(ComplexExpression transform, VariableExpression omega, Expression omega0)
            => new ComplexExpression(transform.Real.Substitute(omega, omega - omega0), transform.Imaginary.Substitute(omega, omega - omega0)).Tidy();

        /// <summary>Similarity theorem $\mathcal{F}\{f(at)\} = \frac{1}{|a|}F(\omega/a)$.</summary>
        public static ComplexExpression Scaling(ComplexExpression transform, VariableExpression omega, Expression a)
            => (One / AbsValue(a) * new ComplexExpression(transform.Real.Substitute(omega, omega / a), transform.Imaginary.Substitute(omega, omega / a))).Tidy();

        /// <summary>Convolution theorem $\mathcal{F}\{f * g\} = F(\omega)\,G(\omega)$ with $(f*g)(t) = \int f(\tau)g(t-\tau)\,d\tau$.</summary>
        public static ComplexExpression Convolution(ComplexExpression f, ComplexExpression g) => (f * g).Tidy();

        #endregion
    }
}
