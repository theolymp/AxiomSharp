using System.Numerics;
using System.Text;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// The polynomial ring $R[x]$ over a coefficient ring $R$ (for example $\mathbb{Q}$ via <see cref="RationalField"/>,
/// a prime field <see cref="FiniteField"/> $\mathbb{Z}_p$, a <see cref="GaloisField"/> $\mathrm{GF}(p^n)$ or a
/// residue ring <see cref="IntegerModuloRing"/>).
/// </summary>
/// <remarks>
/// <para>
/// Ring operations (sum, product, powers, derivative, evaluation, composition) work over every commutative ring.
/// Division with remainder needs a divisor whose leading coefficient is a unit; gcd, extended gcd and square-free
/// factorisation need a field. Irreducibility tests and complete factorisation are available over finite fields
/// (Rabin's test, Cantor–Zassenhaus) and over $\mathbb{Q}$ (rational roots and Berlekamp–Zassenhaus with Hensel lifting, see
/// <see cref="RationalPolynomials"/>).
/// </para>
/// <para>Euclid's algorithm, the square-free decomposition and the factorisation steps are reported through <see cref="Steps"/>.</para>
/// </remarks>
/// <typeparam name="T">Coefficient type.</typeparam>
public sealed class PolynomialRing<T> : Ring<Polynomial<T>> where T : IEquatable<T>
{
    private int? _characteristic;
    private List<T>? _coefficientElements;

    /// <summary>Creates $R[x]$ over <paramref name="coefficientRing"/>; <paramref name="variable"/> is used for printing.</summary>
    public PolynomialRing(IRing<T> coefficientRing, string variable = "x")
    {
        ArgumentNullException.ThrowIfNull(coefficientRing);
        if (!coefficientRing.IsCommutative)
        {
            throw new ArgumentException("The coefficient ring must be commutative.", nameof(coefficientRing));
        }

        if (!coefficientRing.HasUnity)
        {
            throw new ArgumentException("The coefficient ring must have a unity 1.", nameof(coefficientRing));
        }

        CoefficientRing = coefficientRing;
        // Q[x] shares the Core default domain of Rational, so it mixes with Polynomial.Of(...).
        Domain = coefficientRing is RationalField
            ? (ICoefficientRing<T>)(object)WitnessField<Rational, FieldOf<Rational>>.Instance
            : coefficientRing is DomainRing view ? view.Domain
            : coefficientRing as ICoefficientRing<T> ?? new RingDomain(coefficientRing);
        Variable = variable;
        Zero = Polynomial<T>.ZeroOver(Domain);
        One = Constant(coefficientRing.One!);
        X = Monomial(coefficientRing.One!, 1);
    }

    /// <summary>The coefficient ring $R$.</summary>
    /// <summary>
    /// Creates $R[x]$ over a computational coefficient domain (a witness such as
    /// <c>WitnessField&lt;GF&lt;P7&gt;, ElementField&lt;GF&lt;P7&gt;&gt;&gt;.Instance</c>, or any <see cref="Ring{T}"/>); the finite-field
    /// algorithms use its <see cref="ICoefficientRing{T}.Cardinality"/> and <see cref="ICoefficientRing{T}.Elements"/>.
    /// </summary>
    public PolynomialRing(ICoefficientRing<T> domain, string variable = "x")
        : this(domain as IRing<T> ?? new DomainRing(domain), variable) { }

    /// <summary>Creates $R[x]$ over a ring that is both an algebraic structure and a computational domain.</summary>
    public PolynomialRing(Ring<T> coefficientRing, string variable = "x") : this((IRing<T>)coefficientRing, variable) { }

    /// <summary>The coefficient ring as an algebraic structure (a view of <see cref="Domain"/> when created from a domain).</summary>
    public IRing<T> CoefficientRing { get; }

    /// <summary>The coefficient ring as the domain of the Core polynomials (<see cref="Polynomial{T}.Domain"/>).</summary>
    public ICoefficientRing<T> Domain { get; }

    /// <summary>The coefficient ring as a field, or <c>null</c> if it is not one.</summary>
    public IField<T>? CoefficientField => CoefficientRing as IField<T>;

    private bool IsFieldDomain => Domain.IsField;

    /// <summary>Name of the indeterminate used by <see cref="Polynomial{T}.ToString(string)"/>.</summary>
    public string Variable { get; }

