using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// Integrands $R(x, y) = \frac{A(x) + B(x)\,y}{D(x)}$ on $y^2 = P(x)$ with $P$ square-free over $\mathbb Q$ of degree 3 to 6 (genus 1 and 2): the part that can be decided by reduction alone.
/// </summary>
/// <remarks>
/// <para><b>Splitting.</b> The part without $y$ is rational and integrated by the transcendental algorithm. The part $F(x)\,y = \frac{FP}{y}$ is a differential $\omega = \frac{A}{B\,y}\,dx$ with polynomials $A, B$.</para>
/// <para><b>Reduction.</b> At a root $a$ of $\gcd(B, P)$ (a branch point, local parameter $t$ with $x - a = t^2$) the poles have no residue and are removed by
/// $\left(\frac{S\,y}{G^k}\right)'$ with $G \mid P$. At the other roots of $B$ the Hermite step $\left(\frac{S\,y}{V^{m-1}}\right)'$ lowers a pole order $m \ge 2$ by one (solving a congruence modulo $V$).
/// Afterwards $B$ is square-free and prime to $P$; the quotient $Q = A \operatorname{quo} B$ is a polynomial, and the identity
/// $\frac{d}{dx}(x^m y) = \frac{m x^{m-1}P + \frac12 x^m P'}{y}$ (leading coefficient $m + \frac n2$ times that of $P$, $n = \deg P$) subtracts exact differentials until $\deg Q \le n - 2$,
/// the reduction at infinity. What is left is $\omega = \frac{N}{y}\,dx + \frac{R}{By}\,dx$ with $\deg N \le n-2$, $\deg R \lt \deg B$, plus a known exact part $d(g)$ with $g \in \mathbb Q(x)\,y$.</para>
/// <para><b>Decision.</b> (1) $N = R = 0$: the exact part is the antiderivative (checked by differentiation). (2) $R = 0$ and $N \ne 0$. An elementary primitive has the form
/// $g + \sum_i c_i \ln u_i$ (Liouville) with the $c_i$ linearly independent over $\mathbb Q$ and the same differential on both sides; the logarithms produce at a place $p$ the residue
/// $\sum_i c_i \operatorname{ord}_p u_i$. The differential $\omega_N = \frac{N\,dx}{y}$ has no finite poles. If it has no residue at infinity either, independence of the $c_i$ forces all
/// $\operatorname{ord}_p u_i = 0$, so every $u_i$ is constant and $\omega_N = dg$ is exact. The involution $y \mapsto -y$ turns $\omega_N$ into $-\omega_N$, so only the odd part $b\,y$ of $g$ matters,
/// with $b \in \overline{\mathbb Q}(x)$; a pole of $b$ at a finite place would give $d(b\,y)$ a pole there (at a branch point too: order $-2k$ in the local parameter), so $b$ is a polynomial, and
/// $\frac{d}{dx}(b\,y)\,y = b'P + \frac12 bP'$ has degree $\deg b + n - 1 \ge n - 1 \gt \deg N$ unless $b = 0$. Hence $\omega_N$ is not exact and the integral is not elementary.
/// For odd $n$ the point at infinity is fixed by the involution, so the residue there is zero ($\operatorname{res}\,\omega = -\operatorname{res}\,\omega$). For even $n$ there are two points $\infty_\pm$ with opposite residues; the residue at
/// $\infty_+$ is, up to the factor $\frac{1}{\sqrt{\text{lc}}}$, the coefficient of $x^{-1}$ in $N\,y^{-1}$, computed from the series of $(P/(\text{lc}\,x^n))^{-1/2}$ in $1/x$. With residue 0 the integral is not elementary; a non-zero residue asks whether $m(\infty_+ - \infty_-)$ is a principal divisor for some $m$ (a Pell equation) and goes to <see cref="HyperellipticTorsion"/>.
/// (3) $R \ne 0$: simple poles at the points over the roots of $B$ (third kind) are decided by the torsion test of <see cref="HyperellipticTorsion"/> when the poles are rational points; other poles stay <see cref="RischOutcome.Undecided"/>.</para>
/// <para>Called after the genus-0 and the elliptic ($\int\frac{A}{B\sqrt P}$ for cubic and quartic) special cases, so those results are unchanged.</para>
/// </remarks>
internal static class HyperellipticReduction
{
    public static RischResult? Decide(Expression f, string x)
    {
        static IEnumerable<Expression> All(Expression e) => e.GetChildren().SelectMany(All).Prepend(e);
        static bool Half(Expression e) => e is ConstantExpression { Value.Denominator: var d } && d == 2;
        var radicand = All(f).OfType<PowerExpression>().FirstOrDefault(e => Half(e.Exponent) && e.Base.DependsOn(x))?.Base;
        if (radicand is null || !RationalFunctions.TryParse(radicand, x, out var pn, out var pd) || pd.Degree != 0 || pn.Degree is < 3 or > 6)
        {
            return null;
        }

        var P = pn.Scale(1 / pd[0]);
        if (PolyMath.Gcd(P, P.Derivative()).Degree > 0)
        {
            return null;
        }

        var v = Expression.Variable(x);
        var root = Expression.Sqrt(P.ToExpression(v));
        bool Contains(Expression e) => All(e).Any(d => d.Equals(radicand));

        Expression rational = Expression.Constant(Rational.Zero), odd = Expression.Constant(Rational.Zero);
        bool Term(Expression e, int sign)
        {
            int k = 0;
            Expression rest = Expression.Constant(Rational.One);
            bool Walk(Expression t, int s)
            {
                switch (t)
                {
                    case MultiplyExpression m: return Walk(m.Left, s) && Walk(m.Right, s);
                    case DivideExpression d: return Walk(d.Left, s) && Walk(d.Right, -s);
                    case NegateExpression n: rest = -rest; return Walk(n.Operand, s);
                    case PowerExpression p when p.Base.Equals(radicand) && p.Exponent is ConstantExpression { Value: var c } && (c.Denominator == 2 || c.Denominator.IsOne):
                        k += s * (int)(c * 2).Numerator; return true;
                    default:
                        if (Contains(t))
                        {
                            return false;
                        }

                        rest = s > 0 ? rest * t : rest / t;
                        return true;
                }
            }
            if (!Walk(e, 1))
            {
                return false;
            }

            if (sign < 0)
            {
                rest = -rest;
            }

            int whole = (k - (k & 1)) / 2;
            var scaled = whole == 0 ? rest : rest * Expression.Pow(radicand, Expression.Constant(new Rational(whole)));
            if ((k & 1) == 0)
            {
                rational += scaled;
            }
            else
            {
                odd += scaled;
            }

            return true;
        }
        bool Sum(Expression e, int sign) => e switch
        {
            AddExpression a => Sum(a.Left, sign) && Sum(a.Right, sign),
            SubtractExpression s => Sum(s.Left, sign) && Sum(s.Right, -sign),
            NegateExpression n => Sum(n.Operand, -sign),
            _ => Term(e, sign),
        };
        if (!Sum(f, 1))
        {
            return null;
        }

        odd = odd.Tidy();
        if (odd is ConstantExpression { Value.IsZero: true } || !RationalFunctions.TryParse(odd, x, out var fn, out var fd))
        {
            return null;
        }

        Expression F = Expression.Constant(Rational.Zero);
        if (rational.Tidy() is not ConstantExpression { Value.IsZero: true })
        {
            if (RischIntegration.Integrate(rational.Tidy(), x) is not { Outcome: RischOutcome.Elementary, Antiderivative: { } rat })
            {
                return null;
            }

            F = rat;
        }

        // F(x)*y = F*P / y
        var (A, B) = (fn * P, fd);
        var common = PolyMath.Gcd(A, B);
        if (common.Degree > 0)
        {
            (A, B) = (A / common, B / common);
        }

        Expression T = Expression.Constant(Rational.Zero);

        // poles at branch points (no residue)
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
            var cm = PolyMath.Gcd(U, G);
            if (cm.Degree > 0)
            {
                G /= cm;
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
            T += S.ToExpression(v) * root / Pow(G, k).ToExpression(v);
        }

        // Hermite reduction at the other poles
        while (PolyMath.SquarefreeDecomposition(B).Where(p => p.Factor.Degree > 0).MaxBy(p => p.Multiplicity) is { Multiplicity: >= 2 and var m } top)
        {
            var V = top.Factor;
            var U = B / Pow(V, m);
            var (g, s, _) = PolyMath.ExtendedGcd((U * V.Derivative() * P).Scale(m - 1) % V, V);
            var S = ((-A * s).Scale(1 / g[0])) % V;
            var d = ((S.Derivative() * P + (S * P.Derivative()).Scale(new Rational(1, 2))) * V - (S * V.Derivative() * P).Scale(m - 1)) * U;
            T += S.ToExpression(v) * root / Pow(V, m - 1).ToExpression(v);
            (A, var remainder) = (A - d).DivRem(V);
            if (!remainder.IsZero)
            {
                return null;
            }

            B /= V;
        }

        // quotient: reduction at infinity; remainder: simple poles
        var (Q, R) = A.DivRem(B);
        var cr = PolyMath.Gcd(R, B);
        if (!R.IsZero && cr.Degree > 0)
        {
            (R, B) = (R / cr, B / cr);
        }

        var (exact, N0) = Reduce(Q, P);
        T = (T + exact.ToExpression(v) * root).Tidy();
        Steps.AddFormula("Reduction on the curve $y^2 = P$", $"\\int {f.ToLatex()}\\,dx = {(F + T).Tidy().ToLatex()} + \\int\\left(\\frac{{{N0.ToExpression(v).ToLatex()}}}{{{root.ToLatex()}}} + \\frac{{{R.ToExpression(v).ToLatex()}}}{{{(B.ToExpression(v) * root).ToLatex()}}}\\right)dx");

        var inf = P.Degree % 2 == 0 ? InfinityCoefficient(N0, P) : Rational.Zero;
        if (R.IsZero && N0.IsZero)
        {
            var total = (F + T).Tidy();
            return Antiderivatives.Verify(total, f, x) ? new RischResult(RischOutcome.Elementary, total, "Elementary: an algebraic function plus a rational integral.") : null;
        }
        if (R.IsZero && inf.IsZero)
        {
            return new RischResult(RischOutcome.NotElementary, null,
                "After removing exact differentials the remainder is a non-zero differential without residues, which is not the differential of an algebraic function.");
        }

        // residues: third kind at the finite poles, +-s at the two points at infinity of an even degree
        Rational? infinityResidue = null;
        if (!inf.IsZero)
        {
            if (HyperellipticTorsion.SqrtOrNull(P[P.Degree]) is not { } lead)
            {
                return new RischResult(RischOutcome.Undecided, null, "The remainder has residues at the two points at infinity, which are not rational (the leading coefficient is not a square).");
            }

            infinityResidue = -inf / lead;
        }
        var t = HyperellipticTorsion.Decide(P, N0, R, B, infinityResidue, v, root);
        if (t.Kind == RischOutcome.Elementary)
        {
            var total = (F + T).Tidy() + t.Log!;
            return Antiderivatives.Verify(total, f, x) ? new RischResult(RischOutcome.Elementary, total, t.Message) : new RischResult(RischOutcome.Undecided, null, "The logarithmic part found did not verify by differentiation.");
        }
        return new RischResult(t.Kind, null, t.Message);
    }

