using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus.Risch;

/// <summary>
/// The tangent monomial $t = \tan u$ with a polynomial $u$ in $x$: $Dt = u'(1 + t^2)$, over $K = \mathbb{Q}(a, \dots)(x)$ or $K = \mathbb{Q}(x)(\theta)$ with one exponential or logarithm $\theta$ (the rotation equation then splits by powers of $\theta$). The monomial is nonlinear, and the
/// factor $s = 1 + t^2$ is special: $Ds = 2u' t\,s$ is a multiple of $s$.
/// </summary>
/// <remarks>
/// <para>The integrand is split into a part with a denominator coprime to $s$ (the normal part), a part $\sum_m a_m/s^m$ and a polynomial in $t$.
/// The normal part is handled as for logarithms: Hermite reduction, then Rothstein–Trager residues, which must be constants.</para>
/// <para>The special poles are removed from the top order down. For $b = b_0 + b_1 t$ one has $D(b/s^m) = (b_x - 2m u' t\,b)/s^m + b_t u'/s^{m-1}$
/// where $b_x$ differentiates the coefficients. Modulo $s$ (where $t^2 = -1$) the first term has the coefficients $b_0' + 2mu' b_1$ and $b_1' - 2mu' b_0$,
/// so the pole of order $m$ with numerator $a_0 + a_1 t$ is the derivative of a rational function exactly when $c = b_0 + i b_1$ solves $c' - 2m i u' c = a_0 + i a_1$ with $c \in \mathbb{Q}(i)(x)$.
/// A logarithm contributes no pole at $s$ and the homogeneous equation has no rational solution, so the top coefficient is forced and an unsolvable equation proves that the integral is not elementary.</para>
/// <para>A polynomial $p \in K[t]$ of degree $n \ge 2$ loses its top term by subtracting $D\big(\tfrac{p_n}{(n-1)u'}\,t^{n-1}\big)$. What is left is $p_0 + p_1 t$ with $p_0, p_1 \in K$:
/// a derivative plus logarithms can only produce $p_1 t$ as $c\,D\ln s = 2cu'\,t$ with a constant $c$, so $p_1/(2u')$ must be a constant, and $p_0$ must be elementary over $K$.</para>
/// </remarks>
internal sealed partial class RischAlgorithm
{
    private Polynomial<TowerElement> SpecialFactor(int L)
        => RischPoly.Of(T.Zero(L - 1), [T.One(L - 1), T.Zero(L - 1), T.One(L - 1)]);

    /// <summary>Splits $d = s^k \cdot d_n$ with $d_n$ coprime to $s = 1 + t^2$; returns $s^k$ and $d_n$.</summary>
    private (Polynomial<TowerElement> Special, Polynomial<TowerElement> Normal) SplitSpecial(Polynomial<TowerElement> den, int L)
    {
        var s = SpecialFactor(L);
        var normal = den;
        var special = PolyOne(L);
        while (normal.Degree >= 2 && (normal % s).IsZero)
        {
            normal = normal / s;
            special = special * s;
        }
        return (special, normal);
    }