    /// <summary>
    /// The characteristic of $R$: the least $k \ge 1$ with $k \cdot 1 = 0$ for finite rings, and $0$ for infinite
    /// coefficient rings (assumed to have characteristic $0$, as $\mathbb{Q}$).
    /// </summary>
    public int Characteristic => _characteristic ??= checked((int)Domain.Characteristic);

    /// <inheritdoc/>
    public override Polynomial<T> Zero { get; }
    /// <inheritdoc/>
    public override Polynomial<T> One { get; }
    /// <summary>The indeterminate $x$.</summary>
    public Polynomial<T> X { get; }

    /// <summary>$R[x]$ is infinite; enumerating it throws <see cref="InvalidOperationException"/>.</summary>
    public override IEnumerable<Polynomial<T>> Elements => throw new InvalidOperationException("A polynomial ring is infinite.");
    /// <inheritdoc/>
    public override int? Order => null;
    /// <inheritdoc/>
    public override bool IsCommutative => true;
    /// <summary>$R[x]$ is an integral domain exactly when $R$ is one.</summary>
    public override bool IsIntegralDomain => CoefficientRing.IsIntegralDomain;
    /// <summary>$R[x]$ satisfies the ring axioms iff $R$ does; delegates to <see cref="IAlgebraicStructure{T}.VerifyAxioms"/> of $R$.</summary>
    public override bool VerifyAxioms() => CoefficientRing.VerifyAxioms();
    /// <summary>True if the polynomial was created by this ring and all its coefficients lie in $R$.</summary>
    public override bool Contains(Polynomial<T> element) => (ReferenceEquals(element.Domain, Domain) || element.Domain.Equals(Domain)) && element.Coefficients.All(CoefficientRing.Contains);

    #region Construction

    /// <summary>Creates $a_0 + a_1 x + \dots + a_n x^n$ from the coefficients, constant term first.</summary>
    public Polynomial<T> Create(params T[] coefficients) => Create((IEnumerable<T>)coefficients);

    /// <summary>Creates a polynomial from its coefficients, constant term first; trailing zeros are removed.</summary>
    public Polynomial<T> Create(IEnumerable<T> coefficients) => Polynomial<T>.Create(Domain, coefficients);

    /// <summary>The constant polynomial $c$.</summary>
    public Polynomial<T> Constant(T c) => Create(c);

    /// <summary>The monomial $c x^k$.</summary>
    public Polynomial<T> Monomial(T c, int k) => Polynomial<T>.MonomialOver(Domain, c, k);

    /// <summary>The monic polynomial $\prod_i (x - r_i)$ with the given roots.</summary>
    public Polynomial<T> FromRoots(params T[] roots)
    {
        var p = One;
        foreach (var r in roots)
        {
            p = Multiply(p, Create(Domain.Negate(r), Domain.One));
        }

        return p;
    }

    #endregion

    #region Ring operations

    /// <inheritdoc/>
    public override Polynomial<T> Add(Polynomial<T> left, Polynomial<T> right) => left + right;

    /// <summary>Difference $p - q$.</summary>
    public Polynomial<T> Subtract(Polynomial<T> left, Polynomial<T> right) => left - right;

    /// <inheritdoc/>
    public override Polynomial<T> AdditiveInverse(Polynomial<T> element) => -element;

    /// <summary>
    /// Number of coefficients of the shorter factor from which <see cref="Multiply"/> switches from the schoolbook method to
    /// Karatsuba's method.
    /// </summary>
    public const int KaratsubaThreshold = PolyMath.KaratsubaThreshold;

    /// <summary>Product $\left(\sum a_i x^i\right)\left(\sum b_j x^j\right) = \sum_k \left(\sum_{i+j=k} a_i b_j\right) x^k$.</summary>
    /// <remarks>
    /// Short factors use the schoolbook sum ($O(nm)$ coefficient products). When both factors have at least
    /// <see cref="KaratsubaThreshold"/> coefficients, Karatsuba's method splits $a = a_0 + x^h a_1$, $b = b_0 + x^h b_1$ and
    /// uses $ab = a_0 b_0 + x^h\left[(a_0 + a_1)(b_0 + b_1) - a_0 b_0 - a_1 b_1\right] + x^{2h} a_1 b_1$: three half-size products
    /// instead of four, $O(n^{\log_2 3}) \approx O(n^{1.585})$ coefficient products. Both methods give the same exact result in
    /// every commutative ring.
    /// </remarks>
    public override Polynomial<T> Multiply(Polynomial<T> left, Polynomial<T> right) => left * right;

