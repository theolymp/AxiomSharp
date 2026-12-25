using AxiomSharp.Core.Algebra;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Factorisation in $\mathbb{F}_q[x_1, \dots, x_n]$ by evaluation and multivariate Hensel lifting, the same scheme as over
/// $\mathbb{Q}$ (see <see cref="MultivariatePolynomials"/>) with the coefficient field as a parameter.
/// </summary>
/// <remarks>
/// <para>The lifting needs one point $a$ with $\operatorname{lc}_x f(a) \ne 0$ and a square-free image $f(x, a)$. Over a small field there
/// may be none: $x^2 + xy + y^2 + 1$ over $\mathbb{F}_2$ has a square zero image at every one of its four points. Then the polynomial is
/// factored over an extension $\mathbb{F}_{q^m}$, where points are plentiful, and the factors are mapped back: the Frobenius
/// automorphism $\sigma(c) = c^q$ fixes $\mathbb{F}_q$, so it permutes the factors over $\mathbb{F}_{q^m}$ of a polynomial over
/// $\mathbb{F}_q$, and the product over each orbit $\{h, \sigma h, \sigma^2 h, \dots\}$ is an irreducible factor over $\mathbb{F}_q$.</para>
/// <para>Square-free decomposition is Musser's algorithm in characteristic $p$: with a variable $x$ whose derivative does not vanish,
/// $c = f / \gcd(f, f_x)$ holds the factors with multiplicity prime to $p$ and a non-zero $x$-derivative, which the gcd loop sorts by
/// multiplicity; what remains is decomposed again. If every derivative vanishes, $f = g^p$ with $g$ read off the finite field: exponents
/// divided by $p$, coefficients $c \mapsto c^{q/p}$ (the inverse Frobenius). So the decomposition is always complete. The check
/// $\prod g_i^{m_i} = f$ guards it; what the lifting cannot prove is left to the Kronecker substitution of
/// <see cref="MultivariatePolynomials.Factor{T}"/>.</para>
/// </remarks>
internal static class FiniteFieldHensel
{
    /// <summary>
    /// $f = \prod_i g_i^{m_i}$ with monic irreducible $g_i$ over a finite field, or <c>null</c> if the method does not reach a
    /// proven factorisation (the caller then uses Kronecker substitution).
    /// </summary>
    public static List<(MultivariatePolynomial<T> Factor, int Multiplicity)>? Factor<T>(MultivariatePolynomial<T> f, int maxCandidates, ref bool complete)
        where T : IEquatable<T>
    {
        var domain = f.Ring.Domain;
        if (!domain.IsField || domain.Characteristic <= 0 || domain.Cardinality <= 0)
        {
            return null;
        }

        var parts = SquareFree(f.MakeMonic());
        if (parts is null)
        {
            return null;
        }

        var result = new List<(MultivariatePolynomial<T>, int)>();
        bool reached = true;
        foreach (var (part, x, multiplicity) in parts)
        {
            var found = Irreducibles(part, x, maxCandidates, ref reached);
            if (found is null)
            {
                return null;
            }

            foreach (var g in found)
            {
                result.Add((g.MakeMonic(), multiplicity));
            }
        }
        complete &= reached;
        return [.. result.GroupBy(p => p.Item1).Select(g => (g.Key, g.Sum(p => p.Item2)))];
    }

    // ---- square-free decomposition --------------------------------------------------------------------------------

    /// <summary>
    /// $f = \prod_i g_i^{m_i}$ with square-free $g_i$, each with a variable $x_i$ such that $\gcd(g_i, \partial g_i / \partial x_i) = 1$;
    /// <c>null</c> if the product is not reproduced.
    /// </summary>
    private static List<(MultivariatePolynomial<T> Part, int Variable, int Multiplicity)>? SquareFree<T>(MultivariatePolynomial<T> f)
        where T : IEquatable<T>
    {
        var parts = new List<(MultivariatePolynomial<T>, int, int)>();
        Decompose(f, 1, parts);
        var product = f.Ring.One;
        foreach (var (g, _, m) in parts)
        {
            product *= g.Power(m);
        }

        return product.MakeMonic().Equals(f.MakeMonic()) ? parts : null;
    }

