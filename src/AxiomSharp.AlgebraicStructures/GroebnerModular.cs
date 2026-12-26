using System.Numerics;
using System.Text;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.AlgebraicStructures;

// Groebner bases over Q by computation modulo word primes, Chinese remaindering and rational reconstruction
public static partial class Groebner
{
    private const int MaxModularPrimes = 400;


    /// <summary>
    /// The reduced Gröbner basis over $\mathbb{Q}$ from images modulo primes $p \lt 2^{31}$. The generators are homogenised with a
    /// new variable $h$ (the order compares total degrees first, then the order of the ring), so that the images can be checked:
    /// the candidate $G$ is reconstructed coefficient by coefficient and accepted only if it is a Gröbner basis (Buchberger's
    /// criterion), every homogenised generator reduces to 0 by it, and its leading monomials are those of the image modulo $p$.
    /// Then $J = \langle f_i^h\rangle \subseteq \langle G \rangle$, and in every degree $d$ one has
    /// $\dim \langle G\rangle_d = \dim (J \bmod p)_d \le \dim J_d$, so both ideals are equal. Setting $h = 1$ gives a
    /// Gröbner basis of the ideal of the generators, which is then reduced. False if no candidate passes within the prime limit.
    /// </summary>
    internal static bool TryModularBasis(MultivariatePolynomialRing<Rational> ring, IReadOnlyList<MultivariatePolynomial<Rational>> input,
        GroebnerAlgorithm algorithm, out IReadOnlyList<MultivariatePolynomial<Rational>> basis)
    {
        basis = [];
        var generators = input.Where(f => !f.IsZero).ToList();
        if (generators.Count == 0)
        {
            return true;
        }

        bool homogeneous = generators.All(f => f.Terms.All(t => t.Monomial.TotalDegree == f.Terms[0].Monomial.TotalDegree));
        var work = ring;
        if (!homogeneous)
        {
            var name = "h";
            while (ring.Variables.Contains(name))
            {
                name += "_";
            }

            work = new MultivariatePolynomialRing<Rational>(ring.Domain, new HomogenizedOrder(ring.Order), [.. ring.Variables, name]);
            generators = [.. generators.Select(f => Homogenize(f, work))];
        }

        // primitive integer generators: then every prime gives a p-integral image
        var integral = generators.Select(Primitive).ToList();
        var groups = new Dictionary<string, Images>();
        IReadOnlyList<MultivariatePolynomial<Rational>>? candidate = null;
        string candidateShape = "";
        int primes = 0;
        foreach (var p in ModP.Primes())
        {
            if (++primes > MaxModularPrimes)
            {
                return false;
            }

            if (integral.Any(f => f.LeadingCoefficient.Numerator % p == 0))
            {
                continue;
            }

            var field = new WordPrimeField(p);
            var ringP = new MultivariatePolynomialRing<long>(field, work.Order, [.. work.Variables]);
            var image = DirectBasis(ringP, [.. integral.Select(f => ringP.Create(f.Terms.Select(t => (t.Monomial, ModP.Reduce(t.Coefficient.Numerator, p)))))], algorithm);
            var shape = Shape(image);

            if (candidate is not null && shape == candidateShape && Matches(candidate, image, p))
            {
                if (IsContainingGroebnerBasis(candidate, integral))
                {
                    basis = homogeneous ? candidate : Dehomogenize(candidate, ring);
                    return true;
                }

                candidate = null;
            }

            if (!groups.TryGetValue(shape, out var images))
            {
                groups[shape] = images = new Images(image);
            }

            images.Add(image, p);

            // unlucky primes give other leading monomials; only the most frequent shape is reconstructed
            if (images.Count >= groups.Values.Max(g => g.Count) && images.IsDue() && images.TryReconstruct(work, out var next))
            {
                candidate = next;
                candidateShape = shape;
            }
        }

        return false;
    }

    // the leading monomials of a reduced basis
    private static string Shape<T>(IReadOnlyList<MultivariatePolynomial<T>> basis)
    {
        var s = new StringBuilder();
        foreach (var g in basis)
        {
            s.Append(g.LeadingMonomial).Append(';');
        }

        return s.ToString();
    }

