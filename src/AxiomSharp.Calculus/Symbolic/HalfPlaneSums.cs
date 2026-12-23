using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Residue sums over a half-plane as sums over <b>all</b> roots of an irreducible polynomial. For a non-real root the principal root gives
/// $i\operatorname{sgn}(\operatorname{Im}\alpha) = -\frac{\sqrt{-\alpha^2}}{\alpha}$, so the half-plane needs no selection of roots and
/// $e^{i\operatorname{sgn}(\operatorname{Im}\alpha)\,w\alpha} = e^{-w\sqrt{-\alpha^2}}$.
/// </summary>
internal static class HalfPlaneSums
{
    private static Expression C(Rational v) => Expression.Constant(v);

    /// <summary>
    /// $J = \operatorname{PV}\!\int_{-\infty}^\infty \frac{N(x)}{q(x)^m}\,e^{iwx}\,dx$ for $w \ge 0$. With the principal part $a_{-l}$ at the roots and $D = i\operatorname{sgn}(\operatorname{Im}\alpha)$
    /// it is $\operatorname{Re}J = \pi\sum_\alpha\sum_l a_{-l}D\frac{(wD)^{l-1}}{(l-1)!}e^{wD\alpha}$; the imaginary part has no factor $D$.
    /// </summary>
    public static (Expression Re, Expression Im) Integral(Transforms.CubicPart part, Expression w)
    {
        Expression Side(bool real) => (Expression.Pi * part.RootSum((root, l) =>
        {
            var decay = Expression.Sqrt(-root * root);
            Expression g = real ? -decay / root : C(1);
            Rational factorial = Rational.One;
            for (int k = 1; k < l; k++)
            {
                (g, factorial) = (g * (-w * decay / root), factorial * k);
            }

            if (!factorial.IsOne)
            {
                g = g / C(factorial);
            }

            return w.IsZero ? g : g * Expression.Exp(-(w * decay));
        })).Tidy();
        // without the exponential function the coefficients of higher powers vanish
        return w.IsZero ? (Side(true), C(0)) : (Side(true), Side(false));
    }

    /// <summary>Whether the polynomial has a real root (Sturm's theorem at $\pm\infty$).</summary>
    public static bool HasRealRoot(Polynomial<Rational> p)
    {
        if (p.Degree % 2 == 1)
        {
            return true;
        }

        var chain = new List<Polynomial<Rational>> { p, p.Derivative() };
        while (chain[^1].Degree > 0)
        {
            var rest = chain[^2].DivRem(chain[^1]).Remainder;
            if (rest.IsZero)
            {
                break;
            }

            chain.Add(Rational.NegativeOne * rest);
        }
        int Changes(bool left)
        {
            var signs = chain.Select(q => q[q.Degree].IsNegative != (left && q.Degree % 2 == 1)).ToList();
            return signs.Zip(signs.Skip(1)).Count(s => s.First != s.Second);
        }
        return Changes(true) != Changes(false);
    }

    /// <summary>
    /// $\operatorname{PV}\!\int_{-\infty}^\infty \frac{B u + C}{(u^2 + a^2)^l}\,e^{-i\omega u}\,du$ for $a \gt 0$ with
    /// $G_1 = \frac\pi a e^{-a|\omega|}$, $G_l = -\frac{1}{2a(l-1)}\frac{\partial G_{l-1}}{\partial a}$.
    /// </summary>
    public static ComplexExpression Quadratic(Expression b, Expression c, int power, Expression width, Expression omega)
    {
        var a = Expression.Variable("a__w");
        var size = Expression.Abs(omega);
        // G_l = π e^{-a|ω|} P_l
        Expression Even(int l)
        {
            Expression p = 1 / a;
            for (int k = 2; k <= l; k++)
            {
                p = ((size * p - p.Differentiate(a).Simplify()) / (C(2 * (k - 1)) * a)).Expand().Simplify();
            }

            return p;
        }
        Expression Full(Expression p) => (Expression.Pi * p.Substitute(a.Name, width) * Expression.Exp(-(width * size).Tidy())).Tidy();
        var real = c.IsZero ? C(0) : (c * Full(Even(power))).Tidy();
        if (b.IsZero)
        {
            return ComplexExpression.FromReal(real);
        }

        var odd = power == 1 ? -(Expression.Function("sign", omega) * Full(C(1))) : -(omega * Full(Even(power - 1)) / C(2 * (power - 1)));
        return new(real, (b * odd).Tidy());
    }
}