    /// <summary>Schoolbook product, always $O(nm)$ (reference for <see cref="Multiply"/>).</summary>
    public Polynomial<T> MultiplySchoolbook(Polynomial<T> left, Polynomial<T> right)
    {
        if (left.IsZero || right.IsZero)
        {
            return Zero;
        }

        var c = new T[left.Coefficients.Length + right.Coefficients.Length - 1];
        Array.Fill(c, Domain.Zero);
        Schoolbook(left.Coefficients.AsSpan(), right.Coefficients.AsSpan(), c);
        return Create(c);
    }

    private void Schoolbook(ReadOnlySpan<T> a, ReadOnlySpan<T> b, Span<T> c)
    {
        var zero = Domain.Zero;
        for (int i = 0; i < a.Length; i++)
        {
            if (Domain.IsZero(a[i]))
            {
                continue;
            }

            for (int j = 0; j < b.Length; j++)
            {
                c[i + j] = Domain.Add(c[i + j], Domain.Multiply(a[i], b[j]));
            }
        }
    }

    /// <summary>Scalar multiple $c \cdot p$.</summary>
    public Polynomial<T> Scale(T c, Polynomial<T> p) => p.Scale(c);

    /// <summary>Power $p^k$ for $k \ge 0$ by repeated squaring.</summary>
    public Polynomial<T> Power(Polynomial<T> p, int k) => p.Pow(k);

    /// <summary>
    /// The units of $R[x]$ over an integral domain are the constant units of $R$; returns their inverse, otherwise <c>null</c>.
    /// </summary>
    public override Polynomial<T>? MultiplicativeInverse(Polynomial<T> element)
    {
        if (element.Degree != 0)
        {
            return null;
        }

        return TryInverse(element.Coefficients[0], out var inv) ? Constant(inv) : null;
    }

    /// <summary>The formal derivative $\left(\sum a_k x^k\right)' = \sum k\, a_k x^{k-1}$ (with $k a = a + \dots + a$).</summary>
    public Polynomial<T> Derivative(Polynomial<T> p) => p.Derivative();

    /// <summary>Evaluates $p(c)$ by Horner's scheme $(\dots(a_n c + a_{n-1}) c + \dots) c + a_0$.</summary>
    public T Evaluate(Polynomial<T> p, T value) => p.Evaluate(value);

    /// <summary>Composition $p(q(x))$ by Horner's scheme.</summary>
    public Polynomial<T> Compose(Polynomial<T> p, Polynomial<T> q) => p.Compose(q);

    #endregion

    #region Division, gcd

    /// <summary>
    /// Division with remainder: $a = q b + r$ with $\deg r \lt \deg b$. Requires $b \ne 0$ with an invertible leading coefficient
    /// (always true over a field).
    /// </summary>
    /// <exception cref="DivideByZeroException"><paramref name="divisor"/> is zero.</exception>
    /// <exception cref="ArgumentException">The leading coefficient of <paramref name="divisor"/> is not a unit.</exception>
    public (Polynomial<T> Quotient, Polynomial<T> Remainder) DivideWithRemainder(Polynomial<T> dividend, Polynomial<T> divisor) => dividend.DivRem(divisor);

    /// <summary>True if <paramref name="divisor"/> divides <paramref name="dividend"/> (remainder zero).</summary>
    public bool Divides(Polynomial<T> divisor, Polynomial<T> dividend) => DivideWithRemainder(dividend, divisor).Remainder.IsZero;

    /// <summary>Exact quotient $a / b$; throws <see cref="ArgumentException"/> if the remainder is not zero.</summary>
    public Polynomial<T> DivideExact(Polynomial<T> dividend, Polynomial<T> divisor)
    {
        var (q, r) = DivideWithRemainder(dividend, divisor);
        if (!r.IsZero)
        {
            throw new ArgumentException($"{divisor} does not divide {dividend}.");
        }

        return q;
    }

    /// <summary>The monic associate $p / \operatorname{lc}(p)$ (zero stays zero).</summary>
    public Polynomial<T> MakeMonic(Polynomial<T> p) => p.MakeMonic();

