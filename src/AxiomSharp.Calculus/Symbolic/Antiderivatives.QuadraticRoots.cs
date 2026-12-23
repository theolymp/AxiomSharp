using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class Antiderivatives
{
    /// <summary>
    /// $\int R(x)\,\sqrt{P(x)}^{\,k}\,dx$ for a rational $R$ (also with complex poles), a quadratic $P = ax^2 + bx + c$ and an odd $k$.
    /// </summary>
    /// <remarks>
    /// With $G = R\,P^{(k+1)/2}$ the integrand is $G/\sqrt P$. Completing the square, $x = v - \frac{b}{2a}$, gives $P = a(v^2 + q)$ for $a \gt 0$
    /// and $P = |a|(q - v^2)$ for $a \lt 0$. $G(v) = E(v^2) + v\,O(v^2)$ splits into an even and an odd part, and both become rational:
    /// the even part by $u = v/\sqrt{v^2 + q}$ ($v^2 = \frac{qu^2}{1 - u^2}$, $\frac{dv}{\sqrt{v^2 + q}} = \frac{du}{1 - u^2}$; for $q - v^2$:
    /// $v^2 = \frac{qu^2}{1 + u^2}$, $\frac{du}{1 + u^2}$), the odd part by $w = \sqrt{v^2 \pm q}$ ($v\,dv = \pm w\,dw$). So
    /// $\int\frac{dx}{(x^2 + 1)\sqrt{x^2 + 2}} = \arctan\frac{x}{\sqrt{x^2 + 2}}$.
    /// </remarks>
    private static Expression? QuadraticRoot(Expression f, string x)
    {
        // the square root of a quadratic and its odd power k in f
        static IEnumerable<Expression> All(Expression e) => e.GetChildren().SelectMany(All).Prepend(e);
        static bool Half(Expression e) => e is ConstantExpression { Value.Denominator: var d } && d == 2;
        var radicand = All(f).OfType<PowerExpression>().FirstOrDefault(e => Half(e.Exponent) && e.Base.DependsOn(x))?.Base;
        if (radicand is null || !RationalFunctions.TryParse(radicand, x, out var pn, out var pd) || pd.Degree != 0 || pn.Degree != 2)
        {
            return null;
        }

        var P = pn.Scale(1 / pd[0]);
        int k = 0;
        Expression rest = Expression.Constant(Rational.One);
        bool Walk(Expression e, int sign)
        {
            switch (e)
            {
                case MultiplyExpression m: return Walk(m.Left, sign) && Walk(m.Right, sign);
                case DivideExpression d: return Walk(d.Left, sign) && Walk(d.Right, -sign);
                case NegateExpression n: rest = -rest; return Walk(n.Operand, sign);
                case PowerExpression p when p.Base.Equals(radicand) && p.Exponent is ConstantExpression { Value: var c } && (c.Denominator == 2 || c.Denominator.IsOne):
                    k += sign * (int)(c * 2).Numerator; return true;
                default:
                    if (Contains(e))
                    {
                        return false;
                    }

                    rest = sign > 0 ? rest * e : rest / e;
                    return true;
            }
        }
        bool Contains(Expression e) => All(e).Any(d => d.Equals(radicand));
        if (!Walk(f, 1) || k % 2 == 0)
        {
            return null;
        }

        if (!RationalFunctions.TryParse((rest * Expression.Pow(P.ToExpression(Expression.Variable(x)), (k + 1) >> 1)).Tidy(), x, out var gn, out var gd))
        {
            return null;
        }

        Rational a = P[2], h = P[1] / (2 * a), q = (P[0] - P[1] * P[1] / (4 * a)) / a;      // P = a((x + h)² + q)
        int sign = a.IsPositive ? 1 : -1;
        if (q.IsZero || (sign < 0 && !q.IsNegative))
        {
            return null;
        }

        if (sign < 0)
        {
            q = -q;                                                                  // P = |a|(q - (x + h)²), q > 0
        }
        // G(v) = g(v - h) as a fraction of polynomials in v
        var shift = Polynomial.Of([-h, Rational.One]);
        var (num, den) = (gn.Compose(shift), gd.Compose(shift));
        Polynomial<Rational> Mirror(Polynomial<Rational> p) => Polynomial.Of([.. p.Coefficients.Select((c, i) => i % 2 == 0 ? c : -c)]);
        var (nm, dm) = (Mirror(num), Mirror(den));
        var common = den * dm;                                                                  // even
        var even = num * dm + nm * den;                                                         // 2·E·common, even
        var odd = num * dm - nm * den;                                                          // 2·v·O·common, odd
        Polynomial<Rational> Halve(Polynomial<Rational> p, int start) =>                       // p(v) = r(v²)·v^start
            Polynomial.Of([.. p.Coefficients.Where((_, i) => i % 2 == start).DefaultIfEmpty(Rational.Zero)]);
        var v = (Expression.Variable(x) + Expression.Constant(h)).Tidy();
        var scale = Expression.Sqrt(Expression.Constant(Rational.Abs(a)));
        Expression total = Expression.Constant(Rational.Zero);
        var Q = Expression.Constant(q);

        if (!even.IsZero)
        {
            // ∫ E(v²) dv/√(v² ± q) with v² = q u²/(1 ∓ u²) and du/(1 ∓ u²)
            // r(q u²/D) = H(u)/D^n with D = 1 ∓ u²
            var D = Polynomial.Of([Rational.One, Rational.Zero, sign > 0 ? -Rational.One : Rational.One]);
            Polynomial<Rational> Power(Polynomial<Rational> p, int n) => Enumerable.Range(0, n).Aggregate(Polynomial.Of([Rational.One]), (r, _) => r * p);
            (Polynomial<Rational> H, int N) Homogenise(Polynomial<Rational> r)
            {
                int n = r.Degree;
                var sum = Polynomial.Of([Rational.Zero]);
                for (int i = 0; i <= n; i++)
                {
                    if (!r[i].IsZero)
                    {
                        sum += Polynomial.Of([.. Enumerable.Repeat(Rational.Zero, 2 * i), r[i] * Rational.Pow(q, i)]) * Power(D, n - i);
                    }
                }

                return (sum, n);
            }
            var (eh, en) = Homogenise(Halve(even, 0));
            var (ch, cn) = Homogenise(Halve(common, 0));
            int d = cn - en - 1;                                                                // E/(2C) · 1/D
            var (A, B) = d >= 0 ? (eh * Power(D, d), ch.Scale(2)) : (eh, ch.Scale(2) * Power(D, -d));
            (A, B) = RationalFunctions.Reduce(A, B);
            var F = Quiet(() => TryIntegrate(RationalFunctions.ToExpression(A, B, Expression.Variable("__u")), "__u"));
            if (F is null)
            {
                return null;
            }

            var back = v / Expression.Sqrt(sign > 0 ? v * v + Q : Q - v * v);
            total += F.Substitute("__u", back);
        }
        if (!odd.IsZero)
        {
            // ∫ v O(v²) dv/√(v² + q) = ∫ O(w² - q) dw, ∫ v O(v²) dv/√(q - v²) = -∫ O(q - w²) dw
            var square = sign > 0 ? Polynomial.Of([-q, Rational.Zero, Rational.One]) : Polynomial.Of([q, Rational.Zero, -Rational.One]);
            var (A, B) = RationalFunctions.Reduce(Halve(odd, 1).Compose(square).Scale(sign), Halve(common, 0).Compose(square).Scale(2));
            var F = Quiet(() => TryIntegrate(RationalFunctions.ToExpression(A, B, Expression.Variable("__w")), "__w"));
            if (F is null)
            {
                return null;
            }

            total += F.Substitute("__w", Expression.Sqrt(sign > 0 ? v * v + Q : Q - v * v));
        }
        Steps.Add("Completed square, even part by u = v/√(v² ± q), odd part by w = √(v² ± q)", rule: "substitution for the root of a quadratic");
        return (total / scale).Tidy();
    }
}
