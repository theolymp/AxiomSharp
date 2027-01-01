using AxiomSharp.Core.Expressions;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// $\int\frac{A(x)}{\sqrt{P(x)}}\,dx$ with a polynomial $A$ and a square-free $P$ of degree 3 or 4: elementary or not.
/// </summary>
/// <remarks>
/// <para>$\frac{d}{dx}\left(x^m\sqrt P\right) = \frac{m x^{m-1}P + \frac12 x^m P'}{\sqrt P}$ has degree $m + n - 1$ in the numerator ($n = \deg P$), with the leading
/// coefficient $(m + \frac n2)$ times that of $P$. Subtracting these lowers $A$ to a remainder $R$ of degree at most $n - 2$:
/// $\int\frac{A}{\sqrt P} = S\sqrt P + \int\frac{R}{\sqrt P}$ with a polynomial $S$.</para>
/// <para>On the curve $y^2 = P$ (genus 1) $\frac{dx}{y}$ has no poles, and for $n = 3$ also $\frac{x\,dx}{y}$ has no residues. An elementary integral of such a differential
/// would have no logarithms (they bring residues), so it would be an algebraic function and the differential exact. But $\frac{dx}{y}$ and $\frac{x\,dx}{y}$ are
/// independent modulo exact differentials. So for $n = 3$ the integral is elementary exactly when $R = 0$. For $n = 4$, $\frac{x\,dx}{y}$ and $\frac{x^2\,dx}{y}$
/// have residues at the two points at infinity ($\int\frac{x\,dx}{\sqrt{x^4 + 1}}$ is elementary); a constant $R \ne 0$ is not.</para>
/// </remarks>
internal static class EllipticIntegrals
{
    public static RischResult? Decide(Expression f, string x)
    {
        static IEnumerable<Expression> All(Expression e) => e.GetChildren().SelectMany(All).Prepend(e);
        static bool Half(Expression e) => e is ConstantExpression { Value.Denominator: var d } && d == 2;
        var radicand = All(f).OfType<PowerExpression>().FirstOrDefault(e => Half(e.Exponent) && e.Base.DependsOn(x))?.Base;
        if (radicand is null || !RationalFunctions.TryParse(radicand, x, out var pn, out var pd) || pd.Degree != 0 || pn.Degree is not (3 or 4))
        {
            return null;
        }

        var P = pn.Scale(1 / pd[0]);
        if (PolyMath.Gcd(P, P.Derivative()).Degree > 0)
        {
            return null;
        }

        int k = 0;
        Expression rest = Expression.Constant(Rational.One);
        bool Contains(Expression e) => All(e).Any(d => d.Equals(radicand));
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
        if (!Walk(f, 1) || k != -1)
        {
            return null;
        }

        if (!RationalFunctions.TryParse(rest.Tidy(), x, out var an, out var ad))
        {
            return null;
        }

        var quartic = P.Degree == 4 ? P.RationalRoots() : [];
        if (ad.Degree > 0 && PolyMath.Gcd(ad, P).Degree > 0)
        {
            return BranchPoles(an, ad, P, f, x);
        }

        if (quartic is [var r, ..] && ad.Degree > 0)
        {
            return Quartic(rest.Tidy(), P, r, f, x);
        }

        if (P.Degree == 4 && quartic is [] && ad.Degree > 0)
        {
            return PointQuartic(rest.Tidy(), P, f, x);
        }

        if (ad.Degree > 0 && P.Degree == 3 && PolyMath.Gcd(ad, P).Degree == 0 && PolyMath.Gcd(ad, ad.Derivative()).Degree > 0)
        {
            return Hermite(an, ad, P, f, x);
        }

        if (ad.Degree > 0)
        {
            return P.Degree == 3 ? ThirdKind(an, ad, P, f, x) : null;
        }

        var A = an.Scale(1 / ad[0]);

        int n = P.Degree;
        (var S, A) = Reduce(A, P);
        var root = Expression.Sqrt(P.ToExpression(Expression.Variable(x)));
        if (A.IsZero)
        {
            var F = (S.ToExpression(Expression.Variable(x)) * root).Tidy();
            return Antiderivatives.Verify(F, f, x) ? new RischResult(RischOutcome.Elementary, F, "Elementary: an algebraic antiderivative.") : null;
        }
        if (n == 3 || A.Degree == 0)
        {
            Steps.AddFormula("Reduction to an elliptic integral", $"\\int {f.ToLatex()}\\,dx = {(S.ToExpression(Expression.Variable(x)) * root).Tidy().ToLatex()} + \\int\\frac{{{A.ToExpression(Expression.Variable(x)).ToLatex()}}}{{{root.ToLatex()}}}\\,dx");
            return new RischResult(RischOutcome.NotElementary, null, "An elliptic integral: the remainder after the reduction is a non-zero differential of the first or second kind.");
        }
        return quartic is [var r4, ..] ? Quartic(rest.Tidy(), P, r4, f, x) : P.Degree == 4 ? PointQuartic(rest.Tidy(), P, f, x) : null;
    }

    /// <summary>
    /// Poles at branch points, $\int\frac{A}{B\sqrt P}\,dx$ with $G = \gcd(B, P)$: at a root of $P$ the integrand has no residue, so these poles are of the second kind.
    /// With $P = GH$, $B = G^kU$ and $\gcd(U, G) = 1$, $\left(\frac{S\sqrt P}{G^k}\right)' = \frac{S'GH + \frac12 SP' - kSG'H}{G^k\sqrt P}$ is $\equiv \left(\frac12 - k\right)SG'H \pmod G$
    /// in the numerator, so $S \equiv \frac{A}{(\frac12 - k)UG'H} \pmod G$ lowers $k$ by one. At the end $B$ is prime to $P$ and the other cases apply.
    /// </summary>
    static RischResult? BranchPoles(Polynomial<Rational> A, Polynomial<Rational> B, Polynomial<Rational> P, Expression f, string x)
    {
        var v = Expression.Variable(x);
        var root = Expression.Sqrt(P.ToExpression(v));
        Expression T = Expression.Constant(Rational.Zero);
        for (int guard = 0; guard < 64; guard++)
        {
            var G = PolyMath.Gcd(B, P);
            if (G.Degree <= 0)
            {
                break;
            }

            int k = 0;
            var U = B;
            for (var (q, r) = U.DivRem(G); r.IsZero; (q, r) = U.DivRem(G)) { U = q; k++; }
            var common = PolyMath.Gcd(U, G);
            if (common.Degree > 0)
            {
                G /= common;
            }

            G = G.Scale(1 / G[G.Degree]);
            U = B;
            for (int j = 0; j < k; j++)
            {
                U /= G;
            }

            var H = P / G;
            var (g, s, _) = PolyMath.ExtendedGcd((U * G.Derivative() * H).Scale(new Rational(1, 2) - k).DivRem(G).Remainder, G);
            if (g.Degree != 0)
            {
                return null;
            }

            var S = (A * s.Scale(1 / g[0])).DivRem(G).Remainder;
            var N = S.Derivative() * G * H + (S * P.Derivative()).Scale(new Rational(1, 2)) - (S * G.Derivative() * H).Scale(k);
            var (reduced, rest) = (A - N * U).DivRem(G);
            if (!rest.IsZero)
            {
                return null;
            }

            (A, B) = (reduced, B / G);
            T += S.ToExpression(v) * root / Power(G, k).ToExpression(v);
        }
        var g2 = (A.ToExpression(v) / (B.ToExpression(v) * root)).Tidy();
        Steps.Add("Poles at branch points have no residue: they are removed by derivatives of $S\\sqrt P/G^k$.");
        var found = A.IsZero ? new RischResult(RischOutcome.Elementary, Expression.Constant(Rational.Zero), "Only the reduced part is left.") : Decide(g2, x);
        if (found is null)
        {
            return null;
        }

        if (found.Outcome != RischOutcome.Elementary)
        {
            return found;
        }

        var F = (found.Antiderivative! + T).Tidy();
        return Antiderivatives.Verify(F, f, x) ? found with { Antiderivative = F } : null;
    }