    /// <summary>
    /// The resultant $\operatorname{Res}(a, b) = \operatorname{lc}(a)^{\deg b} \prod_{a(\alpha) = 0} b(\alpha)$ (the Sylvester
    /// determinant), computed by Euclid's algorithm in $O(\deg a \deg b)$ field operations: with $a = qb + r$,
    /// $\operatorname{Res}(a, b) = (-1)^{\deg a \deg b} \operatorname{lc}(b)^{\deg a - \deg r} \operatorname{Res}(b, r)$,
    /// $\operatorname{Res}(a, c) = c^{\deg a}$ for a constant $c$, and $0$ if $a$ and $b$ have a common factor. Requires a field.
    /// </summary>
    public T Resultant(Polynomial<T> a, Polynomial<T> b)
    {
        RequireField("resultant");
        return PolyMath.Resultant(a, b);
    }

    /// <summary>
    /// The monic greatest common divisor by Euclid's algorithm $r_{k+1} = r_{k-1} \bmod r_k$; $\gcd(0,0) = 0$. Requires a field.
    /// Over a number field $K = \mathbb{Q}(\theta)$ of degree $\ge 2$ (and both degrees $\ge 2$) the modular algorithm of
    /// <see cref="NumberFieldPolynomials.Gcd"/> is used instead (Euclid when steps are recorded).
    /// </summary>
    public Polynomial<T> Gcd(Polynomial<T> a, Polynomial<T> b)
    {
        if (CoefficientRing is AlgebraicNumberField { Degree: > 1 } && a.Degree >= 2 && b.Degree >= 2 && !Steps.IsRecording
            && Contains(a) && Contains(b)
            && NumberFieldModularGcd.TryGcd((Polynomial<NumberFieldElement>)(object)a, (Polynomial<NumberFieldElement>)(object)b) is { } g)
        {
            return (Polynomial<T>)(object)g;
        }

        // Over Q the cofactors are not needed and grow quickly: the integer gcd gives the same monic polynomial.
        if (typeof(T) == typeof(Rational))
        {
            RequireField("gcd");
            return PolyMath.Gcd(a, b);
        }

        return ExtendedGcd(a, b).Gcd;
    }

    /// <summary>
    /// Extended Euclidean algorithm: the monic $g = \gcd(a,b)$ and Bézout cofactors $s, t$ with $s a + t b = g$.
    /// Every division step is reported through <see cref="Steps"/>. Requires a field.
    /// </summary>
    public (Polynomial<T> Gcd, Polynomial<T> S, Polynomial<T> T) ExtendedGcd(Polynomial<T> a, Polynomial<T> b)
    {
        RequireField("gcd");
        return PolyMath.ExtendedGcd(a, b);
    }

    /// <summary>The monic least common multiple $\operatorname{lcm}(a,b) = ab / \gcd(a,b)$. Requires a field.</summary>
    public Polynomial<T> Lcm(Polynomial<T> a, Polynomial<T> b)
    {
        if (a.IsZero || b.IsZero)
        {
            return Zero;
        }

        return MakeMonic(DivideExact(Multiply(a, b), Gcd(a, b)));
    }

    /// <summary>$a^e \bmod m$ by repeated squaring (for large exponents such as $q^d$ in finite-field algorithms).</summary>
    public Polynomial<T> PowerMod(Polynomial<T> a, BigInteger exponent, Polynomial<T> modulus) => PolyMath.PowerMod(a, exponent, modulus);

    #endregion

    #region Square-free factorisation

    /// <summary>True if $p$ has no repeated factor: $\gcd(p, p') = 1$ (and $p' \ne 0$ for non-constant $p$). Requires a field.</summary>
    public bool IsSquareFree(Polynomial<T> p)
    {
        if (p.Degree < 1)
        {
            return true;
        }

        var d = Derivative(p);
        return !d.IsZero && Gcd(p, d).Degree == 0;
    }

