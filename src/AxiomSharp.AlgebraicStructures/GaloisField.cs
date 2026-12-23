using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// The finite field $\mathrm{GF}(p^n) = \mathbb{F}_p[x] / (m)$ for a prime $p$ and a monic irreducible modulus $m$ of
/// degree $n$. Elements are the polynomials of degree $\lt n$ over $\mathbb{F}_p$ in the residue class $\alpha$ of $x$
/// (so $m(\alpha) = 0$); arithmetic is polynomial arithmetic modulo $m$.
/// </summary>
/// <remarks>
/// The field has $q = p^n$ elements, its multiplicative group is cyclic of order $q - 1$ and the Frobenius map
/// $a \mapsto a^p$ is a field automorphism of order $n$. Sizes are limited to $q \le 2^{30}$ so that elements can be
/// enumerated with <see cref="int"/> counters.
/// </remarks>
public sealed class GaloisField : Field<Polynomial<int>>, ICoefficientFormatter<Polynomial<int>>
{
    private readonly BigInteger _size;
    private List<Polynomial<int>>? _elements;

    /// <summary>
    /// Creates $\mathrm{GF}(p^n)$ with the first monic irreducible polynomial of degree $n$ over $\mathbb{F}_p$ in
    /// lexicographic order of the coefficients $(a_0, \dots, a_{n-1})$ as modulus (for $n = 1$ this is $x$).
    /// </summary>
    public GaloisField(int p, int n) : this(new FiniteField(p), FindModulus(new FiniteField(p), n)) { }

    /// <summary>
    /// Creates $\mathrm{GF}(p^n)$ with the Conway polynomial $C_{p,n}$ as modulus (<see cref="ConwayPolynomial"/>), so that
    /// $\alpha$ is a primitive element and the fields $\mathrm{GF}(p^d) \subseteq \mathrm{GF}(p^n)$, $d \mid n$, are embedded
    /// compatibly: $\alpha^{(p^n-1)/(p^d-1)}$ is the generator of the Conway field $\mathrm{GF}(p^d)$.
    /// </summary>
    public static GaloisField Conway(int p, int n) => new(new FiniteField(p), ConwayPolynomial(p, n));

    /// <summary>
    /// The Conway polynomial $C_{p,n}$: the least monic primitive polynomial $f$ of degree $n$ over $\mathbb{F}_p$ (its root has
    /// multiplicative order $p^n - 1$) that is compatible with the smaller Conway polynomials,
    /// $C_{p,d}\bigl(x^{(p^n-1)/(p^d-1)}\bigr) \equiv 0 \pmod f$ for every divisor $d \lt n$ of $n$. "Least" refers to the order in which
    /// $f = x^n + \sum_{i \lt n} (-1)^{n-i} a_i x^i$ ($0 \le a_i \lt p$) is ranked lexicographically by $(a_{n-1}, a_{n-2}, \dots, a_0)$.
    /// Found by search in that order (fast for the small fields this class supports).
    /// </summary>
    public static Polynomial<int> ConwayPolynomial(int p, int n)
    {
        if (n < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "The degree must be at least 1.");
        }

        var field = new FiniteField(p);
        if (BigInteger.Pow(p, n) > (1 << 30))
        {
            throw new ArgumentException("GF(p^n) is limited to p^n <= 2^30 elements.");
        }

        lock (ConwayCache)
        {
            if (ConwayCache.TryGetValue((p, n), out var cached))
            {
                return cached;
            }
        }
        var ring = new PolynomialRing<int>(field);
        var q = BigInteger.Pow(p, n);
        var order = q - 1;
        var primes = PrimeFactors(order).ToList();
        var smaller = Enumerable.Range(1, n - 1).Where(d => n % d == 0).Select(d => (d, ConwayPolynomial(p, d))).ToList();
        var a = new int[n];                      // a[0] = a_{n-1}, ..., a[n-1] = a_0, counted lexicographically
        while (true)
        {
            var coefficients = new int[n + 1];
            coefficients[n] = 1;
            for (int i = 0; i < n; i++)
            {
                int c = a[n - 1 - i];
                coefficients[i] = (n - i) % 2 == 0 ? c : (p - c) % p;
            }
            var f = ring.Create(coefficients);
            if (coefficients[0] != 0 && IsPrimitivePolynomial(ring, f, order, primes)
                && smaller.All(s => IsCompatible(ring, f, s.Item2, (q - 1) / (BigInteger.Pow(p, s.d) - 1))))
            {
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Conway polynomial C({p},{n}): the first primitive polynomial compatible with the subfields",
                        f.ToLatex(), "Conway polynomial");
                }