    private static void Decompose<T>(MultivariatePolynomial<T> f, int multiplicity, List<(MultivariatePolynomial<T>, int, int)> parts)
        where T : IEquatable<T>
    {
        if (f.IsConstant)
        {
            return;
        }

        int n = f.Ring.Variables.Count;
        int x = -1;
        for (int v = 0; v < n; v++)
        {
            if (f.DegreeIn(v) > 0 && !Derivative(f, v).IsZero && (x < 0 || f.DegreeIn(v) < f.DegreeIn(x)))
            {
                x = v;
            }
        }

        if (x < 0)
        {
            int p = (int)f.Ring.Domain.Characteristic;
            if (Steps.IsRecording)
            {
                Steps.Add($"All partial derivatives vanish: take the p-th root (p = {p})", rule: "inverse Frobenius");
            }

            Decompose(PthRoot(f), multiplicity * p, parts);
            return;
        }

        // Musser: g keeps the factors whose multiplicity is divisible by p or whose x-derivative vanishes
        var g = MultivariatePolynomials.Gcd(f, Derivative(f, x));
        var c = DivideExact(f.MakeMonic(), g);
        for (int k = 1; !c.IsConstant; k++)
        {
            var next = MultivariatePolynomials.Gcd(c, g);
            var part = DivideExact(c, next);
            if (!part.IsConstant)
            {
                parts.Add((part.MakeMonic(), x, multiplicity * k));
            }

            c = next;
            g = DivideExact(g, next);
        }
        Decompose(g.MakeMonic(), multiplicity, parts);
    }

    /// <summary>The $g$ with $g^p = f$ for $f$ with exponents divisible by $p$ over $\mathbb{F}_q$: $c^{q/p}$ is the $p$-th root of $c$.</summary>
    private static MultivariatePolynomial<T> PthRoot<T>(MultivariatePolynomial<T> f) where T : IEquatable<T>
    {
        var domain = f.Ring.Domain;
        int p = (int)domain.Characteristic;
        long order = domain.Cardinality / p;
        return f.Ring.Create(f.Terms.Select(t =>
        {
            var (root, square) = (domain.One, t.Coefficient);
            for (long e = order; e > 0; e >>= 1)
            {
                if ((e & 1) == 1)
                {
                    root = domain.Multiply(root, square);
                }

                square = domain.Multiply(square, square);
            }

            return (new Monomial([.. t.Monomial.Exponents.Select(e => e / p)]), root);
        }));
    }

    // ---- irreducible factors of a square-free polynomial -----------------------------------------------------------

    private static List<MultivariatePolynomial<T>>? Irreducibles<T>(MultivariatePolynomial<T> f, int x, int maxCandidates, ref bool complete)
        where T : IEquatable<T>
    {
        var ring = f.Ring;
        var domain = ring.Domain;
        int n = ring.Variables.Count;

        var others = Enumerable.Range(0, n).Where(v => v != x && f.DegreeIn(v) > 0).ToArray();
        var univariate = new PolynomialRing<T>(domain);
        if (others.Length == 0)
        {
            var image = univariate.Factor(f.ToUnivariate(x));
            return [.. image.Factors.SelectMany(p => Enumerable.Repeat(FromUnivariate(ring, x, p.Factor), p.Multiplicity))];
        }
        if (f.DegreeIn(x) == 1)
        {
            return [f];
        }

        var point = ChoosePoint(f, x, others);
        if (point is null)
        {
            return Extension(f, x, maxCandidates, ref complete);
        }

        var shifted = f;
        for (int i = 0; i < others.Length; i++)
        {
            shifted = Shift(shifted, others[i], point[i]);
        }

        var images = ImageFactors(shifted, x, others, univariate);
        if (images is null)
        {
            return null;
        }

        if (images.Count == 1)
        {
            return [f];
        }

        if (Steps.IsRecording)
        {
            Steps.Add($"Evaluate at {string.Join(", ", others.Select((v, i) => $"{ring.Variables[v]} = {Text(domain, point[i])}"))}: {images.Count} univariate factors", rule: "evaluation");
        }

        var lc = CoefficientIn(shifted, x, shifted.DegreeIn(x));
        int bound = YDegree(lc, x) + YDegree(shifted, x);
        var lifts = HenselLift(shifted, x, images, bound, univariate);
        if (lifts is null)
        {
            return null;
        }

        Steps.Add($"Hensel lifting of {images.Count} factors to total degree {bound}", rule: "multivariate Hensel lifting");
        var found = Recombine(shifted, x, lifts, bound, maxCandidates, ref complete);
        var result = new List<MultivariatePolynomial<T>>();
        foreach (var h in found)
        {
            var back = h;
            for (int i = 0; i < others.Length; i++)
            {
                back = Shift(back, others[i], domain.Negate(point[i]));
            }

            result.Add(back);
        }
        return result;
    }

