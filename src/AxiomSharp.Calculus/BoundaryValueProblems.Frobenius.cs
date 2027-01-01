using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// The second Frobenius solution $y_2 = c\,y_1\ln x + x^{r_2}\sum_{k\ge0} b_kx^k$ when the indicial roots $r_1 \ge r_2$ differ by
/// an integer $N = r_1 - r_2$.
/// </summary>
/// <param name="First">The solution $y_1 = x^{r_1}\sum a_kx^k$ of the larger root ($a_0 = 1$).</param>
/// <param name="Exponent">$r_2$.</param>
/// <param name="LogCoefficient">$c$ (exact; $c = 1$ for a double root, possibly $0$ for $N \gt 0$, then no logarithm is needed).</param>
/// <param name="Coefficients">$b_0, b_1, \dots$ (for $N \gt 0$: $b_0 = 1$, $b_N = 0$; for $N = 0$: $b_0 = 0$).</param>
/// <param name="Partial">The truncated $y_2$ as an expression.</param>
public sealed partial record LogarithmicSeriesSolution(SeriesSolution First, Rational Exponent, Rational LogCoefficient,
    IReadOnlyList<Rational> Coefficients, Expression Partial);

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// The second solution of $x^2y'' + x\,p(x)\,y' + q(x)\,y = 0$ when the indicial roots $r_1 \ge r_2$ are rational and differ
    /// by an integer $N \ge 0$ (see <see cref="LogarithmicSeriesSolution"/>).
    /// </summary>
    /// <remarks>
    /// With $L[y] = x^2y'' + xpy' + qy$ and $L[y_1] = 0$: $L[y_1\ln x] = 2xy_1' + (p - 1)y_1 = \sum_m d_mx^{r_1+m}$,
    /// $d_m = a_mF'(r_1 + m) + \sum_{j=1}^{m}p_ja_{m-j}$. Comparing the coefficients of $x^{r_2+k}$ in $L[y_2] = 0$ gives
    /// $b_kF(r_2 + k) + \sum_{j=1}^{k}b_{k-j}\bigl((r_2 + k - j)p_j + q_j\bigr) + c\,d_{k-N} = 0$ ($d_m = 0$ for $m \lt 0$).
    /// For $N \gt 0$, $F(r_2 + N) = F(r_1) = 0$ and $d_0 = F'(r_1) = N$ determine $c = -S_N/N$ ($S_N$ the sum at $k = N$) and
    /// leave $b_N$ free ($b_N = 0$ is chosen); for $N = 0$, $c = 1$ and $b_0 = 0$.
    /// </remarks>
    /// <exception cref="NotSupportedException">$p$ or $q$ has no rational Taylor series at $0$, or the roots are not rational or do not differ by an integer.</exception>
    public static LogarithmicSeriesSolution FrobeniusSecondSolution(Expression p, Expression q, Expression x, int terms = 8)
    {
        var eq = FrobeniusEquation.Read(p, q, x);

        var indicial = eq.Indicial;
        var (roots, rest) = indicial.RationalRootsWithMultiplicity();
        if (rest.Degree > 0)
        {
            throw new NotSupportedException("The roots of the indicial equation are not rational.");
        }

        var rs = roots.Select(r => r.Root).OrderByDescending(r => r).ToList();
        var (r1, r2) = (rs[0], rs.Count > 1 ? rs[^1] : rs[0]);
        if (!(r1 - r2).IsInteger)
        {
            throw new NotSupportedException("The indicial roots do not differ by an integer; use Frobenius.");
        }

        int n = (int)(r1 - r2).Numerator;
        int count = Math.Max(terms, n + 1);
        return SecondSolution(eq, r1, r2, n, count, x);
    }

    private static LogarithmicSeriesSolution SecondSolution(FrobeniusEquation eq, Rational r1, Rational r2, int n, int count, Expression x)
    {
        var indicial = eq.Indicial;
        // first solution a_k
        var a = new List<Rational> { Rational.One };
        for (int k = 1; k < count; k++)
        {
            var sum = Rational.Zero;
            for (int j = 1; j <= k; j++)
            {
                sum += a[k - j] * eq.F(j, r1 + k - j);
            }

            a.Add(-sum / indicial.Evaluate(r1 + k));
        }
        Expression first = C(Rational.Zero);
        for (int k = 0; k < a.Count; k++)
        {
            if (!a[k].IsZero)
            {
                first += C(a[k]) * Expression.Pow(x, C(r1 + k));
            }
        }

        var y1 = new SeriesSolution(r1, a, first.Tidy());
        Rational D(int m)
        {
            if (m < 0)
            {
                return Rational.Zero;
            }

            var d = Rational.Zero;
            for (int j = 0; j <= m; j++)
            {
                d += a[m - j] * eq.DerivativeF(j, r1 + m - j);
            }

            return d;
        }
        var b = new List<Rational>();
        Rational c;
        if (n == 0)
        {
            c = Rational.One;
            b.Add(Rational.Zero);
            Steps.Add($"Double indicial root r = {r1}: y₂ = y₁ ln x + x^r Σ b_k x^k", null, "Frobenius method");
        }
        else
        {
            c = Rational.Zero;
            b.Add(Rational.One);
            Steps.Add($"Roots r₁ = {r1}, r₂ = {r2} differ by N = {n}: y₂ = c y₁ ln x + x^(r₂) Σ b_k x^k", null, "Frobenius method");
        }
        for (int k = 1; k < count; k++)
        {
            var sum = Rational.Zero;
            for (int j = 1; j <= k; j++)
            {
                sum += b[k - j] * eq.F(j, r2 + k - j);
            }

            if (k == n)
            {
                c = -sum / n;   // d_0 = F'(r_1) = N
                b.Add(Rational.Zero);
                Steps.AddValue("Coefficient of the logarithm (the recurrence breaks down at k = N)", "c", c);
                continue;
            }
            b.Add(-(sum + c * D(k - n)) / indicial.Evaluate(r2 + k));
        }
        Expression series = C(Rational.Zero);
        for (int k = 0; k < b.Count; k++)
        {
            if (!b[k].IsZero)
            {
                series += C(b[k]) * Expression.Pow(x, C(r2 + k));
            }
        }

        Expression y2 = c.IsZero ? series : C(c) * y1.Partial * Expression.Ln(x) + series;
        y2 = y2.Tidy();
        Steps.AddFormula("Second solution", $"y_2 = {y2.ToLatex()} + \\dots", "Frobenius method");
        return new LogarithmicSeriesSolution(y1, r2, c, b, y2);
    }
}

