using System.Numerics;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// The torsion test for the third-kind remainder $\omega = \left(N + \frac{R}{B}\right)\frac{dx}{y}$ on $y^2 = P(x)$ (rational points only).
/// </summary>
/// <remarks>
/// <para><b>Criterion.</b> After the reduction of <see cref="HyperellipticReduction"/> the differential $\omega$ has simple poles at finite points and at most poles at infinity of order below that of any non-zero $d(b\,y)$,
/// $b \in \overline{\mathbb Q}[x]$. If $\omega = \sum c_j\,\frac{du_j}{u_j} + dv$ (Liouville, $c_j$ linearly independent over $\mathbb Q$), the involution $y \mapsto -y$ lets $u_j$ have norm one and $v = b\,y$ odd;
/// a pole of $b$ at a finite place gives a pole of order at least $2$ of $dv$, and a polynomial $b \ne 0$ gives a pole at infinity of larger order than those of $\omega$ and of the logarithmic parts, so $v = 0$.
/// All residues of $\omega$ are rational here (points $(x_0, \pm y_0)$ with $x_0, y_0 \in \mathbb Q$, and for an even degree the two points $\infty_\pm$ when the leading coefficient is a square), so they span $\mathbb Q$ and the relation $r_p = \sum c_j \operatorname{ord}_p u_j$
/// forces all but one logarithm to be constant: $\omega = \frac{c}{m}\,\frac{du}{u}$ with $c \in \mathbb Q$ and a function $u$ whose divisor is $m D$, where $D = \sum n_p\,p$ has coprime integer coefficients with $\operatorname{res}_p\omega = c\,n_p$.
/// Conversely, $u$ is determined by $D$ up to a constant. So $\int\omega$ is elementary exactly when $[D]$ has finite order in the Jacobian <em>and</em> $\omega = \frac{c}{m}\frac{du}{u}$ for the resulting $u$ (checked exactly by cross-multiplying).</para>
/// <para><b>Order bound.</b> For an odd prime $p$ not dividing the denominators, the leading coefficient or the discriminant of $P$, the curve has good reduction, and the torsion of the Jacobian injects into $J(\mathbb F_p)$. The order of $J(\mathbb F_p)$ is
/// $\#C(\mathbb F_p)$ in genus 1 and $\frac{N_1^2 + N_2}{2} - p$ in genus 2 ($N_k = \#C(\mathbb F_{p^k})$, counted by enumeration, including the points at infinity). If $[D]$ is torsion its order divides $N = \gcd_p \# J(\mathbb F_p)$ over at most 12 primes below 200,
/// so $[D]$ is torsion exactly when $N D$ is principal.</para>
/// <para><b>Riemann-Roch search.</b> Let $k_i = m|n_i|$ for the poles $x_i$ and $Q = \prod (x - x_i)^{k_i}$. A function with divisor $mD$ has the form $u = \frac{a(x) + b(x)\,y}{Q}$ with polynomials $a$, $b$ of bounded degree; the prescribed zeros at the finite points are linear conditions
/// on the Taylor coefficients of $y$, the conditions at the two points at infinity are linear conditions on the coefficients of the Laurent series of $y$ in $1/x$ (even degree) or are the degree bounds $2\deg a, 2\deg b + n \le 2\sum k_i$ (odd degree). The prescribed degree of the zero divisor equals the degree of the pole divisor, so a non-zero solution has exactly the divisor $mD$.
/// The solution space has dimension one for a principal divisor. The search is capped (at most 60 unknowns); beyond the cap, with irrational or non-rational poles, or with a leading coefficient that is not a square when infinity has a residue, the result is <see cref="RischOutcome.Undecided"/>.</para>
/// </remarks>
internal static class HyperellipticTorsion
{
    internal readonly record struct Outcome(RischOutcome Kind, Expression? Log, string Message);

    const int MaxUnknowns = 60;