    /// <summary>A point of the field for the variables <paramref name="others"/> with full degree and square-free image, or <c>null</c>.</summary>
    private static T[]? ChoosePoint<T>(MultivariatePolynomial<T> f, int x, int[] others) where T : IEquatable<T>
    {
        var domain = f.Ring.Domain;
        var univariate = new PolynomialRing<T>(domain);
        int degree = f.DegreeIn(x);
        var elements = domain.Elements.ToList();
        var index = new int[others.Length];
        for (long t = 0; t < 20_000; t++)
        {
            var point = new T[others.Length];
            for (int i = 0; i < others.Length; i++)
            {
                point[i] = elements[index[i]];
            }

            var image = f;
            for (int i = 0; i < others.Length; i++)
            {
                image = image.Substitute(f.Ring.Variables[others[i]], point[i]);
            }

            var u = image.ToUnivariate(x);
            if (u.Degree == degree && univariate.IsSquareFree(u))
            {
                return point;
            }

            int k = 0;
            while (k < index.Length && ++index[k] == elements.Count)
            {
                index[k++] = 0;
            }

            if (k == index.Length)
            {
                return null;
            }
        }
        return null;
    }

    private static List<Polynomial<T>>? ImageFactors<T>(MultivariatePolynomial<T> shifted, int x, int[] others, PolynomialRing<T> univariate) where T : IEquatable<T>
    {
        var image = shifted;
        foreach (int v in others)
        {
            image = image.Substitute(shifted.Ring.Variables[v], shifted.Ring.Domain.Zero);
        }

        var u = image.ToUnivariate(x);
        if (u.Degree != shifted.DegreeIn(x))
        {
            return null;
        }

        var factored = univariate.Factor(u);
        if (!factored.IsComplete)
        {
            return null;
        }

        return [.. factored.Factors.SelectMany(p => Enumerable.Repeat(p.Factor.MakeMonic(), p.Multiplicity))];
    }

    // ---- Hensel lifting --------------------------------------------------------------------------------------------

    private static List<MultivariatePolynomial<T>>? HenselLift<T>(MultivariatePolynomial<T> F, int x, List<Polynomial<T>> u, int bound,
        PolynomialRing<T> univariate) where T : IEquatable<T>
    {
        var ring = F.Ring;
        var domain = ring.Domain;
        var lc = CoefficientIn(F, x, F.DegreeIn(x));
        var inverse = SeriesInverse(lc, x, bound);
        if (inverse is null)
        {
            return null;
        }

        var m = Truncate(Multiply(inverse, F, x, bound), x, bound);
        var lifts = u.Select(p => FromUnivariate(ring, x, p)).ToList();
        var product = u.Aggregate(univariate.One, (a, b) => a * b);
        var sigma = new List<Polynomial<T>>();
        foreach (var ui in u)
        {
            var cofactor = univariate.DivideExact(product, ui);
            var (g, s, _) = univariate.ExtendedGcd(cofactor % ui, ui);
            if (g.Degree != 0)
            {
                return null;                            // the image factors are not coprime
            }

            if (!domain.TryInverse(g.LeadingCoefficient, out var scale))
            {
                return null;
            }

            sigma.Add(univariate.Scale(scale, s) % ui);
        }
        for (int k = 1; k <= bound; k++)
        {
            var approx = lifts.Aggregate(ring.One, (a, b) => Multiply(a, b, x, k));
            var error = new Dictionary<Monomial, Dictionary<int, T>>();
            foreach (var (mono, c) in Homogeneous(m, x, k).Terms.Concat(Homogeneous(approx, x, k).Terms.Select(t => (t.Monomial, domain.Negate(t.Coefficient)))))
            {
                var beta = WithExponent(mono, x, 0);
                if (!error.TryGetValue(beta, out var e))
                {
                    error[beta] = e = [];
                }

                e[mono[x]] = e.TryGetValue(mono[x], out var old) ? domain.Add(old, c) : c;
            }
            foreach (var (beta, e) in error)
            {
                int degree = e.Count == 0 ? 0 : e.Keys.Max();
                var coefficients = new T[degree + 1];
                Array.Fill(coefficients, domain.Zero);
                foreach (var (d, c) in e)
                {
                    coefficients[d] = c;
                }

                var eb = univariate.Create(coefficients);
                if (eb.IsZero)
                {
                    continue;
                }

                for (int i = 0; i < lifts.Count; i++)
                {
                    var s = (eb * sigma[i]) % u[i];
                    if (s.IsZero)
                    {
                        continue;
                    }

                    lifts[i] += Multiply(FromUnivariate(ring, x, s), ring.Term(domain.One, beta), x, bound);
                }
            }
        }
        return lifts;
    }