    /// <summary>
    /// Square-free decomposition $p = c \prod_i s_i^{\,i}$ with pairwise coprime, square-free, monic $s_i$ (only the
    /// non-trivial $s_i$ are returned, each with its exponent $i$). Characteristic 0 uses Yun's algorithm; in
    /// characteristic $p$ the parts with exponents divisible by $p$ are recovered through $p$-th roots of the
    /// coefficients (finite coefficient fields). Requires a field.
    /// </summary>
    public IReadOnlyList<FactorPower<Polynomial<T>>> SquareFreeFactorization(Polynomial<T> p)
    {
        RequireField("square-free factorisation");
        if (p.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no factorisation.", nameof(p));
        }

        var f = MakeMonic(p);
        var parts = Characteristic == 0 ? Yun(f) : SquareFreeCharP(f);
        var result = parts.GroupBy(x => x.Multiplicity)
            .Select(g => new FactorPower<Polynomial<T>>(g.Select(x => x.Factor).Aggregate(One, Multiply), g.Key))
            .Where(x => x.Factor.Degree > 0).OrderBy(x => x.Multiplicity).ToList();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Square-free decomposition", string.Join(" ", result.Select(x => $@"\left({x.Factor.ToLatex()}\right)^{{{x.Multiplicity}}}")), "square-free factorisation");
        }

