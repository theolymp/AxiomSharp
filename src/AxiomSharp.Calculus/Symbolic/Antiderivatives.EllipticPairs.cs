using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Antiderivatives
{
    /// <summary>
    /// Radicands with one complex pair: $c = \cos\varphi = \frac{N(x)}{D(x)}$ with linear $N$, $D$, so that $x$ and $\frac{1}{x - p}$ are of the form
    /// $\frac{u + vc}{w + zc}$, and $\frac{dx}{\sqrt P} = \kappa\frac{d\varphi}{\Delta}$, $\Delta = \sqrt{1 - k^2s^2}$, $s = \sin\varphi$.
    /// </summary>
    /// <remarks>
    /// <para><b>One root.</b> $P = a(x - r)(x^2 + bx + c)$, $\sigma = \operatorname{sign} a$, $S = \sqrt{r^2 + br + c}$, $d = \sigma(x - r) = S\tan^2\frac\varphi2$, that is
    /// $\cos\varphi = \frac{S - d}{S + d}$, then $\kappa = \frac{\sigma}{\sqrt{|a|S}}$, $k^2 = \frac12 - \frac{\sigma(2r + b)}{4S}$, valid on the whole set $d \gt 0$.</para>
    /// <para><b>Two roots and a pair.</b> $P = a(x - r_1)(x - r_2)q(x)$, $r_1 \gt r_2$, $q = x^2 + bx + c \gt 0$, $\alpha = \sqrt{q(r_1)}$, $\beta = \sqrt{q(r_2)}$,
    /// $M = r_1r_2 + \frac b2(r_1 + r_2) + c$. With $u = \frac{x - r_1}{x - r_2}$ one has $\frac{dx}{\sqrt P} = \frac{du}{\sqrt{au(\beta^2u^2 - 2Mu + \alpha^2)}}$, and
    /// $\sigma u = \frac{\alpha}{\beta}\tan^2\frac\varphi2$ gives $\kappa = \frac{\sigma}{\sqrt{|a|\alpha\beta}}$, $k^2 = \frac12 + \frac{\sigma M}{2\alpha\beta}$, on all of $P \gt 0$
    /// (through infinity for $a \gt 0$).</para>
    /// <para><b>The integrals.</b> $\int\frac{u + vc}{w + zc}\frac{d\varphi}{\Delta}$ is $\frac vz F$ plus a multiple of $G_g = \int\frac{d\varphi}{(1 + gc)\Delta}$, $g = \frac zw$.
    /// $G_{\pm1} = F - E \pm \frac{s\Delta}{1 \pm c}$ (and $s\Delta = -\kappa c'(x)\sqrt P$). Otherwise $G_g = \frac{\Pi(n)}{1 - g^2} - g\int\frac{\cos\varphi\,d\varphi}{(1 - g^2 + g^2s^2)\Delta}$,
    /// $n = \frac{g^2}{g^2 - 1}$, and the last integral is elementary in $\frac{s}{\Delta}$. For $|g| \lt 1$ it is an arctangent. For $|g| \gt 1$ (the pole lies where $P \gt 0$)
    /// $n \gt 1$; the reciprocal relation $\Pi(n) = F - \Pi(k^2/n) + \frac{1}{2p}\ln\left|\frac{\Delta c + ps}{\Delta c - ps}\right|$, $p^2 = (n - 1)\left(1 - \frac{k^2}{n}\right)$,
    /// and the logarithm of the second integral combine to
    /// $G_g = \frac{F - \Pi(k^2/n)}{1 - g^2} - \frac{g}{2(1 - g^2)q}\ln\frac{(g^2 - k^2(g^2 - 1)s^2)(\Delta + qs)^2}{(gc\Delta + qs)^2}$, $q^2 = \frac{g^2 + k^2(1 - g^2)}{g^2 - 1}$,
    /// which is singular only at the pole $c = -\frac1g$.</para>
    /// </remarks>
    private sealed record MoebiusForm(
        Polynomial<Rational> P,
        Expression Modulus,
        Expression Kappa,
        (Expression N0, Expression N1, Expression D0, Expression D1) Cosine,
        Amplitude Amp,
        Func<Rational?, Expression> CosineAt,
        string Substitution)
    {
        public Expression CosineOf(Expression x) => (Cosine.N1 * x + Cosine.N0) / (Cosine.D1 * x + Cosine.D0);
    }

    private enum Ratio { NoCosine, NoConstant, PlusOne, MinusOne, Less, Greater }

    // κ·factor ∫ (u + vc)/(w + zc) dφ/Δ, g = z/w of the given size
    private static void Moebius(Primitive terms, MoebiusForm form, Rational factor, Expression u, Expression v, Expression w, Expression z, Ratio ratio)
    {
        if (factor.IsZero)
        {
            return;
        }

        var k = form.Modulus;
        var scale = (Constant(factor) * form.Kappa).Tidy();
        Expression S(Expression c) => Expression.Sqrt(1 - c * c);
        Expression Delta(Expression c) => Expression.Sqrt(1 - Expression.Pow(k, Constant(2)) * (1 - c * c));
        // an elementary term as a function of cos φ, which vanishes at the roots (c = ±1)
        void Elementary(Expression coefficient, Func<Expression, Expression> h) => terms.AddElementary(coefficient,
            x => h(form.CosineOf(x)),
            (t, _) => t is { } at && Horner(form.P, at).IsZero ? Constant(Rational.Zero) : h(form.CosineAt(t)).Tidy());

        if (ratio == Ratio.NoCosine)
        {
            terms.Add(scale * u / w, form.Amp);
            Elementary(scale * v / w / k, c => Expression.Asin(k * S(c)));
            return;
        }

        terms.Add(scale * v / z, form.Amp);
        if (ratio == Ratio.NoConstant)
        {
            // ∫ dφ/(cos φ Δ) = ln((Δ + k's)²/c²)/(4k') · 2
            var k1 = Expression.Sqrt((1 - Expression.Pow(k, Constant(2))).Tidy()).Tidy();
            Elementary(scale * u / z / (2 * k1), c => Expression.Log(Expression.Pow(Delta(c) + k1 * S(c), Constant(2)) / Expression.Pow(c, Constant(2))));
            return;
        }

        var rest = (scale * (u / w - v / z)).Tidy();
        if (ratio is Ratio.PlusOne or Ratio.MinusOne)
        {
            var sign = ratio == Ratio.PlusOne ? Rational.One : -Rational.One;
            terms.Add(rest, form.Amp);
            terms.Add(-rest, form.Amp, second: true);
            var (n0, n1, d0, d1) = form.Cosine;
            var epsilon = Constant(sign);
            // s Δ/(1 + εc) = √P W with W = -κ c'/(1 + εc)
            var lambda2 = (d1 + epsilon * n1).Tidy() is ConstantExpression { Value.IsZero: true } || d1.Tidy() is ConstantExpression { Value.IsZero: true }
                ? Constant(Rational.Zero)
                : (-form.Kappa * (n1 * d0 - n0 * d1) / (d1 * (d1 + epsilon * n1))).Tidy();
            terms.AddAlgebraic((rest * epsilon).Tidy(),
                x => -form.Kappa * (n1 * d0 - n0 * d1) / ((d1 * x + d0) * (d1 * x + d0 + epsilon * (n1 * x + n0))),
                lambda2);
            return;
        }

        var g = (z / w).Tidy();
        var g2 = (g * g).Tidy();
        var k2 = (k * k).Tidy();
        var alpha = (1 - g2).Tidy();
        var beta = (g2 + k2 * alpha).Tidy();
        if (ratio == Ratio.Less)
        {
            var n = (-g2 / alpha).Tidy();
            terms.Add(rest / alpha, form.Amp, n: n);
            var root = Expression.Sqrt((beta / alpha).Tidy()).Tidy();
            Elementary(-rest * g / Expression.Sqrt((alpha * beta).Tidy()), c => Expression.Atan(root * S(c) / Delta(c)));
            return;
        }

        var m = (k2 * (g2 - 1) / g2).Tidy();
        terms.Add(rest / alpha, form.Amp);
        terms.Add(-rest / alpha, form.Amp, n: m);
        var q = Expression.Sqrt((beta / (g2 - 1)).Tidy()).Tidy();
        var square = (k2 * (g2 - 1)).Tidy();
        Elementary(-rest * g / (2 * alpha * q), c => Expression.Log(
            (g2 - square * (1 - c * c)) * Expression.Pow(Delta(c) + q * S(c), Constant(2))
            / Expression.Pow(g * c * Delta(c) + q * S(c), Constant(2))));
    }

    private static List<RootForm> OneRootAndPair(Polynomial<Rational> P, ReducedRoot reduced, Rational r, Rational b, Rational c, List<Rational> poles)
    {
        var a = P[3];
        int sign = a > 0 ? 1 : -1;
        var square = r * r + b * r + c;
        var s = Expression.Sqrt(Constant(square)).Tidy();
        var k = Expression.Sqrt((Constant(new Rational(1, 2)) - Constant(sign * (2 * r + b) / 4) / s).Tidy()).Tidy();
        Expression Cos(Expression v)
        {
            var d = (Constant(sign) * (v - Constant(r))).Tidy();
            return (s - d) / (s + d);
        }

        var amp = new Amplitude(v => Expression.Acos(Cos(v).Tidy()),
            (t, _) => t is not { } v ? (null, 2) : v == r ? (null, 0) : (Expression.Acos(Cos(Constant(v)).Tidy()), 0));
        var form = new MoebiusForm(P, k, (Constant(sign) / Expression.Sqrt((Constant(Rational.Abs(a)) * s).Tidy())).Tidy(),
            ((s + Constant(sign * r)).Tidy(), Constant(-sign), (s - Constant(sign * r)).Tidy(), Constant(sign)), amp,
            t => t is { } v ? v == r ? Constant(1) : Cos(Constant(v)).Tidy() : Constant(-1),
            $@"\cos\varphi = \frac{{s - d}}{{s + d}},\; d = {LatexFormatter.Format((Constant(sign) * (Expression.Variable("x") - Constant(r))).Tidy())},\; s = {s.ToLatex()},\; k = {k.ToLatex()}");

        List<(Rational? From, Rational? To)[]> components = [[sign > 0 ? (r, null) : (null, r)]];
        return Assemble(components, poles, (_, intervals) =>
        {
            var terms = new Primitive(P, k);
            var one = Constant(1);
            var zero = Constant(0);
            Moebius(terms, form, reduced.L0, one, zero, one, zero, Ratio.NoCosine);
            // x = ((r + σs) + (r - σs) c)/(1 + c)
            Moebius(terms, form, reduced.L1, (Constant(r) + Constant(sign) * s).Tidy(), (Constant(r) - Constant(sign) * s).Tidy(), one, one, Ratio.PlusOne);
            foreach (var (p, coefficient) in reduced.Simple)
            {
                // 1/(x - p) = (1 + c)/(w + zc), w = r + σs - p, z = r - σs - p
                var w = (Constant(r - p) + Constant(sign) * s).Tidy();
                var z = (Constant(r - p) - Constant(sign) * s).Tidy();
                var middle = (r - p) * (r - p) == square;
                var ratio = middle && sign * (r - p) > 0 ? Ratio.NoCosine
                    : middle ? Ratio.NoConstant
                    : sign * (p - r) > 0 ? Ratio.Greater : Ratio.Less;
                Moebius(terms, form, coefficient, one, one, w, z, ratio);
            }

            reduced.AddAlgebraic(terms);
            return new RootForm(intervals, terms, form.Substitution);
        });
    }

    private static List<RootForm> TwoRootsAndPair(Polynomial<Rational> P, ReducedRoot reduced, Rational r1, Rational r2, Rational b, Rational c, List<Rational> poles)
    {
        var a = P[4];
        int sign = a > 0 ? 1 : -1;
        var (v1, v2) = (r1 * r1 + b * r1 + c, r2 * r2 + b * r2 + c);
        var mean = r1 * r2 + b * (r1 + r2) / 2 + c;
        var alpha = Expression.Sqrt(Constant(v1)).Tidy();
        var beta = Expression.Sqrt(Constant(v2)).Tidy();
        var product = Expression.Sqrt(Constant(v1 * v2)).Tidy();
        var k = Expression.Sqrt((Constant(new Rational(1, 2)) + Constant(sign * mean / 2) / product).Tidy()).Tidy();
        Expression Cos(Expression v)
        {
            var near = (alpha * (v - Constant(r2))).Tidy();
            var far = (beta * (Constant(sign) * (v - Constant(r1)))).Tidy();
            return (near - far) / (near + far);
        }

        // at infinity u = 1
        var infinity = ((alpha - sign * beta) / (alpha + sign * beta)).Tidy();
        var amp = new Amplitude(v => Expression.Acos(Cos(v).Tidy()),
            (t, _) => t is { } v
                ? v == r1 ? (null, 0) : v == r2 ? (null, 2) : (Expression.Acos(Cos(Constant(v)).Tidy()), 0)
                : v1 == v2 ? (null, 1) : (Expression.Acos(infinity), 0));
        var form = new MoebiusForm(P, k, (Constant(sign) / Expression.Sqrt((Constant(Rational.Abs(a)) * product).Tidy())).Tidy(),
            (((beta * Constant(sign * r1)) - alpha * Constant(r2)).Tidy(), (alpha - sign * beta).Tidy(),
                (-(beta * Constant(sign * r1)) - alpha * Constant(r2)).Tidy(), (alpha + sign * beta).Tidy()), amp,
            t => t is { } v ? v == r1 ? Constant(1) : v == r2 ? Constant(-1) : Cos(Constant(v)).Tidy() : infinity,
            $@"\cos\varphi = \frac{{\alpha(x - ({Latex(r2)})) - \sigma\beta(x - ({Latex(r1)}))}}{{\alpha(x - ({Latex(r2)})) + \sigma\beta(x - ({Latex(r1)}))}},\; \sigma = {sign},\; \alpha = {alpha.ToLatex()},\; \beta = {beta.ToLatex()},\; k = {k.ToLatex()}");

        List<(Rational? From, Rational? To)[]> components = [sign > 0 ? [(r1, null), (null, r2)] : [(r2, r1)]];
        return Assemble(components, poles, (_, intervals) =>
        {
            var red = reduced.WithoutSquare(P, r1);
            if (intervals.Length == 2 && !red.L1.IsZero)
            {
                return null;
            }

            var terms = new Primitive(P, k);
            var one = Constant(1);
            var zero = Constant(0);
            Moebius(terms, form, red.L0, one, zero, one, zero, Ratio.NoCosine);

            // x = (u₀ + v₀c)/(w₀ + z₀c)
            var (w0, z0) = ((beta - sign * alpha).Tidy(), (beta + sign * alpha).Tidy());
            var (u0, x1) = ((beta * Constant(r1) - sign * alpha * Constant(r2)).Tidy(), (beta * Constant(r1) + sign * alpha * Constant(r2)).Tidy());
            Moebius(terms, form, red.L1, u0, x1, w0, z0,
                v1 == v2 ? sign > 0 ? Ratio.NoConstant : Ratio.NoCosine : sign > 0 ? Ratio.Greater : Ratio.Less);

            foreach (var (p, coefficient) in red.Simple)
            {
                // 1/(x - p) = (w₀ + z₀c)/(U + Vc), U = β(r₁ - p) - σα(r₂ - p), V = β(r₁ - p) + σα(r₂ - p)
                var U = (u0 - Constant(p) * w0).Tidy();
                var V = (x1 - Constant(p) * z0).Tidy();
                var equal = v2 * (r1 - p) * (r1 - p) == v1 * (r2 - p) * (r2 - p);
                var same = sign * (r1 - p).Numerator.Sign * (r2 - p).Numerator.Sign > 0;
                var ratio = p == r1 ? Ratio.MinusOne : p == r2 ? Ratio.PlusOne
                    : equal && same ? Ratio.NoConstant
                    : equal ? Ratio.NoCosine
                    : Horner(P, p) > 0 ? Ratio.Greater : Ratio.Less;
                Moebius(terms, form, coefficient, w0, z0, U, V, ratio);
            }

            red.AddAlgebraic(terms);
            return new RootForm(intervals, terms, form.Substitution);
        });
    }

    /// <summary>
    /// Two complex pairs, $a \gt 0$: $\frac{dx}{\sqrt P} = \lambda\frac{dt}{R}$, $R = \sqrt{(t^2 + \mu)(t^2 + \nu)}$, $\mu \lt \nu$, with $t = q\tan\varphi$, $q^2 = \mu$,
    /// $\frac{dt}{R} = \frac{d\varphi}{\sqrt\nu\,\Delta}$, $k^2 = 1 - \frac{\mu}{\nu}$ (or $x = \sqrt r\tan\frac\varphi2$ for $a(x^4 + ex^2 + r^2)$ with $|e| \lt 2r$).
    /// </summary>
    /// <remarks>
    /// <para><b>The substitutions.</b> $P = aq_1q_2$, $q_i = x^2 + b_ix + c_i$. For $b_1 = b_2 = b$ put $t = x + \frac b2$, $q_i = t^2 + \mu_i$.
    /// Otherwise take $b_1 \gt b_2$ and the real roots $\alpha \lt \beta$ of $(b_1 - b_2)z^2 + 2(c_1 - c_2)z + b_2c_1 - b_1c_2$; then $x = \frac{\alpha + \beta t}{1 + t}$
    /// gives $q_i(x)(1 + t)^2 = q_i(\beta)(t^2 + \mu_i)$ with $\mu_i = \frac{q_i(\alpha)}{q_i(\beta)}$ and $\mu_1 \lt \mu_2$ (the roots of the $q_i$ lie on the circle
    /// with diameter $[\alpha, \beta]$, and $\sqrt{\mu_i}$ is the ratio of their distances to its ends). As a function of $x$ the angle of the point
    /// $(q(\beta - x), x - \alpha)$, which moves on a line past the origin, is continuous on the whole line, so there is no branch point, and
    /// $\int_{-\infty}^{\infty}\frac{dx}{\sqrt P}$ is one period $2K$.</para>
    /// <para><b>A pole $\frac{1}{t - \tau}$.</b> $\frac{1}{t - \tau} = \frac{t}{t^2 - \tau^2} + \frac{\tau}{t^2 - \tau^2}$. The first part is elementary in $t^2$; the second is
    /// $\Pi(n)$ with $n = 1 + \frac{\mu}{\tau^2} \gt 1$, which the reciprocal relation turns into $\Pi(m)$, $m = \frac{k^2}{n}$, and a logarithm. Together
    /// $\int\frac{dt}{(t - \tau)R} = -\frac{1}{\tau\sqrt\nu}\left(F - \frac{\mu}{\tau^2 + \mu}\Pi(m)\right) + \frac{1}{2w}\ln\frac{(\Delta\cos\varphi - \eta\sin\varphi)^2}{E\,D}$
    /// with $w = R(\tau)$, $\eta = \frac{\mu w}{\tau(\tau^2 + \mu)\sqrt\nu}$, $E = \mu(\nu + \tau^2)\sin^2\varphi + \nu(\tau^2 + \mu)\cos^2\varphi$ and
    /// $D = 2w^2\cos^2\varphi + (\mu\sin^2\varphi - \tau^2\cos^2\varphi)(2\tau^2 + \mu + \nu) + 2wq\sqrt{\mu\sin^2\varphi + \nu\cos^2\varphi}$: singular only at $t = \tau$.
    /// For $\tau = 0$ only the logarithm $\frac{1}{2q\sqrt\nu}\ln\frac{\mu\sin^2\varphi}{2\mu\nu\cos^2\varphi + (\mu + \nu)\mu\sin^2\varphi + 2\mu\sqrt\nu\sqrt{\mu\sin^2\varphi + \nu\cos^2\varphi}}$ remains.
    /// Also $\int\frac{t\,dt}{R} = \ln\left(\sqrt{t^2 + \mu} + \sqrt{t^2 + \nu}\right)$ and $\int\frac{t^2\,dt}{R} = -\sqrt\nu\,E + \frac{tR}{t^2 + \mu}$.</para>
    /// </remarks>
    private sealed record PairsForm(
        Expression Mu,
        Expression Nu,
        Expression Q,
        Func<Expression, Expression> T,
        Func<Expression, (Expression Cos, Expression Sin)> Angle,
        Func<int, (Expression Cos, Expression Sin)> AtInfinity,
        Amplitude Amp)
    {
        public Expression Modulus => Expression.Sqrt((1 - Mu / Nu).Tidy()).Tidy();

        private void Elementary(Primitive terms, Expression coefficient, Func<Expression, Expression, Expression> h) => terms.AddElementary(coefficient,
            x => { var (c, s) = Angle(x); return h(c, s); },
            (t, side) => { var (c, s) = t is { } v ? Angle(Constant(v)) : AtInfinity(side); return h(c.Tidy(), s.Tidy()).Tidy(); });

        // coefficient ∫ dt/R
        public void First(Primitive terms, Expression coefficient) => terms.Add(coefficient / Expression.Sqrt(Nu), Amp);

        // coefficient ∫ t dt/R; diverges at t = ∞
        public void Linear(Primitive terms, Expression coefficient) => terms.AddElementary(coefficient,
            x => Expression.Log(Expression.Sqrt(Expression.Pow(T(x), Constant(2)) + Mu) + Expression.Sqrt(Expression.Pow(T(x), Constant(2)) + Nu)),
            (t, _) => t is { } v
                ? Expression.Log(Expression.Sqrt(Expression.Pow(T(Constant(v)), Constant(2)) + Mu) + Expression.Sqrt(Expression.Pow(T(Constant(v)), Constant(2)) + Nu)).Tidy()
                : null);

        // coefficient ∫ dt/((t - τ)R), τ² = τ·τ
        public void Pole(Primitive terms, Expression coefficient, Expression tau)
        {
            coefficient = coefficient.Tidy();
            var (mu, nu, q) = (Mu, Nu, Q);
            var k = Modulus;
            Expression Squared(Expression e) => Expression.Pow(e, Constant(2));
            Expression Delta(Expression s) => Expression.Sqrt(1 - Squared(k) * Squared(s));
            Expression Middle(Expression c, Expression s) => Expression.Sqrt(mu * Squared(s) + nu * Squared(c));
            var rootNu = Expression.Sqrt(nu);
            if (tau is ConstantExpression { Value.IsZero: true })
            {
                Elementary(terms, coefficient / (2 * q * rootNu), (c, s) => Expression.Log(
                    mu * Squared(s) / (2 * mu * nu * Squared(c) + (mu + nu) * mu * Squared(s) + 2 * mu * rootNu * Middle(c, s))));
                return;
            }

            var tau2 = (tau * tau).Tidy();
            var w = Expression.Sqrt(((tau2 + mu) * (tau2 + nu)).Tidy()).Tidy();
            var m = ((1 - mu / nu) * tau2 / (tau2 + mu)).Tidy();
            var eta = (mu * w / (tau * (tau2 + mu) * rootNu)).Tidy();
            var scale = (-coefficient / (tau * rootNu)).Tidy();
            terms.Add(scale, Amp);
            terms.Add(-scale * mu / (tau2 + mu), Amp, n: m);
            Elementary(terms, coefficient / (2 * w), (c, s) => Expression.Log(
                Squared(Delta(s) * c - eta * s)
                / ((mu * (nu + tau2) * Squared(s) + nu * (tau2 + mu) * Squared(c))
                    * (2 * Squared(w) * Squared(c) + (mu * Squared(s) - tau2 * Squared(c)) * (2 * tau2 + mu + nu) + 2 * w * q * Middle(c, s)))));
        }

        public string Latex => $@"\mu = {Mu.ToLatex()},\; \nu = {Nu.ToLatex()},\; k = {Modulus.ToLatex()}";
    }

    private static List<RootForm> TwoPairs(Polynomial<Rational> P, ReducedRoot reduced, List<Polynomial<Rational>> factors,
        List<(Rational B, Rational C)> quadratics, List<Rational> poles)
    {
        var a = P[4];
        var (e, g) = (P[2] / a, P[0] / a);
        var even = P[3].IsZero && P[1].IsZero;
        if (even && e * e - 4 * g < 0)
        {
            return Symmetric(P, reduced, e, g);
        }

        if (quadratics is [var first, var second])
        {
            // q1 has the larger linear coefficient, or for equal ones the smaller constant
            var (q1, q2) = first.B > second.B || first.B == second.B && first.C < second.C ? (first, second) : (second, first);
            return q1.B == q2.B
                ? Shifted(P, reduced, q1.B / 2, Constant(q1.C - q1.B * q1.B / 4), Constant(q2.C - q2.B * q2.B / 4), poles)
                : Unequal(P, reduced, q1, q2, poles);
        }

        if (even && factors is [{ Degree: 4 }] && g > 0 && e > 0)
        {
            // x⁴ + ex² + g = (x² + s₁)(x² + s₂) with irrational s₁ < s₂
            var rootD = Expression.Sqrt(Constant(e * e - 4 * g));
            return Shifted(P, reduced, Rational.Zero, ((Constant(e) - rootD) / Constant(2)).Tidy(), ((Constant(e) + rootD) / Constant(2)).Tidy(), poles);
        }

        return [];
    }

    // the whole line cut at the poles
    private static List<RootForm> OnTheLine(List<Rational> poles, Func<(Rational? From, Rational? To)[], RootForm?> build) =>
        Assemble([[(null, null)]], poles, (_, intervals) => build(intervals));

    // two pairs with a common linear coefficient 2h: (t² + μ)(t² + ν), t = x + h
    private static List<RootForm> Shifted(Polynomial<Rational> P, ReducedRoot reduced, Rational h, Expression mu, Expression nu, List<Rational> poles)
    {
        var a = P[4];
        var q = Expression.Sqrt(mu).Tidy();
        Expression T(Expression v) => (v + Constant(h)).Tidy();
        var amp = new Amplitude(v => Expression.Atan(((v + Constant(h)) / q).Tidy()),
            (at, side) => at is { } v ? Angle(Expression.Atan(((Constant(v) + Constant(h)) / q).Tidy())) : (null, side));
        var form = new PairsForm(mu, nu, q, T,
            v =>
            {
                var t = T(v);
                var norm = Expression.Sqrt(Expression.Pow(t, Constant(2)) + mu);
                return (q / norm, t / norm);
            },
            side => (Constant(0), Constant(side)), amp);
        var lambda = (1 / Expression.Sqrt(Constant(a))).Tidy();

        return OnTheLine(poles, intervals =>
        {
            var terms = new Primitive(P, form.Modulus);
            // x² = t² - 2hx - h²
            var x1 = reduced.L1 - 2 * h * reduced.L2;
            var constant = reduced.L0 - h * h * reduced.L2;
            form.First(terms, lambda * Constant(constant - h * x1));
            if (!x1.IsZero)
            {
                form.Linear(terms, lambda * Constant(x1));
            }

            if (!reduced.L2.IsZero)
            {
                terms.Add(-lambda * Constant(reduced.L2) * Expression.Sqrt(nu), amp, second: true);
                // t R/(t² + μ) = √P t/(√a (t² + μ))
                var w = (lambda * Constant(reduced.L2) * lambda).Tidy();
                terms.AddAlgebraic(w, v => T(v) / (Expression.Pow(T(v), Constant(2)) + mu), Constant(-h));
            }

            foreach (var (p, c) in reduced.Simple)
            {
                form.Pole(terms, lambda * Constant(c), Constant(p + h));
            }

            reduced.AddAlgebraic(terms);
            return new RootForm(intervals, terms, $@"t = {T(Expression.Variable("x")).ToLatex()} = {q.ToLatex()}\tan\varphi,\; {form.Latex}")
            {
                WholeLine = terms.OnlyFirstKind ? (2 * lambda * Constant(constant) / Expression.Sqrt(nu) * Expression.Function("elliptick", form.Modulus)).Tidy() : null,
            };
        });
    }

    // two pairs x² + b x + c with b1 > b2; α, β = m ∓ s with s² rational, and everything is computed in ℚ(s)
    private static List<RootForm> Unequal(Polynomial<Rational> P, ReducedRoot reduced, (Rational B, Rational C) q1, (Rational B, Rational C) q2, List<Rational> poles)
    {
        var a = P[4];
        var d = q1.B - q2.B;
        var m = (q2.C - q1.C) / d;
        var square = ((q1.C - q2.C) * (q1.C - q2.C) - d * (q2.B * q1.C - q1.B * q2.C)) / (d * d);
        var s = Expression.Sqrt(Constant(square)).Tidy();
        Expression In((Rational U, Rational V) z) => (Constant(z.U) + Constant(z.V) * s).Tidy();
        (Rational U, Rational V) Times((Rational U, Rational V) y, (Rational U, Rational V) z) => (y.U * z.U + y.V * z.V * square, y.U * z.V + y.V * z.U);
        (Rational U, Rational V) Over((Rational U, Rational V) y, (Rational U, Rational V) z)
        {
            var norm = z.U * z.U - z.V * z.V * square;
            var (u, v) = Times(y, (z.U, -z.V));
            return (u / norm, v / norm);
        }

        // q(m ± s)
        (Rational U, Rational V) At((Rational B, Rational C) q, int sign) => (m * m + q.B * m + q.C + square, sign * (2 * m + q.B));
        var mu = Over(At(q1, -1), At(q1, 1));
        var nu = Over(At(q2, -1), At(q2, 1));
        var q = Expression.Sqrt(In(mu)).Tidy();
        var product = Times(At(q1, 1), At(q2, 1));
        // dx/√P = λ dt/R
        var lambda = (2 * s / Expression.Sqrt(In((a * product.U, a * product.V)))).Tidy();
        var offset = Expression.Atan(q).Tidy();
        // α + μβ
        var (u1, v1) = Times(mu, (m, 1));
        var shift = In((m + u1, v1 - 1));
        var slope = In((1 + mu.U, mu.V));
        var width = (q * (2 * s)).Tidy();
        Expression Phi(Expression v) => offset + Expression.Atan(((v * slope - shift) / width).Tidy());
        var quarter = (Expression.Pi / 2).Tidy();
        var (alpha, beta) = (In((m, -1)), In((m, 1)));
        var amp = new Amplitude(Phi,
            (at, side) => at is { } v ? Angle(Phi(Constant(v)).Tidy()) : ((offset + side * quarter).Tidy(), 0));
        var one = Expression.Sqrt((1 + In(mu)).Tidy());
        var form = new PairsForm(In(mu), In(nu), q,
            v => (v - alpha) / (beta - v),
            v =>
            {
                var c = q * (beta - v);
                var sine = v - alpha;
                var norm = Expression.Sqrt(Expression.Pow(c, Constant(2)) + Expression.Pow(sine, Constant(2)));
                return (c / norm, sine / norm);
            },
            side => ((-side * q / one).Tidy(), (side / one).Tidy()), amp);

        return OnTheLine(poles, intervals =>
        {
            var terms = new Primitive(P, form.Modulus);
            // x = β + (α - β)/(1 + t)
            form.First(terms, lambda * (Constant(reduced.L0) + Constant(reduced.L1) * beta));
            if (!reduced.L1.IsZero)
            {
                form.Pole(terms, lambda * Constant(reduced.L1) * (alpha - beta), Constant(-1));
            }

            if (!reduced.L2.IsZero)
            {
                // x² = β² + 2β(α - β)/(1 + t) + (α - β)²/(1 + t)², and with R² = (t² + μ)(t² + ν), J = ∫ dt/((t + 1)R):
                // ∫ dt/((t + 1)² R) = -(R/(t + 1) - (2 + μ + ν) J + ∫ dt/R - ∫ t² dt/R)/((1 + μ)(1 + ν))
                var square2 = lambda * Constant(reduced.L2);
                form.First(terms, square2 * Expression.Pow(beta, Constant(2)));
                form.Pole(terms, square2 * 2 * beta * (alpha - beta), Constant(-1));
                var factor = (-square2 * Expression.Pow(alpha - beta, Constant(2)) / ((1 + In(mu)) * (1 + In(nu)))).Tidy();
                form.First(terms, factor);
                form.Pole(terms, -factor * (2 + In(mu) + In(nu)), Constant(-1));
                terms.Add(factor * Expression.Sqrt(In(nu)), amp, second: true);
                // R/(t + 1) - t R/(t² + μ) = √P W(x)
                var constant = (Expression.Pow(alpha, Constant(2)) + In(mu) * Expression.Pow(beta, Constant(2))).Tidy();
                terms.AddAlgebraic(factor,
                    v => lambda * (shift - slope * v) / (slope * Expression.Pow(v, Constant(2)) - 2 * shift * v + constant),
                    (-lambda * shift / slope).Tidy());
            }

            foreach (var (p, c) in reduced.Simple)
            {
                var near = (alpha - Constant(p)).Tidy();
                var far = (beta - Constant(p)).Tidy();
                if (far is ConstantExpression { Value.IsZero: true })
                {
                    // 1/(x - β) = (1 + t)/(α - β)
                    form.First(terms, lambda * Constant(c) / (alpha - beta));
                    form.Linear(terms, lambda * Constant(c) / (alpha - beta));
                    continue;
                }

                // 1/(x - p) = (1 + (1 + τ)/(t - τ))/(β - p), τ = (p - α)/(β - p)
                var tau = (-near / far).Tidy();
                form.First(terms, lambda * Constant(c) / far);
                form.Pole(terms, lambda * Constant(c) * (1 + tau) / far, tau);
            }

            reduced.AddAlgebraic(terms);
            return new RootForm(intervals, terms, $@"\varphi = {Phi(Expression.Variable("x")).ToLatex()},\; {form.Latex}")
            {
                // one period of the integrand in φ
                WholeLine = terms.OnlyFirstKind
                    ? (2 * lambda * Constant(reduced.L0 + reduced.L1 * m) / Expression.Sqrt(In(nu)) * Expression.Function("elliptick", form.Modulus)
                        + 2 * lambda * Constant(reduced.L1) * s / Expression.Sqrt(In(nu)) * Expression.Function("elliptick", form.Modulus)).Tidy()
                    : null,
            };
        });
    }

    // a (x⁴ + ex² + r²) with |e| < 2r: x = √r tan(φ/2); poles are not reduced
    private static List<RootForm> Symmetric(Polynomial<Rational> P, ReducedRoot reduced, Rational e, Rational g)
    {
        if (reduced.Simple.Values.Any(c => !c.IsZero))
        {
            return [];
        }

        var a = P[4];
        var r = Expression.Sqrt(Constant(g)).Tidy();
        var root = Expression.Sqrt(r).Tidy();
        var k = Expression.Sqrt((Constant(new Rational(1, 2)) - Constant(e / 4) / r).Tidy()).Tidy();
        var kappa = (1 / (2 * Expression.Sqrt((Constant(a) * r).Tidy()))).Tidy();
        Expression Phi(Expression v) => 2 * Expression.Atan((v / root).Tidy());
        var amp = new Amplitude(Phi, (at, side) => at is { } v ? Angle(Phi(Constant(v)).Tidy()) : (null, 2 * side));

        var terms = new Primitive(P, k);
        // x² = r (1 - cos φ)/(1 + cos φ), ∫ x² = κ r (F - 2E) + 2κ r tan(φ/2) Δ
        terms.Add(kappa * (Constant(reduced.L0) + Constant(reduced.L2) * r), amp);
        terms.Add(-2 * kappa * Constant(reduced.L2) * r, amp, second: true);
        if (!reduced.L2.IsZero)
        {
            // tan(φ/2) Δ = √P x/(√r √a (x² + r))
            terms.AddAlgebraic(2 * kappa * r * Constant(reduced.L2) / (root * Expression.Sqrt(Constant(a))),
                v => v / (Expression.Pow(v, Constant(2)) + r), Constant(0));
        }

        if (!reduced.L1.IsZero)
        {
            Expression Log(Expression v) => Expression.Log(2 * Expression.Pow(v, Constant(2)) + Constant(e)
                + 2 * Expression.Sqrt(Expression.Pow(v, Constant(4)) + Constant(e) * Expression.Pow(v, Constant(2)) + Constant(g)));
            terms.AddElementary(Constant(reduced.L1) / (2 * Expression.Sqrt(Constant(a))), Log,
                (t, _) => t is { } v ? Log(Constant(v)).Tidy() : null);
        }

        reduced.AddAlgebraic(terms);
        return [new RootForm([(null, null)], terms, $@"x = {root.ToLatex()}\tan\frac\varphi2,\; k = {k.ToLatex()}")];
    }
}