/// <summary>
/// The Frobenius solutions for indicial roots $r = a \pm \omega$, $\omega^2 = m$, that are irrational ($m \gt 0$ not a square) or
/// complex ($m \lt 0$). The coefficients of $y = x^{a + \omega}\sum_k c_kx^k$ lie in $\mathbb{Q}(\omega)$, $c_k = u_k + v_k\,\omega$.
/// </summary>
/// <param name="RealPart">$a = \frac{1 - p_0}{2}$.</param>
/// <param name="Radicand">$m = \frac{(p_0 - 1)^2}{4} - q_0$ ($\omega = \sqrt m$, for $m \lt 0$ $\omega = i\beta$, $\beta = \sqrt{-m}$).</param>
/// <param name="RationalParts">$u_0 = 1, u_1, \dots$</param>
/// <param name="RadicalParts">$v_0 = 0, v_1, \dots$</param>
/// <param name="First">$m \gt 0$: $y_1 = x^{a + \sqrt m}\sum(u_k + v_k\sqrt m)x^k$; $m \lt 0$: the real part
/// $x^a\sum x^k\bigl(u_k\cos(\beta\ln x) - \beta v_k\sin(\beta\ln x)\bigr)$.</param>
/// <param name="Second">$m \gt 0$: $y_2 = x^{a - \sqrt m}\sum(u_k - v_k\sqrt m)x^k$; $m \lt 0$: the imaginary part
/// $x^a\sum x^k\bigl(\beta v_k\cos(\beta\ln x) + u_k\sin(\beta\ln x)\bigr)$.</param>
public sealed partial record RadicalSeriesSolution(Rational RealPart, Rational Radicand, IReadOnlyList<Rational> RationalParts,
    IReadOnlyList<Rational> RadicalParts, Expression First, Expression Second)
{
    /// <summary><c>true</c> for complex indicial roots ($m \lt 0$).</summary>
    public bool IsComplex => Radicand.IsNegative;
}

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// Frobenius solutions of $x^2y'' + x\,p(x)\,y' + q(x)\,y = 0$ when the indicial roots $a \pm \omega$ are not rational
    /// (see <see cref="RadicalSeriesSolution"/>). The recurrence $c_kF(r + k) = -\sum_{j=1}^{k}c_{k-j}\bigl((r + k - j)p_j + q_j\bigr)$
    /// with $F(r + k) = k^2 + 2k\omega$ is evaluated exactly in $\mathbb{Q}(\omega)$ (division by $u + v\omega$ through the conjugate,
    /// $\frac{1}{u + v\omega} = \frac{u - v\omega}{u^2 - mv^2}$). The roots never differ by an integer, so both solutions are
    /// series; for complex roots $x^{i\beta} = \cos(\beta\ln x) + i\sin(\beta\ln x)$ turns the complex solution into two real ones
    /// (its real and imaginary part). Rational $p$, $q$ are treated as in <see cref="Frobenius"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">$p$ or $q$ is not a rational function with rational coefficients that is finite at $0$, or the indicial roots are rational.</exception>
    public static RadicalSeriesSolution FrobeniusRadical(Expression p, Expression q, Expression x, int terms = 8)
    {
        var eq = FrobeniusEquation.Read(p, q, x);
        var a = (1 - eq.P(0)) / 2;
        var m = a * a - eq.Q(0);
        if (m.IsZero || (m.IsPositive && PolynomialRoots.IsSquare(m, out _)))
        {
            throw new NotSupportedException("The indicial roots are rational; use Frobenius.");
        }

        Steps.AddFormula("Indicial roots in Q(ω)", $"r = {LatexFormatter.Format(a)} \\pm \\omega, \\quad \\omega^2 = {LatexFormatter.Format(m)}", "Frobenius method");
        var u = new List<Rational> { Rational.One };
        var v = new List<Rational> { Rational.Zero };
        for (int k = 1; k < terms; k++)
        {
            // S = Σ c_{k-j} F_j(a + ω + k - j), with F_j(s) = d_j s(s - 1) + p_j s + q_j
            Rational su = Rational.Zero, sv = Rational.Zero;
            for (int j = 1; j <= k; j++)
            {
                var (cu, cv) = (u[k - j], v[k - j]);
                var s = a + k - j;
                var (fu, fv) = (eq.F(j, s) + eq.D(j) * m, eq.DerivativeF(j, s));
                su += cu * fu + m * cv * fv;
                sv += cu * fv + cv * fu;
            }
            // c_k = -S / (k² + 2kω)
            var (du, dv) = ((Rational)(k * k), (Rational)(2 * k));
            var norm = du * du - m * dv * dv;
            u.Add(-(su * du - m * sv * dv) / norm);
            v.Add(-(sv * du - su * dv) / norm);
        }
        Expression first = C(Rational.Zero), second = C(Rational.Zero);
        if (m.IsPositive)
        {
            var omega = Expression.Sqrt(C(m));
            for (int k = 0; k < terms; k++)
            {
                if (u[k].IsZero && v[k].IsZero)
                {
                    continue;
                }

                first += (C(u[k]) + C(v[k]) * omega) * Expression.Pow(x, C(a + k) + omega);
                second += (C(u[k]) - C(v[k]) * omega) * Expression.Pow(x, C(a + k) - omega);
            }
        }
        else
        {
            Expression beta = PolynomialRoots.IsSquare(-m, out var b) ? C(b) : Expression.Sqrt(C(-m));
            var angle = (beta * Expression.Ln(x)).Tidy();
            var (cos, sin) = (Expression.Cos(angle), Expression.Sin(angle));
            for (int k = 0; k < terms; k++)
            {
                if (u[k].IsZero && v[k].IsZero)
                {
                    continue;
                }

                var power = Expression.Pow(x, C(a + k));
                first += power * (C(u[k]) * cos - (C(v[k]) * beta).Tidy() * sin);
                second += power * ((C(v[k]) * beta).Tidy() * cos + C(u[k]) * sin);
            }
        }
        var result = new RadicalSeriesSolution(a, m, u, v, first.Tidy(), second.Tidy());
        Steps.AddFormula(m.IsNegative ? "Real solutions (real and imaginary part)" : "Series solutions for r = a ± √m",
            $"y_1 = {result.First.ToLatex()} + \\dots,\\quad y_2 = {result.Second.ToLatex()} + \\dots", "Frobenius method");
        return result;
    }
}

