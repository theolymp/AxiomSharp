using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// Binomial differentials $\int x^m (a + b x^n)^p\,dx$ with rational $m, n \ne 0, p$ and nonzero constants $a, b$ (rationals, letters, or products and quotients of them, free of $x$): elementary or not.
/// </summary>
/// <remarks>
/// <para><b>Theorem (Chebyshev).</b> The integral is elementary exactly when at least one of $p$, $\frac{m+1}{n}$, $\frac{m+1}{n} + p$ is an integer.
/// If none is, the integral is proved not to be elementary (for example $\int\frac{dx}{\sqrt{x^3 + 1}}$ with $m = 0, n = 3, p = -\frac12$, or $\int\sqrt[3]{1 + x^2}\,dx$).</para>
/// <para><b>The three substitutions.</b> Let $s$ be a common denominator of the rational numbers involved.
/// (1) $p \in \mathbb{Z}$: put $x = t^{s}$ with $s$ the common denominator of $m$ and $n$; the integrand becomes a rational function of $t$.
/// (2) $\frac{m+1}{n} \in \mathbb{Z}$: put $a + b x^n = t^{s}$ with $s$ the denominator of $p$. Then $x^m\,dx = \frac{s}{nb}\left(\frac{t^s - a}{b}\right)^{(m+1)/n - 1} t^{s-1}\,dt$,
/// again rational in $t$.
/// (3) $\frac{m+1}{n} + p \in \mathbb{Z}$: put $a x^{-n} + b = t^{s}$ with $s$ the denominator of $p$. Then $x^n = \frac{a}{t^s - b}$ and
/// $x^m (a + b x^n)^p\,dx = -\frac{s}{n}\left(\frac{a}{t^s - b}\right)^{(m+1)/n + p}\frac{t^{sp + s - 1}}{t^s - b}\,dt$.
/// The rational integral is found by the Risch algorithm in $t$ and mapped back. Terms with a rational power of $x$ (such as $1 + \sqrt[4]{x}$) are
/// recognised for $x > 0$.</para>
/// <para><b>Letters.</b> The decision depends only on $m, n, p$, so the proof of non-elementarity holds for every nonzero $a, b$ (letters are assumed nonzero). In the elementary cases the same substitutions run with $a, b$ as parameters of the rational integrator,
/// and the result is checked by differentiation at sample values of the letters; if the integrator cannot handle the parameters, the result stays <c>Undecided</c>.
/// <b>All results with fractional powers of $x$ hold for $x > 0$.</b></para>
/// </remarks>
internal static class BinomialDifferentials
{
    public static RischResult? Decide(Expression f, string x)
    {
        if (x == "t__b")
        {
            return null; // the inner rational integral must not recurse
        }

        if (!Parse(f, x, out var m, out var n, out var p, out var a, out var b, out var coef))
        {
            return null;
        }

        bool IsInt(Rational r) => r.Denominator.IsOne;
        var q = (m + 1) / n;
        if (!IsInt(p) && !IsInt(q) && !IsInt(q + p))
        {
            Steps.Add($"Binomial differential with m = {m}, n = {n}, p = {p}: none of p, (m+1)/n, (m+1)/n + p is an integer (Chebyshev)");
            return new RischResult(RischOutcome.NotElementary, null,
                $"A binomial differential x^m (a + b x^n)^p with m = {m}, n = {n}, p = {p}: p, (m+1)/n = {q} and (m+1)/n + p = {q + p} are no integers, so the integral is not elementary (Chebyshev).");
        }
        var t = Expression.Variable("t__b");
        var X = Expression.Variable(x);
        Expression C(Rational r) => Expression.Constant(r);
        Expression Pow(Expression e, Rational r) => Expression.Pow(e, C(r));
        Expression g, back;
        if (IsInt(p))
        {
            var s = Lcm(m.Denominator, n.Denominator);
            g = Pow(t, m * s) * Pow(a + b * Pow(t, n * s), p) * C(s) * Pow(t, new Rational(s - 1));
            back = Pow(X, new Rational(1, s));
        }
        else if (IsInt(q))
        {
            var s = p.Denominator;
            g = C(new Rational(s) / n) / b * Pow((Pow(t, new Rational(s)) - a) / b, q - 1) * Pow(t, p * s + s - 1);
            back = Pow(a + b * Pow(X, n), new Rational(1, s));
        }
        else
        {
            var s = p.Denominator;
            var ts = Pow(t, new Rational(s)) - b;
            g = C(-new Rational(s) / n) * Pow(a / ts, q + p) * Pow(t, p * s + s - 1) / ts;
            back = Pow(a + b * Pow(X, n), new Rational(1, s)) * Pow(X, -n / s); // t = (a x^-n + b)^(1/s), written to stay valid for x < 0 when n/s is an integer
        }
        var r = RischIntegration.Integrate((g * coef).Tidy(), "t__b");

        if (!r.IsElementary)
        {
            return null;
        }

        var F = r.Antiderivative!.Substitute("t__b", back).Tidy();
        if (!Antiderivatives.Verify(F, f, x))
        {
            return null;
        }

        Steps.Add("Binomial differential: the substitution of Chebyshev's theorem gives a rational integrand");
        return new RischResult(RischOutcome.Elementary, F, "Elementary (binomial differential).");
    }

