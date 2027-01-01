namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Members of the multivariate factorisation $f = c \prod_i f_i^{m_i}$ (<see cref="Factored{R, U}"/> with a rational unit $c$
/// and monic irreducible factors $f_i \in \mathbb{Q}[x_1, \dots, x_n]$, by increasing total degree).
/// </summary>
public static class MultivariateFactoredExtensions
{
    extension(Factored<MultivariatePolynomial<Rational>, Rational> factorization)
    {
        /// <summary>The product $c \prod_i f_i^{m_i}$.</summary>
        public MultivariatePolynomial<Rational> Expand(MultivariatePolynomialRing<Rational> ring) =>
            factorization.Factors.Aggregate(ring.Constant(factorization.Unit), (p, f) => p * f.Factor.Power(f.Multiplicity));

        /// <summary>The factorisation as an expression $c \prod_i f_i^{m_i}$.</summary>
        public Expression ToExpression()
        {
            Expression? result = factorization.Unit == Rational.One && factorization.Factors.Count > 0 ? null : Expression.Constant(factorization.Unit);
            foreach (var (f, m) in factorization.Factors)
            {
                var e = m == 1 ? f.ToExpression() : Expression.Pow(f.ToExpression(), Expression.Constant(new Rational(m)));
                result = result is null ? e : result * e;
            }
            return result!;
        }
    }
}

/// <summary>
/// Greatest common divisors, content, square-free decomposition and factorisation into irreducible factors in
/// $\mathbb{Q}[x_1, \dots, x_n]$.
/// </summary>
/// <remarks>
/// <para><b>Gcd.</b> $\mathbb{Q}[x_1, \dots, x_n] = R[x]$ with $R = \mathbb{Q}[\text{other variables}]$ is a unique factorisation
/// domain, and Gauss's lemma gives $\gcd(a, b) = \gcd(\operatorname{cont} a, \operatorname{cont} b) \cdot
/// \gcd(\operatorname{pp} a, \operatorname{pp} b)$, where the content $\operatorname{cont}_x f$ is the gcd of the coefficients of
/// $f$ as a polynomial in $x$ (computed recursively in fewer variables) and $\operatorname{pp} f = f / \operatorname{cont} f$. The
/// primitive parts are handled by the primitive polynomial remainder sequence $r_{k+1} = \operatorname{pp}\bigl(\operatorname{prem}_x
/// (r_{k-1}, r_k)\bigr)$ with the pseudo-remainder $\operatorname{prem}$ (division after multiplying by powers of the leading
/// coefficient, so no fractions in $R$ arise); its last non-zero element is the primitive gcd.</para>
/// <para><b>Factorisation.</b> After removing the content (factored recursively) and splitting into square-free parts by Yun's
/// algorithm in the main variable $x$ (the variable of least positive degree), each primitive square-free part $f$ is factored
/// by evaluation and Hensel lifting:</para>
/// <list type="number">
/// <item>Choose integers $a$ for the other variables $y$ with $\operatorname{lc}_x f(a) \ne 0$ and $f(x, a)$ square-free (several
/// points are tried and the one with the fewest factors is kept), and factor the univariate image
/// $f(x, a) = \operatorname{lc}_x f(a) \prod_i u_i(x)$ over $\mathbb{Q}$ (Zassenhaus with lattice recombination). One factor means
/// $f$ is irreducible.</item>
/// <item>Move the point to the origin, $F(x, y) = f(x, y + a)$, and lift the monic factorisation of $M = F / \operatorname{lc}_x F$ in
/// $\mathbb{Q}[[y]][x]$ (the leading coefficient $L = \operatorname{lc}_x F$ has $L(0) \ne 0$, so $1/L$ is a power series): if
/// $M \equiv \prod_i U_i$ modulo the $k$-th power of the ideal $(y)$, the homogeneous part $e$ of degree $k$ of
/// $M - \prod_i U_i$ is $\sum_{|\beta| = k} e_\beta(x) y^\beta$, and $U_i \leftarrow U_i + \sum_\beta s_{i\beta} y^\beta$ with
/// $s_{i\beta} = e_\beta \sigma_i \bmod u_i$ solves $\sum_i s_{i\beta} \prod_{j \ne i} u_j = e_\beta$, where
/// $\sum_i \sigma_i \prod_{j \ne i} u_j = 1$ ($\sigma_i$ is the inverse of $\prod_{j \ne i} u_j$ modulo $u_i$; the $u_i$ are pairwise
/// coprime because the image is square-free). Since the $u_i$ are coprime the lifting is unique.</item>
/// <item>Leading coefficients: a true factor $h$ of $F$ has the monic image $h / \operatorname{lc}_x h = \prod_{i \in S} U_i$ for a
/// subset $S$, so $L \prod_{i \in S} U_i = (L / \operatorname{lc}_x h)\, h$ is a polynomial of total degree in $y$ at most
/// $B = \deg_y L + \deg_y F$. Lifting to precision $B$ therefore recovers it exactly; its primitive part in $x$ is $h$ up to a
/// constant. Subsets are tested by increasing size with trial division; every found factor is removed together with its $U_i$
/// (the remaining lifts stay valid for the quotient).</item>
/// <item>Shift back $y \mapsto y - a$.</item>
/// </list>
/// <para>The subset search is exponential in the number of univariate factors in the worst case (a polynomial whose images all
/// split much further than the polynomial itself); it stops after <c>maxCandidates</c> products with
/// <see cref="Factored{R, U}.IsComplete"/> <c>false</c>.</para>
/// </remarks>
public static partial class MultivariatePolynomials
{
    /// <summary>
    /// The monic greatest common divisor over any coefficient field $K$ (for example $\mathrm{GF}(p)$), with $\gcd(0, 0) = 0$:
    /// $\operatorname{lcm}(a, b)$ generates the principal ideal $\langle a \rangle \cap \langle b \rangle$ (its reduced Gröbner
    /// basis), and $\gcd(a, b) = a b / \operatorname{lcm}(a, b)$ by exact division. Over $\mathbb{Q}$ the overload without a type
    /// argument uses the faster modular algorithm.
    /// </summary>
    /// <exception cref="InvalidOperationException">A coefficient that must be inverted is not invertible ($K$ is not a field).</exception>
    public static MultivariatePolynomial<T> Gcd<T>(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b)
    {
        if (!a.Ring.Equals(b.Ring))
        {
            throw new ArgumentException("The polynomials belong to different rings.");
        }

        var ring = a.Ring.Join(b.Ring);
        (a, b) = (ring.Embed(a), ring.Embed(b));

        if (a.IsZero)
        {
            return b.MakeMonic();
        }

        if (b.IsZero)
        {
            return a.MakeMonic();
        }

        if (a.IsConstant || b.IsConstant)
        {
            return a.Ring.One;
        }

        var lcm = Lcm(a, b);
        return Groebner.Divide(a * b, [lcm]).Quotients[0].MakeMonic();
    }

    /// <summary>
    /// The monic least common multiple over any coefficient field: the generator of $\langle a \rangle \cap \langle b \rangle$
    /// ($0$ if $a$ or $b$ is $0$).
    /// </summary>
    public static MultivariatePolynomial<T> Lcm<T>(MultivariatePolynomial<T> a, MultivariatePolynomial<T> b)
    {
        if (!a.Ring.Equals(b.Ring))
        {
            throw new ArgumentException("The polynomials belong to different rings.");
        }

        var ring = a.Ring.Join(b.Ring);
        (a, b) = (ring.Embed(a), ring.Embed(b));

        if (a.IsZero || b.IsZero)
        {
            return a.Ring.Zero;
        }

        var meet = new PolynomialIdeal<T>(a).Intersect(new PolynomialIdeal<T>(b));
        return meet.GroebnerBasis.Single().MakeMonic();
    }

    /// <summary>The monic greatest common divisor of <paramref name="a"/> and <paramref name="b"/> ($\gcd(0, 0) = 0$).</summary>
    public static MultivariatePolynomial<Rational> Gcd(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b)
    {
        Same(a, b);
        return GcdCore(a, b).MakeMonic();
    }

    /// <summary>
    /// The monic gcd by Brown's dense modular algorithm alone (<see cref="Gcd"/> uses it first and falls back to the primitive
    /// remainder sequence); <c>null</c> when no result was verified within the prime budget.
    /// </summary>
    /// <remarks>
    /// $a, b$ are scaled to primitive integer polynomials and $\gamma = \gcd(\operatorname{lc} a, \operatorname{lc} b) \in \mathbb{Z}$
    /// (lexicographic leading coefficients). For each word prime $p \nmid \operatorname{lc} a \cdot \operatorname{lc} b$ the monic gcd in
    /// $\mathbb{Z}_p[x_1, \dots, x_n]$ is computed recursively: remove the contents in the last variable $x_n$ (univariate gcds),
    /// evaluate $x_n = \alpha$ at points where both leading coefficients stay non-zero, take the gcd in $n - 1$ variables, scale it by
    /// $\gamma_n(\alpha)$ (the gcd of the leading coefficients in $\mathbb{Z}_p[x_n]$) and interpolate (Newton) through
    /// $\deg \gamma_n + \min(\deg_{x_n} a, \deg_{x_n} b) + 1$ points of the least leading monomial; images with a larger leading
    /// monomial come from unlucky points and are dropped. The primitive part of the interpolant, times the content gcd, is accepted
    /// when it divides both inputs modulo $p$. The images, scaled by $\gamma$, are combined by the Chinese remainder theorem
    /// (symmetric residues); the result is returned when its primitive part is the same for two consecutive primes and divides
    /// $a$ and $b$ exactly over $\mathbb{Q}$. A constant image proves $\gcd = 1$, since the image of the true gcd divides every
    /// image. After the first image of a level only the coefficients of its monomials are unknown (Zippel's sparse interpolation):
    /// univariate gcds at random points give a linear system for them, whose solution is used when it divides both images.
    /// </remarks>
    public static MultivariatePolynomial<Rational>? ModularGcd(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b)
    {
        Same(a, b);
        if (a.IsZero)
        {
            return b.MakeMonic();
        }

        if (b.IsZero)
        {
            return a.MakeMonic();
        }

        if (a.IsConstant || b.IsConstant)
        {
            return a.Ring.One;
        }

        return MultivariateModularGcd.TryGcd(a, b);
    }

    /// <summary>The monic least common multiple $ab / \gcd(a, b)$ (0 if one argument is 0).</summary>
    public static MultivariatePolynomial<Rational> Lcm(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b)
    {
        Same(a, b);
        if (a.IsZero || b.IsZero)
        {
            return a.Ring.Zero;
        }

        return DivideExact(a * b, GcdCore(a, b)).MakeMonic();
    }

    /// <summary>
    /// The content $\operatorname{cont}_x f$ with respect to <paramref name="variable"/>: the monic gcd of the coefficients of $f$
    /// as a polynomial in that variable (a polynomial in the other variables).
    /// </summary>
    public static MultivariatePolynomial<Rational> Content(MultivariatePolynomial<Rational> f, string variable) => Content(f, f.Ring.IndexOf(variable)).MakeMonic();

    /// <summary>The primitive part $f / \operatorname{cont}_x f$ with respect to <paramref name="variable"/>.</summary>
    public static MultivariatePolynomial<Rational> PrimitivePart(MultivariatePolynomial<Rational> f, string variable) => PrimitivePart(f, f.Ring.IndexOf(variable));

    /// <summary>The content of <paramref name="f"/> as a polynomial in the variable <paramref name="variable"/> of its ring.</summary>
    /// <exception cref="ArgumentException">The variable is not a variable of the ring.</exception>
    public static MultivariatePolynomial<Rational> Content(MultivariatePolynomial<Rational> f, VariableExpression variable)
        => Content(f, IndexIn(f, variable)).MakeMonic();

    /// <summary>The primitive part of <paramref name="f"/> with respect to the variable <paramref name="variable"/> of its ring.</summary>
    /// <exception cref="ArgumentException">The variable is not a variable of the ring.</exception>
    public static MultivariatePolynomial<Rational> PrimitivePart(MultivariatePolynomial<Rational> f, VariableExpression variable)
        => PrimitivePart(f, IndexIn(f, variable));

    // a different variable of the same name as a ring variable is not the ring's variable
    private static int IndexIn(MultivariatePolynomial<Rational> f, VariableExpression variable)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(variable);
        return f.Ring.Holds(variable.Symbol) ? f.Ring.IndexOf(variable.Name)
            : throw new ArgumentException($"'{variable.Name}' is not a variable of {f.Ring}.", nameof(variable));
    }

    /// <summary>The exact quotient $a / b$.</summary>
    /// <exception cref="ArgumentException"><paramref name="b"/> does not divide <paramref name="a"/>.</exception>
    public static MultivariatePolynomial<Rational> DivideExact(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b) =>
        TryDivide(a, b, out var q) ? q : throw new ArgumentException($"{b} does not divide {a}.");

    /// <summary>True if <paramref name="f"/> (not constant) is irreducible over $\mathbb{Q}$.</summary>
    /// <exception cref="NotSupportedException">The recombination reached its search limit, so irreducibility is not proven.</exception>
    public static bool IsIrreducible(MultivariatePolynomial<Rational> f)
    {
        if (f.IsConstant)
        {
            return false;
        }

        var r = Factor(f);
        if (r.Factors is [{ Multiplicity: 1 }])
        {
            return true;
        }

        if (!r.IsComplete && r.Factors.Count == 1)
        {
            throw new NotSupportedException("The recombination reached its search limit; irreducibility is not proven.");
        }

        return false;
    }

    /// <summary>Factorises a polynomial expression in the given variables over $\mathbb{Q}$, e.g. $x^2 - y^2 = (x - y)(x + y)$.</summary>
    public static Expression Factor(Expression expression, params string[] variables)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var ring = new MultivariatePolynomialRing(variables);
        ring.Resolve(expression.GetSymbols());
        return Factor(ring.FromExpression(expression)).ToExpression();
    }

    /// <summary>Factorises a polynomial expression in typed variables: <c>Factor(e, x, y)</c>.</summary>
    public static Expression Factor(Expression expression, params VariableList variables)
    {
        ArgumentNullException.ThrowIfNull(expression);
        static Expression Run(Expression e, VariableList v) => Factor(new MultivariatePolynomialRing(v).FromExpression(e)).ToExpression();

        // Listed variables that share a name get stand-ins; the ring itself rejects an unlisted variable of a listed name.
        return variables.Names.Distinct().Count() == variables.Count
            ? Run(expression, variables)
            : SymbolIsolation.Distinct([expression], [.. variables], (e, v) => Run(e[0], VariableList.Of(v)), (r, back) => back(r));
    }

    /// <summary>
    /// Factorises $f = c \prod_i f_i^{m_i}$ over $\mathbb{Q}$ into monic irreducible factors (see the class remarks for the method).
    /// </summary>
    /// <param name="f">A non-zero polynomial.</param>
    /// <param name="maxCandidates">Maximal number of subset products tested per recombination.</param>
    public static Factored<MultivariatePolynomial<Rational>, Rational> Factor(MultivariatePolynomial<Rational> f, int maxCandidates = 200_000)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (f.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no factorisation.", nameof(f));
        }

        var found = new List<(MultivariatePolynomial<Rational>, int)>();
        bool complete = true;
        using (Steps.Section($"Factor {f} over Q"))
        {
            Collect(f, 1, found, maxCandidates, ref complete);
        }

        var merged = found.GroupBy(p => p.Item1).Select(g => new FactorPower<MultivariatePolynomial<Rational>>(g.Key, g.Sum(p => p.Item2), complete))
            .OrderBy(p => p.Factor.TotalDegree).ThenBy(p => ExpressionText.Key(p.Factor), StringComparer.Ordinal).ToList();
        var unit = f.LeadingCoefficient;   // the factors are monic, so the leading coefficients multiply to LC(f) / c = 1
        foreach (var p in merged)
        {
            unit /= Rational.Pow(p.Factor.LeadingCoefficient, p.Multiplicity);
        }

        var result = new Factored<MultivariatePolynomial<Rational>, Rational>(unit, merged, complete);
        if (Steps.IsRecording)
        {
            Steps.Add($"{f} = {result}", rule: "factorisation over Q");
        }

        return result;
    }

    private static void Collect(MultivariatePolynomial<Rational> f, int multiplicity, List<(MultivariatePolynomial<Rational>, int)> found, int maxCandidates, ref bool complete)
    {
        if (f.IsConstant)
        {
            return;
        }

        int n = f.Ring.Variables.Count;
        int x = Enumerable.Range(0, n).Where(i => f.DegreeIn(i) > 0).MinBy(f.DegreeIn);
        var content = Content(f, x);
        if (!content.IsConstant)
        {
            Steps.Add($"Content with respect to {f.Ring.Variables[x]}: {content.MakeMonic()}", rule: "content");
            Collect(content, multiplicity, found, maxCandidates, ref complete);
        }
        var primitive = DivideExact(f, content);
        // a square-free image of full degree proves square-freeness (a square g^2 | f would give g(x, a)^2 | f(x, a)), so the
        // gcd-based decomposition is needed only when no such image is found
        var parts = HasSquareFreeImage(primitive, x) ? [(primitive, 1)] : Yun(primitive, x);
        foreach (var (part, k) in parts)
        {
            foreach (var h in FactorSquareFree(part, x, maxCandidates, ref complete))
            {
                found.Add((h.MakeMonic(), multiplicity * k));
            }
        }
    }

    private static bool HasSquareFreeImage(MultivariatePolynomial<Rational> f, int x)
    {
        var others = Enumerable.Range(0, f.Ring.Variables.Count).Where(i => i != x && f.DegreeIn(i) > 0).ToArray();
        for (int t = 0; t < 24; t++)
        {
            var image = f;
            for (int i = 0; i < others.Length; i++)
            {
                image = image.Substitute(f.Ring.Variables[others[i]], PointCoordinate(t, i));
            }

            var u = image.ToUnivariate(x);
            if (u.Degree == f.DegreeIn(x) && RationalPolynomials.Ring.IsSquareFree(u))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Deterministic small integer coordinates: 0 for <paramref name="t"/> = 0, then a scattered sequence with growing range.</summary>
    private static Rational PointCoordinate(int t, int i)
    {
        if (t == 0)
        {
            return Rational.Zero;
        }

        int range = 1 + t / 8;
        return new Rational((int)(((uint)t * 2654435761u + (uint)i * 40503u) >> 7) % (2 * range + 1) - range);
    }

    /// <summary>Yun's square-free decomposition of a polynomial that is primitive in $x$: parts $q_k$ with $f \sim \prod_k q_k^k$.</summary>
    private static List<(MultivariatePolynomial<Rational>, int)> Yun(MultivariatePolynomial<Rational> f, int x)
    {
        var result = new List<(MultivariatePolynomial<Rational>, int)>();
        var df = Derivative(f, x);
        var c = GcdCore(f, df);
        var w = DivideExact(f, c);
        var y = DivideExact(df, c);
        var z = y - Derivative(w, x);
        for (int k = 1; w.DegreeIn(x) > 0; k++)
        {
            var g = GcdCore(w, z);
            if (g.DegreeIn(x) > 0)
            {
                result.Add((g, k));
            }

            w = DivideExact(w, g);
            y = DivideExact(z, g);
            z = y - Derivative(w, x);
        }
        if (result.Count > 1 || (result.Count == 1 && result[0].Item2 > 1))
        {
            Steps.Add($"Square-free decomposition: {string.Join(" · ", result.Select(r => $"({r.Item1.MakeMonic()})^{r.Item2}"))}", rule: "Yun's algorithm");
        }

        return result;
    }

    private static IEnumerable<MultivariatePolynomial<Rational>> FactorSquareFree(MultivariatePolynomial<Rational> f, int x, int maxCandidates, ref bool complete)
    {
        var ring = f.Ring;
        var others = Enumerable.Range(0, ring.Variables.Count).Where(i => i != x && f.DegreeIn(i) > 0).ToArray();
        if (others.Length == 0)
        {
            var uf = RationalPolynomials.Factor(f.ToUnivariate(x), maxCandidates);
            complete &= uf.IsComplete;
            return uf.Factors.Select(p => FromUnivariate(ring, x, p.Factor)).ToList();
        }
        if (f.DegreeIn(x) == 1)
        {
            return [f];
        }

        var (point, image) = ChoosePoint(f, x, others, maxCandidates, ref complete);
        if (Steps.IsRecording)
        {
            Steps.Add($"Evaluate at {string.Join(", ", others.Select((v, i) => $"{ring.Variables[v]} = {point[i]}"))}: " +
                      $"{(image.Count == 1 ? "irreducible image" : $"{image.Count} univariate factors " + string.Join(" · ", image.Select(u => $"({u})")))}",
                      rule: "evaluation");
        }

        if (image.Count == 1)
        {
            return [f];
        }

        var shifted = f;
        for (int i = 0; i < others.Length; i++)
        {
            shifted = Shift(shifted, others[i], point[i]);
        }

        var lc = CoefficientIn(shifted, x, shifted.DegreeIn(x));
        int bound = YDegree(lc, x) + YDegree(shifted, x);
        var lifted = HenselLift(shifted, x, image, bound);
        Steps.Add($"Hensel lifting of {image.Count} factors to total degree {bound} in {string.Join(", ", others.Select(v => ring.Variables[v]))}", rule: "multivariate Hensel lifting");
        var factors = Recombine(shifted, x, lifted, bound, maxCandidates, ref complete);
        var result = new List<MultivariatePolynomial<Rational>>();
        foreach (var h in factors)
        {
            var back = h;
            for (int i = 0; i < others.Length; i++)
            {
                back = Shift(back, others[i], -point[i]);
            }

            result.Add(back);
        }
        return result;
    }

    /// <summary>
    /// An evaluation point for the variables <paramref name="others"/> with non-vanishing leading coefficient and square-free image;
    /// of the first few admissible points the one with the fewest univariate factors is used.
    /// </summary>
    private static (Rational[] Point, List<Polynomial<Rational>> Factors) ChoosePoint(MultivariatePolynomial<Rational> f, int x, int[] others,
        int maxCandidates, ref bool complete)
    {
        var q = RationalPolynomials.Ring;
        int degree = f.DegreeIn(x);
        (Rational[] Point, List<Polynomial<Rational>> Factors)? best = null;
        bool bestComplete = true;
        int admissible = 0;
        for (int t = 0; t < 2000 && admissible < 3; t++)
        {
            var point = new Rational[others.Length];
            for (int i = 0; i < others.Length; i++)
            {
                point[i] = PointCoordinate(t, i);
            }

            var image = f;
            for (int i = 0; i < others.Length; i++)
            {
                image = image.Substitute(f.Ring.Variables[others[i]], point[i]);
            }

            var u = image.ToUnivariate(x);
            if (u.Degree != degree || !q.IsSquareFree(u))
            {
                continue;
            }

            admissible++;
            var uf = RationalPolynomials.Factor(u, maxCandidates);
            var factors = uf.Factors.Select(p => p.Factor).ToList();
            if (best is null || factors.Count < best.Value.Factors.Count) { best = (point, factors); bestComplete = uf.IsComplete; }
            if (factors.Count == 1)
            {
                break;
            }
        }
        if (best is null)
        {
            throw new InvalidOperationException($"No admissible evaluation point found for {f}.");
        }

        complete &= bestComplete;
        return best.Value;
    }

    /// <summary>Lifts the monic factorisation $M(x, 0) = \prod u_i$ of $M = F / \operatorname{lc}_x F$ to total degree <paramref name="bound"/> in the other variables.</summary>
    private static List<MultivariatePolynomial<Rational>> HenselLift(MultivariatePolynomial<Rational> F, int x, List<Polynomial<Rational>> u, int bound)
    {
        var ring = F.Ring;
        var q = RationalPolynomials.Ring;
        var lc = CoefficientIn(F, x, F.DegreeIn(x));
        var m = Truncate(Multiply(SeriesInverse(lc, x, bound), F, x, bound), x, bound);
        var lifts = u.Select(p => FromUnivariate(ring, x, p)).ToList();
        var product = u.Aggregate(q.One, (a, b) => a * b);
        var sigma = new List<Polynomial<Rational>>();
        foreach (var ui in u)
        {
            var cofactor = q.DivideExact(product, ui);
            var (g, s, _) = q.ExtendedGcd(cofactor % ui, ui);
            if (g.Degree != 0)
            {
                throw new InvalidOperationException("The image factors are not coprime.");
            }

            sigma.Add(q.Scale(1 / g.LeadingCoefficient, s) % ui);
        }
        for (int k = 1; k <= bound; k++)
        {
            var approx = lifts.Aggregate(ring.One, (a, b) => Multiply(a, b, x, k));
            var error = new Dictionary<Monomial, Dictionary<int, Rational>>();
            foreach (var (mono, c) in Homogeneous(m, x, k).Terms.Concat(Homogeneous(approx, x, k).Terms.Select(t => (t.Monomial, -t.Coefficient))))
            {
                var beta = WithExponent(mono, x, 0);
                if (!error.TryGetValue(beta, out var e))
                {
                    error[beta] = e = [];
                }

                e[mono[x]] = e.TryGetValue(mono[x], out var old) ? old + c : c;
            }
            foreach (var (beta, e) in error)
            {
                var deg = e.Count == 0 ? 0 : e.Keys.Max();
                var coefficients = new Rational[deg + 1];
                Array.Fill(coefficients, Rational.Zero);
                foreach (var (d, c) in e)
                {
                    coefficients[d] = c;
                }

                var eb = q.Create(coefficients);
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

                    lifts[i] += Multiply(FromUnivariate(ring, x, s), ring.Term(Rational.One, beta), x, bound);
                }
            }
        }
        return lifts;
    }

    private static List<MultivariatePolynomial<Rational>> Recombine(MultivariatePolynomial<Rational> F, int x, List<MultivariatePolynomial<Rational>> lifts, int bound,
        int maxCandidates, ref bool complete)
    {
        var result = new List<MultivariatePolynomial<Rational>>();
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
                foreach (var i in subset.OrderByDescending(i => i))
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

    // ---- gcd and content ----

    private static MultivariatePolynomial<Rational> GcdCore(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b)
    {
        if (a.IsZero)
        {
            return b;
        }

        if (b.IsZero)
        {
            return a;
        }

        if (a.IsConstant || b.IsConstant)
        {
            return a.Ring.One;
        }

        int n = a.Ring.Variables.Count;
        int v = Enumerable.Range(0, n).Where(i => a.DegreeIn(i) > 0 && b.DegreeIn(i) > 0).DefaultIfEmpty(-1).First();
        if (v < 0)
        {
            return a.Ring.One;   // a common divisor involves only variables of both, i.e. none: it is constant
        }

        if (a.Terms.Count + b.Terms.Count > 4 && MultivariateModularGcd.TryGcd(a, b) is { } modular)
        {
            return modular;
        }

        var ca = Content(a, v);
        var cb = Content(b, v);
        var c = GcdCore(ca, cb);
        var pa = DivideExact(a, ca);
        var pb = DivideExact(b, cb);
        if (pa.DegreeIn(v) < pb.DegreeIn(v))
        {
            (pa, pb) = (pb, pa);
        }

        while (!pb.IsZero && pb.DegreeIn(v) > 0)
        {
            var r = PseudoRemainder(pa, pb, v);
            pa = pb;
            pb = r.IsZero ? r : PrimitivePart(r, v).MakeMonic();
        }
        return (pb.IsZero ? c * PrimitivePart(pa, v) : c).MakeMonic();
    }

    private static MultivariatePolynomial<Rational> Content(MultivariatePolynomial<Rational> f, int v)
    {
        if (f.IsZero)
        {
            return f;
        }

        if (f.DegreeIn(v) == 0)
        {
            return f.MakeMonic();
        }

        MultivariatePolynomial<Rational>? g = null;
        foreach (var c in Coefficients(f, v).Values.OrderBy(c => c.Terms.Count))
        {
            g = g is null ? c : GcdCore(g, c);
            if (g.IsConstant)
            {
                return f.Ring.One;
            }
        }
        return g!.MakeMonic();
    }

    private static MultivariatePolynomial<Rational> PrimitivePart(MultivariatePolynomial<Rational> f, int v) => f.IsZero ? f : DivideExact(f, Content(f, v));

    /// <summary>$\operatorname{prem}_v(a, b)$: $a$ reduced by $b$ after multiplications by $\operatorname{lc}_v(b)$.</summary>
    private static MultivariatePolynomial<Rational> PseudoRemainder(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b, int v)
    {
        int n = b.DegreeIn(v);
        var lcb = CoefficientIn(b, v, n);
        var r = a;
        while (!r.IsZero && r.DegreeIn(v) >= n)
        {
            int d = r.DegreeIn(v);
            var lcr = CoefficientIn(r, v, d);
            r = lcb * r - lcr * VariablePower(r.Ring, v, d - n) * b;
        }
        return r;
    }

    private static bool TryDivide(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b, out MultivariatePolynomial<Rational> quotient)
    {
        if (b.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (b.IsConstant) { quotient = a * (1 / b.LeadingCoefficient); return true; }
        for (int i = 0; i < a.Ring.Variables.Count; i++)
        {
            if (b.DegreeIn(i) > a.DegreeIn(i) && !a.IsZero) { quotient = a.Ring.Zero; return false; }
        }

        var (q, r) = Groebner.Divide(a, [b]);
        quotient = q[0];
        return r.IsZero;
    }

    private static void Same(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (!a.Ring.Equals(b.Ring))
        {
            throw new ArgumentException("Both polynomials must belong to the same ring.");
        }

        var ring = a.Ring.Join(b.Ring);
        (a, b) = (ring.Embed(a), ring.Embed(b));
    }

    // ---- term-level helpers ----

    private static Dictionary<int, MultivariatePolynomial<Rational>> Coefficients(MultivariatePolynomial<Rational> f, int v)
    {
        var parts = new Dictionary<int, List<(Monomial, Rational)>>();
        foreach (var (m, c) in f.Terms)
        {
            if (!parts.TryGetValue(m[v], out var list))
            {
                parts[m[v]] = list = [];
            }

            list.Add((WithExponent(m, v, 0), c));
        }
        return parts.ToDictionary(p => p.Key, p => f.Ring.Create(p.Value));
    }

    private static MultivariatePolynomial<Rational> CoefficientIn(MultivariatePolynomial<Rational> f, int v, int k) =>
        f.Ring.Create(f.Terms.Where(t => t.Monomial[v] == k).Select(t => (WithExponent(t.Monomial, v, 0), t.Coefficient)));

    private static Monomial WithExponent(Monomial m, int v, int e)
    {
        var a = (int[])m.Exponents.Clone();
        a[v] = e;
        return new Monomial(a);
    }

    private static MultivariatePolynomial<Rational> VariablePower(MultivariatePolynomialRing<Rational> ring, int v, int k)
    {
        var e = new int[ring.Variables.Count];
        e[v] = k;
        return ring.Term(Rational.One, new Monomial(e));
    }

    private static MultivariatePolynomial<Rational> Derivative(MultivariatePolynomial<Rational> f, int v) =>
        f.Ring.Create(f.Terms.Where(t => t.Monomial[v] > 0).Select(t => (WithExponent(t.Monomial, v, t.Monomial[v] - 1), t.Coefficient * t.Monomial[v])));

    private static MultivariatePolynomial<Rational> FromUnivariate(MultivariatePolynomialRing<Rational> ring, int v, Polynomial<Rational> p) =>
        ring.Create(p.Coefficients.Select((c, k) => (WithExponent(Monomial.One(ring.Variables.Count), v, k), c)));

    /// <summary>$f(\dots, y_v + a, \dots)$ by the binomial theorem.</summary>
    private static MultivariatePolynomial<Rational> Shift(MultivariatePolynomial<Rational> f, int v, Rational a)
    {
        if (a.IsZero)
        {
            return f;
        }

        var terms = new List<(Monomial, Rational)>();
        foreach (var (m, c) in f.Terms)
        {
            int e = m[v];
            var binomial = Rational.One;
            for (int k = e; k >= 0; k--)
            {
                // C(e, k) a^(e-k) y^k
                terms.Add((WithExponent(m, v, k), c * binomial * Rational.Pow(a, e - k)));
                binomial = binomial * k / (e - k + 1);
            }
        }
        return f.Ring.Create(terms);
    }

    /// <summary>Total degree in all variables except $x$.</summary>
    private static int YDegree(MultivariatePolynomial<Rational> f, int x) => f.IsZero ? 0 : f.Terms.Max(t => t.Monomial.TotalDegree - t.Monomial[x]);

    private static MultivariatePolynomial<Rational> Truncate(MultivariatePolynomial<Rational> f, int x, int bound) =>
        f.Ring.Create(f.Terms.Where(t => t.Monomial.TotalDegree - t.Monomial[x] <= bound));

    private static MultivariatePolynomial<Rational> Homogeneous(MultivariatePolynomial<Rational> f, int x, int k) =>
        f.Ring.Create(f.Terms.Where(t => t.Monomial.TotalDegree - t.Monomial[x] == k));

    /// <summary>The product truncated to total degree <paramref name="bound"/> in the variables other than $x$.</summary>
    private static MultivariatePolynomial<Rational> Multiply(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b, int x, int bound)
    {
        var sum = new Dictionary<Monomial, Rational>();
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
                sum[m] = sum.TryGetValue(m, out var old) ? old + ca * cb : ca * cb;
            }
        }
        return a.Ring.Create(sum.Select(kv => (kv.Key, kv.Value)));
    }

    /// <summary>$1/L$ as a power series truncated at total degree <paramref name="bound"/> ($L$ free of $x$, $L(0) \ne 0$).</summary>
    private static MultivariatePolynomial<Rational> SeriesInverse(MultivariatePolynomial<Rational> lc, int x, int bound)
    {
        var l0 = lc.Terms.Where(t => t.Monomial.IsOne).Select(t => t.Coefficient).DefaultIfEmpty(Rational.Zero).First();
        if (l0.IsZero)
        {
            throw new InvalidOperationException("The leading coefficient vanishes at the evaluation point.");
        }

        var rest = lc - l0;
        var inverse = lc.Ring.Constant(1 / l0);
        // 1/L = (1 - rest/L) / l0: each iteration fixes one more degree
        for (int k = 1; k <= bound; k++)
        {
            inverse = (lc.Ring.One - Multiply(rest, inverse, x, bound)) * (1 / l0);
        }

        return inverse;
    }
}
