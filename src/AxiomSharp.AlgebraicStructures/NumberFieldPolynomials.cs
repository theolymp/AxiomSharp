using System.Text;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// An algebraic number field $K = \mathbb{Q}(\theta) \cong \mathbb{Q}[t]/(m)$ ($m$ monic irreducible of degree $n$) as an
/// <see cref="IField{T}"/> over the exact elements <see cref="NumberFieldElement"/> of the core module, so that
/// <see cref="PolynomialRing{T}"/> works over $K$ (gcd, square-free decomposition and the factorisation of
/// <see cref="NumberFieldPolynomials"/>).
/// </summary>
/// <remarks>
/// Multiplication by $a \in K$ is a $\mathbb{Q}$-linear map of the $n$-dimensional space $K$; in the power basis
/// $1, \theta, \dots, \theta^{n-1}$ its matrix $M_a$ has the coordinates of $a\theta^j$ as column $j$. The norm and trace are
/// $N(a) = \det M_a = \prod_{i=1}^{n} \sigma_i(a)$ and $\operatorname{Tr}(a) = \operatorname{tr} M_a = \sum_i \sigma_i(a)$ over the
/// $n$ embeddings $\sigma_i : \theta \mapsto \theta_i$ into $\mathbb{C}$.
/// </remarks>
public sealed class AlgebraicNumberField : Field<NumberFieldElement>, ICoefficientFormatter<NumberFieldElement>
{
    /// <summary>Wraps <paramref name="field"/>; with <paramref name="checkIrreducible"/> its modulus is proven irreducible over $\mathbb{Q}$.</summary>
    /// <exception cref="ArgumentException">The modulus is reducible, so $\mathbb{Q}[t]/(m)$ is not a field.</exception>
    public AlgebraicNumberField(NumberField field, bool checkIrreducible = true)
    {
        ArgumentNullException.ThrowIfNull(field);
        NumberField = field;
        if (checkIrreducible && field.Degree > 1 && !RationalPolynomials.IsIrreducible(DefiningPolynomial))
        {
            throw new ArgumentException($"The modulus {DefiningPolynomial} is reducible over Q.", nameof(field));
        }
    }

    /// <summary>$\mathbb{Q}[t]/(m)$ for the ascending coefficients of an irreducible $m$ (made monic).</summary>
    public AlgebraicNumberField(params Rational[] modulus) : this(new NumberField(modulus)) { }

    /// <summary>The core number field.</summary>
    public NumberField NumberField { get; }

    /// <summary>The degree $n = [K : \mathbb{Q}]$.</summary>
    public int Degree => NumberField.Degree;

    /// <summary>The monic defining polynomial $m$ of $\theta$.</summary>
    public Polynomial<Rational> DefiningPolynomial => Polynomial.Of([.. NumberField.Modulus]);

    /// <summary>The generator $\theta$.</summary>
    public NumberFieldElement Generator => NumberField.Generator;

    /// <summary>The element $c_0 + c_1\theta + c_2\theta^2 + \dots$ (reduced modulo $m$).</summary>
    public NumberFieldElement Element(params Rational[] coefficients) => NumberField.FromPolynomial(coefficients);

    /// <summary>The rational <paramref name="r"/> as an element of $K$.</summary>
    public NumberFieldElement FromRational(Rational r) => NumberField.FromRational(r);

    /// <summary>The polynomial ring $K[x]$.</summary>
    public PolynomialRing<NumberFieldElement> PolynomialRing(string variable = "x") => new(this, variable);

    /// <summary>A number field is infinite; enumerating it throws <see cref="InvalidOperationException"/>.</summary>
    public override IEnumerable<NumberFieldElement> Elements => throw new InvalidOperationException("A number field is infinite.");
    /// <inheritdoc/>
    public override int? Order => null;
    /// <inheritdoc/>
    public override NumberFieldElement Zero => NumberField.Zero;
    /// <inheritdoc/>
    public override NumberFieldElement One => NumberField.One;
    /// <inheritdoc/>
    public override bool Contains(NumberFieldElement element) => element.Field is not null && element.Field.Equals(NumberField);
    /// <inheritdoc/>
    public override NumberFieldElement Add(NumberFieldElement left, NumberFieldElement right) => left + right;
    /// <inheritdoc/>
    public override NumberFieldElement Multiply(NumberFieldElement left, NumberFieldElement right) => left * right;
    /// <inheritdoc/>
    public override NumberFieldElement AdditiveInverse(NumberFieldElement element) => -element;
    /// <summary>$1/a$ by the extended Euclidean algorithm modulo $m$ (<c>default</c> for $0$).</summary>
    public override NumberFieldElement MultiplicativeInverse(NumberFieldElement element) => element.IsZero ? default : element.Reciprocal();
    /// <inheritdoc/>
    public override NumberFieldElement Divide(NumberFieldElement dividend, NumberFieldElement divisor) => dividend / divisor;
    /// <summary>The field axioms hold iff the modulus is irreducible.</summary>
    public override bool VerifyAxioms() => Degree == 1 || RationalPolynomials.IsIrreducible(DefiningPolynomial);

