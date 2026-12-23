using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    #region Irreducible cubic factors of the denominator

    /// <summary>
    /// An irreducible cubic factor $q$ of multiplicity $m$ of a denominator with the numerator $N$ of its part $N/q^m$ and the
    /// principal part at a root $\rho$: $N/q^m = \sum_{l=1}^{m} a_{-l}(\rho)\,(x - \rho)^{-l} + (\text{analytic})$, where each
    /// coefficient is a polynomial of degree $\le 2$ in $\rho$ (an element of $\mathbb{Q}(\rho) = \mathbb{Q}[y]/(q)$); the same
    /// polynomials serve all three roots. <see cref="Residue"/> is $a_{-1}$; for $m = 1$ it is $N\,(q')^{-1} \bmod q$.
    /// </summary>
    internal sealed record CubicPart(Polynomial<Rational> Factor, Polynomial<Rational> Numerator, int Multiplicity,
        IReadOnlyList<Polynomial<Rational>> PrincipalPart)
    {
        /// <summary>$a_{-1}$: the residue at every root $\rho$ is $r(\rho)$.</summary>
        public Polynomial<Rational> Residue => PrincipalPart[0];

        /// <summary>The roots have no simple closed form: the result is a sum over them.</summary>
        public bool IsRootSum => Factor.Degree > 3;

        /// <summary>
        /// $\sum_\rho \sum_l a_{-l}(\rho)\,g_l(\rho)$ over all roots of the factor, as an exact <see cref="RootSumExpression"/>; $g_l$ is the image of
        /// $(x - \rho)^{-l}$. A simple pole uses the shorter form $a_{-1}(\rho) = N(\rho)/q'(\rho)$.
        /// </summary>
        public Expression RootSum(Func<Expression, int, Expression> image)
            => new RootSumExpression(Factor.Coefficients, root =>
            {
                if (Multiplicity == 1)
                {
                    return (Numerator.ToExpression(root) * image(root, 1) / Factor.Derivative().ToExpression(root)).Tidy();
                }

                Expression sum = C(0);
                for (int l = 1; l <= Multiplicity; l++)
                {
                    if (!PrincipalPart[l - 1].IsZero)
                    {
                        sum += PrincipalPart[l - 1].ToExpression(root) * image(root, l);
                    }
                }

                return sum.Tidy();
            });

        /// <summary>The same factor with the single coefficient <paramref name="r"/> (for residue sums of one power).</summary>
        public CubicPart WithResidue(Polynomial<Rational> r) => this with { PrincipalPart = [r] };
    }

    /// <summary>
    /// The roots of a monic irreducible cubic $q$ as real expressions: three real roots, or one real root and the pair
    /// $\sigma \pm i\omega$ ($\omega \gt 0$).
    /// </summary>
    internal sealed record CubicRoots(Expression[] Real, Expression? Sigma, Expression? Omega);

    /// <summary>
    /// Splits the proper fraction $P/Q$ into $P_0/Q_0 + \sum_i N_i/q_i^{m_i}$, where the $q_i$ are the irreducible cubic factors of
    /// $Q$ over $\mathbb{Q}$ (multiplicity $m_i$) and $Q = Q_0\prod q_i^{m_i}$, together with the principal parts at their roots. With
    /// <paramref name="higher"/> this includes the irreducible factors of higher degree whose roots have no simple closed form
    /// (<see cref="CubicPart.IsRootSum"/>).
    /// </summary>
    internal static (Polynomial<Rational> Num, Polynomial<Rational> Den, List<CubicPart> Cubics)? SplitCubicFactors(
        Polynomial<Rational> p, Polynomial<Rational> q, bool higher = false)
    {
        var cubics = new List<CubicPart>();
        if (q.Degree < 3)
        {
            return (p, q, cubics);
        }

        var factorization = PolynomialRoots.Factor(q.Coefficients);
        foreach (var f in factorization.Factors)
        {
            if (!f.IsIrreducible || f.Degree < 3 || (f.Degree > 3 && (!higher || PolynomialRoots.TryExactRoots(f.Factor.Coefficients, out _))))
            {
                continue;
            }

            int mult = f.Multiplicity;
            var c = Polynomial.Of(f.Factor.Coefficients).MakeMonic();
            var cm = c.Pow(mult);
            var h = q.DivRem(cm);
            if (!h.Remainder.IsZero)
            {
                return null;
            }

            var rest = h.Quotient;
            // P/(c^m·H) = N/c^m + P₀/H with N = P·H⁻¹ mod c^m and P₀ = (P - N·H)/c^m
            var n = (p * InverseModulo(rest, cm)).DivRem(cm).Remainder;
            var (p0, zero) = (p - n * rest).DivRem(cm);
            if (!zero.IsZero)
            {
                return null;
            }

            var principal = CubicPrincipalPart(n, c, mult);
            cubics.Add(new CubicPart(c, n, mult, principal));
            if (Steps.IsRecording)
            {
                var X = Expression.Variable("x");
                var R = Expression.Variable("rho");
                var den = mult == 1 ? c.ToExpression(X).ToLatex() : $"({c.ToExpression(X).ToLatex()})^{{{mult}}}";
                var parts = string.Join(" + ", principal.Select((a, l) => $"\\frac{{{a.ToExpression(R).ToLatex()}}}{{(x - \\rho)^{{{l + 1}}}}}"));
                Steps.AddFormula(mult == 1 ? "Split off the irreducible factor (Bézout identity)"
                        : "Split off the repeated irreducible factor (Bézout identity) and expand at a root ρ",
                    $"\\frac{{{n.ToExpression(X).ToLatex()}}}{{{den}}} = {parts} + \\dots", "partial fractions");
            }
            p = p0;
            q = rest;
        }
        return (p, q, cubics);
    }

    /// <summary>
    /// Principal part of $N/q^m$ at a root $\rho$ of the monic irreducible cubic $q$: with $u = x - \rho$ and $q(x) = u\,Q_\rho(x)$,
    /// $N/q^m = u^{-m}G(u)$ with $G = N/Q_\rho^{\,m}$ analytic at $u = 0$, so $a_{-l} = g_{m-l}$ from the Taylor coefficients $g_k$
    /// of $G$, computed in $\mathbb{Q}(\rho)$ (polynomials in $\rho$ reduced modulo $q$).
    /// </summary>
    internal static List<Polynomial<Rational>> CubicPrincipalPart(Polynomial<Rational> n, Polynomial<Rational> c, int m)
    {
        Polynomial<Rational> Red(Polynomial<Rational> a) => a.DivRem(c).Remainder;
        // Taylor shift p(ρ + u) = Σ_k u^k Σ_i p_i binom(i, k) ρ^{i-k}
        Polynomial<Rational>[] Shift(Polynomial<Rational> poly, int terms)
        {
            var r = new Polynomial<Rational>[terms];
            for (int k = 0; k < terms; k++)
            {
                var acc = Polynomial.Of();
                for (int i = k; i <= poly.Degree; i++)
                {
                    if (!poly[i].IsZero)
                    {
                        acc = acc + Polynomial.Monomial(poly[i] * Binomial(i, k), i - k);
                    }
                }

                r[k] = Red(acc);
            }
            return r;
        }
        Polynomial<Rational>[] MulSeries(Polynomial<Rational>[] a, Polynomial<Rational>[] b)
        {
            var r = new Polynomial<Rational>[m];
            for (int k = 0; k < m; k++)
            {
                var acc = Polynomial.Of();
                for (int j = 0; j <= k; j++)
                {
                    acc = acc + a[j] * b[k - j];
                }

                r[k] = Red(acc);
            }
            return r;
        }
        var qrho = Shift(c, m + 1).Skip(1).ToArray();          // Q_ρ(ρ + u) = q(ρ + u)/u
        var den = Enumerable.Range(0, m).Select(k => k == 0 ? Polynomial.Of(1) : Polynomial.Of()).ToArray();
        for (int i = 0; i < m; i++)
        {
            den = MulSeries(den, qrho);
        }

        var num = Shift(n, m);
        var inv0 = InverseModulo(den[0], c);
        var g = new Polynomial<Rational>[m];
        for (int k = 0; k < m; k++)
        {
            var acc = num[k];
            for (int j = 1; j <= k; j++)
            {
                acc = acc - den[j] * g[k - j];
            }

            g[k] = Red(Red(acc) * inv0);
        }
        return [.. Enumerable.Range(1, m).Select(l => g[m - l])];
    }

    private static Rational Binomial(int n, int k)
    {
        Rational r = Rational.One;
        for (int i = 1; i <= k; i++)
        {
            r = r * (n - k + i) / i;
        }

        return r;
    }

    /// <summary>$a^{-1} \bmod m$ for coprime $a$, $m$ (extended Euclidean algorithm).</summary>
    private static Polynomial<Rational> InverseModulo(Polynomial<Rational> a, Polynomial<Rational> m)
    {
        // invariant: s_i·a ≡ r_i (mod m)
        Polynomial<Rational> r0 = m, r1 = a.DivRem(m).Remainder, s0 = Polynomial.Of(), s1 = Polynomial.Of(1);
        while (r1.Degree >= 1)
        {
            var (quo, rem) = r0.DivRem(r1);
            (r0, r1) = (r1, rem);
            (s0, s1) = (s1, s0 - quo * s1);
        }
        if (r1.IsZero)
        {
            throw new ArgumentException("The polynomials are not coprime.");
        }

        return ((1 / r1[0]) * s1).DivRem(m).Remainder;
    }

    /// <summary>
    /// The roots of the monic irreducible cubic $x^3 + a x^2 + b x + c$. With $x = y - a/3$ it becomes $y^3 + p y + q$ and with
    /// $\Delta = q^2/4 + p^3/27$: for $\Delta \gt 0$ Cardano's formula $y_0 = u + v$, $u, v = \sqrt[3]{-q/2 \pm \sqrt\Delta}$, and the
    /// pair $-\frac{u + v}{2} \pm i\frac{\sqrt3}{2}(u - v)$; for $\Delta \lt 0$ the trigonometric form
    /// $y_k = 2\sqrt{-p/3}\cos\left(\frac13\arccos\left(\frac{3q}{2p}\sqrt{-3/p}\right) - \frac{2\pi k}{3}\right)$. ($\Delta = 0$ would
    /// mean a repeated, hence rational, root.)
    /// </summary>
    internal static CubicRoots RootsOfCubic(Polynomial<Rational> cubic)
    {
        var m = cubic.MakeMonic();
        Rational a = m[2], b = m[1], c = m[0];
        var p = b - a * a / 3;
        var q = 2 * a * a * a / 27 - a * b / 3 + c;
        var delta = q * q / 4 + p * p * p / 27;
        var shift = C(-a / 3);
        Expression Shift(Expression y) => (a.IsZero ? y : y + shift).Tidy();
        if (delta.IsPositive)
        {
            var root = SurdExpression(delta);
            var u = Expression.Function("cbrt", (C(-q / 2) + root).Tidy());
            var v = Expression.Function("cbrt", (C(-q / 2) - root).Tidy());
            var sigma = Shift(-(u + v) / C(2));
            var omega = (Expression.Sqrt(C(3)) / C(2) * (u - v)).Tidy();
            Steps.Add("Irreducible cubic with Δ = q²/4 + p³/27 > 0: one real root and a complex pair (Cardano's formula)", null, "Cardano's formula");
            return new CubicRoots([Shift(u + v)], sigma, omega);
        }
        Steps.Add("Irreducible cubic with Δ = q²/4 + p³/27 < 0: three real roots (trigonometric form)", null, "trigonometric method");
        var radius = C(2) * Expression.Sqrt(C(-p / 3));
        var phi = Expression.Function("arccos", (C(3 * q / (2 * p)) * Expression.Sqrt(C(-3 / p))).Tidy()) / C(3);
        return new CubicRoots([.. Enumerable.Range(0, 3).Select(k => Shift(radius * (k == 0 ? Expression.Cos(phi)
            : Expression.Cos(phi - C(new Rational(2 * k, 3)) * Expression.Pi))))], null, null);
    }

    /// <summary>$\sqrt r$ for a positive rational, with square factors pulled out.</summary>
    private static Expression SurdExpression(Rational r)
    {
        var (k, d) = PolynomialRoots.SqrtParts(r);
        if (d.IsOne)
        {
            return C(k);
        }

        return k.IsOne ? Expression.Sqrt(C(d)) : C(k) * Expression.Sqrt(C(d));
    }

    /// <summary>$r(\rho) = r_0 + r_1\rho + r_2\rho^2$ for a real root expression.</summary>
    internal static Expression AtRoot(Polynomial<Rational> r, Expression rho)
    {
        Expression? acc = null;
        for (int k = 0; k <= r.Degree; k++)
        {
            if (r[k].IsZero)
            {
                continue;
            }

            var term = k == 0 ? C(r[k]) : C(r[k]) * (k == 1 ? rho : Expression.Pow(rho, C(k)));
            acc = acc is null ? term : acc + term;
        }
        return acc ?? Zero;
    }

    /// <summary>Real and imaginary part of $r(\sigma + i\omega)$ for $r$ of degree $\le 2$.</summary>
    internal static (Expression Re, Expression Im) AtComplexRoot(Polynomial<Rational> r, Expression sigma, Expression omega)
    {
        Rational r0 = r[0], r1 = r.Degree >= 1 ? r[1] : Rational.Zero, r2 = r.Degree >= 2 ? r[2] : Rational.Zero;
        // r(σ + iω) = r₀ + r₁σ + r₂(σ² - ω²) + iω(r₁ + 2r₂σ)
        var re = C(r0) + C(r1) * sigma + C(r2) * (Expression.Pow(sigma, C(2)) - Expression.Pow(omega, C(2)));
        var im = omega * (C(r1) + C(2 * r2) * sigma);
        return (re.Tidy(), im.Tidy());
    }

    /// <summary>
    /// $\sum_\rho r(\rho)\,g(\rho)$ over the three roots of the cubic, with $g$ given for real roots and, for the pair
    /// $\sigma \pm i\omega$, as the real and imaginary part of $g(\sigma + i\omega)$: the pair contributes
    /// $2(\operatorname{Re} r\,\operatorname{Re} g - \operatorname{Im} r\,\operatorname{Im} g)$.
    /// </summary>
    internal static Expression CubicResidueSum(CubicPart part, Func<Expression, Expression> realTerm,
        Func<Expression, Expression, (Expression Re, Expression Im)> complexTerm)
    {
        var roots = RootsOfCubic(part.Factor);
        Expression? acc = null;
        foreach (var rho in roots.Real)
        {
            var coefficient = AtRoot(part.Residue, rho);
            if (coefficient.IsZero)
            {
                continue;
            }

            var term = coefficient * realTerm(rho);
            acc = acc is null ? term : acc + term;
        }
        if (roots.Sigma is { } sigma && roots.Omega is { } omega)
        {
            var (re, im) = AtComplexRoot(part.Residue, sigma, omega);
            var (gRe, gIm) = complexTerm(sigma, omega);
            var pair = C(2) * (re * gRe - im * gIm);
            acc = acc is null ? pair : acc + pair;
        }
        return acc ?? Zero;
    }

    /// <summary>The sum of the regular partial-fraction terms and the terms of the cubic factors.</summary>
    internal static Expression WithCubic(Expression regular, Expression? cubic)
        => cubic is null ? regular : regular.IsZero ? cubic : regular + cubic;

    #endregion
}