    /// <summary>
    /// Poles of higher order, $\int\frac{A}{U V^m\sqrt P}\,dx$ with a square-free $V$ prime to $UP$ and $m \ge 2$: since
    /// $\left(\frac{S\sqrt P}{V^{m-1}}\right)' = \frac{(S'P + \frac12 SP')V - (m-1)SV'P}{V^m\sqrt P}$, choosing $S \equiv -\frac{A}{(m-1)UV'P} \pmod V$
    /// makes the difference divisible by $V$ and lowers $m$ by one (Hermite reduction on the curve). At the end the poles are simple.
    /// </summary>
    static Polynomial<Rational> Power(Polynomial<Rational> p, int m) => m == 0 ? Polynomial.Of([Rational.One]) : p * Power(p, m - 1);

    static RischResult? Hermite(Polynomial<Rational> A, Polynomial<Rational> B, Polynomial<Rational> P, Expression f, string x)
    {
        var v = Expression.Variable(x);
        var root = Expression.Sqrt(P.ToExpression(v));
        Expression algebraic = Expression.Constant(Rational.Zero);
        while (PolyMath.SquarefreeDecomposition(B).Where(p => p.Factor.Degree > 0).MaxBy(p => p.Multiplicity) is { Multiplicity: >= 2 and var m } top)
        {
            var V = top.Factor;
            var U = B / Power(V, m);
            var (g, s, _) = PolyMath.ExtendedGcd((U * V.Derivative() * P).Scale(m - 1) % V, V);
            var S = ((-A * s).Scale(1 / g[0])) % V;
            var d = ((S.Derivative() * P + (S * P.Derivative()).Scale(new Rational(1, 2))) * V - (S * V.Derivative() * P).Scale(m - 1)) * U;
            algebraic += S.ToExpression(v) * root / Power(V, m - 1).ToExpression(v);
            (A, var remainder) = (A - d).DivRem(V);
            if (!remainder.IsZero)
            {
                return null;
            }

            B /= V;
        }
        algebraic = algebraic.Tidy();
        Steps.AddFormula("Hermite reduction of the poles of higher order", $"\\int {f.ToLatex()}\\,dx = {algebraic.ToLatex()} + \\int\\frac{{{A.ToExpression(v).ToLatex()}}}{{{(B.ToExpression(v) * root).ToLatex()}}}\\,dx");
        if (Decide((A.ToExpression(v) / (B.ToExpression(v) * root)).Tidy(), x) is not { } found)
        {
            return null;
        }

        if (found.Outcome != RischOutcome.Elementary)
        {
            return found;
        }

        var F = (algebraic + found.Antiderivative!).Tidy();
        return Antiderivatives.Verify(F, f, x) ? found with { Antiderivative = F } : null;
    }

    /// <summary>
    /// $\int\frac{A(x)}{B(x)\sqrt{P(x)}}\,dx$ with $\deg P = 3$ and a square-free $B$ whose roots $a_i$ are rational and no roots of $P$: the residues decide.
    /// </summary>
    /// <remarks>
    /// The differential has simple poles at the points $(a_i, \pm\sqrt{P(a_i)})$ with residues $\pm\frac{c_i}{\sqrt{P(a_i)}}$, $c_i = \frac{A(a_i)}{B'(a_i)}$; the rest of it
    /// (first and second kind) has none. Write $P(a_i) = d\,t_i^2$ with a common $d$ for those $a_i$ whose values differ by rational squares; on the curve
    /// $d\,Y^2 = P(x)$ (isomorphic to $y^2 = P$ over $\mathbb Q(\sqrt d)$) the points $Q_i = (a_i, t_i)$ are rational. An elementary integral is $v_0 + \sum_j r_j\ln v_j$,
    /// so a multiple of the residue divisor $\sum_i \frac{c_i}{t_i}\left(Q_i - (-Q_i)\right)$ must be the divisor of a function: with integers $m_i \propto \frac{c_i}{t_i}$
    /// the sum $\sum_i m_i Q_i$ must be a point of finite order. Over $\mathbb Q$ that order is at most 12, so testing $k\cdot S$ for $k \le 12$ decides it.
    /// Square classes are linearly independent over $\mathbb Q$, so each class is tested on its own, and one of infinite order suffices. A point of finite order is the pseudo-elliptic case (for example
    /// $\int\frac{dx}{x\sqrt{x^3 + 1}}$): not decided here.
    /// </remarks>
    static RischResult? ThirdKind(Polynomial<Rational> A, Polynomial<Rational> B, Polynomial<Rational> P, Expression f, string x)
    {
        if (PolyMath.Gcd(B, B.Derivative()).Degree > 0 || PolyMath.Gcd(B, P).Degree > 0)
        {
            return null;
        }

        var roots = B.RationalRoots();
        var classes = new List<(Rational D, List<(Rational A, Rational T, Rational C)> Points)>();
        var chords = new List<(Rational D, Polynomial<Rational> Line, Rational C)>();
        if (roots.Count != B.Degree)
        {
            foreach (var factor in PolynomialRoots.Factor(B.Coefficients).Factors)
            {
                if (factor.Factor.Degree == 1)
                {
                    continue;
                }

                if ((factor.Factor.Degree == 2 ? Trace(A, B, P, factor.Factor, classes, chords) : TraceField(A, B, P, factor.Factor, classes, chords)) is false)
                {
                    return null;
                }
            }
        }
        foreach (var a in roots)
        {
            var c = A.Evaluate(a) / B.Derivative().Evaluate(a);
            if (c.IsZero)
            {
                continue;
            }

            var value = P.Evaluate(a);
            var group = classes.FirstOrDefault(g => Root(value / g.D) is not null);
            if (group.Points is null)
            {
                classes.Add(group = (value, []));
            }

            var t = Root(value / group.D)!.Value;
            group.Points.Add((a, t, c / t));
        }
        bool infinite = false;
        foreach (var (d, points) in classes)
        {
            var f3 = P.Scale(1 / d);
            var lcm = points.Aggregate(BigInteger.One, (l, p) => l * p.C.Denominator / BigInteger.GreatestCommonDivisor(l, p.C.Denominator));
            (Rational X, Rational Y)? sum = null;
            // heights grow with the square of the multiplier: large weights are left open
            if (points.Any(p => BigInteger.Abs((p.C * lcm).Numerator) > 100))
            {
                return null;
            }

            foreach (var (a, t, c) in points)
            {
                sum = Add(f3, sum, Times(f3, (c * lcm).Numerator, (a, t)));
            }

            infinite |= !Finite(f3, sum);
        }
        if (!infinite)
        {
            return Pseudo(A, B, P, classes, chords, f, x);
        }

        Steps.Add("Third kind: a multiple of the residue divisor is no divisor of a function: the point $\\sum_i m_i Q_i$ has infinite order.");
        return new RischResult(RischOutcome.NotElementary, null, "An elliptic integral of the third kind: the poles are no points of finite order on the curve.");
    }