    private static System.Numerics.BigInteger Lcm(System.Numerics.BigInteger u, System.Numerics.BigInteger v)
        => u / System.Numerics.BigInteger.GreatestCommonDivisor(u, v) * v;

    // f = coef * x^m0 * (a + b x^n)^p, the binomial normalised so that its lowest term has exponent 0 (the power of x moves into m)
    private static bool Parse(Expression f, string x, out Rational m, out Rational n, out Rational p, out Expression a, out Expression b, out Expression coef)
    {
        m = n = p = default; a = b = coef = Expression.Constant(Rational.One);
        Rational mm = Rational.Zero, pp = Rational.Zero;
        Expression c = Expression.Constant(Rational.One);
        (Expression C, Rational K)[]? terms = null;
        Expression? binomial = null;
        bool ok = true;
        bool IsX(Expression e) => e is VariableExpression v && v.Name == x;
        bool Free(Expression e) => !e.GetVariables().Contains(x);
        void Walk(Expression e, Rational s)
        {
            if (!ok)
            {
                return;
            }

            if (Free(e))
            {
                // a constant factor (rational or symbolic, free of x), assumed nonzero
                if (e is ConstantExpression { Value: var z } && z.IsZero || !s.Denominator.IsOne || s.Numerator.GetBitLength() > 8) { ok = false; return; }
                c = c * Expression.Pow(e, Expression.Constant(s));
                return;
            }
            switch (e)
            {
                case MultiplyExpression mu: Walk(mu.Left, s); Walk(mu.Right, s); return;
                case DivideExpression d: Walk(d.Left, s); Walk(d.Right, -s); return;
                case NegateExpression ng: c = -c; Walk(ng.Operand, s); return;
                case var v when IsX(v): mm += s; return;
                case PowerExpression { Exponent: ConstantExpression { Value: var q } } pw:
                    if (IsX(pw.Base)) { mm += s * q; return; }
                    if (pw.Base is AddExpression or SubtractExpression) { Sum(pw.Base, s * q); return; }
                    if (q.Denominator.IsOne) { Walk(pw.Base, s * q); return; }
                    ok = false; return;
                case AddExpression or SubtractExpression: Sum(e, s); return;
                default: ok = false; return;
            }
        }
        void Sum(Expression e, Rational power)
        {
            if (binomial is not null && !binomial.Equals(e)) { ok = false; return; }
            binomial = e;
            pp += power;
            if (terms is null && !Terms(e, out terms))
            {
                ok = false;
            }
        }
        bool Terms(Expression e, out (Expression C, Rational K)[] result)
        {
            result = [];
            var list = new List<(Expression, Rational)>();
            bool Collect(Expression u, Expression sign)
            {
                switch (u)
                {
                    case AddExpression ad: return Collect(ad.Left, sign) && Collect(ad.Right, sign);
                    case SubtractExpression sb: return Collect(sb.Left, sign) && Collect(sb.Right, -sign);
                    case NegateExpression ng: return Collect(ng.Operand, -sign);
                    default:
                        if (Term(u, out var cc, out var kk)) { list.Add((sign * cc, kk)); return true; }
                        return false;
                }
            }
            if (!Collect(e, Expression.Constant(Rational.One)))
            {
                return false;
            }

            result = [.. list];
            return list.Count == 2 && list[0].Item2 != list[1].Item2;
        }
        bool Term(Expression u, out Expression cc, out Rational kk)
        {
            cc = Expression.Constant(Rational.One); kk = Rational.Zero;
            if (Free(u)) { cc = u; return !(u is ConstantExpression { Value: var z } && z.IsZero); }
            switch (u)
            {
                case var v when IsX(v): kk = Rational.One; return true;
                case PowerExpression { Exponent: ConstantExpression { Value: var q } } pw when IsX(pw.Base): kk = q; return true;
                case NegateExpression ng when Term(ng.Operand, out cc, out kk): cc = -cc; return true;
                case MultiplyExpression mu when Term(mu.Left, out var c1, out var k1) && Term(mu.Right, out var c2, out var k2): cc = c1 * c2; kk = k1 + k2; return true;
                case DivideExpression d when Free(d.Right) && Term(d.Left, out cc, out kk): cc = cc / d.Right; return true;
                default: return false;
            }
        }
        Walk(f, Rational.One);
        if (!ok || terms is null || pp.IsZero)
        {
            return false;
        }

        var (t0, t1) = terms[0].K < terms[1].K ? (terms[0], terms[1]) : (terms[1], terms[0]);
        // (c0 x^k0 + c1 x^k1)^p = x^(k0 p) (c0 + c1 x^(k1 - k0))^p
        a = t0.C; b = t1.C; n = t1.K - t0.K; p = pp; m = mm + t0.K * pp; coef = c;
        return true;
    }
}