    private static List<MultivariatePolynomial<T>> Recombine<T>(MultivariatePolynomial<T> F, int x, List<MultivariatePolynomial<T>> lifts, int bound,
        int maxCandidates, ref bool complete) where T : IEquatable<T>
    {
        var result = new List<MultivariatePolynomial<T>>();
        var remaining = Enumerable.Range(0, lifts.Count).ToList();
        var current = F;
        int tested = 0;
        for (int size = 1; 2 * size <= remaining.Count;)
        {
            bool split = false;
            foreach (var subset in Subsets(remaining.Count, size))
            {
                if (++tested > maxCandidates) { complete = false; result.Add(current); return result; }
                var lc = CoefficientIn(current, x, current.DegreeIn(x));
                var candidate = subset.Aggregate(lc, (p, i) => Multiply(p, lifts[remaining[i]], x, bound));
                candidate = PrimitivePart(candidate, x);
                if (candidate.DegreeIn(x) < 1 || !TryDivide(current, candidate, out var quotient))
                {
                    continue;
                }

                if (Steps.IsRecording)
                {
                    Steps.Add($"True factor {candidate.MakeMonic()} from {size} lifted factor(s)", rule: "recombination");
                }

                result.Add(candidate);
                current = quotient;
                foreach (int i in subset.OrderByDescending(i => i))
                {
                    remaining.RemoveAt(i);
                }

                split = true;
                break;
            }
            if (!split)
            {
                size++;
            }
        }
        result.Add(current);
        return result;
    }

    private static IEnumerable<int[]> Subsets(int n, int k)
    {
        if (k > n)
        {
            yield break;
        }

        var c = Enumerable.Range(0, k).ToArray();
        while (true)
        {
            yield return (int[])c.Clone();
            int i = k - 1;
            while (i >= 0 && c[i] == n - k + i)
            {
                i--;
            }

            if (i < 0)
            {
                yield break;
            }

            c[i]++;
            for (int j = i + 1; j < k; j++)
            {
                c[j] = c[j - 1] + 1;
            }
        }
    }

    // ---- small fields: factor over an extension and take Frobenius orbits ------------------------------------------

    private static List<MultivariatePolynomial<T>>? Extension<T>(MultivariatePolynomial<T> f, int x, int maxCandidates, ref bool complete) where T : IEquatable<T>
    {
        if (f is MultivariatePolynomial<Polynomial<int>> { Ring.Domain: GaloisField small } source)
        {
            return Tower(source, small, x, maxCandidates, ref complete)?.Cast<MultivariatePolynomial<T>>().ToList();
        }

        if (f is not MultivariatePolynomial<int> prime || f.Ring.Domain.Cardinality != f.Ring.Domain.Characteristic)
        {
            return null;
        }

        int p = (int)f.Ring.Domain.Characteristic;
        for (int m = 2; m <= 8 && Math.Pow(p, m) <= 1e6; m++)
        {
            var big = new GaloisField(p, m);
            var ring = new MultivariatePolynomialRing<Polynomial<int>>(big, f.Ring.Order, [.. f.Ring.Variables]);
            var lifted = ring.Create(prime.Terms.Select(t => (t.Monomial, big.Element(t.Coefficient))));
            bool reached = true;
            var over = Irreducibles(lifted, x, maxCandidates, ref reached);
            if (over is null)
            {
                continue;
            }

            var orbits = FrobeniusOrbits(over, big, p);
            var result = new List<MultivariatePolynomial<int>>();
            foreach (var orbit in orbits)
            {
                var g = orbit.Aggregate(ring.One, (a, b) => a * b).MakeMonic();
                if (!Descend(g, prime.Ring, out var down)) { result.Clear(); break; }
                result.Add(down);
            }
            if (result.Count != orbits.Count)
            {
                continue;
            }

            if (!result.Aggregate(prime.Ring.One, (a, b) => a * b).Equals(prime.MakeMonic()))
            {
                continue;
            }

            Steps.Add($"No evaluation point over F_{p}: factored over F_{{{p}^{m}}} and multiplied the {orbits.Count} Frobenius orbit(s)", rule: "Frobenius descent");
            complete &= reached;
            return [.. result.Cast<MultivariatePolynomial<T>>()];
        }
        return null;
    }