    private static bool Matches(IReadOnlyList<MultivariatePolynomial<Rational>> candidate, IReadOnlyList<MultivariatePolynomial<long>> image, long p)
    {
        for (int i = 0; i < candidate.Count; i++)
        {
            var expected = image[i].Terms.ToDictionary(t => t.Monomial, t => t.Coefficient);
            int found = 0;
            foreach (var (m, c) in candidate[i].Terms)
            {
                if (!ModP.TryReduce(c, p, out var v))
                {
                    return false;
                }

                if (v == 0)
                {
                    continue;
                }

                if (!expected.TryGetValue(m, out var e) || e != v)
                {
                    return false;
                }

                found++;
            }

            if (found != expected.Count)
            {
                return false;
            }
        }

        return true;
    }

    // every generator reduces to 0 and every S-polynomial (except those covered by the criteria) reduces to 0
    private static bool IsContainingGroebnerBasis(IReadOnlyList<MultivariatePolynomial<Rational>> basis, List<MultivariatePolynomial<Rational>> generators)
    {
        if (generators.Any(f => !Reduce(f, basis).IsZero))
        {
            return false;
        }

        var treated = new HashSet<(int, int)>();
        var pairs = new List<(int I, int J, Monomial Lcm)>();
        for (int i = 0; i < basis.Count; i++)
        {
            for (int j = i + 1; j < basis.Count; j++)
            {
                pairs.Add((i, j, basis[i].LeadingMonomial.Lcm(basis[j].LeadingMonomial)));
            }
        }

        foreach (var (i, j, lcm) in pairs.OrderBy(p => p.Lcm.TotalDegree))
        {
            bool covered = basis[i].LeadingMonomial.IsCoprimeTo(basis[j].LeadingMonomial)
                || Enumerable.Range(0, basis.Count).Any(k => k != i && k != j && basis[k].LeadingMonomial.Divides(lcm)
                    && treated.Contains((Math.Min(i, k), Math.Max(i, k))) && treated.Contains((Math.Min(j, k), Math.Max(j, k))));
            if (!covered && !Reduce(SPolynomial(basis[i], basis[j]), basis).IsZero)
            {
                return false;
            }

            treated.Add((i, j));
        }

        return true;
    }

    private static MultivariatePolynomial<Rational> Homogenize(MultivariatePolynomial<Rational> f, MultivariatePolynomialRing<Rational> ring)
    {
        int degree = f.TotalDegree;
        return ring.Create(f.Terms.Select(t => (new Monomial([.. t.Monomial.Exponents, degree - t.Monomial.TotalDegree]), t.Coefficient)));
    }

    // h = 1, then drop the elements whose leading monomial is a multiple of another and reduce the tails
    private static IReadOnlyList<MultivariatePolynomial<Rational>> Dehomogenize(IReadOnlyList<MultivariatePolynomial<Rational>> basis,
        MultivariatePolynomialRing<Rational> ring)
    {
        int n = ring.Variables.Count;
        var affine = basis.Select(g => ring.Create(g.Terms.Select(t => (new Monomial(t.Monomial.Exponents[..n]), t.Coefficient)))).ToList();
        affine.Sort((a, b) => ring.Order.Compare(a.LeadingMonomial, b.LeadingMonomial));
        var minimal = new List<MultivariatePolynomial<Rational>>();
        foreach (var g in affine)
        {
            if (!minimal.Any(m => m.LeadingMonomial.Divides(g.LeadingMonomial)))
            {
                minimal.Add(g);
            }
        }

        if (minimal is [{ IsConstant: true }])
        {
            return [ring.One];
        }

        return [.. minimal.Select((g, i) => Reduce(g, [.. minimal.Where((_, k) => k != i)]).MakeMonic())];
    }

    private static MultivariatePolynomial<Rational> Primitive(MultivariatePolynomial<Rational> f)
    {
        BigInteger denominator = 1;
        foreach (var (_, c) in f.Terms)
        {
            denominator = denominator / BigInteger.GreatestCommonDivisor(denominator, c.Denominator) * c.Denominator;
        }

        BigInteger content = 0;
        foreach (var (_, c) in f.Terms)
        {
            content = BigInteger.GreatestCommonDivisor(content, c.Numerator * (denominator / c.Denominator));
        }

        return f.Ring.Create(f.Terms.Select(t => (t.Monomial, new Rational(t.Coefficient.Numerator * (denominator / t.Coefficient.Denominator) / content))));
    }

