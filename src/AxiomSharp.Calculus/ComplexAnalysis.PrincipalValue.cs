using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    public static partial class ResidueCalculus
    {
        /// <summary>
        /// Cauchy principal value $\operatorname{PV}\int_{-\infty}^{\infty} f\,dx$ for $f = R$, $R\cos ax$ or $R\sin ax$ with a rational
        /// function $R$ with rational coefficients, rational $a$ and simple real poles:
        /// $\lim_{\varepsilon\to 0}$ of the integral without the intervals $|x - x_k| \lt \varepsilon$. This is a value of its own and
        /// not a convergent integral; <see cref="RealIntegral(Expression, VariableExpression)"/> never returns it.
        /// </summary>
        /// <exception cref="NotSupportedException">A real pole of order above 1 (the principal value is then not computed; for even
        /// order it does not exist), or a form that is not covered.</exception>
        /// <exception cref="ArgumentException">$f$ does not decay fast enough at infinity.</exception>
        public static Expression CauchyPrincipalValue(Expression f, VariableExpression x)
        {
            var (rational, wave, a) = SplitWave(f, x.Name);
            var (num, den) = Coefficients(rational, x.Name);
            if (den.Degree - num.Degree < (wave is null ? 2 : 1))
            {
                throw new ArgumentException("The integrand does not decay fast enough at infinity.", nameof(f));
            }

            Steps.AddFormula("Principal value",
                "\\operatorname{PV}\\int_{-\\infty}^{\\infty} f = 2\\pi i \\sum_{\\operatorname{Im} z_k \\gt 0} \\operatorname{Res} + \\pi i \\sum_{\\operatorname{Im} z_k = 0} \\operatorname{Res}");
            var z = Expression.Variable(x.Name);
            var r = num.ToExpression(z) / den.ToExpression(z);
            // the upper half-plane needs a positive frequency; sin(ax) is odd in a
            var poles = Residues(a.IsZero ? r : r * Expression.Exp(Expression.Constant(Rational.Abs(a)) * Expression.Variable("i") * z), x.Name);
            var (re, im) = (Zero, Zero);    // S = 2 Σ_upper + Σ_real
            foreach (var pole in poles)
            {
                int side = Side(pole.Location.Imaginary);
                if (side == 0 && pole.Order > 1)
                {
                    throw new NotSupportedException($"The real pole of order {pole.Order} is not covered: principal values are computed for simple real poles.");
                }

                if (side >= 0)
                {
                    var weight = Expression.Constant(new Rational(side == 0 ? 1 : 2));
                    (re, im) = (re + weight * pole.Residue.Real, im + weight * pole.Residue.Imaginary);
                }
            }

            var value = wave != "sin" ? -(Expression.Pi * im) : a.IsNegative ? -(Expression.Pi * re) : Expression.Pi * re;
            var result = value.Tidy();
            Steps.AddFormula("Result", result.ToLatex());
            return result;
        }

        /// <inheritdoc cref="CauchyPrincipalValue(Expression, VariableExpression)"/>
        public static Expression CauchyPrincipalValue(Expression f, string x) => CauchyPrincipalValue(f, (VariableExpression)Expression.Variable(x));

        /// <summary>
        /// Cauchy principal value $\operatorname{PV}\int_{from}^{to} f\,dx$ of a rational function with rational coefficients whose poles
        /// inside the interval are simple roots of factors of degree 1 or 2; with a factor $\cos ax$ or $\sin ax$ all poles must be
        /// rational, and the result contains the functions <c>Ci</c> and <c>Si</c> (register them in an
        /// <see cref="EvaluationContext"/> to evaluate it).
        /// </summary>
        /// <exception cref="NotSupportedException">A pole of order above 1 inside the interval, or a form that is not covered.</exception>
        /// <exception cref="ArgumentException">An end of the interval is a pole, or the interval is empty.</exception>
        public static Expression CauchyPrincipalValue(Expression f, VariableExpression x, Rational from, Rational to)
        {
            if (from >= to)
            {
                throw new ArgumentException("The lower end must be smaller than the upper end.", nameof(from));
            }

            var (rational, wave, a) = SplitWave(f, x.Name);
            var (num, den) = Coefficients(rational, x.Name);
            if (den.Evaluate(from).IsZero || den.Evaluate(to).IsZero)
            {
                throw new ArgumentException("An end of the interval is a pole.", nameof(from));
            }

            var (polynomial, remainder) = num.DivRem(den);
            var factors = PolynomialRoots.Factor(den.Coefficients).Factors;
            var (inside, outside) = (Polynomial.Of(Rational.One), Polynomial.Of(Rational.One));
            var poles = new List<(Polynomial<Rational> Factor, int Multiplicity)>();
            foreach (var factor in factors)
            {
                var g = factor.Factor;
                int roots = RootsBetween(g, from, to);
                if (roots > 0 && factor.Multiplicity > 1)
                {
                    throw new NotSupportedException("A pole of order above 1 lies inside the interval; principal values are computed for simple poles.");
                }

                if (roots > 0 && g.Degree > 2)
                {
                    throw new NotSupportedException("Poles inside the interval must be roots of factors of degree 1 or 2.");
                }

                poles.Add((g, factor.Multiplicity));
                for (int k = 0; k < factor.Multiplicity; k++)
                {
                    (inside, outside) = roots > 0 ? (inside * g, outside) : (inside, outside * g);
                }
            }

            var z = Expression.Variable(x.Name);
            Expression result = Zero;
            if (wave is null)
            {
                // remainder/den = u/inside + v/outside with rational polynomials
                var (u, v) = Separate(remainder, inside, outside);
                var proper = polynomial.ToExpression(z) + v.ToExpression(z) / outside.ToExpression(z);
                result += Proper(proper, z, from, to);
                foreach (var (g, _) in poles)
                {
                    if (RootsBetween(g, from, to) == 0)
                    {
                        continue;
                    }

                    // the part of u/inside over g: n/g with n = u·(inside/g)^{-1} mod g
                    var (n, _) = Separate(u, g, inside.DivRem(g).Quotient);
                    result += LogarithmPart(n, g, from, to);
                }
            }
            else
            {
                if (poles.Any(p => p.Factor.Degree != 1) || poles.Any(p => p.Multiplicity > 1))
                {
                    throw new NotSupportedException("With cos or sin on a finite interval all poles must be rational and simple.");
                }

                var trig = Expression.Function(wave, Expression.Constant(a) * z);
                result += Proper(polynomial.ToExpression(z) * trig, z, from, to);
                var derivative = den.Derivative();
                foreach (var (g, _) in poles)
                {
                    var r = -g[0] / g[1];
                    var c = remainder.Evaluate(r) / derivative.Evaluate(r);
                    if (c.IsZero)
                    {
                        continue;
                    }

                    // x = r + u: Ci(a|u|) is even, so the principal value is the difference of the ends
                    var frequency = Rational.Abs(a);
                    Expression Ci(Rational t) => Expression.Function("Ci", Expression.Constant(frequency * Rational.Abs(t - r)));
                    Expression Si(Rational t) => t > r
                        ? Expression.Function("Si", Expression.Constant(frequency * (t - r)))
                        : -Expression.Function("Si", Expression.Constant(frequency * (r - t)));
                    var shift = Expression.Constant(frequency * r);
                    var (cos, sin) = r.IsZero ? (Expression.Constant(Rational.One), Zero) : (Expression.Cos(shift), Expression.Sin(shift));
                    var (dc, ds) = (Ci(to) - Ci(from), Si(to) - Si(from));
                    var term = wave == "cos" ? cos * dc - sin * ds : Expression.Constant(new Rational(a.IsNegative ? -1 : 1)) * (cos * ds + sin * dc);
                    result += Expression.Constant(c) * term;
                }
            }

            result = result.Tidy();
            Steps.AddFormula("Principal value", $"\\operatorname{{PV}}\\int_{{{from}}}^{{{to}}} = {result.ToLatex()}");
            return result;
        }

        /// <inheritdoc cref="CauchyPrincipalValue(Expression, VariableExpression, Rational, Rational)"/>
        public static Expression CauchyPrincipalValue(Expression f, string x, Rational from, Rational to)
            => CauchyPrincipalValue(f, (VariableExpression)Expression.Variable(x), from, to);

        private static int Side(Expression imaginary)
        {
            var v = imaginary.Tidy();
            if (v.IsZero)
            {
                return 0;
            }

            var value = v.Evaluate(EvaluationContext.Empty.WithDigits(40));
            return Rational.Abs(value) > Rational.Pow(10, -20)
                ? (value.IsNegative ? -1 : 1)
                : throw new NotSupportedException("It cannot be decided whether a pole is real.");
        }

        // (R, "cos" or "sin" or null, frequency) with f = R·wave(ax)
        private static (Expression Rational, string? Wave, Rational A) SplitWave(Expression f, string x)
        {
            string? wave = null;
            var a = Rational.Zero;
            Expression Walk(Expression e, bool below)
            {
                switch (e)
                {
                    case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                        return Walk(m.Left, below) * Walk(m.Right, below);
                    case DivideExpression d when d.GetType() == typeof(DivideExpression):
                        return Walk(d.Left, below) / Walk(d.Right, !below);
                    case NegateExpression n:
                        return -Walk(n.Operand, below);
                    case FunctionExpression { FunctionName: KnownFunctions.Cos or KnownFunctions.Sin } g when !below && wave is null && g.DependsOn(x):
                        if (g.Argument.Substitute(x, Zero).Simplify().IsZero
                            && g.Argument.Differentiate(x).Simplify() is ConstantExpression { Value: { IsZero: false } k })
                        {
                            (wave, a) = (g.FunctionName, k);
                            return Expression.Constant(AxiomSharp.Core.NumberSystems.Rational.One);
                        }

                        return g;
                    default:
                        return e;
                }
            }

            return (Walk(f, false), wave, a);
        }

        private static (Polynomial<Rational> Num, Polynomial<Rational> Den) Coefficients(Expression rational, string x)
            => RationalFunctions.TryParse(rational, x, out var num, out var den) && !den.IsZero
                ? RationalFunctions.Reduce(num, den)
                : throw new NotSupportedException("The integrand must be R(x), R(x) cos(ax) or R(x) sin(ax) with a rational function R and rational a.");

        private static Expression Proper(Expression f, Expression x, Rational from, Rational to)
        {
            if (f.Tidy().IsZero)
            {
                return Zero;
            }

            return ImproperIntegrals.Evaluate(f, x, from, to).Exact
                ?? throw new NotSupportedException("The regular part of the integrand has no exact integral.");
        }

        // r/(p q) = u/p + v/q for coprime p, q and deg r < deg pq
        private static (Polynomial<Rational> U, Polynomial<Rational> V) Separate(Polynomial<Rational> r, Polynomial<Rational> p, Polynomial<Rational> q)
        {
            // extended Euclidean algorithm: s q ≡ 1 (mod p)
            var (a, b) = (p, q.DivRem(p).Remainder);
            var (s, t) = (Polynomial.Of(), Polynomial.Of(Rational.One));
            while (!b.IsZero)
            {
                var (quotient, rest) = a.DivRem(b);
                (a, b) = (b, rest);
                (s, t) = (t, s - quotient * t);
            }

            var u = p.Degree == 0 ? Polynomial.Of() : (r * (Rational.One / a[0] * s)).DivRem(p).Remainder;
            return (u, (r - u * q).DivRem(p).Quotient);
        }

        /// <summary>The number of real roots of an irreducible $g$ in $(a, b)$, from $g$ of degree 1 or 2 exactly and by Sturm otherwise.</summary>
        private static int RootsBetween(Polynomial<Rational> g, Rational a, Rational b)
        {
            var chain = new List<Polynomial<Rational>> { g, g.Derivative() };
            while (chain[^1].Degree > 0)
            {
                chain.Add(Polynomial.Of() - chain[^2].DivRem(chain[^1]).Remainder);
            }

            int Changes(Rational t)
            {
                var signs = chain.Select(p => p.Evaluate(t)).Where(v => !v.IsZero).Select(v => v.IsNegative).ToList();
                return signs.Zip(signs.Skip(1)).Count(pair => pair.First != pair.Second);
            }

            return Changes(a) - Changes(b);
        }

        // PV ∫ n/g for n/g with simple poles, g of degree 1 or 2 and at least one root inside
        private static Expression LogarithmPart(Polynomial<Rational> n, Polynomial<Rational> g, Rational from, Rational to)
        {
            var lead = g[g.Degree];
            if (g.Degree == 1)
            {
                var r = -g[0] / lead;
                var c = n.Evaluate(r) / lead;
                return c.IsZero ? Zero : Expression.Constant(c) * Expression.Ln(Expression.Constant(Rational.Abs((to - r) / (from - r))));
            }

            // n/g = (α g' + β)/g; the roots are m ± √d
            var m = -g[1] / (lead * 2);
            var d = m * m - g[0] / lead;
            var alpha = (n.Degree >= 1 ? n[1] : Rational.Zero) / (lead * 2);
            var beta = (n.Degree >= 0 ? n[0] : Rational.Zero) - alpha * g[1];
            Expression result = Zero;
            if (!alpha.IsZero)
            {
                result += Expression.Constant(alpha) * Expression.Ln(Expression.Constant(Rational.Abs(g.Evaluate(to) / g.Evaluate(from))));
            }

            if (!beta.IsZero)
            {
                var root = Expression.Sqrt(Expression.Constant(d));
                Expression Log(Rational t) => Expression.Ln(Expression.Abs((Expression.Constant(t - m) - root) / (Expression.Constant(t - m) + root)));
                result += Expression.Constant(beta / (lead * 2)) / root * (Log(to) - Log(from));
            }

            return result;
        }
    }
}
