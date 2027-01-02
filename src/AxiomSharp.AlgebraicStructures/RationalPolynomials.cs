using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// The field $\mathbb{Q}$ of rational numbers as an <see cref="IField{T}"/>, for use as the coefficient field of
/// <see cref="PolynomialRing{T}"/> and of the matrix Lie algebras.
/// </summary>
public sealed class RationalField : Field<Rational>
{
    /// <summary>The shared instance.</summary>
    public static readonly RationalField Instance = new();

    /// <summary>$\mathbb{Q}$ is infinite; enumerating it throws <see cref="InvalidOperationException"/>.</summary>
    public override IEnumerable<Rational> Elements => throw new InvalidOperationException("Infinite field");
    /// <inheritdoc/>
    public override int? Order => null;
    /// <inheritdoc/>
    public override Rational Zero => Rational.Zero;
    /// <inheritdoc/>
    public override Rational One => Rational.One;

    /// <inheritdoc/>
    public override bool Contains(Rational element) => element.Denominator != 0;
    /// <inheritdoc/>
    public override Rational Add(Rational left, Rational right) => left + right;
    /// <inheritdoc/>
    public override Rational Multiply(Rational left, Rational right) => left * right;
    /// <inheritdoc/>
    public override Rational AdditiveInverse(Rational element) => -element;

    /// <summary>
    /// Multiplicative inverse $1/a$; for $0$ (the only non-invertible element) returns 0, as <c>Field&lt;Rational&gt;</c> has no null.
    /// </summary>
    public override Rational MultiplicativeInverse(Rational element) =>
        element.IsZero ? Rational.Zero : Rational.One / element;

    /// <summary>$(\mathbb{Q}, +, \cdot)$ is a field; nothing to check.</summary>
    public override bool VerifyAxioms() => true;

    /// <summary>Returns <c>Q</c>.</summary>
    public override string ToString() => "Q";
}

/// <summary>
/// Polynomials over $\mathbb{Q}$: conversion from and to <see cref="Expression"/>, rational roots and factorisation into
/// irreducible factors.
/// </summary>
/// <remarks>
/// <para>
/// Factorisation over $\mathbb{Q}$ proceeds in three stages, each reported through <see cref="Steps"/>:
/// the square-free decomposition (Yun), the rational root test (every root $p/q$ in lowest terms of an integer
/// polynomial $a_n x^n + \dots + a_0$ has $p \mid a_0$ and $q \mid a_n$), and the Berlekamp–Zassenhaus method with Hensel
/// lifting for the remaining factors: the primitive integer polynomial is made monic by $F(x) = c^{n-1}f(x/c)$, factored
/// modulo a prime $p$ for which it stays square-free, the modular factors are lifted to a modulus $p^k$ above twice the
/// coefficient bound $2^n\lVert F\rVert_2$ of any integer factor, and products of lifted factors (with symmetric residues)
/// are tested by exact division over $\mathbb{Z}$, smallest subsets first. A product that divides is an irreducible
/// factor; when no product of at most half of the remaining factors divides, the rest is irreducible. The degrees of the
/// factors modulo several primes restrict the subsets that have to be divided out.
/// </para>
/// <para>
/// With more than 12 modular factors the recombination uses lattice reduction of the power sums of the lifted factors
/// (van Hoeij's knapsack method, see <see cref="IntegerLattice"/>), so polynomials with many modular factors in every prime
/// but few factors over $\mathbb{Q}$ (such as minimal polynomials of sums of square roots of many primes) need no subset
/// search. Only if the lattice does not separate the factors with $n$ power sums, the subset search takes over; it stops
/// after <c>maxCandidates</c> products, and the result then has <see cref="Factored{R, U}.IsComplete"/>
/// <c>false</c>.
/// </para>
/// </remarks>
public static partial class RationalPolynomials
{
    private static readonly BigInteger DivisorLimit = BigInteger.Pow(10, 12);

    // Q[x] over the Core default domain of Rational (see PolynomialRing's constructor).
    internal static PolynomialRing<Rational> Ring { get; } = new(RationalField.Instance);

    /// <summary>
    /// The distinct rational roots of $p$, found with the rational root test on the primitive integer multiple of $p$.
    /// </summary>
    public static IReadOnlyList<Rational> RationalRoots(Polynomial<Rational> p)
    {
        if (p.IsZero)
        {
            throw new ArgumentException("Every number is a root of the zero polynomial.", nameof(p));
        }

        var roots = new List<Rational>();
        var f = p;
        if (f[0].IsZero)
        {
            roots.Add(Rational.Zero);
            while (f[0].IsZero)
            {
                f = p.Ring.DivideExact(f, p.Ring.X);
            }
        }
        if (f.Degree < 1)
        {
            return roots;
        }

        var a = PrimitiveIntegerCoefficients(f);
        var constant = BigInteger.Abs(a[0]);
        var leading = BigInteger.Abs(a[^1]);
        var ps = Divisors(constant);
        var qs = Divisors(leading);
        if (ps is null || qs is null)
        {
            // too many divisors to list: isolating intervals instead
            roots.AddRange(AxiomSharp.Core.Algebra.Polynomial.Of([.. f.Coefficients]).RationalRoots());
            roots.Sort();
            return roots;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Rational root test: candidates p/q with p | a_0 and q | a_n",
                $@"p \in \{{{string.Join(", ", ps)}\}}, \quad q \in \{{{string.Join(", ", qs)}\}}", "rational root test");
        }