    public static Outcome Decide(Polynomial<Rational> P, Polynomial<Rational> N0, Polynomial<Rational> R, Polynomial<Rational> B, Rational? infinityResidue, Expression v, Expression root)
    {
        static Outcome Undecided(string why) => new(RischOutcome.Undecided, null, why);
        int n = P.Degree;

        // finite poles: rational roots of B with P(x0) a non-zero rational square
        var poles = new List<(Rational X, Rational Y, Rational Res)>();
        if (!R.IsZero)
        {
            var roots = B.RationalRoots();
            if (roots.Count != B.Degree)
            {
                return Undecided("Some poles of the third kind are not rational points: only rational poles are decided.");
            }

            foreach (var x0 in roots)
            {
                var y0 = SqrtOrNull(P.Evaluate(x0));
                if (y0 is null)
                {
                    return Undecided("A pole lies over a point with an irrational ordinate: only rational points are decided.");
                }

                poles.Add((x0, y0.Value, R.Evaluate(x0) / (B.Derivative().Evaluate(x0) * y0.Value)));
            }
        }
        var residues = poles.Select(p => p.Res).ToList();
        if (infinityResidue is { } s)
        {
            residues.Add(s);
        }

        if (residues.Count == 0 || residues.All(r => r.IsZero))
        {
            return Undecided("No residues found.");
        }

        // c: the common unit of the residues; n_p = residue / c are coprime integers
        BigInteger g = 0, l = 1;
        foreach (var r in residues) { g = BigInteger.GreatestCommonDivisor(g, BigInteger.Abs(r.Numerator)); l = l / BigInteger.GreatestCommonDivisor(l, r.Denominator) * r.Denominator; }
        var c = new Rational(g, l);
        BigInteger Scaled(Rational r) => (r / c).Numerator;
        var ns = poles.Select(p => (int)Scaled(p.Res)).ToArray();
        int nInf = infinityResidue is { } si ? (int)Scaled(si) : 0;
        if (ns.Any(k => Math.Abs(k) > 1000) || Math.Abs(nInf) > 1000)
        {
            return Undecided("The residues are too far apart for the divisor search.");
        }

        var bound = OrderBound(P);
        if (bound is null)
        {
            return Undecided("No usable prime of good reduction below 200.");
        }

        long m = bound.Value;

        bool bothKinds = poles.Count > 0 && nInf != 0;
        var variants = bothKinds ? new[] { 1, -1 } : new[] { 1 };
        bool capped = false;
        foreach (var sign in variants)
        {
            var found = FindFunction(P, poles.Select((p, i) => (p.X, p.Y, ns[i])).ToList(), nInf * sign, (int)m, out var a, out var b, out var q);
            if (found == Search.TooLarge) { capped = true; continue; }
            if (found == Search.None)
            {
                continue;
            }
            // exact check: omega = +-(c/m) du/u, du/u odd part = (P(ab' - a'b) + ab P'/2) / ((a^2 - b^2 P) y)
            var norm = a * a - b * b * P;
            var (qq, rr) = norm.DivRem(q * q);
            if (!rr.IsZero || !qq.IsConstant) { capped = true; continue; }
            var num = P * (a * b.Derivative() - a.Derivative() * b) + (a * b * P.Derivative()).Scale(new Rational(1, 2));
            var rhs = (N0 * B + R) * norm;
            foreach (var sg in new[] { 1, -1 })
            {
                if ((num * B).Scale(c / m * sg) != rhs)
                {
                    continue;
                }

                var f = (a.ToExpression(v) + b.ToExpression(v) * root) / q.ToExpression(v);
                return new(RischOutcome.Elementary, Expression.Constant(c / m * sg) * Expression.Ln(Expression.Abs(f)), "Elementary: the residue divisor is torsion and the remainder is the logarithmic differential of its function.");
            }
        }
        if (capped)
        {
            return Undecided("The divisor search was not conclusive.");
        }

        return new(RischOutcome.NotElementary, null,
            $"The residue divisor is not a logarithmic derivative: its class would have to be torsion of order dividing {m} (the gcd of the orders of the Jacobian over the finite fields), and no function has the divisor {m}D, or the function found has a different differential.");
    }