    /// <summary>
    /// Poles at the conjugate roots $\alpha, \bar\alpha \in \mathbb Q(\sqrt D)$ of a quadratic factor $g$ of $B$: with $P(\alpha) = d\,t^2$, $d \in \mathbb Q$, $t \in \mathbb Q(\sqrt D)$
    /// ($d$ from the norm: $2d\,t_0^2 = u \pm \sqrt{u^2 - Dv^2}$ for $P(\alpha) = u + v\sqrt D$) and a rational ratio $\frac{c(\alpha)}{t(\alpha)}$, the two points $Q_\alpha, Q_{\bar\alpha}$ on
    /// $dY^2 = P$ enter the residue divisor with the same weight, so only their sum counts. It is rational: the chord through them has the rational slope
    /// $\lambda = 2t_1$ (with $\alpha = a_0 + \frac12\sqrt D$, $t = t_0 + t_1\sqrt D$) and meets the curve a third time at a rational point $R$, and $Q_\alpha + Q_{\bar\alpha} = -R$.
    /// Returns false when a condition fails (the case is then left open).
    /// </summary>
    static bool Trace(Polynomial<Rational> A, Polynomial<Rational> B, Polynomial<Rational> P, Polynomial<Rational> g,
        List<(Rational D, List<(Rational A, Rational T, Rational C)> Points)> classes, List<(Rational D, Polynomial<Rational> Line, Rational C)> chords)
    {
        var (p, q) = (g[1] / g[2], g[0] / g[2]);
        var D = p * p - 4 * q;
        (Rational, Rational) alpha = (-p / 2, new Rational(1, 2));
        (Rational, Rational) Mul((Rational, Rational) a, (Rational, Rational) b) => (a.Item1 * b.Item1 + D * a.Item2 * b.Item2, a.Item1 * b.Item2 + a.Item2 * b.Item1);
        (Rational, Rational) At(Polynomial<Rational> h)
        {
            (Rational, Rational) r = (Rational.Zero, Rational.Zero);
            for (int k = h.Degree; k >= 0; k--) { r = Mul(r, alpha); r.Item1 += h[k]; }
            return r;
        }
        var (u, v) = At(P);
        var (a0, a1) = At(A);
        var (b0, b1) = At(B.Derivative());
        var norm = b0 * b0 - D * b1 * b1;
        (Rational, Rational) c = ((a0 * b0 - D * a1 * b1) / norm, (a1 * b0 - a0 * b1) / norm);
        if (c is (var z0, var z1) && z0.IsZero && z1.IsZero)
        {
            return true;
        }

        if (Root(u * u - D * v * v) is not { } n)
        {
            return false;
        }

        foreach (var h in new[] { (u + n) / 2, (u - n) / 2 })
        {
            if (h.IsZero)
            {
                continue;
            }

            var group = classes.FirstOrDefault(gr => Root(h / gr.D) is not null);
            var d = group.Points is null ? h : group.D;
            var t0 = Root(h / d)!.Value;
            var t1 = v / (2 * t0 * d);
            if (d * (t0 * t0 + D * t1 * t1) != u)
            {
                continue;
            }
            // c/t rational: c·t̄ / N(t)
            var nt = t0 * t0 - D * t1 * t1;
            var (r0, r1) = Mul(c, (t0, -t1));
            if (!r1.IsZero)
            {
                // Q_α - Q_ᾱ: the line through (α, t) and (ᾱ, -t̄) is Y = √D(mx + k), a rational line on the twist dD·Z² = P
                var m = 2 * t0 / D;
                var k = t1 - m * alpha.Item1;
                var twist = P.Scale(1 / (d * D));
                var X2 = (m * m - twist[2]) / twist[3] - 2 * alpha.Item1;
                // in Z the ratio is √D·c/t, with the rational part r₁D/N(t); on the curve of a known class d'Y² = P with dD = s²d' the point scales by s
                var tw = classes.FirstOrDefault(gr => Root(d * D / gr.D) is not null);
                var dt = tw.Points is null ? d * D : tw.D;
                var sc = Root(d * D / dt)!.Value;
                if (tw.Points is null)
                {
                    classes.Add(tw = (dt, []));
                }

                var weight = r1 * D / nt / sc;
                tw.Points.Add((X2, -sc * (m * X2 + k), weight));
                chords.Add((dt, Polynomial.Of([k, m]).Scale(sc), weight));
                if (r0.IsZero)
                {
                    return true;
                }
            }
            var f3 = P.Scale(1 / d);
            var lambda = 2 * t1;
            var nu = t0 - lambda * alpha.Item1;
            var X = (lambda * lambda - f3[2]) / f3[3] - 2 * alpha.Item1;
            if (group.Points is null)
            {
                classes.Add(group = (d, []));
            }

            group.Points.Add((X, -(lambda * X + nu), r0 / nt));
            chords.Add((d, Polynomial.Of([nu, lambda]), r0 / nt));
            return true;
        }
        return false;
    }