    /// <summary>
    /// Over $\mathbb{F}_{q}$ with $q = p^k$ itself an extension: $\mathbb{F}_q$ embeds into $\mathbb{F}_{p^{km}}$ by $t \mapsto \beta$ for a root $\beta$
    /// of its modulus there; the factors over the large field are grouped into orbits of $\sigma(c) = c^q$ and mapped back through a table of
    /// the embedded elements.
    /// </summary>
    private static List<MultivariatePolynomial<Polynomial<int>>>? Tower(MultivariatePolynomial<Polynomial<int>> f, GaloisField small, int x, int maxCandidates, ref bool complete)
    {
        int p = small.Characteristic, k = small.Degree;
        long q = (long)Math.Pow(p, k);
        for (int m = 2; m <= 8 && Math.Pow(q, m) <= 1e6; m++)
        {
            var big = new GaloisField(p, k * m);
            // a root β of the modulus of the small field in the large one
            var modulus = new PolynomialRing<Polynomial<int>>(big).Create(small.Modulus.Coefficients.Select(c => big.Element(c)));
            var beta = big.Elements.FirstOrDefault(e => modulus.Evaluate(e).IsZero);
            if (beta is null)
            {
                continue;
            }

            Polynomial<int> Embed(Polynomial<int> a)
            {
                var (sum, power) = (big.Zero, big.One);
                foreach (var c in a.Coefficients)
                {
                    sum = big.Add(sum, big.Multiply(big.Element(c), power));
                    power = big.Multiply(power, beta);
                }
                return sum;
            }
            var table = small.Elements.ToDictionary(Embed, e => e);
            var ring = new MultivariatePolynomialRing<Polynomial<int>>(big, f.Ring.Order, [.. f.Ring.Variables]);
            var lifted = ring.Create(f.Terms.Select(t => (t.Monomial, Embed(t.Coefficient))));
            bool reached = true;
            var over = Irreducibles(lifted, x, maxCandidates, ref reached);
            if (over is null)
            {
                continue;
            }

            var orbits = FrobeniusOrbits(over, big, (int)q);
            var result = new List<MultivariatePolynomial<Polynomial<int>>>();
            foreach (var orbit in orbits)
            {
                var g = orbit.Aggregate(ring.One, (a, b) => a * b).MakeMonic();
                var terms = new List<(Monomial, Polynomial<int>)>();
                foreach (var (mono, c) in g.Terms)
                {
                    if (!table.TryGetValue(c, out var back)) { terms = null; break; }
                    terms.Add((mono, back));
                }
                if (terms is null)
                {
                    break;
                }

                result.Add(f.Ring.Create(terms));
            }
            if (result.Count != orbits.Count || !result.Aggregate(f.Ring.One, (a, b) => a * b).Equals(f.MakeMonic()))
            {
                continue;
            }

            Steps.Add($"No evaluation point over F_{q}: factored over F_{{{q}^{m}}} and multiplied the {orbits.Count} Frobenius orbit(s)", rule: "Frobenius descent");
            complete &= reached;
            return result;
        }
        return null;
    }