    // ---- exact square roots

    internal static Rational? SqrtOrNull(Rational r)
    {
        if (r.Numerator.Sign <= 0)
        {
            return null;
        }

        var a = ISqrt(r.Numerator); var d = ISqrt(r.Denominator);
        return a * a == r.Numerator && d * d == r.Denominator ? new Rational(a, d) : null;
    }

    static BigInteger ISqrt(BigInteger n)
    {
        if (n < 2)
        {
            return n;
        }

        var x = (BigInteger)Math.Sqrt((double)n);
        while (x * x > n)
        {
            x--;
        }

        while ((x + 1) * (x + 1) <= n)
        {
            x++;
        }

        return x;
    }

    // ---- order bound from point counts

    static long? OrderBound(Polynomial<Rational> P)
    {
        int n = P.Degree;
        long gcd = 0;
        int used = 0;
        for (int p = 3; p < 200 && used < 12; p += 2)
        {
            if (!IsPrime(p))
            {
                continue;
            }

            if (P.Coefficients.Any(co => (int)(co.Denominator % p) == 0))
            {
                continue;
            }

            var cf = new int[n + 1];
            for (int i = 0; i <= n; i++)
            {
                int num = (int)(((P[i].Numerator % p) + p) % p), den = (int)(P[i].Denominator % p);
                cf[i] = (int)((long)num * ModInverse(den, p) % p);
            }
            if (cf[n] == 0 || !SquareFree(cf, p))
            {
                continue;
            }

            long n1 = CountOverFp(cf, p, n), n2 = CountOverFp2(cf, p, n);
            long order = n <= 4 ? n1 : (n1 * n1 + n2) / 2 - p;
            gcd = gcd == 0 ? order : (long)BigInteger.GreatestCommonDivisor(gcd, order);
            used++;
        }
        return used == 0 || gcd <= 0 ? null : gcd;
    }

    static bool IsPrime(int p) { for (int d = 2; d * d <= p; d++) { if (p % d == 0) { return false; } } return true; }

    static int ModInverse(int a, int p) { long r = 1, b = a % p, e = p - 2; while (e > 0) { if ((e & 1) == 1) { r = r * b % p; } b = b * b % p; e >>= 1; } return (int)r; }

    static int Trim(int[] f) { int d = f.Length - 1; while (d >= 0 && f[d] == 0) { d--; } return d; }

    static bool SquareFree(int[] f, int p)
    {
        var a = (int[])f.Clone();
        var b = new int[Math.Max(f.Length - 1, 1)];
        for (int i = 1; i < f.Length; i++)
        {
            b[i - 1] = (int)((long)i * f[i] % p);
        }

        while (Trim(b) >= 0)
        {
            int db = Trim(b), da = Trim(a);
            var r = (int[])a.Clone();
            int inv = ModInverse(b[db], p);
            for (int d = da; d >= db; d--)
            {
                if (r[d] == 0)
                {
                    continue;
                }

                int factor = (int)((long)r[d] * inv % p);
                for (int i = 0; i <= db; i++)
                {
                    r[d - db + i] = (int)(((r[d - db + i] - (long)factor * b[i]) % p + p) % p);
                }
            }
            (a, b) = (b, r);
        }
        return Trim(a) == 0;
    }

    static long CountOverFp(int[] cf, int p, int n)
    {
        var square = new bool[p];
        for (int i = 1; i < p; i++)
        {
            square[(int)((long)i * i % p)] = true;
        }

        long count = 0;
        for (int x = 0; x < p; x++)
        {
            long v = 0;
            for (int i = n; i >= 0; i--)
            {
                v = (v * x + cf[i]) % p;
            }

            count += v == 0 ? 1 : square[v] ? 2 : 0;
        }
        if (n % 2 == 1)
        {
            count += 1;
        }
        else
        {
            count += square[cf[n]] ? 2 : 0;
        }

        return count;
    }