    static Polynomial<Rational> Pow(Polynomial<Rational> p, int m) => m == 0 ? Polynomial.Of([Rational.One]) : p * Pow(p, m - 1);

    // the sum N_k s_{k+1-h}, i.e. sqrt(lc) times the coefficient of 1/x in N/y at infinity, y = sqrt(lc) x^h W(1/x)^{1/2}, W(t) = P(1/t) t^n / lc: the sum of N_k s_{k+1-h}, s = series of W^{-1/2}
    static Rational InfinityCoefficient(Polynomial<Rational> N, Polynomial<Rational> P)
    {
        if (N.IsZero)
        {
            return Rational.Zero;
        }

        int n = P.Degree, h = n / 2;
        var w = new Rational[n + 2];
        for (int i = 0; i <= n; i++)
        {
            w[i] = P[n - i] / P[n];
        }

        int top = N.Degree + 1 - h;
        var s = new Rational[Math.Max(top, 0) + 2];
        s[0] = Rational.One;
        // W S' = -1/2 W' S, coefficient of t^m
        for (int m = 0; m + 1 < s.Length; m++)
        {
            var acc = Rational.Zero;
            for (int i = 0; i <= m; i++)
            {
                acc -= new Rational(1, 2) * (i + 1) * w[i + 1] * s[m - i];
            }

            for (int i = 1; i <= m; i++)
            {
                acc -= w[i] * (m - i + 1) * s[m - i + 1];
            }

            s[m + 1] = acc / (m + 1);
        }
        var sum = Rational.Zero;
        for (int k = Math.Max(h - 1, 0); k <= N.Degree; k++)
        {
            sum += N[k] * s[k + 1 - h];
        }

        return sum;
    }

    // A = (S y)' y + N with deg N < deg P - 1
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
}