    /// <summary>The matrix $M_a$ of $x \mapsto a x$ in the basis $1, \theta, \dots, \theta^{n-1}$ (column $j$ = coordinates of $a\theta^j$).</summary>
    public Rational[,] MultiplicationMatrix(NumberFieldElement a)
    {
        int n = Degree;
        var m = new Rational[n, n];
        var column = a;
        var theta = Generator;
        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < n; i++)
            {
                m[i, j] = column.Coefficients[i];
            }

            column *= theta;
        }
        return m;
    }

    /// <summary>
    /// The norm $N_{K/\mathbb{Q}}(a) = \det M_a = \prod_i \sigma_i(a) = \operatorname{Res}(m, a(t))$, computed as the resultant
    /// with the monic modulus by Euclid's algorithm ($O(n^2)$ instead of the $O(n^3)$ determinant).
    /// </summary>
    public Rational Norm(NumberFieldElement a) => RationalPolynomials.Ring.Resultant(DefiningPolynomial, Polynomial.Of([.. a.Coefficients]));

    /// <summary>The trace $\operatorname{Tr}_{K/\mathbb{Q}}(a) = \operatorname{tr} M_a = \sum_i \sigma_i(a)$.</summary>
    public Rational Trace(NumberFieldElement a)
    {
        var m = MultiplicationMatrix(a);
        var t = Rational.Zero;
        for (int i = 0; i < Degree; i++)
        {
            t += m[i, i];
        }

        return t;
    }

    /// <summary>The characteristic polynomial $\det(xI - M_a) = \prod_i (x - \sigma_i(a))$ (monic, degree $n$).</summary>
    public Polynomial<Rational> CharacteristicPolynomial(NumberFieldElement a)
    {
        var ring = PolynomialRing();
        return NumberFieldPolynomials.Norm(ring.Create(-a, One));
    }

    /// <summary>
    /// The minimal polynomial of $a$ over $\mathbb{Q}$: the characteristic polynomial is its $(n/d)$-th power
    /// ($d = [\mathbb{Q}(a) : \mathbb{Q}]$), so it is the square-free part $\chi / \gcd(\chi, \chi')$.
    /// </summary>
    public Polynomial<Rational> MinimalPolynomial(NumberFieldElement a)
    {
        var q = RationalPolynomials.Ring;
        var chi = CharacteristicPolynomial(a);
        return q.MakeMonic(q.DivideExact(chi, q.Gcd(chi, chi.Derivative())));
    }

    /// <summary>True if the leading non-zero coordinate of <paramref name="c"/> is negative (it prints as $-|c|$ in a polynomial).</summary>
    public bool IsNegative(NumberFieldElement c) => c.Coefficients.LastOrDefault(x => !x.IsZero) < 0;

    /// <summary>The text of <paramref name="c"/> as a polynomial coefficient (in $\theta$, parenthesised before the variable if it has several terms).</summary>
    public string Format(NumberFieldElement c, bool latex, out bool compound)
    {
        var text = Format(c, latex);
        compound = text.Contains(' ');
        return text;
    }

    /// <summary>The element in the power basis, highest power first, e.g. <c>θ^2 - 1/2θ + 3</c> (LaTeX: <c>\theta^{2} - \frac{1}{2}\theta + 3</c>).</summary>
    public static string Format(NumberFieldElement a, bool latex)
    {
        var c = a.Coefficients;
        var sb = new StringBuilder();
        string theta = latex ? @"\theta" : "θ";
        for (int k = c.Count - 1; k >= 0; k--)
        {
            var v = c[k];
            if (v.IsZero)
            {
                continue;
            }

            bool negative = v < 0;
            var mag = negative ? -v : v;
            sb.Append(sb.Length == 0 ? (negative ? "-" : "") : negative ? " - " : " + ");
            string power = k == 0 ? "" : k == 1 ? theta : latex ? $"{theta}^{{{k}}}" : $"{theta}^{k}";
            string coefficient = latex ? LatexFormatter.Format(mag) : mag.ToString();
            if (k == 0)
            {
                sb.Append(coefficient);
            }
            else if (mag == Rational.One)
            {
                sb.Append(power);
            }
            else
            {
                sb.Append(coefficient).Append(latex ? " " : "").Append(power);
            }
        }
        return sb.Length == 0 ? "0" : sb.ToString();
    }

    /// <summary>E.g. <c>Q(θ), θ^2 - 2 = 0</c>.</summary>
    public override string ToString()
    {
        var m = DefiningPolynomial;
        return $"Q(θ), {m.ToString("θ")} = 0";
    }

    internal static Rational Determinant(Rational[,] matrix)
    {
        int n = matrix.GetLength(0);
        var a = (Rational[,])matrix.Clone();
        var det = Rational.One;
        for (int col = 0; col < n; col++)
        {
            int pivot = col;
            while (pivot < n && a[pivot, col].IsZero)
            {
                pivot++;
            }

            if (pivot == n)
            {
                return Rational.Zero;
            }

            if (pivot != col)
            {
                for (int j = col; j < n; j++)
                {
                    (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);
                }

                det = -det;
            }
            det *= a[col, col];
            for (int i = col + 1; i < n; i++)
            {
                if (a[i, col].IsZero)
                {
                    continue;
                }

                var f = a[i, col] / a[col, col];
                for (int j = col; j < n; j++)
                {
                    a[i, j] -= f * a[col, j];
                }
            }
        }
        return det;
    }
}