    // F_{p^2} = F_p[t]/(t^2 - nu), nu a non-residue; z = a + b t is a square iff its norm a^2 - nu b^2 is a square mod p
    static long CountOverFp2(int[] cf, int p, int n)
    {
        var square = new bool[p];
        for (int i = 1; i < p; i++)
        {
            square[(int)((long)i * i % p)] = true;
        }

        int nu = 2; while (square[nu])
        {
            nu++;
        }

        long count = 0;
        for (int a = 0; a < p; a++)
        {
            for (int b = 0; b < p; b++)
            {
                long va = 0, vb = 0;
                for (int i = n; i >= 0; i--)
                {
                    long na = (va * a + (long)nu * vb % p * b + cf[i]) % p;
                    long nb = (va * b + vb * a) % p;
                    (va, vb) = (na, nb);
                }
                if (va == 0 && vb == 0) { count++; continue; }
                long norm = ((va * va - (long)nu * vb % p * vb) % p + p) % p;
                count += norm == 0 ? 1 : square[norm] ? 2 : 0;
            }
        }

        return count + (n % 2 == 1 ? 1 : 2);
    }

    // ---- Riemann-Roch search for u = (a + b y) / Q with div u = m D

    enum Search { None, Found, TooLarge }

    static Search FindFunction(Polynomial<Rational> P, List<(Rational X, Rational Y, int N)> poles, int nInf, int m, out Polynomial<Rational> a, out Polynomial<Rational> b, out Polynomial<Rational> q)
    {
        int n = P.Degree, h = n / 2;
        a = b = q = Polynomial.Of([Rational.Zero]);
        long K = poles.Sum(p => (long)m * Math.Abs(p.N));
        q = Polynomial.Of([Rational.One]);
        foreach (var p in poles)
        {
            q *= Polynomial.Of([-p.X, Rational.One]).Pow(m * Math.Abs(p.N));
        }

        long alphaPlus, alphaMinus, da, db;
        if (n % 2 == 1) { alphaPlus = alphaMinus = 2 * K; da = K; db = (2 * K - n) >= 0 ? (2 * K - n) / 2 : -1; }
        else
        {
            alphaPlus = K - (long)m * nInf; alphaMinus = K + (long)m * nInf;
            long top = Math.Max(alphaPlus, alphaMinus);
            da = top; db = top - h;
        }
        if (da < 0)
        {
            return Search.None;
        }

        int na = (int)da + 1, nb = (int)Math.Max(db + 1, 0), cols = na + nb;
        if (cols > MaxUnknowns)
        {
            return Search.TooLarge;
        }

        var rows = new List<Rational[]>();

        foreach (var (x0, y0, nk) in poles)
        {
            foreach (int eps in new[] { 1, -1 })
            {
                long e = (long)eps * m * nk, o = e + (long)m * Math.Abs(nk);
                if (o <= 0)
                {
                    continue;
                }

                int order = (int)o;
                // Taylor series of y = sqrt(P(x0 + t)) at (x0, y0)
                var pt = P.Compose(Polynomial.Of([x0, Rational.One]));
                var S = new Rational[order];
                S[0] = y0;
                for (int j = 1; j < order; j++)
                {
                    var acc = pt[j];
                    for (int i = 1; i < j; i++)
                    {
                        acc -= S[i] * S[j - i];
                    }

                    S[j] = acc / (2 * y0);
                }
                var cols2 = new Rational[cols][];
                for (int d = 0; d < Math.Max(na, nb); d++)
                {
                    var pw = Polynomial.Of([x0, Rational.One]).Pow(d);
                    if (d < na)
                    {
                        cols2[d] = new Rational[order];
                        for (int j = 0; j < order; j++)
                        {
                            cols2[d][j] = pw[j];
                        }
                    }
                    if (d < nb)
                    {
                        cols2[na + d] = new Rational[order];
                        for (int j = 0; j < order; j++)
                        {
                            var acc = Rational.Zero;
                            for (int i = 0; i <= j; i++)
                            {
                                acc += pw[i] * S[j - i];
                            }

                            cols2[na + d][j] = eps * acc;
                        }
                    }
                }
                for (int j = 0; j < order; j++)
                {
                    rows.Add(Enumerable.Range(0, cols).Select(cc => cols2[cc][j]).ToArray());
                }
            }
        }

        if (n % 2 == 0)
        {
            var lc = SqrtOrNull(P[n]);
            if (lc is null)
            {
                return Search.TooLarge;
            }

            long top = Math.Max(alphaPlus, alphaMinus), low = Math.Min(alphaPlus, alphaMinus);
            int len = (int)(top - low) + n + 6;
            var w = new Rational[len];
            for (int i = 0; i <= n; i++)
            {
                w[i] = P[n - i] / P[n];
            }

            for (int i = n + 1; i < len; i++)
            {
                w[i] = Rational.Zero;
            }

            var qs = new Rational[len];
            qs[0] = Rational.One;
            for (int j = 1; j < len; j++)
            {
                var acc = w[j];
                for (int i = 1; i < j; i++)
                {
                    acc -= qs[i] * qs[j - i];
                }

                qs[j] = acc / 2;
            }
            foreach (var (alpha, sg) in new[] { (alphaPlus, 1), (alphaMinus, -1) })
            {
                for (long k = alpha + 1; k <= top; k++)
                {
                    var row = new Rational[cols];
                    if (k >= 0 && k < na)
                    {
                        row[(int)k] = Rational.One;
                    }

                    for (int i = 0; i < nb; i++)
                    {
                        long j = i + h - k;
                        if (j >= 0 && j < len)
                        {
                            row[na + i] = sg * lc.Value * qs[(int)j];
                        }
                    }
                    rows.Add(row);
                }
            }
        }

        var basis = Nullspace(rows, cols);
        if (basis.Count == 0)
        {
            return Search.None;
        }

        if (basis.Count > 1)
        {
            return Search.TooLarge;
        }

        a = Polynomial.Of([.. basis[0].Take(na)]);
        b = Polynomial.Of([.. basis[0].Skip(na)]);
        return Search.Found;
    }