                lock (ConwayCache)
                {
                    ConwayCache[(p, n)] = f;
                }

                return f;
            }
            int k = n - 1;
            while (k >= 0 && ++a[k] == p) { a[k] = 0; k--; }
            if (k < 0)
            {
                throw new InvalidOperationException($"No Conway polynomial of degree {n} found (impossible).");
            }
        }
    }

    private static readonly Dictionary<(int, int), Polynomial<int>> ConwayCache = [];

    // f is primitive iff x has order p^n - 1 modulo f (this implies irreducibility: F_p[x]/(f) then has p^n - 1 units)
    private static bool IsPrimitivePolynomial(PolynomialRing<int> ring, Polynomial<int> f, BigInteger order, List<BigInteger> primes)
    {
        var x = ring.X;
        var one = ring.One;
        if (!ring.PowerMod(x, order, f).Equals(one))
        {
            return false;
        }

        foreach (var r in primes)
        {
            if (ring.PowerMod(x, order / r, f).Equals(one))
            {
                return false;
            }
        }

        return true;
    }

    // C_d(x^e) = 0 mod f, by Horner's scheme modulo f
    private static bool IsCompatible(PolynomialRing<int> ring, Polynomial<int> f, Polynomial<int> conway, BigInteger e)
    {
        var y = ring.PowerMod(ring.X, e, f);
        var acc = ring.Zero;
        for (int k = conway.Degree; k >= 0; k--)
        {
            acc = ring.DivideWithRemainder(ring.Add(ring.Multiply(acc, y), ring.Constant(conway[k])), f).Remainder;
        }

        return acc.IsZero;
    }

    /// <summary>Creates $\mathbb{F}_p[x]/(m)$; throws <see cref="ArgumentException"/> if $m$ is not irreducible of degree $\ge 1$.</summary>
    public GaloisField(FiniteField primeField, Polynomial<int> modulus)
    {
        ArgumentNullException.ThrowIfNull(primeField);
        PrimeField = primeField;
        Characteristic = primeField.Order!.Value;
        PolynomialRing = new PolynomialRing<int>(primeField, "α");
        var m = PolynomialRing.Create(modulus.Coefficients);
        if (m.Degree < 1 || !PolynomialRing.IsIrreducible(m))
        {
            throw new ArgumentException($"The modulus {modulus} is not irreducible over F_{Characteristic}.", nameof(modulus));
        }

        Modulus = PolynomialRing.MakeMonic(m);
        Degree = Modulus.Degree;
        _size = BigInteger.Pow(Characteristic, Degree);
        if (_size > (1 << 30))
        {
            throw new ArgumentException("GF(p^n) is limited to p^n <= 2^30 elements.", nameof(modulus));
        }

        Zero = PolynomialRing.Zero;
        One = PolynomialRing.One;
        Generator = Reduce(PolynomialRing.X);
    }

    /// <summary>The prime field $\mathbb{F}_p$.</summary>
    public FiniteField PrimeField { get; }
    /// <summary>The ring $\mathbb{F}_p[\alpha]$ in which the elements are represented.</summary>
    public PolynomialRing<int> PolynomialRing { get; }
    /// <summary>The monic irreducible modulus $m$ with $m(\alpha) = 0$.</summary>
    public Polynomial<int> Modulus { get; }
    /// <summary>The characteristic $p$.</summary>
    public int Characteristic { get; }
    /// <summary>The degree $n = [\mathrm{GF}(p^n) : \mathbb{F}_p]$.</summary>
    public int Degree { get; }
    /// <summary>The residue class $\alpha$ of $x$.</summary>
    public Polynomial<int> Generator { get; }

    /// <inheritdoc/>
    public override Polynomial<int> Zero { get; }
    /// <inheritdoc/>
    public override Polynomial<int> One { get; }
    /// <summary>The number of elements $q = p^n$.</summary>
    public override int? Order => (int)_size;

    /// <summary>All $p^n$ elements $a_0 + a_1\alpha + \dots + a_{n-1}\alpha^{n-1}$, counting $(a_0, \dots, a_{n-1})$ in base $p$.</summary>
    public override IEnumerable<Polynomial<int>> Elements => _elements ??= EnumerateElements().ToList();

    private IEnumerable<Polynomial<int>> EnumerateElements()
    {
        var digits = new int[Degree];
        for (int count = 0; count < (int)_size; count++)
        {
            yield return PolynomialRing.Create(digits);
            for (int i = 0; i < Degree && ++digits[i] == Characteristic; i++)
            {
                digits[i] = 0;
            }
        }
    }

    /// <summary>The element $a_0 + a_1 \alpha + \dots$ (coefficients taken modulo $p$, then reduced modulo $m$).</summary>
    public Polynomial<int> Element(params int[] coefficients)
        => Reduce(PolynomialRing.Create(coefficients.Select(c => ((c % Characteristic) + Characteristic) % Characteristic)));

    /// <inheritdoc/>
    public override bool Contains(Polynomial<int> element)
        => element.Degree < Degree && element.Coefficients.All(c => c >= 0 && c < Characteristic);

    /// <inheritdoc/>
    public override Polynomial<int> Add(Polynomial<int> left, Polynomial<int> right) => PolynomialRing.Add(left, right);
    /// <summary>Product modulo the modulus: $a b \bmod m$.</summary>
    public override Polynomial<int> Multiply(Polynomial<int> left, Polynomial<int> right) => Reduce(PolynomialRing.Multiply(left, right));
    /// <inheritdoc/>
    public override Polynomial<int> AdditiveInverse(Polynomial<int> element) => PolynomialRing.AdditiveInverse(element);

    /// <summary>
    /// The inverse $a^{-1}$ from the extended Euclidean algorithm: $s a + t m = 1$ gives $a^{-1} = s \bmod m$. Returns
    /// <c>null</c> for $0$.
    /// </summary>
    public override Polynomial<int>? MultiplicativeInverse(Polynomial<int> element)
    {
        if (element.IsZero)
        {
            return null;
        }

        var (g, s, _) = PolynomialRing.ExtendedGcd(element, Modulus);
        if (g.Degree != 0)
        {
            return null;
        }

        return Reduce(s);
    }

    /// <summary>$a^k$ for any integer $k$ (negative exponents use $a^{-1}$).</summary>
    public Polynomial<int> Power(Polynomial<int> a, BigInteger k)
    {
        if (k.Sign < 0)
        {
            return Power(MultiplicativeInverse(a) ?? throw new DivideByZeroException("0 has no inverse."), -k);
        }

        return PolynomialRing.PowerMod(a, k, Modulus);
    }

    /// <summary>
    /// The multiplicative order of $a \ne 0$: the least $k \ge 1$ with $a^k = 1$. It divides $q - 1$ (Lagrange), and is found
    /// by removing prime factors $r$ of $q-1$ while $a^{k/r} = 1$.
    /// </summary>
    public BigInteger ElementOrder(Polynomial<int> a)
    {
        if (a.IsZero)
        {
            throw new ArgumentException("0 has no multiplicative order.", nameof(a));
        }

        var order = _size - 1;
        foreach (var r in PrimeFactors(order))
        {
            while ((order % r).IsZero && Power(a, order / r).Equals(One))
            {
                order /= r;
            }
        }

        return order;
    }

    /// <summary>True if $a$ generates the cyclic group $\mathrm{GF}(q)^{\times}$, i.e. has order $q - 1$.</summary>
    public bool IsPrimitive(Polynomial<int> a) => !a.IsZero && ElementOrder(a) == _size - 1;

    /// <summary>The first primitive element in the order of <see cref="Elements"/>.</summary>
    public Polynomial<int> PrimitiveElement()
    {
        foreach (var a in Elements)
        {
            if (a.IsZero || !IsPrimitive(a))
            {
                continue;
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula("Primitive element: its order is q - 1", $@"\operatorname{{ord}}\left({FormatLatex(a)}\right) = {_size - 1}", "primitive element");
            }

            return a;
        }
        throw new InvalidOperationException("Every finite field has a primitive element.");
    }

    /// <summary>The Frobenius automorphism applied $k$ times: $\varphi^k(a) = a^{p^k}$.</summary>
    public Polynomial<int> Frobenius(Polynomial<int> a, int k = 1) => Power(a, BigInteger.Pow(Characteristic, k));

    /// <summary>The trace $\operatorname{Tr}(a) = \sum_{i=0}^{n-1} a^{p^i} \in \mathbb{F}_p$.</summary>
    public int Trace(Polynomial<int> a)
    {
        var sum = Zero;
        var c = a;
        for (int i = 0; i < Degree; i++) { sum = Add(sum, c); c = Frobenius(c); }
        return sum[0];
    }

    /// <summary>The norm $\operatorname{N}(a) = \prod_{i=0}^{n-1} a^{p^i} = a^{(q-1)/(p-1)} \in \mathbb{F}_p$.</summary>
    public int Norm(Polynomial<int> a) => Power(a, (_size - 1) / (Characteristic - 1))[0];

    /// <summary>
    /// The minimal polynomial of $a$ over $\mathbb{F}_p$: $\prod_j (x - a^{p^j})$ over the distinct conjugates
    /// $a, a^p, a^{p^2}, \dots$; the result has coefficients in $\mathbb{F}_p$ and is irreducible.
    /// </summary>
    public Polynomial<int> MinimalPolynomial(Polynomial<int> a)
    {
        var conjugates = new List<Polynomial<int>>();
        var c = a;
        while (!conjugates.Contains(c)) { conjugates.Add(c); c = Frobenius(c); }
        var ring = new PolynomialRing<Polynomial<int>>(this);
        var product = ring.FromRoots([.. conjugates]);
        var primeRing = new PolynomialRing<int>(PrimeField);
        return primeRing.Create(product.Coefficients.Select(x => x[0]));
    }

    /// <summary>Reduces a polynomial in $\alpha$ modulo $m$.</summary>
    public Polynomial<int> Reduce(Polynomial<int> a) => PolynomialRing.DivideWithRemainder(PolynomialRing.Create(a.Coefficients), Modulus).Remainder;

    /// <summary>Returns <c>GF(p^n)</c>.</summary>
    public override string ToString() => Degree == 1 ? $"GF({Characteristic})" : $"GF({Characteristic}^{Degree})";

    /// <summary>An element as a polynomial in the generator $\alpha$, e.g. <c>α + 1</c>.</summary>
    public string Format(Polynomial<int> element) => element.ToString("α");

    /// <summary>An element as LaTeX in the generator $\alpha$.</summary>
    public string FormatLatex(Polynomial<int> element) => element.ToLatex("α");

    bool ICoefficientFormatter<Polynomial<int>>.IsNegative(Polynomial<int> c) => false;

    string ICoefficientFormatter<Polynomial<int>>.Format(Polynomial<int> c, bool latex, out bool compound)
    {
        var text = latex ? FormatLatex(c) : Format(c);
        compound = text.Contains(' ');
        return text;
    }

    private static Polynomial<int> FindModulus(FiniteField field, int n)
    {
        if (n < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "The degree must be at least 1.");
        }

        int p = field.Order!.Value;
        if (BigInteger.Pow(p, n) > (1 << 30))
        {
            throw new ArgumentException("GF(p^n) is limited to p^n <= 2^30 elements.");
        }

        var ring = new PolynomialRing<int>(field);
        var digits = new int[n + 1];
        digits[n] = 1;
        while (true)
        {
            var candidate = ring.Create(digits);
            if ((n == 1 || digits[0] != 0) && ring.IsIrreducible(candidate))
            {
                return candidate;
            }

            int i = 0;
            while (i < n && ++digits[i] == p) { digits[i] = 0; i++; }
            if (i == n)
            {
                throw new InvalidOperationException($"No irreducible polynomial of degree {n} found (impossible).");
            }
        }
    }

    private static IEnumerable<BigInteger> PrimeFactors(BigInteger n)
    {
        for (BigInteger r = 2; r * r <= n; r++)
        {
            if (!(n % r).IsZero)
            {
                continue;
            }

            yield return r;
            while ((n % r).IsZero)
            {
                n /= r;
            }
        }
        if (n > 1)
        {
            yield return n;
        }
    }
}
