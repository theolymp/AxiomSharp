using System.Numerics;
using AxiomSharp.AdvancedFunctions;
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
        if (rest.Degree > 0)
        {
            quadraticPart = QuadraticFactorSum(p, q, rest, start);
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
        if (!digamma.Values.Aggregate(Rational.Zero, (s, c) => s + c).IsZero)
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
    /// The contribution of the irreducible quadratic factors $(n - x)^2 + \omega^2$ ($2x$ an integer, $\omega^2 \gt 0$ rational, any
    /// multiplicity) to $\sum_{n\ge k} P/Q$, when it is elementary. A pole pair $x \pm i\omega$ of order $j$ gives
    /// $2\operatorname{Re}\bigl(c_j\frac{(-1)^j}{(j-1)!}\,\psi^{(j-1)}(k - x + i\omega)\bigr)$; the argument is moved to $x_0 + i\omega$ with
    /// $x_0 \in \{0, \frac12\}$ by the recurrence (rational corrections). By the reflection formula
    /// $\operatorname{Im}\psi(i\omega) = \frac{1}{2\omega} + \frac\pi2\coth\pi\omega$ and
    /// $\operatorname{Im}\psi(\frac12 + i\omega) = \frac\pi2\tanh\pi\omega$, so their derivatives in $\omega$ give
    /// $\operatorname{Im}\psi^{(m)}$ for even $m$ and $\operatorname{Re}\psi^{(m)}$ for odd $m$. The other parts have no closed form:
    /// their coefficients must cancel between all poles with the same $\omega$, $x_0$ and $m$, otherwise the result is <c>null</c>,
    /// as it is for a factor of another form.
    /// </summary>
    private static Expression? QuadraticFactorSum(Polynomial<Rational> p, Polynomial<Rational> q, Polynomial<Rational> rest, int start)
    {
        var factorization = Antiderivatives.Quiet(() => AxiomSharp.Core.Solving.PolynomialRoots.Factor(rest.Coefficients));
        // coefficient K = Re + Im·iω of ψ^(m)(x0 + iω), and the rational part collected on the way
        var classes = new Dictionary<(Rational W, Rational X0, int M), (Rational Re, Rational Im)>();
        var rational = Rational.Zero;
        foreach (var f in factorization.Factors)
        {
            if (f.Degree != 2 || f.Multiplicity > 8)
            {
                return null;
            }

            Rational lead = f.Factor.Coefficients[2], b = f.Factor.Coefficients[1] / lead, c0 = f.Factor.Coefficients[0] / lead;
            var x = -b / 2;
            var w = c0 - x * x;                                                           // ω²
            // ω² < 0 means the real poles x ± θ, θ² = -ω²: then only simple ones at whole or half-integer x stay elementary
            if (w.IsZero || (w.IsNegative && (f.Multiplicity > 1 || !(2 * x).IsInteger)) || Rational.Abs(start - x) > 100_000)
            {
                return null;
            }

            var coefficients = Laurent(p, q, f.Multiplicity, f.Factor);
            var a = start - x;                                                            // X = k - x
            var x0 = a - Rational.Floor(a);                                               // in [0, 1)
            var shift = (int)(a - x0).Numerator;
            Rational factorial = 1;                                                       // (j - 1)!
            for (int j = 1; j <= f.Multiplicity; j++)
            {
                var m = j - 1;
                factorial *= Math.Max(m, 1);
                // c_j at the pole α = x - iω (so that k - α = X + iω): c_j = u + v·iω
                var c = coefficients[j];
                var (u, v) = (c[0] + c[1] * x, -c[1]);
                var scale = (j % 2 == 0 ? 2 : -2) / factorial;
                var (re, im) = (scale * u, scale * v);
                // ψ^(m)(X + iω) = ψ^(m)(x0 + iω) + (-1)^m m! Σ_{l<L} (x0 + l + iω)^{-j}, with L < 0: minus the sum over L ≤ l < 0
                for (int l = Math.Min(shift, 0); l < Math.Max(shift, 0); l++)
                {
                    var y = x0 + l;
                    var (zr, zi) = (Rational.One, Rational.Zero);                          // (y - iω)^j
                    for (int i = 0; i < j; i++)
                    {
                        (zr, zi) = (zr * y + zi * w, zi * y - zr);
                    }

                    var term = (re * zr - im * zi * w) / Rational.Pow(y * y + w, j);
                    rational += (shift > 0 ? 1 : -1) * (m % 2 == 0 ? 1 : -1) * factorial * term;
                }

                var key = (w, x0, m);
                var old = classes.GetValueOrDefault(key, (Rational.Zero, Rational.Zero));
                classes[key] = (old.Item1 + re, old.Item2 + im);
            }
        }

        Expression total = C(0);
        foreach (var ((w, x0, m), (re, im)) in classes)
        {
            if (!x0.IsZero && 2 * x0 != 1)
            {
                // the points x0 + iω and 1 - x0 + iω are related by the reflection formula
                var partner = classes.GetValueOrDefault((w, 1 - x0, m), (Rational.Zero, Rational.Zero));
                var sign = m % 2 == 0 ? 1 : -1;
                if (re != -sign * partner.Item1 || im != sign * partner.Item2)
                {
                    return null;
                }

                if (2 * x0 < 1)
                {
                    total += ReflectedPolygamma(w, x0, m, partner.Item1, partner.Item2);
                }

                continue;
            }

            // Re(K ψ^(m)) = Re K · Re ψ^(m) - Im K · ω · Im ψ^(m); only one of the two parts is elementary
            var even = m % 2 == 0;
            if (!(even ? re : im).IsZero)
            {
                return null;
            }

            // the elementary part is (-1)^⌊m/2⌋ F^(m)(ω) with F(ω) = Im ψ(x0 + iω)
            var coefficient = (even ? -im : re) * (m / 2 % 2 == 0 ? 1 : -1);
            if (coefficient.IsZero)
            {
                continue;
            }

            // for ω = iθ the values continue: ω coth πω = θ cot πθ and ω tanh πω = -θ tan πθ
            var size = Rational.Abs(w);
            var square = AxiomSharp.Core.Solving.PolynomialRoots.IsSquare(size, out var s);
            var omega = square ? C(s) : Expression.Sqrt(C(size));
            if (x0.IsZero)
            {
                // (-1)^m m!/(2ω^(m+1)), times ω for even m: the power of ω is even, so this part is rational
                Rational derivative = even ? Rational.One / 2 : -Rational.One / 2;
                for (int i = 2; i <= m; i++)
                {
                    derivative *= i;
                }

                rational += coefficient * derivative / Rational.Pow(w, even ? m / 2 : (m + 1) / 2);
            }

            // d^m/dω^m of (π/2) t with t = coth πω or tanh πω: in both cases t' = π (1 - t²)
            var polynomial = new List<Rational> { Rational.Zero, Rational.One };
            for (int i = 0; i < m; i++)
            {
                var next = Enumerable.Repeat(Rational.Zero, polynomial.Count + 1).ToList();
                for (int d = 1; d < polynomial.Count; d++)
                {
                    next[d - 1] += d * polynomial[d];
                    next[d + 1] -= d * polynomial[d];
                }

                polynomial = next;
            }

            if (w.IsNegative)
            {
                var angle = (Expression.Pi * omega).Tidy();
                var trigonometric = x0.IsZero ? Expression.Function("cot", angle) : -Expression.Function("tan", angle);
                total += C(coefficient / 2) * omega * Expression.Pi * trigonometric;
                continue;
            }

            var t = Expression.Function(x0.IsZero ? "coth" : "tanh", Expression.Pi * omega);
            Expression derivativeOfT = C(0);
            for (int d = 0; d < polynomial.Count; d++)
            {
                if (!polynomial[d].IsZero)
                {
                    derivativeOfT += d == 0 ? C(polynomial[d]) : C(polynomial[d]) * (d == 1 ? t : Expression.Pow(t, C(d)));
                }
            }

            Expression factor = even ? omega : C(1);
            total += C(coefficient / 2) * factor * (m == 0 ? Expression.Pi : Expression.Pow(Expression.Pi, C(m + 1))) * derivativeOfT;
        }

        total = (C(rational) + total).Tidy();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Irreducible quadratic factors: digamma values at complex points by the reflection formula",
                $"\\operatorname{{Im}}\\psi(i\\omega) = \\frac{{1}}{{2\\omega}} + \\frac{{\\pi}}{{2}}\\coth\\pi\\omega,\\quad \\operatorname{{Im}}\\psi(\\tfrac12 + i\\omega) = \\frac{{\\pi}}{{2}}\\tanh\\pi\\omega;\\quad \\text{{pole part}} = {total.ToLatex()}",
                "digamma function");
        }

        return total;
    }

    // (-1)^m Re(K d^m/dz^m (π cot πz)) at z = y - iω for K = re + im·iω: what remains of
    // Re(K' ψ^(m)(y + iω)) + Re(K ψ^(m)(1 - y + iω)) if K' = -(-1)^m conj(K)
    private static Expression ReflectedPolygamma(Rational w, Rational y, int m, Rational re, Rational im)
    {
        if (re.IsZero && im.IsZero)
        {
            return C(0);
        }

        var omega = AxiomSharp.Core.Solving.PolynomialRoots.IsSquare(w, out var s) ? C(s) : Expression.Sqrt(C(w));
        // cot(π(y - iω)) = (sin 2πy + i sinh 2πω)/(cosh 2πω - cos 2πy)
        var twoPiOmega = C(2) * Expression.Pi * omega;
        var angle = C(2 * y) * Expression.Pi;
        var denominator = Expression.Function("cosh", twoPiOmega) - Expression.Cos(angle);
        var cr = Expression.Function("sin", angle) / denominator;
        var ci = Expression.Function("sinh", twoPiOmega) / denominator;

        // d^m/dz^m cot πz = π^m P_m(cot πz) with P_0 = t and P_{m+1} = -(1 + t²) P_m'
        var polynomial = new List<Rational> { Rational.Zero, Rational.One };
        for (int i = 0; i < m; i++)
        {
            var next = Enumerable.Repeat(Rational.Zero, polynomial.Count + 1).ToList();
            for (int d = 1; d < polynomial.Count; d++)
            {
                next[d - 1] -= d * polynomial[d];
                next[d + 1] -= d * polynomial[d];
            }

            polynomial = next;
        }

        Expression pr = C(0), pi = C(0);
        for (int d = polynomial.Count - 1; d >= 0; d--)
        {
            (pr, pi) = ((pr * cr - pi * ci + C(polynomial[d])).Simplify(), (pr * ci + pi * cr).Simplify());
        }

        var real = C(re) * pr - C(im) * omega * pi;
        return C(m % 2 == 0 ? 1 : -1) * (m == 0 ? Expression.Pi : Expression.Pow(Expression.Pi, C(m + 1))) * real;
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
                Expression total = -c[1] * new FunctionExpression(KnownFunctions.Digamma, C(start) - root);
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