/// <summary>
/// Polynomials over an algebraic number field $K = \mathbb{Q}(\theta)$: the norm $N_{K/\mathbb{Q}}$ of a polynomial and the
/// factorisation into irreducible factors over $K$ by Trager's norm method, which reduces it to the factorisation over
/// $\mathbb{Q}$ (<see cref="RationalPolynomials.Factor"/>, Zassenhaus with lattice recombination).
/// </summary>
/// <remarks>
/// <para><b>Norm.</b> For $g \in K[x]$ the norm $N(g) = \prod_{i=1}^{n} \sigma_i(g) \in \mathbb{Q}[x]$ applies the $n$ embeddings
/// to the coefficients; it equals the resultant $\operatorname{Res}_t\bigl(m(t), g(x, t)\bigr)$. It has degree $n \deg g$ and is
/// computed by interpolation: at $n \deg g + 1$ integer points $c$ the value $N(g)(c) = \operatorname{Res}_t\bigl(m(t), g(c, t)\bigr)$
/// is a resultant of two rational polynomials of degree $\le n$, evaluated by Euclid's algorithm in $O(n^2)$ operations
/// ($g(c, t) = \sum_j c^j g_j(t)$ is formed directly from the coordinates of the coefficients $g_j$). The whole norm costs
/// $O(n^3 \deg^2 g)$ operations instead of the $O(n^4 \deg g)$ of determinants of multiplication matrices.</para>
/// <para><b>Trager's method.</b> Let $g \in K[x]$ be square-free. For $s \in \mathbb{Z}$ put $h(x) = g(x - s\theta)$. If $N(h)$ is
/// square-free and $N(h) = \prod_j N_j$ is its factorisation over $\mathbb{Q}$, then
/// $$ g(x) = \prod_j h_j(x + s\theta), \qquad h_j = \gcd\nolimits_{K[x]}\bigl(N_j(x), h(x)\bigr), $$
/// is the factorisation of $g$ into irreducible factors over $K$: every irreducible factor $u$ of $h$ over $K$ has the
/// irreducible norm $N(u)$ (a power of an irreducible polynomial, and the first power because $N(h)$ is square-free), and the
/// $N(u)$ for different $u$ are coprime, so each $N_j$ shares exactly one factor $u$ with $h$. Only finitely many $s$ make
/// $N(h)$ non-square-free (those for which two of the numbers $\alpha + s\theta_i$, $\alpha$ a root of $\sigma_i(g)$,
/// coincide), so the search $s = 0, 1, -1, 2, -2, \dots$ ends.</para>
/// </remarks>
public static class NumberFieldPolynomials
{
    /// <summary>The norm $N(g) = \prod_i \sigma_i(g) = \operatorname{Res}_t(m(t), g(x, t)) \in \mathbb{Q}[x]$ of $g \in K[x]$.</summary>
    public static Polynomial<Rational> Norm(Polynomial<NumberFieldElement> g)
    {
        var k = FieldOf(g);
        var q = RationalPolynomials.Ring;
        if (g.IsZero)
        {
            return q.Zero;
        }

        int degree = k.Degree * g.Degree;
        var modulus = k.DefiningPolynomial;
        // Newton interpolation through (c, N(g(c))), c = 0..degree
        var xs = new Rational[degree + 1];
        var dd = new Rational[degree + 1];
        for (int i = 0; i <= degree; i++)
        {
            xs[i] = new Rational(i);
            var atC = new Rational[k.Degree];
            Array.Fill(atC, Rational.Zero);
            var power = Rational.One;
            foreach (var coefficient in g.Coefficients)
            {
                for (int j = 0; j < coefficient.Coefficients.Count; j++)
                {
                    atC[j] += power * coefficient.Coefficients[j];
                }

                power *= xs[i];
            }
            dd[i] = q.Resultant(modulus, q.Create(atC));
        }
        for (int level = 1; level <= degree; level++)
        {
            for (int i = degree; i >= level; i--)
            {
                dd[i] = (dd[i] - dd[i - 1]) / (xs[i] - xs[i - level]);
            }
        }

        var result = q.Constant(dd[degree]);
        for (int i = degree - 1; i >= 0; i--)
        {
            result = result * q.Create(-xs[i], Rational.One) + q.Constant(dd[i]);
        }

        return result;
    }