        return result;
    }

    private List<FactorPower<Polynomial<T>>> Yun(Polynomial<T> f)
    {
        var result = new List<FactorPower<Polynomial<T>>>();
        if (f.Degree < 1)
        {
            return result;
        }

        var d = Derivative(f);
        var a = Gcd(f, d);
        var b = DivideExact(f, a);
        var c = DivideExact(d, a);
        var e = Subtract(c, Derivative(b));
        int i = 1;
        while (b.Degree > 0)
        {
            var ai = Gcd(b, e);
            b = DivideExact(b, ai);
            c = DivideExact(e, ai);
            e = Subtract(c, Derivative(b));
            if (ai.Degree > 0)
            {
                result.Add(new(ai, i));
            }

            i++;
        }
        return result;
    }

    private List<FactorPower<Polynomial<T>>> SquareFreeCharP(Polynomial<T> f)
    {
        var result = new List<FactorPower<Polynomial<T>>>();
        if (f.Degree < 1)
        {
            return result;
        }

        int p = Characteristic;
        var c = Gcd(f, Derivative(f));
        var w = DivideExact(f, c);
        int i = 1;
        while (w.Degree > 0)
        {
            var y = Gcd(w, c);
            var factor = DivideExact(w, y);
            if (factor.Degree > 0)
            {
                result.Add(new(factor, i));
            }

            w = y;
            c = DivideExact(c, y);
            i++;
        }
        if (c.Degree > 0)
        {
            var root = PthRoot(c);
            foreach (var part in SquareFreeCharP(MakeMonic(root)))
            {
                result.Add(new(part.Factor, part.Multiplicity * p));
            }
        }
        return result;
    }

    // c(x) = sum a_{kp} x^{kp} (c' = 0): c = (sum a_{kp}^{1/p} x^k)^p, with a^{1/p} = a^{q/p} in a field of order q.
    private Polynomial<T> PthRoot(Polynomial<T> c)
    {
        int p = Characteristic;
        var q = FiniteOrder("p-th roots");
        var e = q / p;
        var coeffs = new List<T>();
        for (int k = 0; k * p <= c.Degree; k++)
        {
            coeffs.Add(PowerCoefficient(c[k * p], e));
        }

        return Create(coeffs);
    }

    #endregion

    #region Finite fields: irreducibility and factorisation

    /// <summary>
    /// Tests irreducibility. Over a finite field $\mathbb{F}_q$ Rabin's test is used: $f$ of degree $n$ is irreducible iff
    /// $x^{q^n} \equiv x \pmod f$ and $\gcd\left(x^{q^{n/r}} - x, f\right) = 1$ for every prime $r \mid n$. Over
    /// $\mathbb{Q}$ the factorisation of <see cref="RationalPolynomials"/> decides, over a number field Trager's method
    /// (<see cref="NumberFieldPolynomials"/>). Constants are not irreducible.
    /// </summary>
    /// <exception cref="NotSupportedException">Other coefficient rings, or an incomplete factorisation over $\mathbb{Q}$.</exception>
    public bool IsIrreducible(Polynomial<T> f)
    {
        if (f.Degree < 1)
        {
            return false;
        }

        if (f.Degree == 1)
        {
            return true;
        }

        if (typeof(T) == typeof(Rational))
        {
            var fq = (Polynomial<Rational>)(object)f;
            return RationalPolynomials.IsIrreducible(fq);
        }
        if (CoefficientRing is AlgebraicNumberField)
        {
            return NumberFieldPolynomials.IsIrreducible((Polynomial<NumberFieldElement>)(object)f);
        }

        RequireField("irreducibility test");
        var q = FiniteOrder("irreducibility test");
        var monic = MakeMonic(f);
        int n = monic.Degree;
        foreach (var r in PrimeFactors(n))
        {
            var h = Subtract(FrobeniusPowerOfX(n / r, q, monic), X);
            if (Gcd(h, monic).Degree > 0)
            {
                Steps.Add($"gcd(x^(q^{n / r}) - x, f) is not 1: f has a factor of degree dividing {n / r}", rule: "Rabin's irreducibility test");
                return false;
            }
        }
        var xqn = FrobeniusPowerOfX(n, q, monic);
        bool irreducible = xqn.Equals(DivideWithRemainder(X, monic).Remainder);
        Steps.Add(irreducible ? $"x^(q^{n}) = x (mod f): f is irreducible" : $"x^(q^{n}) ≠ x (mod f): f is reducible", rule: "Rabin's irreducibility test");
        return irreducible;
    }

    /// <summary>
    /// Complete factorisation into monic irreducible factors with multiplicities. Over a finite field: square-free
    /// decomposition, distinct-degree factorisation and Cantor–Zassenhaus equal-degree splitting (pseudo-random with the
    /// fixed seed <paramref name="seed"/>, so results are reproducible). Over $\mathbb{Q}$: <see cref="RationalPolynomials.Factor"/>;
    /// over a number field (<see cref="AlgebraicNumberField"/>): <see cref="NumberFieldPolynomials.Factor(Polynomial{NumberFieldElement}, int)"/>.
    /// </summary>
    public Factored<Polynomial<T>, T> Factor(Polynomial<T> f, int seed = 1)
    {
        if (f.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no factorisation.", nameof(f));
        }

        if (typeof(T) == typeof(Rational))
        {
            return (Factored<Polynomial<T>, T>)(object)RationalPolynomials.Factor((Polynomial<Rational>)(object)f);
        }

        if (CoefficientRing is AlgebraicNumberField)
        {
            return (Factored<Polynomial<T>, T>)(object)NumberFieldPolynomials.Factor((Polynomial<NumberFieldElement>)(object)f);
        }

        RequireField("factorisation");
        var q = FiniteOrder("factorisation");
        var unit = f.LeadingCoefficient;
        var factors = new List<FactorPower<Polynomial<T>>>();
        var random = new Random(seed);
        foreach (var part in SquareFreeFactorization(f))
        {
            foreach (var (g, d) in DistinctDegreeFactorization(part.Factor))
            {
                foreach (var irreducible in EqualDegreeFactorization(g, d, q, random))
                {
                    factors.Add(new(irreducible, part.Multiplicity, true));
                }
            }
        }
        var merged = factors.GroupBy(x => x.Factor).Select(g => new FactorPower<Polynomial<T>>(g.Key, g.Sum(x => x.Multiplicity), true));
        return new Factored<Polynomial<T>, T>(unit, Sort(merged), true);
    }

    /// <summary>
    /// Distinct-degree factorisation of a square-free monic $f$ over $\mathbb{F}_q$: pairs $(g_d, d)$ where $g_d$ is the
    /// product of all irreducible factors of degree $d$, found as $g_d = \gcd\left(x^{q^d} - x, f\right)$.
    /// </summary>
    public IReadOnlyList<(Polynomial<T> Product, int Degree)> DistinctDegreeFactorization(Polynomial<T> f)
    {
        RequireField("distinct-degree factorisation");
        var q = FiniteOrder("distinct-degree factorisation");
        var result = new List<(Polynomial<T>, int)>();
        var rest = MakeMonic(f);
        var h = DivideWithRemainder(X, rest.Degree > 0 ? rest : One).Remainder;
        int d = 1;
        while (rest.Degree >= 2 * d)
        {
            h = PowerMod(h, q, rest);
            var g = Gcd(Subtract(h, X), rest);
            if (g.Degree > 0)
            {
                result.Add((g, d));
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Product of the irreducible factors of degree {d}", $@"\gcd\left(x^{{q^{{{d}}}}} - x, f\right) = {g.ToLatex()}", "distinct-degree factorisation");
                }

                rest = DivideExact(rest, g);
                h = DivideWithRemainder(h, rest).Remainder;
            }
            d++;
        }
        if (rest.Degree > 0)
        {
            result.Add((rest, rest.Degree));
            if (Steps.IsRecording)
            {
                Steps.AddFormula($"The remaining factor is irreducible of degree {rest.Degree}", rest.ToLatex(), "distinct-degree factorisation");
            }
        }
        return result;
    }

    private List<Polynomial<T>> EqualDegreeFactorization(Polynomial<T> f, int d, BigInteger q, Random random)
    {
        if (f.Degree == d)
        {
            return [f];
        }

        int p = Characteristic;
        var elements = CoefficientElements();
        for (int attempt = 0; attempt < 10_000; attempt++)
        {
            var a = Create(Enumerable.Range(0, f.Degree).Select(_ => elements[random.Next(elements.Count)]));
            if (a.Degree < 1)
            {
                continue;
            }

            var g = Gcd(a, f);
            if (g.Degree == 0)
            {
                Polynomial<T> b;
                if (p != 2)
                {
                    b = Subtract(PowerMod(a, (BigInteger.Pow(q, d) - 1) / 2, f), One);
                }
                else
                {
                    // q = 2^k: trace map a + a^2 + a^4 + ... + a^(2^(kd-1)) mod f
                    int kd = (int)Math.Round(BigInteger.Log(q, 2)) * d;
                    b = Zero;
                    var t = DivideWithRemainder(a, f).Remainder;
                    for (int i = 0; i < kd; i++)
                    {
                        b = Add(b, t);
                        t = DivideWithRemainder(Multiply(t, t), f).Remainder;
                    }
                }
                g = Gcd(b, f);
            }
            if (g.Degree > 0 && g.Degree < f.Degree)
            {
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Split a product of factors of degree {d}", $"{f.ToLatex()} = \\left({g.ToLatex()}\\right) \\cdot \\left({DivideExact(f, g).ToLatex()}\\right)", "Cantor–Zassenhaus");
                }

                var left = EqualDegreeFactorization(g, d, q, random);
                left.AddRange(EqualDegreeFactorization(DivideExact(f, g), d, q, random));
                return left;
            }
        }
        throw new InvalidOperationException("Cantor–Zassenhaus did not split the polynomial (should not happen for a square-free input).");
    }

    // x^(q^k) mod f
    private Polynomial<T> FrobeniusPowerOfX(int k, BigInteger q, Polynomial<T> f)
    {
        var h = DivideWithRemainder(X, f).Remainder;
        for (int i = 0; i < k; i++)
        {
            h = PowerMod(h, q, f);
        }

        return h;
    }

    #endregion

    #region Helpers

    internal bool TryInverse(T c, out T inverse) => Domain.TryInverse(c, out inverse);

    internal T PowerCoefficient(T a, BigInteger e)
    {
        var result = Domain.One;
        var b = a;
        while (!e.IsZero)
        {
            if (!e.IsEven)
            {
                result = Domain.Multiply(result, b);
            }

            e >>= 1;
            if (!e.IsZero)
            {
                b = Domain.Multiply(b, b);
            }
        }
        return result;
    }

    private void RequireField(string operation)
    {
        if (!IsFieldDomain)
        {
            throw new NotSupportedException($"The {operation} needs a coefficient field; {CoefficientRing} is not a field.");
        }
    }

    private BigInteger FiniteOrder(string operation)
        => Domain.Cardinality is > 0 and var q ? q
            : throw new NotSupportedException($"The {operation} is implemented over finite fields (and over Q in RationalPolynomials).");

    private List<T> CoefficientElements() => _coefficientElements ??= Domain.Elements.ToList();

    internal static IEnumerable<int> PrimeFactors(int n)
    {
        for (int r = 2; r * r <= n; r++)
        {
            if (n % r != 0)
            {
                continue;
            }

            yield return r;
            while (n % r == 0)
            {
                n /= r;
            }
        }
        if (n > 1)
        {
            yield return n;
        }
    }

    // by degree, then by the coefficients from the highest power down (numerically if T is comparable)
    internal static IReadOnlyList<FactorPower<Polynomial<T>>> Sort(IEnumerable<FactorPower<Polynomial<T>>> factors)
    {
        var list = factors.ToList();
        list.Sort((a, b) =>
        {
            int c = a.Factor.Degree.CompareTo(b.Factor.Degree);
            for (int k = a.Factor.Degree - 1; c == 0 && k >= 0; k--)
            {
                c = a.Factor[k] is IComparable<T> x ? x.CompareTo(b.Factor[k])
                    : string.CompareOrdinal(ExpressionText.Key(a.Factor[k]), ExpressionText.Key(b.Factor[k]));
            }

            return c != 0 ? c : a.Multiplicity.CompareTo(b.Multiplicity);
        });
        return list;
    }

    /// <summary>The polynomial in the variable of this ring (<see cref="Variable"/>), e.g. <c>α^2 + 1</c>.</summary>
    public string Format(Polynomial<T> p) => p.ToString(Variable);

    /// <summary>The polynomial as LaTeX in the variable of this ring.</summary>
    public string FormatLatex(Polynomial<T> p) => p.ToLatex(Variable);

    // Coefficient domain for an IRing<T> that does not derive from Ring<T>.
    private sealed class RingDomain(IRing<T> ring) : ICoefficientRing<T>
    {
        public T Zero => ring.Zero;
        public T One => ring.One!;
        public T Add(T a, T b) => ring.Add(a, b);
        public T Subtract(T a, T b) => ring.Add(a, ring.AdditiveInverse(b));
        public T Negate(T a) => ring.AdditiveInverse(a);
        public T Multiply(T a, T b) => ring.Multiply(a, b);
        public bool IsZero(T a) => a.Equals(ring.Zero);
        public bool AreEqual(T a, T b) => a.Equals(b);
        public bool TryInverse(T a, out T inverse) => RingFacts.TryInverse(ring, a, out inverse);
        public bool IsField => ring is IField<T>;
        public long Characteristic => RingFacts.Characteristic(ring);
        public long Cardinality => ring.Order ?? 0;
        public IEnumerable<T> Elements => ring.Elements;
        public override string ToString() => ring.ToString() ?? "";
    }

    // The algebraic-structure view of a computational domain (for CoefficientRing when created from a domain).
    private sealed class DomainRing(ICoefficientRing<T> domain) : Field<T>
    {
        public ICoefficientRing<T> Domain => domain;
        public override IEnumerable<T> Elements => domain.Elements;
        public override int? Order => domain.Cardinality is > 0 and <= int.MaxValue and var q ? (int)q : null;
        public override T Zero => domain.Zero;
        public override T? One => domain.One;
        public override bool Contains(T element) => true;
        public override T Add(T left, T right) => domain.Add(left, right);
        public override T Multiply(T left, T right) => domain.Multiply(left, right);
        public override T AdditiveInverse(T element) => domain.Negate(element);
        public override T? MultiplicativeInverse(T element) => domain.TryInverse(element, out var inverse) ? inverse : default;
        public override bool IsIntegralDomain => domain.IsField;
        public override string ToString() => domain.Cardinality is > 0 and var q && q == domain.Characteristic ? $"F_{q}" : domain.ToString() ?? "";
    }

    /// <summary>Returns <c>R[x]</c>, e.g. <c>F_5[x]</c>.</summary>
    public override string ToString() => $"{CoefficientRing}[{Variable}]";

    #endregion
}