    /// <summary>Integrates $f = \sum_m a_m/s^m + p(t)$ (no other denominator) as described in the type remarks.</summary>
    private void IntegrateTangentRest(TowerElement rest, int L, RischPart result)
    {
        var s = SpecialFactor(L);
        var eta = T[L].Eta.ToLevel(L - 1);
        var t = T.T(L);
        var cur = rest;
        for (int guard = 0; ; guard++)
        {
            if (guard > 200)
            {
                throw new RischUndecidedException("Pole reduction did not terminate.");
            }

            if (cur.IsZero)
            {
                return;
            }

            int m = 0;
            var q = cur.Den!;
            while (q.Degree >= 2 && (q % s).IsZero) { q = q / s; m++; }
            if (q.Degree > 0)
            {
                throw new RischUndecidedException("The reduction left a denominator.");
            }

            if (m == 0)
            {
                break;
            }

            var r = cur.Num! % s;
            if (r.IsZero)
            {
                throw new RischUndecidedException("Unexpected zero residue class.");
            }

            var sol = SolveRotation(r[0], r[1], eta, m, L);
            if (sol is null)
            {
                var msg = $"Special pole of order {m} at $1 + t^2$: $c' - {2 * m}\\,i\\,u' c = a_0 + i a_1$ has no rational solution, so the pole is not the derivative of a rational function";
                Steps.Add(msg);
                throw new RischNonElementaryException(msg);
            }
            var b = sol.Value.B0.ToLevel(L).Add(sol.Value.B1.ToLevel(L).Mul(t));
            var piece = b.Div(TowerElement.FromPoly(s.Pow(m), L, T));
            result.G = result.G.Add(piece);
            cur = cur.Sub(piece.Derivative());
            if (!cur.IsZero && cur.Den!.Degree >= 2 * m && (cur.Den % s.Pow(m)).IsZero)
            {
                throw new RischUndecidedException("The pole order did not decrease.");
            }

            Steps.AddFormula($"Special pole of order {m} removed", Tex(piece), "Hermite reduction");
        }
        // polynomial part: lower the degree with D(c t^(n-1)) = (n-1) c u' t^n + ...
        for (int guard = 0; !cur.IsZero && cur.Num!.Degree >= 2; guard++)
        {
            if (guard > 200)
            {
                throw new RischUndecidedException("Polynomial reduction did not terminate.");
            }

            int n = cur.Num.Degree;
            var c = cur.Num[n].Div(eta.Scale(new Rational(n - 1)));
            var q0 = t.Pow(n - 1).Mul(c.ToLevel(L));
            result.G = result.G.Add(q0);
            var next = cur.Sub(q0.Derivative());
            if (!next.IsPolynomial || (!next.IsZero && next.Num!.Degree >= n))
            {
                throw new RischUndecidedException("Polynomial reduction failed.");
            }

            cur = next;
        }
        if (cur.IsZero)
        {
            return;
        }

        var p1 = cur.Num![1];
        var p0 = cur.Num[0];
        if (!p1.IsZero)
        {
            // only c * D ln(1 + t^2) = 2 c u' t gives a term in t
            var ratio = p1.Div(eta.Scale(new Rational(2)));
            if (!ratio.IsConstant(out var c))
            {
                var msg = $"The coefficient ${Tex(p1)}$ of $t$ is not a constant multiple of $2u'$, so it is not a multiple of $D\\ln(1 + t^2)$ and the integral is not elementary";
                Steps.Add(msg);
                throw new RischNonElementaryException(msg);
            }
            var logTerm = c.ToExpression() * Expression.Ln(E(s, L));
            result.Logs.Add(logTerm);
            result.Psi = result.Psi.Add(t.Mul(eta.ToLevel(L)).Scale(c.Mul(Param.Of(new Rational(2)))));
            Steps.AddFormula("Logarithmic term of the tangent", logTerm.Tidy().ToLatex());
        }
        if (!p0.IsZero)
        {
            RischPart sub;
            using (Steps.Section($"Remaining coefficient free of $t$: integrate ${Tex(p0)}$"))
            {
                sub = Integrate(p0, L - 1);
            }

            result.G = result.G.Add(sub.G);
            result.Psi = result.Psi.Add(sub.Psi);
            result.Logs.AddRange(sub.Logs);
        }
    }


    // ---- the equation c' - 2 m i u' c = a0 + i a1 over Q(a,...)(i)(x), split into real and imaginary part ----------------