    /// <summary>
    /// The monic $\gcd(a, b)$ in $K[x]$ by the modular algorithm: for word primes $p$ with $\bar m = m \bmod p$ defined, monic Euclid in
    /// $(\mathbb{Z}_p[t]/(\bar m))[x]$ (a prime is discarded when a leading coefficient is a zero divisor, i.e. not invertible), Chinese
    /// remaindering of the coordinates of images of the least degree, rational reconstruction and exact trial division over $K$.
    /// Falls back to Euclid's algorithm over $K$ if no prime succeeds.
    /// </summary>
    /// <remarks>
    /// A degree-0 image proves coprimality: Euclid succeeded with invertible leading coefficients, so the ideal $(\bar a, \bar b)$ is
    /// the unit ideal and the resultant $\operatorname{Res}_x(a, b) \bmod p$ is a unit, hence $\operatorname{Res}_x(a, b) \ne 0$.
    /// Otherwise the image of the true monic gcd divides the modular gcd, so images of too high degree (unlucky primes) are
    /// recognised and dropped when a smaller degree appears; the result is returned only after the reconstruction is stable over
    /// two consecutive primes and divides $a$ and $b$ exactly.
    /// </remarks>
    public static Polynomial<NumberFieldElement> Gcd(Polynomial<NumberFieldElement> a, Polynomial<NumberFieldElement> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var ring = a.Ring;
        if (a.IsZero || b.IsZero || a.IsConstant || b.IsConstant)
        {
            return ring.ExtendedGcd(a, b).Gcd;
        }

        return NumberFieldModularGcd.TryGcd(a, b) ?? ring.ExtendedGcd(a, b).Gcd;
    }

    /// <summary>The polynomial $f \in \mathbb{Q}[x]$ as an element of $K[x]$.</summary>
    public static Polynomial<NumberFieldElement> Embed(AlgebraicNumberField field, Polynomial<Rational> f, string variable = "x")
        => field.PolynomialRing(variable).Create(f.Coefficients.Select(field.FromRational));

    /// <summary>Factorises $f \in \mathbb{Q}[x]$ over the number field <paramref name="field"/>, e.g. $x^4 + 1$ over $\mathbb{Q}(\sqrt 2)$.</summary>
    public static Factored<Polynomial<NumberFieldElement>, NumberFieldElement> Factor(AlgebraicNumberField field, Polynomial<Rational> f, int maxCandidates = 200_000)
        => Factor(Embed(field, f, f.Ring.Variable), maxCandidates);