    /// <summary>The Chinese-remainder accumulation of the images that share their leading monomials.</summary>
    private sealed class Images(IReadOnlyList<MultivariatePolynomial<long>> first)
    {
        private readonly Dictionary<Monomial, BigInteger>[] residues = [.. first.Select(_ => new Dictionary<Monomial, BigInteger>())];
        private BigInteger modulus = 1;

        public int Count { get; private set; }

        public void Add(IReadOnlyList<MultivariatePolynomial<long>> image, long p)
        {
            for (int i = 0; i < residues.Length; i++)
            {
                var values = image[i].Terms.ToDictionary(t => t.Monomial, t => t.Coefficient);
                foreach (var m in residues[i].Keys.Union(values.Keys).ToList())
                {
                    residues[i][m] = ModP.Crt(residues[i].GetValueOrDefault(m), modulus, values.GetValueOrDefault(m), p);
                }
            }

            modulus *= p;
            Count++;
        }

        // every image at first, later only now and then: reconstruction costs as much as the size of the modulus
        public bool IsDue() => Count <= 8 || Count % (Count / 8) == 0;

        public bool TryReconstruct(MultivariatePolynomialRing<Rational> ring, out IReadOnlyList<MultivariatePolynomial<Rational>> basis)
        {
            var result = new List<MultivariatePolynomial<Rational>>(residues.Length);
            foreach (var polynomial in residues)
            {
                var terms = new List<(Monomial, Rational)>(polynomial.Count);
                foreach (var (m, x) in polynomial)
                {
                    if (!ModP.TryRational(x, modulus, out var value))
                    {
                        basis = [];
                        return false;
                    }

                    terms.Add((m, value));
                }

                result.Add(ring.Create(terms));
            }

            basis = result;
            return true;
        }
    }

    // residues in [0, p) of a prime p < 2^31: sums and products fit a long
    private static long AddMod(long a, long b, long p) => a + b >= p ? a + b - p : a + b;
    private static long SubMod(long a, long b, long p) => a < b ? a - b + p : a - b;
    private static long MulMod(long a, long b, long p) => a * b % p;
    private static long NegMod(long a, long p) => a == 0 ? 0 : p - a;

    /// <summary>$\mathbb{Z}/p$ for a prime $p \lt 2^{31}$, elements in $[0, p)$.</summary>
    private sealed class WordPrimeField(long p) : ICoefficientRing<long>
    {
        public long Zero => 0;
        public long One => 1;
        public bool IsField => true;
        public long Characteristic => p;
        public long Cardinality => p;
        public long Add(long a, long b) => AddMod(a, b, p);
        public long Subtract(long a, long b) => SubMod(a, b, p);
        public long Multiply(long a, long b) => MulMod(a, b, p);
        public long Negate(long a) => NegMod(a, p);
        public bool IsZero(long a) => a == 0;
        public bool AreEqual(long a, long b) => a == b;

        public bool TryInverse(long a, out long inverse)
        {
            inverse = a == 0 ? 0 : ModP.Inverse(a, p);
            return a != 0;
        }
    }

    /// <summary>Total degree first, then <paramref name="inner"/> on all variables but the last (the homogenising one).</summary>
    private sealed class HomogenizedOrder(MonomialOrder inner) : MonomialOrder
    {
        public override int Compare(Monomial? a, Monomial? b)
        {
            if (a!.TotalDegree != b!.TotalDegree)
            {
                return a.TotalDegree.CompareTo(b.TotalDegree);
            }

            return inner.Compare(new Monomial(a.Exponents[..^1]), new Monomial(b.Exponents[..^1]));
        }

        public override bool Equals(object? obj) => obj is HomogenizedOrder o && o.Inner.Equals(Inner);
        public override int GetHashCode() => HashCode.Combine(Inner, 1);
        public override string ToString() => $"homogenised {Inner}";
        private MonomialOrder Inner => inner;
    }
}