    /// <summary>
    /// Poles at the $n \ge 3$ conjugate roots $\theta_i$ of an irreducible factor $g$ of $B$: arithmetic in $\mathbb Q(\theta) = \mathbb Q[x]/(g)$. If $P(\theta) = d\,t^2$ with $d \in \mathbb Q$
    /// and $t \in \mathbb Q(\theta)$ (for odd $n$, $d$ is the norm of $P(\theta)$ up to squares; for even $n$ the norm says nothing about $d$, so the known classes, $\pm1$ and the
    /// square-free products of the small primes in the norm and the discriminant are tried), $s = \frac{P(\theta)}{d}$ has the characteristic polynomial $\chi$, and $\chi(z^2)$ splits into
    /// $\pm h(z)h(-z)$. Writing $h(z) = E(z^2) + zO(z^2)$ gives $t = -\frac{E(s)}{O(s)}$. With a rational residue ratio $\frac{c(\theta)}{t(\theta)}$ the points $(\theta_i, t(\theta_i))$ on
    /// $dY^2 = P$ share one weight. They lie on $Y = t(x)$ with $\deg t \lt n$, whose other zeros are the roots of $q = \frac{P/d - t^2}{g}$: a rational root $b$ gives the
    /// point $(b, t(b))$, a quadratic factor two conjugate points on the chord $Y \equiv \lambda x + \nu \pmod{q}$, whose sum is minus its third point $R$. So the sum of the
    /// $(\theta_i, t(\theta_i))$ is the sum of the $(b, -t(b))$ and the $R$; for $n = 3$ there is one $b$ (none when $\deg t \lt 2$).
    /// An irrational ratio $\rho = \frac{c}{t}$ of degree two over $\mathbb Q$ ($\rho^2 = a\rho + b$) lies in a quadratic subfield: $s = \rho - \frac a2$ has $s^2 = D \in \mathbb Q$.
    /// Then $T_1 = \frac{st}{D}$ has $dD\,T_1(\theta)^2 = P(\theta)$, so the points $(\theta_i, T_1(\theta_i))$ lie on the twist $dD\,Z^2 = P$, and there
    /// $\frac{c}{T_1} = \frac{D\rho}{s} = D + \frac a2 s$. The residues split along the basis $\frac{1}{\sqrt d}, \frac{\sqrt D}{\sqrt d}$: the weight $\frac a2$ goes to the
    /// $(\theta_i, t(\theta_i))$ on $dY^2 = P$ and the weight $D$ to the $(\theta_i, T_1(\theta_i))$ on the twist, each summed as above. Ratios of higher degree stay open.
    /// </summary>
    static bool TraceField(Polynomial<Rational> A, Polynomial<Rational> B, Polynomial<Rational> P, Polynomial<Rational> g,
        List<(Rational D, List<(Rational A, Rational T, Rational C)> Points)> classes, List<(Rational D, Polynomial<Rational> Line, Rational C)> chords)
    {
        int n = g.Degree;
        g = g.Scale(1 / g[n]);
        Polynomial<Rational> Mod(Polynomial<Rational> p) => p.DivRem(g).Remainder;
        Polynomial<Rational>? Inv(Polynomial<Rational> p)
        {
            var (G, S, _) = PolyMath.ExtendedGcd(p, g);
            return G.Degree != 0 ? null : S.Scale(1 / G[0]);
        }
        Rational Trace(Polynomial<Rational> a)
        {
            Rational sum = Rational.Zero;
            var basis = Polynomial.Of([Rational.One]);
            for (int j = 0; j < n; j++, basis = Mod(basis * Polynomial.Of([Rational.Zero, Rational.One])))
            {
                if (Mod(a * basis) is var m && m.Degree >= j)
                {
                    sum += m[j];
                }
            }

            return sum;
        }
        // the elementary symmetric functions e₀..eₙ of the conjugates of a (Newton's identities)
        Rational[] Symmetric(Polynomial<Rational> a)
        {
            var p = new Rational[n + 1];
            var power = Polynomial.Of([Rational.One]);
            for (int k = 1; k <= n; k++) { power = Mod(power * a); p[k] = Trace(power); }
            var e = new Rational[n + 1];
            e[0] = Rational.One;
            for (int k = 1; k <= n; k++)
            {
                Rational acc = Rational.Zero;
                for (int i = 1; i <= k; i++)
                {
                    acc += (i % 2 == 1 ? e[k - i] : -e[k - i]) * p[i];
                }

                e[k] = acc / k;
            }
            return e;
        }
        if (Inv(Mod(B.Derivative())) is not { } inverse)
        {
            return false;
        }

        var c = Mod(A * inverse);
        if (c.IsZero)
        {
            return true;
        }

        var pt = Mod(P);
        var ep = Symmetric(pt);
        var norm = ep[n];
        if (norm.IsZero)
        {
            return false;
        }

        var candidates = new List<Rational>();
        if (n % 2 == 1)
        {
            candidates.Add(classes.FirstOrDefault(gr => Root(norm / gr.D) is not null) is { Points: not null } known ? known.D : SquareFree(norm));
        }
        else
        {
            candidates.AddRange(classes.Select(gr => gr.D));
            var disc = Symmetric(Mod(g.Derivative()))[n];
            var primes = Enumerable.Range(2, 98).Where(p => Enumerable.Range(2, p - 2).All(k => p % k != 0)
                && new[] { norm.Numerator, norm.Denominator, disc.Numerator, disc.Denominator }.Any(m => m % p == 0)).Take(5).ToList();
            for (int mask = 0; mask < 1 << primes.Count; mask++)
            {
                Rational m = Rational.One;
                for (int i = 0; i < primes.Count; i++)
                {
                    if ((mask >> i & 1) == 1)
                    {
                        m *= primes[i];
                    }
                }

                candidates.Add(m);
                candidates.Add(-m);
            }
        }
        foreach (var d in candidates.Distinct())
        {
            var s = pt.Scale(1 / d);
            // χ(z²) with the coefficient of z^{2(n-k)} equal to (-1)^k e_k(s), e_k(s) = e_k(P(θ))/d^k
            var chi = new Rational[2 * n + 1];
            for (int k = 0; k <= n; k++)
            {
                chi[2 * (n - k)] = (k % 2 == 0 ? ep[k] : -ep[k]) / Rational.Pow(d, k);
            }

            if (PolynomialRoots.Factor(chi).Factors.FirstOrDefault(fc => fc.Factor.Degree == n && fc.Multiplicity == 1) is not { Factor: { } h })
            {
                continue;
            }

            h = h.Scale(1 / h[n]);
            Polynomial<Rational> E = Polynomial.Of([Rational.Zero]), O = Polynomial.Of([Rational.Zero]), sk = Polynomial.Of([Rational.One]);
            for (int j = 0; j <= n; j += 2, sk = Mod(sk * s))
            {
                E += sk.Scale(h[j]);
                if (j + 1 <= n)
                {
                    O += sk.Scale(h[j + 1]);
                }
            }
            if (Inv(O) is not { } oInv)
            {
                continue;
            }

            var t = Mod(E.Scale(-Rational.One) * oInv);
            if (!(Mod(t * t) - s).IsZero)
            {
                continue;
            }

            if (Inv(t) is not { } tInv)
            {
                return false;
            }

            var ratio = Mod(c * tInv);
            if (ratio.Degree <= 0)
            {
                return Place(d, t, ratio.IsZero ? Rational.Zero : ratio[0]);
            }
            // ρ = c/t of degree 2 over Q: ρ² = aρ + b, s = ρ - a/2 with s² = D. On the twist dD·Z² = P the points are (θ, T₁(θ)) with T₁ = s·t/D,
            // and c/T₁ = Dρ/s = D + (a/2)·s: weight D there, a/2 on dY² = P
            int top = ratio.Degree;
            var square = Mod(ratio * ratio);
            if (square.Degree > top)
            {
                return false;
            }

            var a = square[top] / ratio[top];
            var rest = square - ratio.Scale(a);
            if (rest.Degree > 0)
            {
                return false;
            }

            var D = (rest.IsZero ? Rational.Zero : rest[0]) + a * a / 4;
            if (D.IsZero || Root(D) is not null)
            {
                return false;
            }

            var T1 = Mod((ratio - Polynomial.Of([a / 2])) * t).Scale(1 / D);
            // on the curve of a known class d'Y² = P with dD = s²d' the point scales by s and the weight by 1/s
            var tw = classes.FirstOrDefault(gr => Root(d * D / gr.D) is not null);
            var dt = tw.Points is null ? d * D : tw.D;
            var sc = Root(d * D / dt)!.Value;
            return Place(dt, T1.Scale(sc), D / sc) && (a.IsZero || Place(d, t, a / 2));
        }
        return false;

        // the points (θᵢ, t(θᵢ)) on dY² = P with the common weight w: the other zeros of Y - t(x) enter instead
        bool Place(Rational d, Polynomial<Rational> t, Rational w)
        {
            var f3 = P.Scale(1 / d);
            var (q, r) = (f3 - t * t).DivRem(g);
            if (!r.IsZero)
            {
                return false;
            }

            var extra = new List<(Rational X, Rational Y, Rational C)>();
            var lines = new List<(Polynomial<Rational> Line, Rational C)>();
            if (q.Degree > 0)
            {
                foreach (var factor in PolynomialRoots.Factor(q.Coefficients).Factors)
                {
                    var qf = factor.Factor.Scale(1 / factor.Factor[factor.Factor.Degree]);
                    var weight = w * factor.Multiplicity;
                    if (qf.Degree == 1)
                    {
                        extra.Add((-qf[0], -t.Evaluate(-qf[0]), weight));
                    }
                    else if (qf.Degree == 2)
                    {
                        // the chord Y = λx + ν through the two conjugate points meets the curve a third time at R = (X, λX + ν)
                        var line = t.DivRem(qf).Remainder;
                        var (nu, lambda) = (line[0], line.Degree >= 1 ? line[1] : Rational.Zero);
                        var X = (lambda * lambda - f3[2]) / f3[3] + qf[1];
                        extra.Add((X, lambda * X + nu, weight));
                        lines.Add((Polynomial.Of([nu, lambda]), -weight));
                    }
                    else
                    {
                        return false;
                    }
                }
            }

            var group = classes.FirstOrDefault(gr => gr.D == d);
            if (group.Points is null)
            {
                classes.Add(group = (d, []));
            }

            group.Points.AddRange(extra);
            chords.Add((d, t, w));
            chords.AddRange(lines.Select(l => (d, l.Line, l.C)));
            return true;
        }
    }