/// <summary>
/// $x^2Dy'' + xPy' + Qy = 0$ with $D(0) = 1$, given by the Taylor coefficients at $0$: for rational $p$, $q$ the equation
/// $x^2y'' + x\,p\,y' + q\,y = 0$ multiplied by their common denominator $D$ (polynomials), otherwise $D = 1$ and the series
/// of $p$ and $q$.
/// </summary>
internal sealed record FrobeniusEquation(Func<int, Rational> D, Func<int, Rational> P, Func<int, Rational> Q)
{
    /// <summary>$F_j(s) = d_js(s - 1) + p_js + q_j$, the factor of $a_k$ in the coefficient of $x^{r+k+j}$ ($s = r + k$).</summary>
    public Rational F(int j, Rational s) => D(j) * s * (s - 1) + P(j) * s + Q(j);

    /// <summary>$F_j'(s)$.</summary>
    public Rational DerivativeF(int j, Rational s) => D(j) * (2 * s - 1) + P(j);

    /// <summary>$F_0(r) = r^2 + (p(0) - 1)r + q(0)$.</summary>
    public Polynomial<Rational> Indicial => Polynomial.Of([Q(0), P(0) - 1, Rational.One]);

    public static FrobeniusEquation Read(Expression p, Expression q, Expression x)
    {
        var xv = VariableNames.Of(x);
        var (tp, tq) = (p.Tidy(), q.Tidy());
        if (Quotient(tp, xv) is not { } rp || Quotient(tq, xv) is not { } rq)
        {
            var sp = Series(tp, xv);
            var sq = Series(tq, xv);
            return new FrobeniusEquation(j => j == 0 ? Rational.One : Rational.Zero, j => sp[j], j => sq[j]);
        }

        var (pn, pd) = rp;
        var (qn, qd) = rq;
        Polynomial<Rational> common;
        using (Steps.Suppress())
        {
            common = PolyMath.Gcd(pd, qd);
        }

        var cofactor = qd.DivRem(common).Quotient;
        var d = pd * cofactor;
        var d0 = d.Evaluate(Rational.Zero);
        if (d0.IsZero)
        {
            throw new NotSupportedException("p and q must be finite at 0 (otherwise 0 is not a regular singular point).");
        }

        var scale = 1 / d0;
        return new FrobeniusEquation(Coefficient(scale * d), Coefficient(scale * (pn * cofactor)),
            Coefficient(scale * (qn * pd.DivRem(common).Quotient)));
    }

    private static Func<int, Rational> Coefficient(Polynomial<Rational> p) => j => j <= p.Degree ? p[j] : Rational.Zero;

    private static PowerSeries<Rational> Series(Expression e, string x)
        => RationalTaylor.TryExpand(e, x)
           ?? throw new NotSupportedException($"{e} has no Taylor series at 0 with rational coefficients that can be expanded.");

    private static (Polynomial<Rational> Numerator, Polynomial<Rational> Denominator)? Quotient(Expression e, string x)
    {
        if (Polynomial.TryFrom(e, x, out var polynomial))
        {
            return (polynomial, Polynomial.Of(1));
        }

        return RationalFunctions.TryParse(e, x, out var n, out var d) ? (n, d) : null;
    }
}