    private (TowerElement B0, TowerElement B1)? SolveRotation(TowerElement a0, TowerElement a1, TowerElement eta, int m, int L)
    {
        int lb = L - 1;
        if (lb <= 1)
        {
            return SolveRotationBase(a0, a1, eta, m, []);
        }

        if (lb != 2)
        {
            throw new RischUndecidedException("The tangent can only follow a single exponential or logarithm.");
        }

        var ext = T[2];
        var th = T.T(2);
        var e1 = eta.ToLevel(1);
        a0 = a0.ToLevel(2);
        a1 = a1.ToLevel(2);
        if (ext.Kind == RischExtensionKind.Exponential)
        {
            // c = sum c_k th^k (Laurent): c_k' + (k g' - 2 m i u') c_k = a_k with c_k in Q(i)(x). A denominator of c coprime to th would give
            // c' - 2 m i u' c a pole of order one more than that of c, which a does not have; for a Laurent right-hand side c is Laurent
            int s0 = a0.IsZero ? 0 : a0.Den!.Order, s1 = a1.IsZero ? 0 : a1.Den!.Order;
            if ((!a0.IsZero && a0.Den!.Degree != s0) || (!a1.IsZero && a1.Den!.Degree != s1))
            {
                throw new RischUndecidedException("The coefficient has a denominator in the exponential.");
            }

            var (gn, gd) = Fraction(ext.Eta.ToLevel(1));
            if (gd.Length != 1)
            {
                throw new RischUndecidedException("The derivative of the exponent is not a polynomial.");
            }

            var gp = PScale(gn, Param.One.Div(gd[0]));
            int lo = Math.Min(a0.IsZero ? int.MaxValue : -s0, a1.IsZero ? int.MaxValue : -s1);
            int hi = Math.Max(a0.IsZero ? int.MinValue : a0.Num!.Degree - s0, a1.IsZero ? int.MinValue : a1.Num!.Degree - s1);
            var b0 = T.Zero(2);
            var b1 = T.Zero(2);
            for (int k = lo; k <= hi; k++)
            {
                var ck0 = Coef(a0, k + s0);
                var ck1 = Coef(a1, k + s1);
                if (ck0.IsZero && ck1.IsZero)
                {
                    continue;
                }

                var sol = SolveRotationBase(ck0, ck1, eta, m, PScale(gp, Param.Of(new Rational(k))));
                if (sol is null)
                {
                    return null;
                }

                var f = k >= 0 ? th.Pow(k) : th.Pow(-k).Inverse();
                b0 = b0.Add(sol.Value.B0.ToLevel(2).Mul(f));
                b1 = b1.Add(sol.Value.B1.ToLevel(2).Mul(f));
            }
            return (b0, b1);
        }
        if (ext.Kind == RischExtensionKind.Logarithm)
        {
            // c = sum c_k th^k with th' = g'/g: the top coefficient solves the equation over Q(i)(x) and is forced (the homogeneous equation has no
            // rational solution), then c_k' - 2 m i u' c_k = a_k - (k + 1) c_{k+1} th'
            if ((!a0.IsZero && a0.Den!.Degree != 0) || (!a1.IsZero && a1.Den!.Degree != 0))
            {
                throw new RischUndecidedException("The coefficient has a denominator in the logarithm.");
            }

            int n = Math.Max(a0.IsZero ? 0 : a0.Num!.Degree, a1.IsZero ? 0 : a1.Num!.Degree);
            var thp = ext.Eta.ToLevel(1);
            var b0 = T.Zero(2);
            var b1 = T.Zero(2);
            TowerElement prev0 = T.Zero(1), prev1 = T.Zero(1);
            for (int k = n; k >= 0; k--)
            {
                var r0 = Coef(a0, k).Sub(prev0.Scale(new Rational(k + 1)).Mul(thp));
                var r1 = Coef(a1, k).Sub(prev1.Scale(new Rational(k + 1)).Mul(thp));
                var sol = SolveRotationBase(r0, r1, eta, m, []);
                if (sol is null)
                {
                    return null;
                }

                (prev0, prev1) = sol.Value;
                var f = th.Pow(k);
                b0 = b0.Add(prev0.ToLevel(2).Mul(f));
                b1 = b1.Add(prev1.ToLevel(2).Mul(f));
            }
            return (b0, b1);
        }
        throw new RischUndecidedException("The tangent can only follow an exponential or a logarithm.");

        TowerElement Coef(TowerElement a, int j) => a.IsZero || j < 0 || j > a.Num!.Degree ? T.Zero(1) : a.Num[j].ToLevel(1);
    }

