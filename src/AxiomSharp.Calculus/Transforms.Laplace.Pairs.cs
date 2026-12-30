using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    public static partial class Laplace
    {
        /// <summary>The factors of a term: a constant, one exponential and powers of polynomials in $s$.</summary>
        private sealed class Shape
        {
            public Expression Constant = One;
            public Expression? Exponent;
            public readonly List<(Polynomial<Rational> Base, Rational Power)> Powers = [];

            public bool Read(Expression e, string s, Rational power)
            {
                if (!e.DependsOn(s))
                {
                    Constant = power.IsOne ? Constant * e : Constant * Expression.Pow(e, C(power));
                    return true;
                }

                switch (e)
                {
                    case MultiplyExpression m:
                        return Read(m.Left, s, power) && Read(m.Right, s, power);
                    case DivideExpression d when d.GetType() == typeof(DivideExpression):
                        return Read(d.Left, s, power) && Read(d.Right, s, -power);
                    case NegateExpression n when power.IsInteger:
                        Constant = -Constant;
                        return Read(n.Operand, s, power);
                    case FunctionExpression { FunctionName: KnownFunctions.Sqrt } r:
                        return Read(r.Argument, s, power / 2);
                    case FunctionExpression { FunctionName: KnownFunctions.Exp } x when power.IsOne && Exponent is null:
                        Exponent = x.Argument;
                        return true;
                    case PowerExpression { Right: ConstantExpression { Value: var k } } p:
                        return Read(p.Left, s, power * k);
                }

                if (!Polynomial.TryFrom(e, s, out var q) || q.Degree is < 1 or > 2)
                {
                    return false;
                }

                var lead = q[q.Degree];
                if (lead.IsNegative && !power.IsInteger)
                {
                    return false;
                }

                Constant *= lead.IsOne ? One : Expression.Pow(C(lead), C(power));
                var monic = q.Scale(1 / lead);
                var at = Powers.FindIndex(x => x.Base.Equals(monic));
                if (at < 0)
                {
                    Powers.Add((monic, power));
                }
                else
                {
                    Powers[at] = (monic, Powers[at].Power + power);
                }

                return true;
            }
        }

        /// <summary>
        /// Table of inverses of non-rational transforms: $e^{-a\sqrt s}s^{-\nu}$, $(s + b)^{-\nu}$, $1/\sqrt{s^2 + q}$,
        /// $e^{k/s}/s$, $\arctan(a/s)$, $\ln\frac{s+b}{s+c}$, $\ln(1 + a^2/s^2)$, $1/(\sqrt s + a)$ and $1/(s\sqrt{s+a})$.
        /// Returns <c>null</c> when none applies or a condition on a letter cannot be proved.
        /// </summary>
        private static Expression? SpecialInverse(Expression F, string s, VariableExpression t)
        {
            switch (F)
            {
                case AddExpression a:
                    return Inverse(a.Left, s, t) is { } l && Inverse(a.Right, s, t) is { } r ? (l + r).Tidy() : null;
                case SubtractExpression d:
                    return Inverse(d.Left, s, t) is { } l2 && Inverse(d.Right, s, t) is { } r2 ? (l2 - r2).Tidy() : null;
                case NegateExpression n:
                    return Inverse(n.Operand, s, t) is { } o ? (-o).Tidy() : null;
            }

            if (LogarithmicInverse(F, s, t) is { } logarithmic)
            {
                return logarithmic;
            }

            var half = new Rational(1, 2);
            // 1/(√s + a) = 1/√(πt) - a e^{a²t} erfc(a√t)
            if (F is DivideExpression { Left: var top, Right: AddExpression { Left: var root, Right: var offset } }
                && !top.DependsOn(s) && !offset.DependsOn(s) && IsRootOf(root, s))
            {
                var value = One / Expression.Sqrt(Expression.Pi * t)
                    - offset * Expression.Exp(offset * offset * t) * Expression.Function("erfc", offset * Expression.Sqrt(t));
                return Pair("L^{-1}{1/(√s+a)} = 1/√(πt) - a e^{a²t} erfc(a√t)", top * value);
            }

            var shape = new Shape();
            if (!shape.Read(F, s, Rational.One))
            {
                return null;
            }

            var factors = shape.Powers.Where(x => !x.Power.IsZero).ToList();
            var c = shape.Constant;
            var origin = Polynomial.X;

            if (shape.Exponent is { } exponent)
            {
                var nu = factors is [] ? Rational.Zero
                    : factors is [var only] && only.Base.Equals(origin) ? -only.Power : (Rational?)null;
                if (nu is not { } order)
                {
                    return null;
                }

                // e^{k/s}/s = L{J₀(2√(-kt))} for k < 0 and L{I₀(2√(kt))} for k > 0
                if (order.IsOne && PowerCoefficient(exponent, s, Rational.NegativeOne) is ConstantExpression { Value: var kv } && !kv.IsZero)
                {
                    var argument = 2 * Expression.Sqrt(C(Rational.Abs(kv)) * t);
                    return Pair("L^{-1}{e^{k/s}/s} = J₀(2√(-kt)) for k < 0, I₀(2√(kt)) for k > 0",
                        c * (kv.IsNegative ? SpecialFunctions.Bessel.J(Zero, argument) : SpecialFunctions.Bessel.I(Zero, argument)));
                }

                if (PowerCoefficient((-exponent).Tidy(), s, half) is not { } minus)
                {
                    return null;
                }

                var positive = minus is ConstantExpression { Value: var mv } ? mv.IsPositive : Assumptions.IsPositive(minus);
                if (!positive)
                {
                    return null;
                }

                var gauss = Expression.Exp(-(minus * minus) / (4 * t));
                var erfc = Expression.Function("erfc", minus / (2 * Expression.Sqrt(t)));
                Expression? image = order == Rational.Zero ? minus * gauss / (2 * Expression.Sqrt(Expression.Pi) * Expression.Pow(t, C(new Rational(3, 2))))
                    : order == half ? gauss / Expression.Sqrt(Expression.Pi * t)
                    : order.IsOne ? erfc
                    : order == new Rational(3, 2) ? 2 * Expression.Sqrt(t / Expression.Pi) * gauss - minus * erfc
                    : null;
                return image is null ? null : Pair("Table: inverse of e^{-a√s} s^{-ν}, a > 0", c * image);
            }

            if (factors is [var f1])
            {
                var nu = -f1.Power;
                if (f1.Base.Degree == 1 && nu.IsPositive && !nu.IsInteger)
                {
                    var b = f1.Base[0];
                    var value = Expression.Pow(t, C(nu - 1)) / Gamma(nu);
                    return Pair("L^{-1}{(s+b)^{-ν}} = t^{ν-1} e^{-bt}/Γ(ν)", c * (b.IsZero ? value : value * Expression.Exp(C(-b) * t)));
                }

                if (f1.Base.Degree == 2 && f1.Base[1].IsZero && nu == half && !f1.Base[0].IsZero)
                {
                    var q = f1.Base[0];
                    var argument = (Expression.Sqrt(C(Rational.Abs(q))) * t).Tidy();
                    return Pair("L^{-1}{1/√(s²+a²)} = J₀(at), L^{-1}{1/√(s²-a²)} = I₀(at)",
                        c * (q.IsPositive ? SpecialFunctions.Bessel.J(Zero, argument) : SpecialFunctions.Bessel.I(Zero, argument)));
                }
            }

            // 1/(s √(s+a)) = L{erf(√(at))/√a}
            if (factors.Count == 2 && factors.FirstOrDefault(x => x.Base.Equals(origin)) is { Base: not null, Power: var p0 } && p0 == Rational.NegativeOne
                && factors.FirstOrDefault(x => !x.Base.Equals(origin)) is { Base.Degree: 1, Power: var p1 } other && p1 == -half && other.Base[0].IsPositive)
            {
                var a = other.Base[0];
                return Pair("L^{-1}{1/(s√(s+a))} = erf(√(at))/√a",
                    c * Expression.Function("erf", Expression.Sqrt(C(a) * t)) / Expression.Sqrt(C(a)));
            }

            return null;
        }

        /// <summary>The constant $c$ with $e = c\,s^p$, or <c>null</c> when $e$ has another form.</summary>
        private static Expression? PowerCoefficient(Expression e, string s, Rational p)
        {
            var shape = new Shape();
            return shape.Read(e, s, Rational.One) && shape.Exponent is null && shape.Powers.Where(x => !x.Power.IsZero).ToList() is [var only]
                && only.Base.Equals(Polynomial.X) && only.Power == p
                ? shape.Constant.Tidy()
                : null;
        }

        private static bool IsRootOf(Expression e, string s)
            => e is FunctionExpression { FunctionName: KnownFunctions.Sqrt, Argument: VariableExpression v } && v.Name == s
               || e is PowerExpression { Left: VariableExpression w, Right: ConstantExpression { Value: var k } } && w.Name == s && k == new Rational(1, 2);

        private static Expression Pair(string rule, Expression value)
        {
            var result = value.Tidy();
            Steps.AddFormula(rule, $"f(t) = {result.ToLatex()}");
            return result;
        }

        /// <summary>$\arctan(a/s)$, $\arctan(a/s)/s$, $\ln\frac{s+b}{s+c}$ and $\ln(1 + a^2/s^2)$, each times a constant.</summary>
        private static Expression? LogarithmicInverse(Expression F, string s, VariableExpression t)
        {
            Expression constant = One;
            FunctionExpression? function = null;
            var overS = false;
            while (F is not FunctionExpression)
            {
                switch (F)
                {
                    case MultiplyExpression m when !m.Left.DependsOn(s): constant *= m.Left; F = m.Right; break;
                    case MultiplyExpression m2 when !m2.Right.DependsOn(s): constant *= m2.Right; F = m2.Left; break;
                    case DivideExpression d when d.GetType() == typeof(DivideExpression) && !d.Right.DependsOn(s): constant /= d.Right; F = d.Left; break;
                    case DivideExpression { Right: VariableExpression v } q when v.Name == s && !overS: overS = true; F = q.Left; break;
                    default: return null;
                }
            }

            function = (FunctionExpression)F;
            if (function.FunctionName == KnownFunctions.Atan)
            {
                if (PowerCoefficient(function.Argument, s, Rational.NegativeOne) is not { } a)
                {
                    return null;
                }

                return overS
                    ? Pair("L^{-1}{arctan(a/s)/s} = Si(at)", constant * Expression.Function("si", a * t))
                    : Pair("L^{-1}{arctan(a/s)} = sin(at)/t", constant * Expression.Sin(a * t) / t);
            }

            if (function.FunctionName != KnownFunctions.Ln || overS)
            {
                return null;
            }

            // ln(1 + q/s²) = L{2 (1 - cos(√q t))/t}
            if (function.Argument is AddExpression { Left: var first, Right: var second } && (first.IsOne || second.IsOne)
                && PowerCoefficient(first.IsOne ? second : first, s, -2) is ConstantExpression { Value: var qv } && qv.IsPositive)
            {
                return Pair("L^{-1}{ln(1+a²/s²)} = 2(1 - cos at)/t", constant * 2 * (1 - Expression.Cos(Expression.Sqrt(C(qv)).Tidy() * t)) / t);
            }

            var argument = function.Argument.Tidy();
            var (numerator, denominator) = argument is DivideExpression q2 ? (q2.Left, q2.Right) : (null!, null!);
            if (numerator is null && argument is AddExpression { Left: var one, Right: DivideExpression { Right: var den } k } && one.IsOne && !k.Left.DependsOn(s))
            {
                (numerator, denominator) = ((den + k.Left).Tidy(), den);
            }

            if (numerator is not null && Polynomial.TryFrom(numerator, s, out var n1) && Polynomial.TryFrom(denominator, s, out var d1)
                && n1.Degree == 1 && d1.Degree == 1 && n1[1] == d1[1])
            {
                var (b, c) = (n1[0] / n1[1], d1[0] / d1[1]);
                Expression Decay(Rational r) => r.IsZero ? One : Expression.Exp(C(-r) * t);
                return Pair("L^{-1}{ln((s+b)/(s+c))} = (e^{-ct} - e^{-bt})/t", constant * (Decay(c) - Decay(b)) / t);
            }

            return null;
        }

        /// <summary>
        /// A bound $\sigma$ such that $\int_0^\infty e^{-st}f(t)\,dt$ converges for $\operatorname{Re} s \gt \sigma$, read from the
        /// growth of the factors of $f$; <c>-infinity</c> when it converges everywhere.
        /// </summary>
        /// <remarks>
        /// $e^{at}$ has $\sigma = a$, $\sinh at$, $\cosh at$ and $I_n(at)$ have $|a|$, polynomials, logarithms, sines, cosines,
        /// $J_n$, Si, Ci, erf, erfc and step functions have $0$, $e^{-pt^2}$ and impulses have $-\infty$. Sums take the maximum and
        /// products add, so the bound is sufficient but cancellations may give a larger half plane. Returns <c>null</c> when
        /// <see cref="Transform(Expression, VariableExpression, VariableExpression)"/> has no rule for $f$ or the growth is not recognised.
        /// </remarks>
        public static Expression? ConvergenceAbscissa(Expression function, VariableExpression t)
        {
            ArgumentNullException.ThrowIfNull(function);
            ArgumentNullException.ThrowIfNull(t);
            using (Steps.Section("Region of convergence"))
            {
                var s = Expression.Variable(t.Name == "s" ? "p" : "s");
                if (Antiderivatives.Quiet(() => Forward(function.Tidy(), t.Name, (VariableExpression)s, 0)) is null
                    || Growth(function.Tidy(), t.Name) is not { } growth)
                {
                    return null;
                }

                var result = growth.Everywhere ? -Expression.Function("infinity", One) : C(growth.Rate);
                Steps.AddFormula("The integral converges", $"\\operatorname{{Re}} s > {result.ToLatex()}");
                return result;
            }
        }

        private static (Rational Rate, bool Everywhere)? Growth(Expression f, string t)
        {
            if (!f.DependsOn(t))
            {
                return (Rational.Zero, false);
            }

            switch (f)
            {
                case VariableExpression:
                    return (Rational.Zero, false);
                case NegateExpression n:
                    return Growth(n.Operand, t);
                case AddExpression or SubtractExpression:
                    var (x, y) = f is AddExpression a ? (a.Left, a.Right) : (((SubtractExpression)f).Left, ((SubtractExpression)f).Right);
                    return Growth(x, t) is { } l && Growth(y, t) is { } r
                        ? l.Everywhere ? r : r.Everywhere ? l : (l.Rate > r.Rate ? l.Rate : r.Rate, false)
                        : null;
                case MultiplyExpression m:
                    return Growth(m.Left, t) is { } p && Growth(m.Right, t) is { } q
                        ? (p.Rate + q.Rate, p.Everywhere || q.Everywhere)
                        : null;
                case DivideExpression d when d.GetType() == typeof(DivideExpression) && Polynomial.TryFrom(d.Right, t, out _):
                    return Growth(d.Left, t);
                case PowerExpression { Right: var e } pw when !e.DependsOn(t):
                    if (Polynomial.TryFrom(pw.Left, t, out _))
                    {
                        return (Rational.Zero, false);
                    }

                    return e is ConstantExpression { Value: var k } && k.IsPositive && Growth(pw.Left, t) is { } g ? (g.Rate * k, g.Everywhere) : null;
            }

            if (!IsFunction(f, out var name, out var arg))
            {
                return null;
            }

            if (name.StartsWith("delta", StringComparison.Ordinal))
            {
                return (Rational.Zero, true);
            }

            if (name == "exp")
            {
                if (Polynomial.TryFrom(arg, t, out var poly))
                {
                    return poly.Degree <= 1 ? (poly[1], false) : poly[poly.Degree].IsNegative ? (Rational.Zero, true) : null;
                }

                return TryMonomial(arg, t, out var sign, out _, out var power) && sign < 0 && power.IsNegative ? (Rational.Zero, false) : null;
            }

            var linear = Polynomial.TryFrom(arg, t, out var u) && u.Degree <= 1;
            if (name is "sinh" or "cosh" || name.StartsWith("besseli", StringComparison.OrdinalIgnoreCase))
            {
                return linear ? (Rational.Abs(u![1]), false) : null;
            }

            // |f| grows like f; Ei(at) decays for a < 0 and grows like e^{at}/(at) for a > 0; the root of a growing function is not read
            switch (name)
            {
                case "abs":
                    return Growth(arg, t);
                case "ei":
                    return linear ? (u![1].IsPositive ? u[1] : Rational.Zero, false) : null;
                case "sqrt" or "floor" when !Polynomial.TryFrom(arg, t, out _):
                    return null;
            }

            return name is "sin" or "cos" or "ln" or "log" or "sqrt" or "sign" or "floor" or "si" or "ci" or "erf" or "erfc"
                    or "heaviside" or "step" || name.StartsWith("besselj", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("LaguerreL", StringComparison.Ordinal)
                ? (Rational.Zero, false)
                : null;
        }
    }
}
