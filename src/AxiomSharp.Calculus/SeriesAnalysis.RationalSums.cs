using AxiomSharp.AdvancedFunctions;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class SeriesAnalysis
{
    /// <summary>
    /// $\sum_{n \ge k} P(n)/Q(n)$ for $\deg Q \ge \deg P + 2$ when $Q$ splits into rational linear factors, through the digamma
    /// and (Hurwitz) zeta functions. Every other denominator, and a Hurwitz value $\zeta(m, a)$ without a form in $\zeta(m)$, gives the
    /// exact sum over the poles with $\psi$ and its derivatives; <c>null</c> only if the series diverges or has a pole in the range.
    /// </summary>
    /// <remarks>
    /// Partial fractions $\frac{P}{Q} = \sum_j\sum_{m=1}^{M_j}\frac{c_{j,m}}{(n - r_j)^m}$ give, with $a_j = k - r_j \gt 0$,
    /// $\sum_{n\ge k}\frac{1}{(n-r_j)^m} = \zeta(m, a_j)$ for $m \ge 2$ and $\sum_{n \ge k}\sum_j\frac{c_{j,1}}{n - r_j} = -\sum_j c_{j,1}\psi(a_j)$
    /// (valid because $\sum_j c_{j,1} = 0$ when $\deg Q \ge \deg P + 2$). Arguments are reduced to $(0, 1]$ with
    /// $\psi(x+1) = \psi(x) + \frac1x$ and $\zeta(m, x+1) = \zeta(m, x) - x^{-m}$. Then $\psi(1) = -\gamma$, Gauss's digamma theorem
    /// $\psi(\frac pq) = -\gamma - \ln 2q - \frac\pi2\cot\frac{\pi p}{q} + 2\sum_{l=1}^{\lfloor (q-1)/2\rfloor}\cos\frac{2\pi l p}{q}\,\ln\sin\frac{\pi l}{q}$
    /// (the $\gamma$ terms cancel), $\zeta(m, 1) = \zeta(m)$ and $\zeta(m, \frac12) = (2^m - 1)\zeta(m)$; $\zeta(2l)$ is the rational
    /// multiple $\frac{(-1)^{l+1}B_{2l}(2\pi)^{2l}}{2(2l)!}$ of $\pi^{2l}$, odd values stay as <c>zeta(m)</c>.
    /// </remarks>
    private static Expression? RationalSum(Expression term, string n, int start)
    {
        if (!RationalFunctions.TryParse(term, n, out var p, out var q) || p.IsZero || q.Degree < p.Degree + 2)
        {
            return null;
        }

        var (roots, rest) = q.RationalRootsWithMultiplicity();
        if (roots.Any(r => r.Root.IsInteger && r.Root >= start))
        {
            return null;            // a pole inside the summation range
        }

        Expression? quadraticPart = null;
        Rational quadraticResidueSum = Rational.Zero;
        if (rest.Degree > 0)
        {
            quadraticPart = QuadraticFactorSum(p, q, rest, start, out quadraticResidueSum);
            if (quadraticPart is null)
            {
                return DigammaSum(p, q, start);
            }
        }

        Rational rational = Rational.Zero;
        var digamma = new Dictionary<Rational, Rational>();                               // ψ(a') with a' ∈ (0, 1] -> coefficient
        var zeta = new Dictionary<(int M, Rational A), Rational>();                      // ζ(m, a') -> coefficient
        var latex = new List<string>();
        foreach (var (root, multiplicity) in roots)
        {
            var coefficients = PartialFractionCoefficients(p, q, root, multiplicity);    // c_{j,1..M}
            var a = start - root;
            var reduced = a - Rational.Ceiling(a) + 1;                                    // a' ∈ (0, 1], a = a' + L
            var shift = (int)(a - reduced).Numerator;
            for (int m = 1; m <= multiplicity; m++)
            {
                var c = coefficients[m - 1];
                if (c.IsZero)
                {
                    continue;
                }

                latex.Add($"\\frac{{{LatexFormatter.Format(c)}}}{{{(m == 1 ? "" : "(")}{(Expression.Variable(n) - C(root)).Tidy().ToLatex()}{(m == 1 ? "" : $")^{{{m}}}")}}}");
                if (m == 1)
                {
                    // -c ψ(a) = -c ψ(a') - c Σ_{i<L} 1/(a' + i)    (L < 0: + c Σ_{i=1}^{-L} 1/(a' - i))
                    digamma[reduced] = digamma.GetValueOrDefault(reduced, Rational.Zero) - c;
                    for (int i = 0; i < shift; i++)
                    {
                        rational -= c / (reduced + i);
                    }

                    for (int i = 1; i <= -shift; i++)
                    {
                        rational += c / (reduced - i);
                    }
                }
                else
                {
                    // c ζ(m, a) = c ζ(m, a') - c Σ_{i<L} (a' + i)^{-m}    (L < 0: + c Σ_{i=1}^{-L} (a' - i)^{-m})
                    zeta[(m, reduced)] = zeta.GetValueOrDefault((m, reduced), Rational.Zero) + c;
                    for (int i = 0; i < shift; i++)
                    {
                        rational -= c / Rational.Pow(reduced + i, m);
                    }

                    for (int i = 1; i <= -shift; i++)
                    {
                        rational += c / Rational.Pow(reduced - i, m);
                    }
                }
            }
        }
        if (!(digamma.Values.Aggregate(Rational.Zero, (s, c) => s + c) - quadraticResidueSum).IsZero)
        {
            return null;   // would diverge
        }

        Expression total = C(rational);
        if (quadraticPart is not null)
        {
            total += quadraticPart;
        }

        foreach (var (a, c) in digamma)
        {
            if (c.IsZero || a.IsOne)
            {
                continue;                                            // ψ(1) + γ = 0
            }

            total += C(c) * DigammaPlusGamma(a);
        }
        foreach (var ((m, a), c) in zeta)
        {
            if (c.IsZero)
            {
                continue;
            }

            if (!a.IsOne && a != new Rational(1, 2))
            {
                return DigammaSum(p, q, start);                      // no zeta value: polygamma sum over the poles
            }

            var factor = a.IsOne ? Rational.One : BigInteger.Pow(2, m) - 1;
            total += C(c * factor) * RiemannZeta(m);
        }
        Steps.AddFormula("Partial fractions", $"{term.ToLatex()} = {string.Join(" + ", latex)}", "partial fractions");
        Steps.AddFormula("Digamma and zeta values",
            @"\sum_{n\ge k}\frac{1}{(n-r)^m} = \zeta(m, k-r)\ (m\ge2),\quad \sum_{n\ge k}\sum_j \frac{c_j}{n-r_j} = -\sum_j c_j\,\psi(k-r_j)", "digamma function");
        return total.Tidy();
    }

    // Σ_{n≥k} 1/(n+s)^m = (-1)^m ψ^(m-1)(k+s)/(m-1)! for m ≥ 2; the terms of order 1 sum to -Σ c ψ(k+s), because their
    // coefficients add up to 0 when the term is O(1/n^2)
    private static Expression? ParameterRationalSum(Expression term, string n, int start)
    {
        if (ParameterFractions.Decompose(term, n, direct: true) is not { } fractions
            || fractions.NumeratorDegree > fractions.DenominatorDegree - 2
            || fractions.Poles.Any(p => p.Shift is ConstantExpression { Value: var s } && s.IsInteger && -s >= start))
        {
            return null;            // not of this form, divergent, or a pole inside the summation range
        }

        Expression total = C(0);
        foreach (var pole in fractions.Poles)
        {
            var name = pole.Order == 1 ? "digamma" : "polygamma" + (pole.Order - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var factor = pole.Order % 2 == 0 ? Rational.One : -Rational.One;
            for (int i = 2; i < pole.Order; i++)
            {
                factor /= i;
            }

            total += C(factor) * pole.Coefficient * Expression.Function(name, C(start) + pole.Shift);
        }

        SpecialFunctionRegistration.EnsureRegistered();
        Steps.AddFormula("Partial fractions over the parameters, digamma and polygamma functions",
            @"\sum_{n\ge k}\frac{1}{(n+s)^m} = \frac{(-1)^m}{(m-1)!}\,\psi^{(m-1)}(k+s)\ (m\ge2),\quad \sum_{n\ge k}\sum_j \frac{c_j}{n+s_j} = -\sum_j c_j\,\psi(k+s_j)",
            "digamma function");
        return total.Tidy();
    }

    /// <summary>
    /// The contribution of simple irreducible quadratic factors $n^2 + bn + c$ ($b$ an integer, complex roots $r, \bar r$,
    /// $r = -\frac b2 + i\omega$) to $\sum_{n\ge k} P/Q$: with the residue $\gamma i = P(r)/Q'(r)$ (it must be purely imaginary, otherwise
    /// $\operatorname{Re}\psi$ at a complex point would remain), $-\bigl(i\gamma\,\psi(k - r) - i\gamma\,\psi(k - \bar r)\bigr) =
    /// -2\gamma\operatorname{Im}\psi(x + i\omega)$ with $x = k + \frac b2 \in \frac12\mathbb{Z}$, and
    /// $\operatorname{Im}\psi(i\omega) = \frac{1}{2\omega} + \frac\pi2\coth\pi\omega$,
    /// $\operatorname{Im}\psi(\frac12 + i\omega) = \frac\pi2\tanh\pi\omega$ (reflection formula), shifted by
    /// $\operatorname{Im}\frac{1}{x + i\omega} = -\frac{\omega}{x^2 + \omega^2}$. <c>null</c> if a factor does not have this form.
    /// </summary>
    private static Expression? QuadraticFactorSum(Polynomial<Rational> p, Polynomial<Rational> q, Polynomial<Rational> rest, int start,
        out Rational realResidueSum)
    {
        realResidueSum = Rational.Zero;
        var factorization = Antiderivatives.Quiet(() => AxiomSharp.Core.Solving.PolynomialRoots.Factor(rest.Coefficients));
        var dq = q.Derivative();
        Expression total = C(0);
        foreach (var f in factorization.Factors)
        {
            if (f.Degree != 2 || f.Multiplicity != 1)
            {
                return null;
            }

            Rational b = f.Factor.Coefficients[1] / f.Factor.Coefficients[2], c0 = f.Factor.Coefficients[0] / f.Factor.Coefficients[2];
            var d4 = 4 * c0 - b * b;
            if (!d4.IsPositive || !b.IsInteger)
            {
                return null;
            }

            bool square = AxiomSharp.Core.Solving.PolynomialRoots.IsSquare(d4, out var s);
            var root = square
                ? AlgebraicNumber.Gaussian(-b / 2, s / 2)
                : new AlgebraicNumber(-b / 2, Rational.Zero, Rational.Zero, new Rational(1, 2), d4);
            AlgebraicNumber Eval(Polynomial<Rational> poly)
            {
                var acc = AlgebraicNumber.Zero;
                for (int i = poly.Degree; i >= 0; i--)
                {
                    acc = acc * root + AlgebraicNumber.Of(poly[i]);
                }

                return acc;
            }
            var residue = Eval(p) / Eval(dq);
            if (!(residue.A.IsZero && residue.B.IsZero))
            {
                return null;                     // Re ψ at a complex point has no closed form
            }

            var gamma = AlgebraicNumber.Make(residue.C, residue.E, Rational.Zero, Rational.Zero, residue.D).RealExpression();
            var omega = square ? C(s / 2) : Expression.Sqrt(C(d4)) / C(2);
            var x = start + b / 2;
            var x0 = x - Rational.Floor(x);                                               // 0 or 1/2
            var pi = Expression.Pi;
            Expression im = x0.IsZero
                ? 1 / (C(2) * omega) + pi / C(2) * Expression.Function("coth", pi * omega)
                : pi / C(2) * Expression.Function("tanh", pi * omega);
            Rational shift = Rational.Zero;                                               // Σ 1/(j² + ω²), ω·shift is added
            for (var j = x0; j < x; j += 1)
            {
                shift -= 1 / (j * j + d4 / 4);
            }

            for (var j = x; j < x0; j += 1)
            {
                shift += 1 / (j * j + d4 / 4);
            }

            if (!shift.IsZero)
            {
                im += C(shift) * omega;
            }

            total += C(-2) * gamma * im;
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Irreducible quadratic factor: imaginary part of the digamma function (reflection formula)",
                    $"\\operatorname{{Res}}_{{r}} = {(gamma * Expression.Variable("i")).Tidy().ToLatex()},\\quad -2\\gamma\\,\\operatorname{{Im}}\\psi({LatexFormatter.Format(x)} + i\\omega) = {(C(-2) * gamma * im).Tidy().ToLatex()}",
                    "digamma function");
            }
        }
        return total.Tidy();
    }

    /// <summary>Coefficients $c_m$ of $\frac{c_m}{(n-r)^m}$, $m = 1..M$, in the partial fraction decomposition of $P/Q$ at the root $r$ of order $M$.</summary>
    private static Rational[] PartialFractionCoefficients(Polynomial<Rational> p, Polynomial<Rational> q, Rational r, int multiplicity)
    {
        // Taylor coefficients at r: P(r + u) = Σ a_i u^i, Q(r + u) = u^M Σ b_i u^i with b_i = Q^{(i+M)}(r)/(i+M)!
        int order = multiplicity;
        var a = new Rational[order];
        var b = new Rational[order];
        var dp = p;
        var dq = q;
        Rational factorial = Rational.One;
        for (int i = 0; i < multiplicity; i++) { dq = dq.Derivative(); factorial *= i + 1; }
        var qFactorial = factorial;                                                       // M!
        Rational pFactorial = Rational.One;
        for (int i = 0; i < order; i++)
        {
            if (i > 0) { pFactorial *= i; qFactorial *= i + multiplicity; }
            a[i] = dp.Evaluate(r) / pFactorial;
            b[i] = dq.Evaluate(r) / qFactorial;
            dp = dp.Derivative();
            dq = dq.Derivative();
        }
        // h = P/(Q/(n-r)^M) = Σ d_i u^i;   c_{M-i} = d_i
        var d = new Rational[order];
        for (int i = 0; i < order; i++)
        {
            var s = a[i];
            for (int l = 1; l <= i; l++)
            {
                s -= b[l] * d[i - l];
            }

            d[i] = s / b[0];
        }
        var c = new Rational[multiplicity];
        for (int i = 0; i < order; i++)
        {
            c[multiplicity - 1 - i] = d[i];
        }

        return c;
    }

    /// <summary>$\psi(p/q) + \gamma$ for $0 \lt p/q \lt 1$ by Gauss's digamma theorem.</summary>
    private static Expression DigammaPlusGamma(Rational x)
    {
        int p = (int)x.Numerator, q = (int)x.Denominator;
        if (q == 2)
        {
            return -2 * Expression.Function("ln", C(2));
        }

        var pi = Expression.Pi;
        Expression r = -Expression.Function("ln", C(2 * q)) - pi / 2 * Expression.Function("cot", C(new Rational(p, q)) * pi);
        for (int l = 1; l <= (q - 1) / 2; l++)
        {
            r += 2 * Expression.Cos(C(new Rational(2 * l * p, q)) * pi) * Expression.Function("ln", Expression.Sin(C(new Rational(l, q)) * pi));
        }

        return r;
    }

    /// <summary>$\zeta(m)$: a rational multiple of $\pi^m$ for even $m$, otherwise the symbolic (evaluable) <c>zeta(m)</c>.</summary>
    private static Expression RiemannZeta(int m)
    {
        if (m % 2 == 1)
        {
            return Expression.Function("zeta", C(m));
        }
        // ζ(2l) = (-1)^{l+1} B_{2l} (2π)^{2l} / (2 (2l)!)
        var bernoulli = Bernoulli(m);
        var factorial = Rational.One;
        for (int i = 2; i <= m; i++)
        {
            factorial *= i;
        }

        var coefficient = ((m / 2) % 2 == 1 ? 1 : -1) * bernoulli * BigInteger.Pow(2, m) / (2 * factorial);
        return C(coefficient) * Expression.Pow(Expression.Pi, C(m));
    }

    // all poles simple: Σ_{n≥k} P(n)/Q(n) = -Σ_{Q(α)=0} P(α)/Q'(α) ψ(k - α), because the residues add up to 0
    private static Expression? DigammaSum(Polynomial<Rational> p, Polynomial<Rational> q, int start)
    {
        (p, q) = RationalFunctions.Reduce(p, q);
        // the roots of multiplicity m: P/Q = Σ_j c_j/(n - α)^j near α, and Σ_{n≥k} (n - α)^-j = (-1)^j ψ^(j-1)(k - α)/(j - 1)!
        Expression sum = C(0);
        foreach (var group in PolynomialRoots.Factor(q.Coefficients).Factors.GroupBy(f => f.Multiplicity))
        {
            int m = group.Key;
            var roots = group.Select(f => f.Factor).Aggregate((a, b) => a * b);
            var coefficients = Laurent(p, q, m, roots);
            sum += new RootSumExpression(roots.Coefficients, root =>
            {
                var c = coefficients.Select(u => u.ToExpression(root)).ToArray();
                Expression total = -c[1] * new FunctionExpression("digamma", C(start) - root);
                Rational factorial = 1;
                for (int j = 2; j <= m; j++)
                {
                    factorial *= j - 1;
                    total += C((j % 2 == 0 ? 1 : -1) / factorial) * c[j] * new FunctionExpression($"polygamma{j - 1}", C(start) - root);
                }
                return total.Tidy();
            });
        }
        sum = sum.Tidy();
        Steps.AddFormula("Sum over the poles: $\\sum_\\alpha\\bigl(-c_1\\psi(k - \\alpha) + \\sum_{j\\ge2} \\frac{(-1)^j c_j}{(j-1)!}\\psi^{(j-1)}(k - \\alpha)\\bigr)$", sum.ToLatex(), "digamma function");
        return sum;
    }

    /// <summary>
    /// The principal part $\sum_{j=1}^{m} c_j (n - \alpha)^{-j}$ of $P/Q$ at a root $\alpha$ of multiplicity $m$, as expressions in $\alpha$:
    /// with $P(\alpha + t) = \sum a_i t^i$ and $Q(\alpha + t) = t^m \sum b_i t^i$ ($a_i = P^{(i)}(\alpha)/i!$, $b_i = Q^{(m+i)}(\alpha)/(m+i)!$)
    /// the series quotient $\sum d_l t^l$ gives $c_{m-l} = d_l$. All of them are polynomials in $\alpha$ reduced modulo the polynomial
    /// <paramref name="roots"/> of the roots; $b_0$ does not vanish there and is inverted by the extended Euclidean algorithm.
    /// </summary>
    internal static Polynomial<Rational>[] Laurent(Polynomial<Rational> p, Polynomial<Rational> q, int m, Polynomial<Rational> roots)
    {
        Polynomial<Rational> Taylor(Polynomial<Rational> f, int i)
        {
            Rational factorial = 1;
            for (int k = 2; k <= i; k++)
            {
                factorial *= k;
            }

            for (int k = 0; k < i; k++)
            {
                f = f.Derivative();
            }

            return f.Scale(1 / factorial) % roots;
        }
        var inverse = Inverse(Taylor(q, m), roots);
        var d = new Polynomial<Rational>[m];
        for (int l = 0; l < m; l++)
        {
            var numerator = Taylor(p, l);
            for (int i = 1; i <= l; i++)
            {
                numerator -= Taylor(q, m + i) * d[l - i] % roots;
            }

            d[l] = numerator * inverse % roots;
        }
        var c = new Polynomial<Rational>[m + 1];
        c[0] = p - p;
        for (int l = 0; l < m; l++)
        {
            c[m - l] = d[l];
        }

        return c;
    }

    // u^-1 modulo the square-free r (u coprime to r)
    private static Polynomial<Rational> Inverse(Polynomial<Rational> u, Polynomial<Rational> r)
    {
        var (a, b) = (r, u % r);
        var (s0, s1) = (u - u, u.Constant(Rational.One));                   // coefficients of u: s_i u ≡ remainder
        while (!b.IsZero)
        {
            var (quotient, remainder) = a.DivRem(b);
            (a, b) = (b, remainder);
            (s0, s1) = (s1, s0 - quotient * s1);
        }
        if (a.Degree != 0)
        {
            throw new InvalidOperationException("The leading Laurent coefficient vanishes at a root.");
        }

        return s0.Scale(1 / a.LeadingCoefficient) % r;
    }

    /// <summary>Bernoulli number $B_m$ from $\sum_{j=0}^{m}\binom{m+1}{j}B_j = 0$, $B_0 = 1$.</summary>
    private static Rational Bernoulli(int m)
    {
        var b = new Rational[m + 1];
        b[0] = Rational.One;
        for (int k = 1; k <= m; k++)
        {
            var s = Rational.Zero;
            BigInteger binomial = 1;                                                      // C(k+1, j)
            for (int j = 0; j < k; j++)
            {
                s += binomial * b[j];
                binomial = binomial * (k + 1 - j) / (j + 1);
            }
            b[k] = -s / (k + 1);
        }
        return b[m];
    }
}
