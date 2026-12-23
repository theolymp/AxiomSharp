using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    private static Expression Sum(Expression a, Expression b) => a.IsZero ? b : b.IsZero ? a : a + b;

    private static Expression MapExpression(Expression e, Func<Expression, Expression> f) => f(e);

    public static partial class Laplace
    {
        /// <summary>
        /// The inverse transform of $F(s) = \sum_k e^{-a_k s} R_k(s)$ whose coefficients contain parameters, one result per case:
        /// $\mathcal L^{-1}\{\frac{1}{s^2 + a}\}$ is $\frac{\sin\sqrt a\,t}{\sqrt a}$ for $a \gt 0$, $\frac{\sinh\sqrt{-a}\,t}{\sqrt{-a}}$ for $a \lt 0$ and $t$ for $a = 0$.
        /// The requirements of a case also exclude values where poles coincide. With $f = (s - h)^2 - \delta$ a quadratic factor gives
        /// $\frac{B(s - h) + C}{f} \mapsto e^{ht}\left(B\cosh\sqrt\delta\,t + C\,\frac{\sinh\sqrt\delta\,t}{\sqrt\delta}\right)$, with cosine and sine for $\delta \lt 0$.
        /// </summary>
        /// <exception cref="NotSupportedException">$F$ has another form, or a factor with parameters has a degree above 3 in $s$.</exception>
        public static ParameterCases<Expression> InverseCases(Expression function, VariableExpression s, VariableExpression t)
        {
            ArgumentNullException.ThrowIfNull(function);
            return SymbolIsolation.Distinct([function], [s, t], static (e, v) => new ParameterCases<Expression>(
                InverseAll(e[0], v[0].Name, v[1]) ?? throw new NotSupportedException("F(s) is not a sum of rational functions with supported poles."), MapExpression),
                static (r, back) => r.Map(back));
        }

        /// <summary>The cases of $\mathcal L^{-1}\{R\}$ for a rational $R$ with parameters.</summary>
        private static IReadOnlyList<ParameterCase<Expression>>? InverseParametric(Expression f, string s, Expression t)
            => ParametricFractions.Translate<Expression>(f, s, (c, k) => (c * DeltaDerivative(t, k)).Tidy(), p => Term(p, s, t), Sum, Zero, MapExpression);

        /// <summary>$\frac{A(s)}{f(s)}$ with a simple factor $f$ of degree 5 and above: $\sum_{f(\alpha) = 0} \frac{A(\alpha)}{f'(\alpha)}\,g(\alpha)$.</summary>
        internal static Expression RootTerm(ParametricFractions.Term p, Expression[] monic, Func<Expression, Expression> g)
            => Core.Solving.RootSumExpression.Of(monic, root =>
            {
                Expression Poly(IEnumerable<Expression> c) => c.Select((a, k) => a.IsZero ? Zero : k == 0 ? a : a * (k == 1 ? root : Expression.Pow(root, C(k))))
                    .Where(e => !e.IsZero).DefaultIfEmpty(Zero).Aggregate((x, y) => x + y);
                if (p.Power == 1)
                {
                    return (Poly(p.A) / Poly(monic.Skip(1).Select((c, k) => C(k + 1) * c)) * g(root)).Tidy();
                }
                // f^l: the residue at α is the (l-1)-th derivative of A·g/q^l at α over (l-1)!, with q = f/(s - α) by synthetic division (q_{k-1} = c_k + α q_k)
                var s = Expression.Variable("σ");
                var q = new Expression[monic.Length - 1];
                q[^1] = monic[^1];
                for (int k = q.Length - 1; k > 0; k--)
                {
                    q[k - 1] = (monic[k] + root * q[k]).Tidy();
                }

                Expression PolyIn(IEnumerable<Expression> c, Expression v) => c.Select((a, k) => a.IsZero ? Zero : k == 0 ? a : a * (k == 1 ? v : Expression.Pow(v, C(k))))
                    .Where(e => !e.IsZero).DefaultIfEmpty(Zero).Aggregate((x, y) => x + y);
                Expression h = PolyIn(p.A, s) * g(s) / Expression.Pow(PolyIn(q, s), C(p.Power));
                Rational factorial = Rational.One;
                for (int j = 1; j < p.Power; j++) { h = h.Differentiate(s).Tidy(); factorial *= j; }
                return (h.Substitute("σ", root) / C(factorial)).Tidy();
            });

        private static Expression? Term(ParametricFractions.Term p, string s, Expression t)
        {
            static Expression Over(Expression t, int k) => k == 0 ? One : k == 1 ? t : Expression.Pow(t, C(k)) / C(Factorial(k));   // t^k/k!
            if (p.Monic is { } m)
            {
                return RootTerm(p, m, root => Expression.Exp(root * t));
            }

            if (p.Factor is { } q)
            {
                Expression sum = Zero;
                for (int k = 0; k < p.A.Length; k++)
                {
                    if (p.A[k].IsZero)
                    {
                        continue;
                    }

                    if (InverseRational(Polynomial.X.Pow(k), q.Pow(p.Power), s, t) is not { } g)
                    {
                        return null;
                    }

                    sum = Sum(sum, p.A[k] * g);
                }
                return sum.Tidy();
            }
            var growth = Expression.Exp((p.Half * t).Tidy());
            if (p.Degree == 1)
            {
                return (p.A[0] * Over(t, p.Power - 1) * growth).Tidy();
            }
            // (u, 1)/(u² - δ)^l with u = s - h
            Expression c, d;
            if (p.Sign == 0)
            {
                (c, d) = (Over(t, 2 * p.Power - 2), Over(t, 2 * p.Power - 1));
            }
            else
            {
                var angle = (p.Width * t).Tidy();
                (c, d) = p.Sign > 0 ? (Expression.Cosh(angle), Expression.Sinh(angle) / p.Width) : (Expression.Cos(angle), Expression.Sin(angle) / p.Width);
                // multiplication theorem: c_l = t d_{l-1}/(2(l-1)), and δ d_l = c_l' - d_{l-1} with c_l' = (d_{l-1} + t c_{l-1})/(2(l-1))
                for (int l = 2; l <= p.Power; l++)
                {
                    (c, d) = (t * d / C(2 * (l - 1)), ((d + t * c) / C(2 * (l - 1)) - d) / p.Delta);
                }
            }
            return (growth * Sum(p.A[1].IsZero ? Zero : p.A[1] * c, p.Centered.IsZero ? Zero : p.Centered * d)).Tidy();
        }
    }

    public static partial class ZTransform
    {
        /// <summary>
        /// The inverse Z-transform of a rational function whose coefficients contain parameters, one result per case: the fractions of $F(z)/z$ are translated with
        /// $\frac{A}{(z - p)^l} \mapsto A\binom{n}{l-1}p^{n-l+1}$. Two real roots $h \pm w$ of a quadratic factor give powers of both, complex ones
        /// $h \pm i\omega = \rho e^{\pm i\theta}$ give $\rho^n\cos n\theta$ and $\rho^n\sin n\theta$, and a double root gives $h^n$ and $n h^{n-1}$.
        /// </summary>
        /// <exception cref="NotSupportedException">$F$ has another form, or a factor with parameters has a degree above 2 in $z$.</exception>
        public static ParameterCases<Expression> InverseCases(Expression transform, VariableExpression z, VariableExpression n)
        {
            ArgumentNullException.ThrowIfNull(transform);
            return SymbolIsolation.Distinct([transform], [z, n], static (e, v) => new ParameterCases<Expression>(
                InverseParametric(e[0], v[0].Name, v[1]) ?? throw new NotSupportedException("F(z) is not a rational function with supported poles."), MapExpression),
                static (r, back) => r.Map(back));
        }

        private static IReadOnlyList<ParameterCase<Expression>>? InverseParametric(Expression f, string z, Expression n)
            => ParametricFractions.Translate<Expression>(f, z, null, p => Term(p, z, n), Sum, Zero, MapExpression, divided: true);

        private static Expression? Term(ParametricFractions.Term p, string z, Expression n)
        {
            if (p.Monic is { } m)
            {
                return Laplace.RootTerm(p, m, root => Expression.Pow(root, n));
            }

            Expression Choose(int k)
            {
                Expression c = One;
                for (int i = 0; i < k; i++)
                {
                    c = c.IsOne ? n - C(i) : c * (n - C(i));
                }

                return k < 2 ? (k == 0 ? One : n) : c / C(Factorial(k));
            }
            Expression Shifted(int k) => k == 0 ? n : n - C(k);
            if (p.Factor is { } q)
            {
                Expression sum = Zero;
                for (int k = 0; k < p.A.Length; k++)
                {
                    if (p.A[k].IsZero)
                    {
                        continue;
                    }

                    if (InverseRational(Polynomial.X.Pow(k + 1), q.Pow(p.Power), z, n) is not { } g)
                    {
                        return null;
                    }

                    sum = Sum(sum, p.A[k] * g);
                }
                return sum.Tidy();
            }
            if (p.Degree == 1)
            {
                return (p.A[0] * Choose(p.Power - 1) * Expression.Pow(p.Half, Shifted(p.Power - 1))).Tidy();
            }

            if (p.Sign == 0)
            {
                return Sum(p.A[1].IsZero ? Zero : p.A[1] * Choose(2 * p.Power - 2) * Expression.Pow(p.Half, Shifted(2 * p.Power - 2)),
                    p.Centered.IsZero ? Zero : p.Centered * Choose(2 * p.Power - 1) * Expression.Pow(p.Half, Shifted(2 * p.Power - 1))).Tidy();
            }

            // E_m = (p₊^m + p₋^m)/2 and O_m = (p₊^m - p₋^m)/(2w): u/(u² - δ) ↦ E_n, 1/(u² - δ) ↦ O_n; the powers follow by ∂/∂δ:
            // ∂E_m = m O_{m-1}/2, ∂O_m = (m E_{m-1} - O_m)/(2δ)
            List<(Expression Factor, bool Even, int Shift, int Delta)> Derive(List<(Expression Factor, bool Even, int Shift, int Delta)> terms)
            {
                var next = new List<(Expression, bool, int, int)>();
                foreach (var (a, even, k, d) in terms)
                {
                    if (d != 0)
                    {
                        next.Add((a * C(d), even, k, d - 1));
                    }

                    if (even)
                    {
                        next.Add((a * Shifted(k) / C(2), false, k + 1, d));
                    }
                    else
                    {
                        next.Add((a * Shifted(k) / C(2), true, k + 1, d - 1));
                        next.Add((-a / C(2), false, k, d - 1));
                    }
                }
                return next;
            }
            Expression Value(bool even)
            {
                List<(Expression Factor, bool Even, int Shift, int Delta)> terms = [(One, even, 0, 0)];
                for (int l = 1; l < p.Power; l++)
                {
                    terms = [.. Derive(terms).Select(x => (x.Factor / C(l), x.Even, x.Shift, x.Delta))];
                }

                return terms.Select(x => x.Factor * Wave(x.Even, Shifted(x.Shift)) * Expression.Pow(p.Delta, C(x.Delta))).Aggregate(Zero, Sum);
            }
            Expression Wave(bool even, Expression m)
            {
                if (p.Sign > 0)
                {
                    var (plus, minus) = (Expression.Pow((p.Half + p.Width).Tidy(), m), Expression.Pow((p.Half - p.Width).Tidy(), m));
                    return even ? (plus + minus) / C(2) : (plus - minus) / (C(2) * p.Width);
                }
                var radius = Expression.Sqrt(p.Constant).Tidy();
                var angle = Expression.Function("arccos", (p.Half / radius).Tidy()).Tidy() * m;
                return Expression.Pow(radius, m) * (even ? Expression.Cos(angle) : Expression.Sin(angle) / p.Width);
            }
            return Sum(p.A[1].IsZero ? Zero : p.A[1] * Value(true), p.Centered.IsZero ? Zero : p.Centered * Value(false)).Tidy();
        }
    }
}