        var candidates = new SortedSet<Rational>();
        foreach (var num in ps)
        {
            foreach (var den in qs)
            {
                candidates.Add(new Rational(num, den));
                candidates.Add(new Rational(-num, den));
            }
        }

        foreach (var r in candidates)
        {
            if (!f.Evaluate(r).IsZero)
            {
                continue;
            }

            roots.Add(r);
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Rational root", $@"p\left({LatexFormatter.Format(r)}\right) = 0", "rational root test");
            }
        }
        roots.Sort();
        return roots;
    }

    /// <summary>True if $p$ is irreducible over $\mathbb{Q}$ (degree $\ge 1$, no non-trivial factorisation).</summary>
    /// <exception cref="NotSupportedException">The factorisation hit its search limit, so irreducibility is not proven.</exception>
    public static bool IsIrreducible(Polynomial<Rational> p)
    {
        if (p.Degree < 1)
        {
            return false;
        }

        var f = Factor(p);
        if (f.Factors.Count == 1 && f.Factors[0].Multiplicity == 1)
        {
            return true;
        }

        if (!f.IsComplete && f.Factors.Count == 1)
        {
            throw new NotSupportedException("The recombination reached its search limit; irreducibility is not proven.");
        }

        return false;
    }

    /// <summary>
    /// Factorises $p = c \prod f_i^{m_i}$ over $\mathbb{Q}$ into monic irreducible factors (see the class remarks for the
    /// method and its limits).
    /// </summary>
    /// <param name="p">A non-zero polynomial.</param>
    /// <param name="maxCandidates">Maximal number of products of modular factors tested in the recombination step; when it is
    /// reached the result has <see cref="Factored{R, U}.IsComplete"/> <c>false</c>.</param>
    public static Factored<Polynomial<Rational>, Rational> Factor(Polynomial<Rational> p, int maxCandidates = 200_000)
    {
        if (p.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no factorisation.", nameof(p));
        }

        var ring = p.Ring;
        bool complete = true;
        var factors = new List<FactorPower<Polynomial<Rational>>>();
        foreach (var part in ring.SquareFreeFactorization(p))
        {
            var rest = part.Factor;
            bool rootsTested = false;
            if (SmallEnoughForRootTest(rest))
            {
                foreach (var root in RationalRoots(rest))
                {
                    var linear = ring.Create(-root, Rational.One);
                    factors.Add(new(linear, part.Multiplicity, true));
                    rest = ring.DivideExact(rest, linear);
                }
                rootsTested = true;
            }
            if (rest.Degree < 1)
            {
                continue;
            }

            if (rest.Degree == 1 || (rootsTested && rest.Degree <= 3))
            {
                Steps.Add($"{rest} has degree {rest.Degree} and no rational root: irreducible", rule: "rational root test");
                factors.Add(new(ring.MakeMonic(rest), part.Multiplicity, true));
                continue;
            }
            using (Steps.Section($"Factor {rest} over Z"))
            {
                foreach (var irreducible in Zassenhaus(ring, ring.MakeMonic(rest), maxCandidates, ref complete))
                {
                    factors.Add(new(irreducible, part.Multiplicity, true));
                }
            }
        }
        // A search limit leaves the factors of degree >= 4 unproven (smaller ones are settled by the root test).
        if (!complete)
        {
            factors = [.. factors.Select(f => f.Degree >= 4 ? f with { IsIrreducible = false } : f)];
        }

        return new Factored<Polynomial<Rational>, Rational>(p.LeadingCoefficient, PolynomialRing<Rational>.Sort(factors), complete);
    }

    /// <summary>
    /// The coefficients of the primitive integer polynomial associated with $p$: $p$ multiplied by the least common
    /// denominator, divided by the gcd of the numerators, with positive leading coefficient.
    /// </summary>
    public static BigInteger[] PrimitiveIntegerCoefficients(Polynomial<Rational> p)
    {
        if (p.IsZero)
        {
            return [];
        }

        var lcm = BigInteger.One;
        foreach (var c in p.Coefficients)
        {
            lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, c.Denominator) * c.Denominator;
        }

        var a = p.Coefficients.Select(c => c.Numerator * (lcm / c.Denominator)).ToArray();
        var g = BigInteger.Zero;
        foreach (var x in a)
        {
            g = BigInteger.GreatestCommonDivisor(g, x);
        }

        if (a[^1].Sign < 0)
        {
            g = -g;
        }

        for (int i = 0; i < a.Length; i++)
        {
            a[i] /= g;
        }

        return a;
    }

    private static bool SmallEnoughForRootTest(Polynomial<Rational> p)
    {
        var a = PrimitiveIntegerCoefficients(p);
        return BigInteger.Abs(a[0]) <= DivisorLimit && BigInteger.Abs(a[^1]) <= DivisorLimit;
    }

    private static List<BigInteger>? Divisors(BigInteger n)
    {
        if (n.IsZero)
        {
            return [BigInteger.One];
        }

        if (n > DivisorLimit)
        {
            return null;
        }

        var small = new List<BigInteger>();
        var large = new List<BigInteger>();
        for (BigInteger d = 1; d * d <= n; d++)
        {
            if (!(n % d).IsZero)
            {
                continue;
            }

            small.Add(d);
            if (d * d != n)
            {
                large.Add(n / d);
            }
        }
        large.Reverse();
        small.AddRange(large);
        return small;
    }
}