    /// <summary>Groups the factors into orbits of $\sigma(c) = c^q$ (equal factors stay together).</summary>
    private static List<List<MultivariatePolynomial<Polynomial<int>>>> FrobeniusOrbits(List<MultivariatePolynomial<Polynomial<int>>> factors, GaloisField field, int q)
    {
        var open = factors.Select(g => g.MakeMonic()).ToList();
        var orbits = new List<List<MultivariatePolynomial<Polynomial<int>>>>();
        while (open.Count > 0)
        {
            var orbit = new List<MultivariatePolynomial<Polynomial<int>>> { open[0] };
            open.RemoveAt(0);
            for (var image = Frobenius(orbit[0], field, q); !image.Equals(orbit[0]); image = Frobenius(image, field, q))
            {
                int i = open.FindIndex(g => g.Equals(image));
                if (i < 0)
                {
                    break;
                }

                orbit.Add(open[i]);
                open.RemoveAt(i);
            }
            orbits.Add(orbit);
        }
        return orbits;
    }

    private static MultivariatePolynomial<Polynomial<int>> Frobenius(MultivariatePolynomial<Polynomial<int>> g, GaloisField field, int q)
        => g.Ring.Create(g.Terms.Select(t => (t.Monomial, field.Power(t.Coefficient, q))));

    /// <summary>A polynomial whose coefficients all lie in the prime field, mapped back to it.</summary>
    private static bool Descend(MultivariatePolynomial<Polynomial<int>> g, MultivariatePolynomialRing<int> ring, out MultivariatePolynomial<int> result)
    {
        result = ring.Zero;
        var terms = new List<(Monomial, int)>();
        foreach (var (m, c) in g.Terms)
        {
            if (c.Degree > 0)
            {
                return false;
            }

            terms.Add((m, c.IsZero ? 0 : c[0]));
        }
        result = ring.Create(terms);
        return true;
    }

    // ---- helpers ---------------------------------------------------------------------------------------------------

    private static string Text<T>(ICoefficientRing<T> domain, T value) => value?.ToString() ?? "0";

    private static Monomial WithExponent(Monomial m, int v, int e)
    {
        var a = (int[])m.Exponents.Clone();
        a[v] = e;
        return new Monomial(a);
    }

    private static MultivariatePolynomial<T> CoefficientIn<T>(MultivariatePolynomial<T> f, int v, int k) where T : IEquatable<T> =>
        f.Ring.Create(f.Terms.Where(t => t.Monomial[v] == k).Select(t => (WithExponent(t.Monomial, v, 0), t.Coefficient)));

    private static MultivariatePolynomial<T> Derivative<T>(MultivariatePolynomial<T> f, int v) where T : IEquatable<T> =>
        f.Ring.Create(f.Terms.Where(t => t.Monomial[v] > 0)
            .Select(t => (WithExponent(t.Monomial, v, t.Monomial[v] - 1), f.Ring.Domain.Multiply(t.Coefficient, Times(f.Ring.Domain, t.Monomial[v])))));

    /// <summary>$n \cdot 1$ in the field.</summary>
    private static T Times<T>(ICoefficientRing<T> domain, int n)
    {
        var (sum, add) = (domain.Zero, domain.One);
        for (int k = n; k > 0; k >>= 1)
        {
            if ((k & 1) == 1)
            {
                sum = domain.Add(sum, add);
            }

            add = domain.Add(add, add);
        }
        return sum;
    }

    private static MultivariatePolynomial<T> FromUnivariate<T>(MultivariatePolynomialRing<T> ring, int v, Polynomial<T> p) where T : IEquatable<T> =>
        ring.Create(p.Coefficients.Select((c, k) => (WithExponent(Monomial.One(ring.Variables.Count), v, k), c)));

    /// <summary>$f(\dots, y_v + a, \dots)$ by the binomial theorem.</summary>
    private static MultivariatePolynomial<T> Shift<T>(MultivariatePolynomial<T> f, int v, T a) where T : IEquatable<T>
    {
        var domain = f.Ring.Domain;
        if (domain.IsZero(a))
        {
            return f;
        }

        var terms = new List<(Monomial, T)>();
        foreach (var (m, c) in f.Terms)
        {
            int e = m[v];
            var power = domain.One;                                   // a^(e-k)
            for (int k = e; k >= 0; k--)
            {
                terms.Add((WithExponent(m, v, k), domain.Multiply(domain.Multiply(c, Times(domain, (int)Binomial(e, k))), power)));
                power = domain.Multiply(power, a);
            }
        }
        return f.Ring.Create(terms);
    }

    private static long Binomial(int n, int k)
    {
        long r = 1;
        for (int i = 1; i <= k; i++)
        {
            r = r * (n - k + i) / i;
        }

        return r;
    }