    // the equation c' + (R - 2 m i u') c = a over Q(i)(x), where R is a real polynomial (k g' for the exponential part th^k) and a = a0 + i a1
    private (TowerElement B0, TowerElement B1)? SolveRotationBase(TowerElement a0, TowerElement a1, TowerElement eta, int m, Param[] R)
    {
        eta = eta.ToLevel(1);
        a0 = a0.ToLevel(Math.Min(1, a0.Level));
        a1 = a1.ToLevel(Math.Min(1, a1.Level));
        var (n0, d0) = Fraction(a0);
        var (n1, d1) = Fraction(a1);
        var (we, wd) = Fraction(eta);
        if (wd.Length != 1)
        {
            throw new RischUndecidedException("The derivative of the tangent argument is not a polynomial.");
        }

        var W = PScale(we, Param.Of(new Rational(2 * m)).Div(wd[0]));
        var dg = PDiv(PMul(d0, d1), PGcd(d0, d1));
        var gr = PMul(n0, PDiv(dg, d0));
        var gi = PMul(n1, PDiv(dg, d1));
        // a pole of c of order e needs a pole of order e + 1 of g: the denominator of c divides gcd(Dg, Dg')
        var dc = PGcd(dg, PDer(dg));
        var dc2 = PMul(dc, dc);
        var (qr, rr) = PDivRem(PMul(gr, dc2), dg);
        var (qi, ri) = PDivRem(PMul(gi, dc2), dg);
        if (rr.Length > 0 || ri.Length > 0)
        {
            return null;
        }

        int degR = Math.Max(qr.Length, qi.Length) - 1;
        if (degR < 0)
        {
            return (T.Zero(1), T.Zero(1));
        }
        // -i W N Dc has degree deg N + deg Dc + deg W, which no other term reaches
        int dN = degR - (dc.Length - 1) - (Math.Max(W.Length, R.Length) - 1);
        if (dN < 0)
        {
            return null;
        }

        if (dN > 60)
        {
            throw new RischUndecidedException("Degree too large.");
        }

        var dcd = PDer(dc);
        (Param[] Re, Param[] Im) Apply(Param[] nr, Param[] ni)
        {
            var re = PAdd(PAdd(PSub(PMul(PDer(nr), dc), PMul(nr, dcd)), PMul(PMul(W, ni), dc)), PMul(PMul(R, nr), dc));
            var im = PAdd(PSub(PSub(PMul(PDer(ni), dc), PMul(ni, dcd)), PMul(PMul(W, nr), dc)), PMul(PMul(R, ni), dc));
            return (re, im);
        }
        int unknowns = 2 * (dN + 1);
        var cols = new List<(Param[] Re, Param[] Im)>();
        for (int j = 0; j <= dN; j++)
        {
            cols.Add(Apply(Mono(j), []));
        }

        for (int j = 0; j <= dN; j++)
        {
            cols.Add(Apply([], Mono(j)));
        }

        int rows = Math.Max(Math.Max(qr.Length, qi.Length), cols.Max(c => Math.Max(c.Re.Length, c.Im.Length)));
        var mat = new Param[2 * rows, unknowns + 1];
        for (int i = 0; i < 2 * rows; i++)
        {
            for (int j = 0; j <= unknowns; j++)
            {
                mat[i, j] = Param.Zero;
            }
        }

        for (int j = 0; j < unknowns; j++)
        {
            for (int i = 0; i < rows; i++)
            {
                mat[i, j] = i < cols[j].Re.Length ? cols[j].Re[i] : Param.Zero;
                mat[rows + i, j] = i < cols[j].Im.Length ? cols[j].Im[i] : Param.Zero;
            }
        }

        for (int i = 0; i < rows; i++)
        {
            mat[i, unknowns] = i < qr.Length ? qr[i] : Param.Zero;
            mat[rows + i, unknowns] = i < qi.Length ? qi[i] : Param.Zero;
        }
        var x = GaussSolve(mat, 2 * rows, unknowns);
        if (x is null)
        {
            return null;
        }

        var nrC = Trim(x[..(dN + 1)]);
        var niC = Trim(x[(dN + 1)..]);
        return (FromFraction(nrC, dc), FromFraction(niC, dc));
    }

    private static Param[]? GaussSolve(Param[,] a, int rows, int cols)
    {
        int r = 0;
        var pivots = new int[cols];
        Array.Fill(pivots, -1);
        for (int c = 0; c < cols && r < rows; c++)
        {
            int p = -1;
            for (int i = r; i < rows; i++)
            {
                if (!a[i, c].IsZero) { p = i; break; }
            }

            if (p < 0)
            {
                continue;
            }

            for (int j = 0; j <= cols; j++)
            {
                (a[r, j], a[p, j]) = (a[p, j], a[r, j]);
            }

            var inv = a[r, c].Inverse();
            for (int j = 0; j <= cols; j++)
            {
                a[r, j] = a[r, j].Mul(inv);
            }

            for (int i = 0; i < rows; i++)
            {
                if (i == r || a[i, c].IsZero)
                {
                    continue;
                }

                var f = a[i, c];
                for (int j = 0; j <= cols; j++)
                {
                    a[i, j] = a[i, j].Sub(f.Mul(a[r, j]));
                }
            }
            pivots[c] = r++;
        }
        for (int i = r; i < rows; i++)
        {
            if (!a[i, cols].IsZero)
            {
                return null;
            }
        }

        var x = new Param[cols];
        for (int c = 0; c < cols; c++)
        {
            x[c] = pivots[c] < 0 ? Param.Zero : a[pivots[c], cols];
        }

        return x;
    }