    /// <summary>
    /// $\int\frac{R(x)}{\sqrt{P(x)}}\,dx$ with $\deg P = 4$ and a rational root $r$ of $P$: $x = r + \frac1u$ gives $P = \frac{Q(u)}{u^4}$ with the cubic
    /// $Q(u) = u^4 P\left(r + \frac1u\right)$, $\sqrt P = \frac{\sqrt Q}{u^2}$ and $dx = -\frac{du}{u^2}$, so the integral is $-\int\frac{R(r + 1/u)}{\sqrt{Q(u)}}\,du$.
    /// The substitution is birational, so the cubic case decides it; an antiderivative is taken back with $u = \frac{1}{x - r}$.
    /// </summary>
    static RischResult? Quartic(Expression R, Polynomial<Rational> P, Rational r, Expression f, string x)
    {
        const string name = "υ";
        var u = Expression.Variable(name);
        var line = Polynomial.Of([Rational.One, r]);
        var Q = Polynomial.Of([Rational.Zero]);
        var power = Polynomial.Of([Rational.One]);
        for (int k = 0; k <= 4; k++, power *= line)
        {
            Q += (power * Polynomial.Monomial(Rational.One, 4 - k)).Scale(P[k]);
        }

        var g = (-R.Substitute(x, Expression.Constant(r) + 1 / u) / Expression.Sqrt(Q.ToExpression(u))).Tidy();
        Steps.AddFormula("Substitution $x = r + 1/u$ at the root $r$ of the quartic", $"x = {Expression.Constant(r).ToLatex()} + \\frac{{1}}{{u}}: \\int {f.ToLatex()}\\,dx = \\int {g.Substitute(name, Expression.Variable("u")).ToLatex()}\\,du");
        if (Decide(g, name) is not { } found)
        {
            return null;
        }

        if (found.Outcome != RischOutcome.Elementary)
        {
            return found;
        }

        var F = found.Antiderivative!.Substitute(name, 1 / (Expression.Variable(x) - Expression.Constant(r))).Tidy();
        return Antiderivatives.Verify(F, f, x) ? found with { Antiderivative = F } : null;
    }

