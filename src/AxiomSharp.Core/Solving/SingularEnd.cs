using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// A singular end $t = 0$ of $(P t^{\kappa} y')' + (q + \lambda r) y = 0$ on $[0, 1]$ with rational coefficients, $P(0) \gt 0$. The smaller solution is
/// $y = t^s u$ with $s(s + \kappa - 1)P(0) = -(t^{2-\kappa}q)(0)$ and an analytic $u$, $u(0) = 1$.
/// </summary>
/// <remarks>
/// With $v = P u'$ and $k = \kappa + 2s \ge 1$ the equation becomes $u' = v/P$, $t v' + k v = -(Q + \lambda R)u$, where $R = t^{1-\kappa}r$ and
/// $Q = sP' + \frac{s(s+\kappa-1)P + t^{2-\kappa}q}{t}$ have no pole. The Taylor coefficients follow from a recurrence; if the truncated series leave the defects
/// $|\rho_1|$, $|\rho_2|$, the errors satisfy $|\delta v| \le \frac{Qh\rho_1 + \rho_2}{k - hAQ}$ and $|\delta u| \le h(A|\delta v| + \rho_1)$ on $[0, h]$ with $A = \max\frac1P$.
/// </remarks>
internal sealed class SingularEnd
{
    private const int Order = 18;
    private readonly Expression _p, _a, _q, _r;         // P, 1/P, Q, R
    private readonly string _t;
    private readonly Rational _s, _k;
    private readonly int _kappa;
    private readonly Dictionary<double, (Bounds[] P, Bounds[] A, Bounds[] Q, Bounds[] R, Bounds[] WideA, Bounds[] WideQ, Bounds[] WideR)> _jets = [];

    /// <summary>The exponent $s$ of $y = t^s u$.</summary>
    public Rational Exponent => _s;

    private SingularEnd(Expression p, Expression q, Expression r, string t, Rational s, int kappa)
        => (_p, _a, _q, _r, _t, _s, _k, _kappa) = (p, 1 / p, q, r, t, s, kappa + 2 * s, kappa);

    /// <summary>The end $t = 0$, or <c>null</c> if it is regular.</summary>
    /// <exception cref="NotSupportedException">The coefficients are not rational, or the singularity has another type.</exception>
    public static SingularEnd? Of(Expression p, Expression q, Expression r, string t)
    {
        if (Parse(p, t) is not var (pn, pd) || Parse(q, t) is not var (qn, qd) || Parse(r, t) is not var (rn, rd))
        {
            return null;
        }

        static int Low(Polynomial<Rational> f) { int k = 0; while (f[k].IsZero) { k++; } return k; }
        int kappa = Low(pn) - Low(pd), qo = qn.IsZero ? int.MaxValue : Low(qn) - Low(qd), ro = rn.IsZero ? int.MaxValue : Low(rn) - Low(rd);
        if (kappa == 0 && qo >= 0 && ro >= 0)
        {
            return null;
        }

        if (kappa < 0 || ro < kappa - 1 || qo < kappa - 2)
        {
            throw new NotSupportedException("The singular end of the interval is not a regular singular point.");
        }

        // f t^{-k} as a fraction without a common power of t
        static (Polynomial<Rational> N, Polynomial<Rational> D) Shift(Polynomial<Rational> n, Polynomial<Rational> d, int k)
        {
            if (n.IsZero)
            {
                return (n, Polynomial.Of(1));
            }

            int low = Low(n), other = Low(d), e = low - other - k;
            return (Polynomial.Of([.. n.Coefficients.Skip(low)]) * Polynomial.X.Pow(Math.Max(e, 0)), Polynomial.Of([.. d.Coefficients.Skip(other)]) * Polynomial.X.Pow(Math.Max(-e, 0)));
        }
        var (an, ad) = Shift(pn, pd, kappa);
        var (bn, bd) = Shift(qn, qd, kappa - 2);
        var (cn, cd) = Shift(rn, rd, kappa - 1);
        var p0 = an[0] / ad[0];
        if (!p0.IsPositive)
        {
            throw new NotSupportedException("p is not positive near the singular end.");
        }

        var square = (kappa - 1) * (kappa - 1) - 4 * (bn[0] / bd[0]) / p0;
        if (square.IsNegative)
        {
            throw new NotSupportedException("The solutions oscillate at the singular end.");
        }

        if (!PolynomialRoots.IsSquare(square, out var root))
        {
            throw new NotSupportedException($"The exponent at the singular end, (1 - {kappa} + √({square}))/2, is not rational.");
        }

        var s = (1 - kappa + root) / 2;

        var top = s * (s + kappa - 1) * (an * bd) + bn * ad;          // vanishes at 0 by the choice of s
        var x = Expression.Variable(t);
        var pole = Shift(top, ad * bd, 1);
        Expression Fraction(Polynomial<Rational> n, Polynomial<Rational> d) => d.Degree == 0 ? ((1 / d[0]) * n).ToExpression(x) : n.ToExpression(x) / d.ToExpression(x);
        var slope = Fraction(s * (an.Derivative() * ad - an * ad.Derivative()), ad * ad);
        return new(Fraction(an, ad), (slope + Fraction(pole.N, pole.D)).Simplify(), Fraction(cn, cd), t, s, kappa);
    }