/// <summary>Conveniences of the factorisation records over a <see cref="PolynomialRing{T}"/>.</summary>
public static class PolynomialFactoredRingExtensions
{
    extension<T>(Factored<Polynomial<T>, T> factorization) where T : IEquatable<T>
    {
        /// <summary>Multiplies the factorisation out again in <paramref name="ring"/>: $c \prod f_i^{m_i}$.</summary>
        public Polynomial<T> Expand(PolynomialRing<T> ring) => factorization.Expand(ring.Domain);
    }
}

// The polynomial ring R[x] of a Core polynomial whose domain is a runtime ring (one cached instance per ring).
internal static class PolynomialRingOf
{
    private static class Cache<T> where T : IEquatable<T>
    {
        public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IRing<T>, PolynomialRing<T>> Rings = new();
    }

    extension<T>(Polynomial<T> p) where T : IEquatable<T>
    {
        internal PolynomialRing<T> Ring => p.Domain is IRing<T> ring
            ? Cache<T>.Rings.GetValue(ring, static r => new PolynomialRing<T>(r))
            : p.Domain is WitnessField<Rational, FieldOf<Rational>>
                ? (PolynomialRing<T>)(object)RationalPolynomials.Ring
                : throw new ArgumentException($"The coefficient domain {p.Domain} is not a runtime ring of AlgebraicStructures.", nameof(p));
    }
}