    /// <summary>
    /// $\int\frac{R(x)}{\sqrt{P(x)}}\,dx$ with a quartic $P$ without a rational zero but with a rational point: if the leading coefficient is no square,
    /// $x = x_0 + \frac1u$ at a small $x_0$ with $P(x_0) = s^2$ gives $-\int\frac{R(x_0 + 1/u)}{\sqrt{Q(u)}}\,du$ with $Q(u) = u^4P(x_0 + \frac1u) = s^2u^4 + bu^3 + cu^2 + du + e$.
    /// With $Y^2 = Q$, $\beta = \frac{b}{2s}$, $\gamma = c - \beta^2$ and $w = Y - su^2 - \beta u$, $u$ solves $(\gamma - 2sw)u^2 + (d - 2\beta w)u + e - w^2 = 0$, so
    /// $v = 2(\gamma - 2sw)u + d - 2\beta w$ satisfies $v^2 = C(w) = (d - 2\beta w)^2 - 4(\gamma - 2sw)(e - w^2)$, a cubic. Differentiating the quadratic gives
    /// $\frac{du}{Y} = \frac{2\,dw}{v}$, and $R(u) = a(w) + b(w)v$ in $\mathbb Q(w)[v]$: the integral is $\int\frac{2a(w)}{\sqrt{C(w)}}\,dw + \int 2b(w)\,dw$,
    /// decided by the cubic case (the second part is rational), and taken back by $w$ and $v$ as functions of $x$ and $\sqrt P$.
    /// </summary>
    static RischResult? PointQuartic(Expression R, Polynomial<Rational> P, Expression f, string x)
    {
        Rational? x0 = null, s = Root(P[4]);
        if (s is null)
        {
            for (int h = 0; h <= 40 && x0 is null; h++)
            {
                foreach (var t in Candidates(h))
                {
                    if (Root(P.Evaluate(t)) is { } sq && !sq.IsZero) { (x0, s) = (t, sq); break; }
                }
            }
        }

        if (s is not { } lead)
        {
            return Twist(R, P, f, x);
        }

        const string name = "υ", wName = "ω";
        Expression uVar = Expression.Variable(name), xVar = Expression.Variable(x);
        Polynomial<Rational> Q;
        Expression Ru, back;
        if (x0 is { } a0)
        {
            var line = Polynomial.Of([Rational.One, a0]);
            Q = Polynomial.Of([Rational.Zero]);
            var power = Polynomial.Of([Rational.One]);
            for (int k = 0; k <= 4; k++, power *= line)
            {
                Q += (power * Polynomial.Monomial(Rational.One, 4 - k)).Scale(P[k]);
            }

            Ru = (-R.Substitute(x, Expression.Constant(a0) + 1 / uVar)).Tidy();
            back = 1 / (xVar - Expression.Constant(a0));
        }
        else
        {
            (Q, Ru, back) = (P, R.Substitute(x, uVar), xVar);
        }

        if (!RationalFunctions.TryParse(Ru, name, out var rn, out var rd))
        {
            return null;
        }

        var (beta, c, d, e) = (Q[3] / (2 * lead), Q[2], Q[1], Q[0]);
        var gamma = c - beta * beta;
        // in w: d - 2βw, γ - 2sw, e - w²
        var dw = Polynomial.Of([d, -2 * beta]);
        var gw = Polynomial.Of([gamma, -2 * lead]);
        var C = dw * dw - (gw * Polynomial.Of([e, Rational.Zero, -Rational.One])).Scale(4);
        if (C.Degree != 3 || PolyMath.Gcd(C, C.Derivative()).Degree > 0)
        {
            return null;
        }
        // u = (v - (d - 2βw)) / (2(γ - 2sw)) as a + b v
        var twoG = gw.Scale(2);
        var U = new Pair(new Fraction(-dw, twoG), new Fraction(Polynomial.Of([Rational.One]), twoG));
        var value = Horner(rn, U, C).Times(Horner(rd, U, C).Inverse(C), C);
        var w = Expression.Variable(wName);
        var root = Expression.Sqrt(C.ToExpression(w));
        var g = (value.A.Scale(2).ToExpression(w) / root).Tidy();
        Steps.AddFormula("A rational point turns the quartic into a cubic", $"w = Y - {Expression.Constant(lead).ToLatex()}u^2 - {Expression.Constant(beta).ToLatex()}u,\\ v^2 = {C.ToExpression(Expression.Variable("w")).ToLatex()}");
        var found = value.A.IsZero ? new RischResult(RischOutcome.Elementary, Expression.Constant(Rational.Zero), "Only a rational part is left.") : Decide(g, wName);
        if (found is null)
        {
            return null;
        }

        if (found.Outcome != RischOutcome.Elementary)
        {
            return found;
        }

        var F = found.Antiderivative!;
        if (!value.B.IsZero)
        {
            var rational = RischIntegration.Integrate(value.B.Scale(2).ToExpression(w), wName);
            if (rational.Outcome != RischOutcome.Elementary)
            {
                return null;
            }

            F += rational.Antiderivative!;
        }
        foreach (var sign in new[] { 1, -1 })
        {
            var Y = sign * Expression.Sqrt(Q.ToExpression(uVar));
            var wOf = Y - Expression.Constant(lead) * uVar * uVar - Expression.Constant(beta) * uVar;
            var vOf = (gw.ToExpression(wOf) * 2 * uVar + dw.ToExpression(wOf));
            var G = Replace(F, root, vOf).Substitute(wName, wOf).Substitute(name, back).Tidy();
            if (Antiderivatives.Verify(G, f, x))
            {
                return found with { Antiderivative = G };
            }
        }
        return null;

        static IEnumerable<Rational> Candidates(int h)
        {
            for (int q = 1; q <= h + 1; q++)
            {
                foreach (var p in new[] { h, -h })
                {
                    if (BigInteger.GreatestCommonDivisor(p, q).IsOne || p == 0 && q == 1)
                    {
                        yield return new Rational(p, q);
                    }
                }
            }
        }
        static Expression Replace(Expression e, Expression target, Expression with) =>
            e.Equals(target) ? with : e.GetChildren().Count == 0 ? e : e.WithChildren([.. e.GetChildren().Select(ch => Replace(ch, target, with))]);
        static Pair Horner(Polynomial<Rational> p, Pair u, Polynomial<Rational> C)
        {
            var r = new Pair(Fraction.Zero, Fraction.Zero);
            for (int k = p.Degree; k >= 0; k--)
            {
                r = r.Times(u, C).Plus(new Pair(Fraction.Of(p[k]), Fraction.Zero));
            }

            return r;
        }
    }

    /// <summary>
    /// A quartic $P$ whose curve $y^2 = P$ shows no rational point: the decision does not need one. With a positive leading coefficient $a$,
    /// $\int\frac{R}{\sqrt P}\,dx = \frac{1}{\sqrt a}\int\frac{R}{\sqrt{P/a}}\,dx$, and $y^2 = P/a$ has the two rational points at infinity, so the case with a
    /// rational point decides it. Both curves become isomorphic over $\mathbb Q(\sqrt a)$ by $y \mapsto \sqrt a\,y$, and whether an integral is elementary does not
    /// depend on a constant factor or on the field of constants (the residue ratios stay the same, and a point has finite order over $\mathbb Q$ exactly when it has
    /// over $\overline{\mathbb Q}$). With $a \lt 0$, $x = x_0 + \frac1u$ at a rational $x_0$ with $P(x_0) \gt 0$ first gives $Q(u) = u^4P(x_0 + \frac1u)$ with the leading
    /// coefficient $P(x_0) \gt 0$. If $P$ is negative at every probed point, nothing is decided.
    /// </summary>
    static RischResult? Twist(Expression R, Polynomial<Rational> P, Expression f, string x)
    {
        var a = P[4];
        var v = Expression.Variable(x);
        if (a > 0)
        {
            var g = (R / Expression.Sqrt(P.Scale(1 / a).ToExpression(v))).Tidy();
            Steps.AddFormula("No rational point is needed: the leading coefficient is taken out of the root",
                $@"\int {f.ToLatex()}\,dx = \frac{{1}}{{\sqrt{{{Expression.Constant(a).ToLatex()}}}}}\int {g.ToLatex()}\,dx");
            if (Decide(g, x) is not { } found)
            {
                return null;
            }

            if (found.Outcome != RischOutcome.Elementary)
            {
                return found;
            }

            var F = (found.Antiderivative! / Expression.Sqrt(Expression.Constant(a))).Tidy();
            return Antiderivatives.Verify(F, f, x) ? found with { Antiderivative = F } : null;
        }
        for (int h = 0; h <= 40; h++)
        {
            foreach (var t in new[] { new Rational(h), new Rational(-h), new Rational(1, h + 1), new Rational(-1, h + 1) })
            {
                if (P.Evaluate(t) > 0)
                {
                    const string name = "τ";
                    var u = Expression.Variable(name);
                    var line = Polynomial.Of([Rational.One, t]);
                    var Q = Polynomial.Of([Rational.Zero]);
                    var power = Polynomial.Of([Rational.One]);
                    for (int k = 0; k <= 4; k++, power *= line)
                    {
                        Q += (power * Polynomial.Monomial(Rational.One, 4 - k)).Scale(P[k]);
                    }

                    var g = (-R.Substitute(x, Expression.Constant(t) + 1 / u) / Expression.Sqrt(Q.ToExpression(u))).Tidy();
                    Steps.AddFormula("A point where the quartic is positive moves to infinity", $@"x = {Expression.Constant(t).ToLatex()} + \frac{{1}}{{u}}");
                    if (Decide(g, name) is not { } found)
                    {
                        return null;
                    }

                    if (found.Outcome != RischOutcome.Elementary)
                    {
                        return found;
                    }

                    var F = found.Antiderivative!.Substitute(name, 1 / (v - Expression.Constant(t))).Tidy();
                    return Antiderivatives.Verify(F, f, x) ? found with { Antiderivative = F } : null;
                }
            }
        }

        return null;
    }