    private static int YDegree<T>(MultivariatePolynomial<T> f, int x) where T : IEquatable<T> => f.IsZero ? 0 : f.Terms.Max(t => t.Monomial.TotalDegree - t.Monomial[x]);

    private static MultivariatePolynomial<T> Truncate<T>(MultivariatePolynomial<T> f, int x, int bound) where T : IEquatable<T> =>
        f.Ring.Create(f.Terms.Where(t => t.Monomial.TotalDegree - t.Monomial[x] <= bound));

    private static MultivariatePolynomial<T> Homogeneous<T>(MultivariatePolynomial<T> f, int x, int k) where T : IEquatable<T> =>
        f.Ring.Create(f.Terms.Where(t => t.Monomial.TotalDegree - t.Monomial[x] == k));

    /// <summary>The product truncated to total degree <paramref name="bound"/> in the variables other than $x$.</summary>
    private static MultivariatePolynomial<T> Multiply<T>(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b, int x, int bound) where T : IEquatable<T>
    {
        var domain = a.Ring.Domain;
        var sum = new Dictionary<Monomial, T>();
        foreach (var (ma, ca) in a.Terms)
        {
            int da = ma.TotalDegree - ma[x];
            if (da > bound)
            {
                continue;
            }

            foreach (var (mb, cb) in b.Terms)
            {
                if (da + mb.TotalDegree - mb[x] > bound)
                {
                    continue;
                }

                var m = ma.Multiply(mb);
                var c = domain.Multiply(ca, cb);
                sum[m] = sum.TryGetValue(m, out var old) ? domain.Add(old, c) : c;
            }
        }
        return a.Ring.Create(sum.Select(kv => (kv.Key, kv.Value)));
    }

    /// <summary>$1/L$ as a power series truncated at total degree <paramref name="bound"/> ($L$ free of $x$, $L(0) \ne 0$).</summary>
    private static MultivariatePolynomial<T>? SeriesInverse<T>(MultivariatePolynomial<T> lc, int x, int bound) where T : IEquatable<T>
    {
        var domain = lc.Ring.Domain;
        var l0 = lc.Terms.Where(t => t.Monomial.IsOne).Select(t => t.Coefficient).DefaultIfEmpty(domain.Zero).First();
        if (domain.IsZero(l0) || !domain.TryInverse(l0, out var invert))
        {
            return null;
        }

        var rest = lc - lc.Ring.Constant(l0);
        var inverse = lc.Ring.Constant(invert);
        for (int k = 1; k <= bound; k++)
        {
            inverse = (lc.Ring.One - Multiply(rest, inverse, x, bound)) * invert;
        }

        return inverse;
    }

    private static MultivariatePolynomial<T> Content<T>(MultivariatePolynomial<T> f, int v) where T : IEquatable<T>
    {
        var parts = new Dictionary<int, List<(Monomial, T)>>();
        foreach (var (m, c) in f.Terms)
        {
            if (!parts.TryGetValue(m[v], out var list))
            {
                parts[m[v]] = list = [];
            }

            list.Add((WithExponent(m, v, 0), c));
        }
        var content = f.Ring.Zero;
        foreach (var list in parts.Values)
        {
            content = MultivariatePolynomials.Gcd(content, f.Ring.Create(list));
            if (content.IsConstant && !content.IsZero)
            {
                return f.Ring.One;
            }
        }
        return content.IsZero ? f.Ring.One : content.MakeMonic();
    }

    private static MultivariatePolynomial<T> PrimitivePart<T>(MultivariatePolynomial<T> f, int v) where T : IEquatable<T>
    {
        var content = Content(f, v);
        return content.IsConstant ? f.MakeMonic() : DivideExact(f, content).MakeMonic();
    }

    private static MultivariatePolynomial<T> DivideExact<T>(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b) where T : IEquatable<T>
        => TryDivide(a, b, out var quotient) ? quotient : throw new InvalidOperationException($"{b} does not divide {a} exactly.");

    private static bool TryDivide<T>(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b, out MultivariatePolynomial<T> quotient) where T : IEquatable<T>
    {
        var division = Groebner.Divide(a, [b]);
        quotient = division.Quotients[0];
        return division.Remainder.IsZero;
    }
}