    private (Param[] N, Param[] D) Fraction(TowerElement e)
    {
        if (e.Level == 0)
        {
            if (!e.IsConstant(out var v))
            {
                throw new RischUndecidedException("Not a constant.");
            }

            return (Trim([v]), [Param.One]);
        }
        if (e.Level != 1)
        {
            throw new RischUndecidedException("Not a function of x.");
        }

        Param[] Coeffs(Polynomial<TowerElement> p)
        {
            var r = new Param[p.Degree + 1];
            for (int i = 0; i < r.Length; i++)
            {
                if (!p[i].IsConstant(out r[i]))
                {
                    throw new RischUndecidedException("Not a polynomial in x over the parameters.");
                }
            }

            return Trim(r);
        }
        return (Coeffs(e.Num!), Coeffs(e.Den!));
    }

    private TowerElement FromFraction(Param[] n, Param[] d)
    {
        if (n.Length == 0)
        {
            return T.Zero(1);
        }

        Polynomial<TowerElement> P(Param[] c) => RischPoly.Of(T.Zero(0), c.Select(v => TowerElement.Constant(T, v)));
        return TowerElement.Make(T, 1, P(n), P(d));
    }

    // dense polynomials in x over Q(a, ...), lowest coefficient first, without trailing zeros (the zero polynomial is empty)
    private static Param[] Trim(Param[] a)
    {
        int n = a.Length;
        while (n > 0 && a[n - 1].IsZero)
        {
            n--;
        }

        return n == a.Length ? a : a[..n];
    }

    private static Param[] Mono(int j)
    {
        var r = new Param[j + 1];
        Array.Fill(r, Param.Zero);
        r[j] = Param.One;
        return r;
    }

    private static Param[] PAdd(Param[] a, Param[] b)
    {
        var r = new Param[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = (i < a.Length ? a[i] : Param.Zero).Add(i < b.Length ? b[i] : Param.Zero);
        }

        return Trim(r);
    }

    private static Param[] PScale(Param[] a, Param k) => Trim([.. a.Select(v => v.Mul(k))]);

    private static Param[] PSub(Param[] a, Param[] b) => PAdd(a, PScale(b, Param.Of(new Rational(-1))));

    private static Param[] PMul(Param[] a, Param[] b)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return [];
        }

        var r = new Param[a.Length + b.Length - 1];
        Array.Fill(r, Param.Zero);
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                r[i + j] = r[i + j].Add(a[i].Mul(b[j]));
            }
        }

        return Trim(r);
    }

    private static Param[] PDer(Param[] a)
        => a.Length <= 1 ? [] : Trim([.. a.Select((v, i) => v.Mul(Param.Of(new Rational(i)))).Skip(1)]);

    private static (Param[] Q, Param[] R) PDivRem(Param[] a, Param[] b)
    {
        var r = (Param[])a.Clone();
        if (a.Length < b.Length)
        {
            return ([], Trim(r));
        }

        var q = new Param[a.Length - b.Length + 1];
        Array.Fill(q, Param.Zero);
        var binv = b[^1].Inverse();
        for (int i = a.Length - b.Length; i >= 0; i--)
        {
            var f = r[i + b.Length - 1].Mul(binv);
            q[i] = f;
            if (f.IsZero)
            {
                continue;
            }

            for (int j = 0; j < b.Length; j++)
            {
                r[i + j] = r[i + j].Sub(f.Mul(b[j]));
            }
        }
        return (Trim(q), Trim(r));
    }

    private static Param[] PDiv(Param[] a, Param[] b) => PDivRem(a, b).Q;

    private static Param[] PGcd(Param[] a, Param[] b)
    {
        while (b.Length > 0)
        {
            (a, b) = (b, PDivRem(a, b).R);
        }

        return a.Length == 0 ? a : PScale(a, a[^1].Inverse());
    }
}