    // a rational function N/D in w
    readonly record struct Fraction(Polynomial<Rational> N, Polynomial<Rational> D)
    {
        public static Fraction Zero => Of(Rational.Zero);
        public static Fraction Of(Rational c) => new(Polynomial.Of([c]), Polynomial.Of([Rational.One]));
        public bool IsZero => N.IsZero;
        static Fraction Make(Polynomial<Rational> n, Polynomial<Rational> d)
        {
            if (n.IsZero)
            {
                return Zero;
            }

            var g = PolyMath.Gcd(n, d);
            if (g.Degree > 0)
            {
                (n, d) = (n / g, d / g);
            }

            var lc = d[d.Degree];
            return new(n.Scale(1 / lc), d.Scale(1 / lc));
        }
        public static Fraction operator +(Fraction a, Fraction b) => Make(a.N * b.D + b.N * a.D, a.D * b.D);
        public static Fraction operator -(Fraction a) => new(a.N.Scale(-Rational.One), a.D);
        public static Fraction operator *(Fraction a, Fraction b) => Make(a.N * b.N, a.D * b.D);
        public Fraction Inverse() => Make(D, N);
        public Fraction Scale(Rational c) => Make(N.Scale(c), D);
        public Expression ToExpression(Expression w) => N.ToExpression(w) / D.ToExpression(w);
    }

    // a + b v with v² = C(w)
    readonly record struct Pair(Fraction A, Fraction B)
    {
        public Pair Plus(Pair o) => new(A + o.A, B + o.B);
        public Pair Times(Pair o, Polynomial<Rational> C) => new(A * o.A + B * o.B * new Fraction(C, Polynomial.Of([Rational.One])), A * o.B + B * o.A);
        public Pair Inverse(Polynomial<Rational> C)
        {
            var norm = (A * A + -(B * B * new Fraction(C, Polynomial.Of([Rational.One])))).Inverse();
            return new(A * norm, -(B * norm));
        }
    }

    // A = (S√P)'·√P + rest with deg rest < deg P - 1: the algebraic part S and the remainder (first and second kind)
    static (Polynomial<Rational> S, Polynomial<Rational> Remainder) Reduce(Polynomial<Rational> A, Polynomial<Rational> P)
    {
        int n = P.Degree;
        var S = Polynomial.Of([Rational.Zero]);
        for (int m = A.Degree - n + 1; m >= 0 && !A.IsZero && A.Degree >= n - 1; m = A.Degree - n + 1)
        {
            var d = (m == 0 ? Polynomial.Of([Rational.Zero]) : (Polynomial.Monomial(Rational.One, m - 1) * P).Scale(m))
                + (Polynomial.Monomial(Rational.One, m) * P.Derivative()).Scale(new Rational(1, 2));
            var c = A[A.Degree] / d[d.Degree];
            A -= d.Scale(c);
            S += Polynomial.Monomial(c, m);
        }
        return (S, A);
    }

    /// <summary>
    /// The pseudo-elliptic case: in every square class the point $S = \sum_i m_i Q_i$ (all $m_i \gt 0$ after replacing $Q_i$ by $-Q_i$) has a finite order $N$.
    /// Then the divisor $N\sum_i m_i Q_i - M\infty$ with $M = N\sum_i m_i$ is that of a function $v = A_1(x) + B_1(x)Y$ on $dY^2 = P$, found by linear algebra:
    /// $2\deg A_1 \le M$, $2\deg B_1 + 3 \le M$ leave $M$ unknowns, and $v$ must vanish to order $N m_i$ at $Q_i$ (series of $Y$ in $x - a_i$).
    /// With $\bar v = A_1 - B_1Y$ the logarithm $\frac{1}{N\ell\sqrt d}\ln\left|\frac{v}{\bar v}\right|$ has the same residues as the differential
    /// (for $d = -\delta \lt 0$ its real form is $\frac{2}{N\ell\sqrt\delta}\arctan\frac{\sqrt\delta A_1}{B_1\sqrt P}$);
    /// what is left is $\frac{A_2(x)}{\sqrt P}$ with a polynomial $A_2$, reduced as for the first and second kind.
    /// Conjugate poles $Q_\alpha, Q_{\bar\alpha}$ of weight $m$ enter as the rational point $-R$ (see the chord in <c>Trace</c>): the chord $h = Y - \lambda x - \nu$ vanishes at
    /// $Q_\alpha, Q_{\bar\alpha}, R$, so $v\,h^{Nm}$ has the order $Nm$ at the conjugate poles and none at $\pm R$, and $\frac{m}{\ell\sqrt d}\ln\left|\frac{h}{\bar h}\right|$ is added.
    /// </summary>
    static RischResult? Pseudo(Polynomial<Rational> A, Polynomial<Rational> B, Polynomial<Rational> P,
        List<(Rational D, List<(Rational A, Rational T, Rational C)> Points)> classes, List<(Rational D, Polynomial<Rational> Line, Rational C)> chords,
        Expression f, string x)
    {
        var v = Expression.Variable(x);
        var root = Expression.Sqrt(P.ToExpression(v));
        Polynomial<Rational> num = A, den = B;
        Expression logs = Expression.Constant(Rational.Zero);
        // subtracts (1/(k√d)) d/dx ln(v/v̄) for v = A1 + B1·Y on dY² = P and adds the logarithm
        void Log(Polynomial<Rational> A1, Polynomial<Rational> B1, Rational d, Rational k)
        {
            var norm = A1 * A1 - B1 * B1 * P.Scale(1 / d);
            var W = A1 * (B1.Derivative() * P.Scale(2) + B1 * P.Derivative()) - A1.Derivative() * B1 * P.Scale(2);
            (num, den) = (num * norm.Scale(k * d) - W * den, den * norm.Scale(k * d));
            var sd = Expression.Sqrt(Expression.Constant(Rational.Abs(d)));
            var (a1, b1) = (A1.ToExpression(v), B1.ToExpression(v));
            // d < 0: ln((B₁y + i√δA₁)/(B₁y - i√δA₁)) = 2i·arctan(√δA₁/(B₁y)), so the real form is an arctangent
            logs += (d.IsNegative
                ? 2 * Expression.Atan(sd * a1 / (b1 * root))
                : Expression.Ln(Expression.Abs((sd * a1 + b1 * root) / (sd * a1 - b1 * root)))) / (Expression.Constant(k) * sd);
        }
        foreach (var (d, points) in classes)
        {
            var f3 = P.Scale(1 / d);
            var lcm = points.Aggregate(BigInteger.One, (l, p) => l * p.C.Denominator / BigInteger.GreatestCommonDivisor(l, p.C.Denominator));
            var pts = points.Select(p => (p.C * lcm).Numerator is var m && m.Sign < 0 ? (A: p.A, T: -p.T, M: (int)(-m)) : (A: p.A, T: p.T, M: (int)m)).ToList();
            (Rational X, Rational Y)? sum = null;
            foreach (var (a, t, m) in pts)
            {
                sum = Add(f3, sum, Times(f3, m, (a, t)));
            }

            int N = 1;
            for (var current = sum; current is not null && N <= 12; current = Add(f3, current, sum))
            {
                N++;
            }

            int total = N * pts.Sum(p => p.M);
            // a chord point on Y = 0 (a point of order 2) has no series in x - a: left open
            if (N > 12 || total > 48 || pts.Any(p => p.T.IsZero) || Function(f3, pts, N, total) is not var (A1, B1))
            {
                return null;
            }
            // B₁ = 0 (no points in the class): v/v̄ = 1 adds nothing
            if (!B1.IsZero)
            {
                Log(A1, B1, d, new Rational(N * lcm));
            }

            foreach (var chord in chords.Where(c => c.D == d))
            {
                Log(chord.Line.Scale(-Rational.One), Polynomial.Of([Rational.One]), d, 1 / chord.C);
            }

            var (a1, b1) = (A1.ToExpression(v), B1.ToExpression(v));
            Steps.Add($"Third kind: the residue point has order {N}; v = {(a1 + b1 * Expression.Variable("Y")).Tidy()} has the divisor {N}·Σ mᵢQᵢ - {total}·∞ on {d}Y² = {P.ToExpression(v)}");
        }
        var (q, r) = num.DivRem(den);
        if (!r.IsZero)
        {
            return null;
        }

        var (S, rest) = Reduce(q, P);
        if (!rest.IsZero)
        {
            return new RischResult(RischOutcome.NotElementary, null,
                $"An elliptic integral: the third-kind part is elementary (pseudo-elliptic), the rest {ExpressionText.Factor(rest.ToExpression(v))}/√P is of the first or second kind.");
        }

        var F = (S.ToExpression(v) * root + logs).Tidy();
        return Antiderivatives.Verify(F, f, x) ? new RischResult(RischOutcome.Elementary, F, "Elementary: a pseudo-elliptic integral (the poles are points of finite order).") : null;
    }