    /// <summary>
    /// Factorises $f = c \prod_i f_i^{m_i}$ over $K$ into monic irreducible factors: square-free decomposition over $K$ (Yun),
    /// then Trager's norm method for each square-free part (see the class remarks).
    /// </summary>
    /// <param name="f">A non-zero polynomial over an <see cref="AlgebraicNumberField"/>.</param>
    /// <param name="maxCandidates">Search limit passed to the factorisation of the norm over $\mathbb{Q}$; when it is reached the
    /// result has <see cref="Factored{R, U}.IsComplete"/> <c>false</c>.</param>
    public static Factored<Polynomial<NumberFieldElement>, NumberFieldElement> Factor(Polynomial<NumberFieldElement> f, int maxCandidates = 200_000)
    {
        if (f.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no factorisation.", nameof(f));
        }

        var k = FieldOf(f);
        var ring = f.Ring;
        bool complete = true;
        var factors = new List<FactorPower<Polynomial<NumberFieldElement>>>();
        foreach (var part in ring.SquareFreeFactorization(f))
        {
            foreach (var irreducible in FactorSquareFree(k, ring, part.Factor, maxCandidates, ref complete))
            {
                factors.Add(new(irreducible, part.Multiplicity, true));
            }
        }
        // A search limit leaves the factors of degree >= 4 unproven.
        if (!complete)
        {
            factors = [.. factors.Select(f => f.Degree >= 4 ? f with { IsIrreducible = false } : f)];
        }

        return new Factored<Polynomial<NumberFieldElement>, NumberFieldElement>(f.LeadingCoefficient, PolynomialRing<NumberFieldElement>.Sort(factors), complete);
    }

    /// <summary>True if $f$ (degree $\ge 1$) is irreducible over its number field.</summary>
    /// <exception cref="NotSupportedException">The factorisation of the norm reached its search limit.</exception>
    public static bool IsIrreducible(Polynomial<NumberFieldElement> f)
    {
        if (f.Degree < 1)
        {
            return false;
        }

        if (f.Degree == 1)
        {
            return true;
        }

        var result = Factor(f);
        if (result.Factors is [{ Multiplicity: 1 }])
        {
            return true;
        }

        if (!result.IsComplete && result.Factors.Count == 1)
        {
            throw new NotSupportedException("The recombination reached its search limit; irreducibility is not proven.");
        }

        return false;
    }

    private static List<Polynomial<NumberFieldElement>> FactorSquareFree(AlgebraicNumberField k, PolynomialRing<NumberFieldElement> ring,
        Polynomial<NumberFieldElement> g, int maxCandidates, ref bool complete)
    {
        g = ring.MakeMonic(g);
        if (g.Degree <= 1)
        {
            return [g];
        }

        var q = RationalPolynomials.Ring;
        var theta = k.Generator;
        // s = 0, 1, -1, 2, -2, ...: at most (n deg g)^2 / 2 values make the norm non-square-free
        Polynomial<NumberFieldElement>? h = null;
        Polynomial<Rational>? norm = null;
        int s = 0;
        int limit = k.Degree * k.Degree * g.Degree * g.Degree + 2;
        for (int attempt = 0; attempt <= limit; attempt++)
        {
            s = attempt % 2 == 1 ? (attempt + 1) / 2 : -(attempt / 2);
            var shift = ring.Create(-(new Rational(s) * theta), k.One);
            h = ring.Compose(g, shift);
            norm = Norm(h);
            if (q.IsSquareFree(norm))
            {
                break;
            }

            norm = null;
        }
        if (norm is null || h is null)
        {
            throw new InvalidOperationException("No shift with a square-free norm was found (the input is not square-free).");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Norm of g(x - {s}θ) is square-free", $@"N\bigl(g(x - {s}\theta)\bigr) = {norm.ToLatex()}", "Trager's norm method");
        }

        var normFactors = RationalPolynomials.Factor(norm, maxCandidates);
        complete &= normFactors.IsComplete;
        if (normFactors.Factors.Count == 1)
        {
            Steps.Add($"The norm is irreducible over Q: {g} is irreducible over K", rule: "Trager's norm method");
            return [g];
        }
        var back = ring.Create(new Rational(s) * theta, k.One);
        var result = new List<Polynomial<NumberFieldElement>>();
        foreach (var nf in normFactors.Factors)
        {
            var hj = ring.Gcd(Embed(k, nf.Factor, ring.Variable), h);
            var gj = ring.MakeMonic(ring.Compose(hj, back));
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Factor from the norm factor " + nf.Factor, $@"\gcd\bigl({nf.Factor.ToLatex()}, h\bigr) \;\Rightarrow\; {gj.ToLatex()}", "Trager's norm method");
            }

            result.Add(gj);
        }
        return result;
    }

    private static AlgebraicNumberField FieldOf(Polynomial<NumberFieldElement> f)
        => f.Ring.CoefficientRing as AlgebraicNumberField
           ?? throw new ArgumentException("The polynomial ring must have an AlgebraicNumberField as coefficient ring.", nameof(f));
}