    /// <summary>
    /// The values $(y, p y')$ at $h$ up to the positive factor $h^s$, or <c>null</c> if $[0, h]$ is too long for a proof that $u \gt 0$.
    /// </summary>
    public (Bounds U, Bounds V)? At(double h, double lambda)
    {
        if (!_jets.TryGetValue(h, out var j))
        {
            Bounds[] Jet(Expression e, Bounds over) => IntervalJet.Of(e, _t, over, Order) is { Smooth: true } i && i.C.All(c => c.IsFinite) ? i.C
                : throw new NotSupportedException("The coefficients are not proven smooth near the singular end.");
            var (zero, all) = (Bounds.Zero, new Bounds(0, h));
            try { j = (Jet(_p, new(h, h)), Jet(_a, zero), Jet(_q, zero), Jet(_r, zero), Jet(_a, all), Jet(_q, all), Jet(_r, all)); }
            catch (NotSupportedException) when (h > 1e-6) { return null; }
            _jets[h] = j;
        }
        var l = new Bounds(lambda, lambda);
        var length = new Bounds(0, h);
        var k = Bounds.Around(_k);
        var q = j.Q.Zip(j.R, (a, b) => a + l * b).ToArray();
        var wide = j.WideQ.Zip(j.WideR, (a, b) => a + l * b).ToArray();
        double size = j.WideA[0].Abs().Hi, most = wide[0].Abs().Hi;
        if (h * size * most > 0.25)
        {
            return null;            // k >= 1, so |u - 1| < 1/2
        }
        // the coefficients with the remainder of the Taylor polynomials in the last one
        var (a1, q1) = ((Bounds[])j.A.Clone(), (Bounds[])q.Clone());
        (a1[Order], q1[Order]) = (j.WideA[Order], wide[Order]);
        var (u, v) = (new Bounds[Order], new Bounds[Order]);
        u[0] = Bounds.One;
        Bounds Product(Bounds[] f, Bounds[] g, int n)
        {
            var sum = Bounds.Zero;
            for (int i = Math.Max(0, n - g.Length + 1); i <= Math.Min(n, f.Length - 1); i++)
            {
                sum += f[i] * g[n - i];
            }

            return sum;
        }
        for (int n = 0; n < Order; n++)
        {
            if (n > 0)
            {
                u[n] = Product(a1, v, n - 1) * new Bounds(n, n).Reciprocal()!.Value;
            }

            v[n] = -Product(q1, u, n) * (k + new Bounds(n, n)).Reciprocal()!.Value;
        }
        Bounds Defect(Bounds[] f, Bounds[] g, int from)     // the terms of the product of degree >= from over [0, h]
        {
            var sum = Bounds.Zero;
            for (int n = from; n <= f.Length + g.Length - 2; n++)
            {
                sum += Product(f, g, n) * length.Pow(n);
            }

            return sum;
        }
        double Up(double d) => d * (1 + 1e-12) + double.Epsilon;
        double r1 = Up(Defect(a1, v, Order - 1).Abs().Hi), r2 = Up(Defect(q1, u, Order).Abs().Hi);
        double dv = Up(Up(most * h * r1 + r2) / (_k.ToDouble() * (1 - 1e-12) - h * size * most * (1 + 1e-12))), du = Up(h * Up(size * dv + r1));
        var at = new Bounds(h, h);
        var (x, y) = (Bounds.Zero, Bounds.Zero);
        for (int n = Order - 1; n >= 0; n--)
        {
            (x, y) = (u[n] + at * x, v[n] + at * y);
        }

        (x, y) = (x + new Bounds(-du, du), y + new Bounds(-dv, dv));
        // p y' = t^κ (P s u/t + v) t^s
        return (x, at.Pow(_kappa) * (Bounds.Around(_s) * j.P[0] * x * at.Reciprocal()!.Value + y));
    }

    private static (Polynomial<Rational> N, Polynomial<Rational> D)? Parse(Expression e, string t)
    {
        var one = Polynomial.Of(1);
        switch (e)
        {
            case ConstantExpression c: return (Polynomial.Of(c.Value), one);
            case VariableExpression v when v.Name == t: return (Polynomial.X, one);
            case NegateExpression n when Parse(n.Operand, t) is var (a, b): return (Rational.NegativeOne * a, b);
            case AddExpression s when Parse(s.Left, t) is var (a, b) && Parse(s.Right, t) is var (c, d): return (a * d + c * b, b * d);
            case SubtractExpression s when Parse(s.Left, t) is var (a, b) && Parse(s.Right, t) is var (c, d): return (a * d - c * b, b * d);
            case MultiplyExpression m when Parse(m.Left, t) is var (a, b) && Parse(m.Right, t) is var (c, d): return (a * c, b * d);
            case DivideExpression q when Parse(q.Left, t) is var (a, b) && Parse(q.Right, t) is var (c, d) && !c.IsZero: return (a * d, b * c);
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } p when k.Numerator >= -64 && k.Numerator <= 64 && Parse(p.Base, t) is var (a, b):
                int n2 = (int)k.Numerator;
                return n2 >= 0 ? (a.Pow(n2), b.Pow(n2)) : a.IsZero ? null : (b.Pow(-n2), a.Pow(-n2));
            default: return null;
        }
    }
}