    static List<Rational[]> Nullspace(List<Rational[]> rows, int cols)
    {
        var m = rows.Select(r => (Rational[])r.Clone()).ToList();
        var pivots = new List<int>();
        int rank = 0;
        for (int c = 0; c < cols && rank < m.Count; c++)
        {
            int piv = -1;
            for (int r = rank; r < m.Count; r++)
            {
                if (!m[r][c].IsZero) { piv = r; break; }
            }

            if (piv < 0)
            {
                continue;
            }

            (m[rank], m[piv]) = (m[piv], m[rank]);
            var inv = Rational.One / m[rank][c];
            for (int j = 0; j < cols; j++)
            {
                m[rank][j] *= inv;
            }

            for (int r = 0; r < m.Count; r++)
            {
                if (r == rank || m[r][c].IsZero)
                {
                    continue;
                }

                var f = m[r][c];
                for (int j = 0; j < cols; j++)
                {
                    m[r][j] -= f * m[rank][j];
                }
            }
            pivots.Add(c);
            rank++;
        }
        var result = new List<Rational[]>();
        for (int free = 0; free < cols; free++)
        {
            if (pivots.Contains(free))
            {
                continue;
            }

            var vec = new Rational[cols];
            for (int j = 0; j < cols; j++)
            {
                vec[j] = Rational.Zero;
            }

            vec[free] = Rational.One;
            for (int i = 0; i < pivots.Count; i++)
            {
                vec[pivots[i]] = -m[i][free];
            }

            result.Add(vec);
        }
        return result;
    }
}