    // v = A1 + B1·Y with 2 deg A1 <= M, 2 deg B1 + 3 <= M vanishing to order N·m at each (a, t) on Y² = f3: the kernel of a linear system
    static (Polynomial<Rational>, Polynomial<Rational>)? Function(Polynomial<Rational> f3, List<(Rational A, Rational T, int M)> pts, int N, int M)
    {
        int da = M / 2, db = M >= 3 ? (M - 3) / 2 : -1, cols = da + db + 2;
        var rows = new List<Rational[]>();
        foreach (var (a, t, m) in pts)
        {
            int K = N * m;
            // f3(a + u)/t² = 1 + g1 u + ... (Taylor coefficients), Y = t·sqrt of it
            var g = new Rational[K];
            var dp = f3;
            Rational fact = Rational.One;
            for (int j = 0; j < K; j++, dp = dp.Derivative(), fact *= j)
            {
                g[j] = dp.Evaluate(a) / fact / (t * t);
            }

            var s = new Rational[K];
            s[0] = Rational.One;
            for (int j = 1; j < K; j++)
            {
                var acc = g[j];
                for (int k = 1; k < j; k++)
                {
                    acc -= s[k] * s[j - k];
                }

                s[j] = acc / 2;
            }
            Rational Binomial(int k, int j) { Rational b = Rational.One; for (int i = 0; i < j; i++) { b = b * (k - i) / (i + 1); } return b; }
            Rational Shift(int k, int j) => j > k ? Rational.Zero : Binomial(k, j) * Rational.Pow(a, k - j);
            for (int j = 0; j < K; j++)
            {
                var row = new Rational[cols];
                for (int k = 0; k <= da; k++)
                {
                    row[k] = Shift(k, j);
                }

                for (int k = 0; k <= db; k++)
                {
                    Rational c = Rational.Zero;
                    for (int l = 0; l <= j; l++)
                    {
                        c += Shift(k, l) * t * s[j - l];
                    }

                    row[da + 1 + k] = c;
                }
                rows.Add(row);
            }
        }
        // Gaussian elimination; a free column gives a kernel vector
        var pivots = new List<int>();
        int rank = 0;
        for (int c = 0; c < cols && rank < rows.Count; c++)
        {
            int p = Enumerable.Range(rank, rows.Count - rank).FirstOrDefault(i => !rows[i][c].IsZero, -1);
            if (p < 0)
            {
                continue;
            }

            (rows[rank], rows[p]) = (rows[p], rows[rank]);
            var pr = rows[rank];
            for (int k = 0; k < cols; k++)
            {
                pr[k] = k == c ? pr[k] : pr[k] / pr[c];
            }

            pr[c] = Rational.One;
            for (int i = 0; i < rows.Count; i++)
            {
                if (i != rank && !rows[i][c].IsZero)
                {
                    var factor = rows[i][c]; for (int k = 0; k < cols; k++)
                    {
                        rows[i][k] -= factor * pr[k];
                    }
                }
            }

            pivots.Add(c);
            rank++;
        }
        int free = Enumerable.Range(0, cols).FirstOrDefault(c => !pivots.Contains(c), -1);
        if (free < 0)
        {
            return null;
        }

        var vec = new Rational[cols];
        vec[free] = Rational.One;
        for (int i = 0; i < pivots.Count; i++)
        {
            vec[pivots[i]] = -rows[i][free];
        }

        return (Polynomial.Of(vec[..(da + 1)]), Polynomial.Of(vec[(da + 1)..]));
    }

    // q up to a rational square: the numerator times the denominator, without squares of primes below 1000
    static Rational SquareFree(Rational q)
    {
        var n = BigInteger.Abs(q.Numerator * q.Denominator);
        for (int p = 2; p < 1000 && p * p <= n; p++)
        {
            while (n % (p * p) == 0)
            {
                n /= p * p;
            }
        }

        var root = RationalMath.IntegerSqrt(n);
        if (root * root == n)
        {
            n = BigInteger.One;
        }

        return new Rational(q.Numerator.Sign * n);
    }

    static Rational? Root(Rational q)
    {
        if (q.Numerator.Sign < 0)
        {
            return null;
        }

        var (n, m) = (RationalMath.IntegerSqrt(q.Numerator), RationalMath.IntegerSqrt(q.Denominator));
        return n * n == q.Numerator && m * m == q.Denominator ? new Rational(n, m) : null;
    }

    // chord and tangent on y² = f(x) with a cubic f; null is the point at infinity
    static (Rational X, Rational Y)? Add(Polynomial<Rational> f, (Rational X, Rational Y)? p, (Rational X, Rational Y)? q)
    {
        if (p is not { } u)
        {
            return q;
        }

        if (q is not { } v)
        {
            return p;
        }

        Rational slope;
        if (u.X == v.X)
        {
            if (u.Y == -v.Y)
            {
                return null;
            }

            slope = f.Derivative().Evaluate(u.X) / (2 * u.Y);
        }
        else
        {
            slope = (v.Y - u.Y) / (v.X - u.X);
        }

        var x = (slope * slope - f[2]) / f[3] - u.X - v.X;
        return (x, -(u.Y + slope * (x - u.X)));
    }

    static (Rational X, Rational Y)? Times(Polynomial<Rational> f, BigInteger k, (Rational X, Rational Y) p)
    {
        (Rational X, Rational Y)? result = null, power = k < 0 ? (p.X, -p.Y) : p;
        for (k = BigInteger.Abs(k); k > 0; k >>= 1, power = Add(f, power, power))
        {
            if (!k.IsEven)
            {
                result = Add(f, result, power);
            }
        }

        return result;
    }

    static bool Finite(Polynomial<Rational> f, (Rational X, Rational Y)? s)
    {
        var current = s;
        for (int k = 1; k <= 12; k++, current = Add(f, current, s))
        {
            if (current is null)
            {
                return true;
            }
        }

        return false;
    }
}
