using AxiomSharp.Core.Algebra;

namespace AxiomSharp.AlgebraicStructures;

public static partial class MultivariatePolynomials
{
    /// <summary>
    /// Factorisation of a polynomial in $\mathbb{F}_q[x_1, \dots, x_n]$ over a finite field into monic irreducible factors with
    /// multiplicities, by Kronecker substitution.
    /// </summary>
    /// <remarks>
    /// With $D$ one more than the largest degree in any variable, $K(x_1^{e_1} \cdots x_n^{e_n}) = t^{e_1 + e_2 D + \dots + e_n D^{n-1}}$
    /// maps $f$ to a univariate polynomial without collisions; $K$ is multiplicative, so every factor $g$ of $f$ maps to a
    /// product of irreducible factors of $K(f)$ (Cantor–Zassenhaus over $\mathbb{Z}_p$). It is used only where the faster evaluation with
    /// multivariate Hensel lifting (<see cref="FiniteFieldHensel"/>, also over an extension field when the field is too small for an
    /// evaluation point) does not reach a proven factorisation. Sub-multisets of those factors are
    /// tried by increasing size: a product whose exponents are all base-$D$ digits below $D$ is mapped back by $K^{-1}$, and kept
    /// when it divides the rest of $f$ exactly. A found factor's univariate factors are removed, so each search starts again on
    /// the quotient. The search is exponential in the number of univariate factors in the worst case and stops after
    /// <paramref name="maxCandidates"/> products with <see cref="Factored{R, U}.IsComplete"/> <c>false</c>. Over $\mathbb{Q}$
    /// the overload without a type argument uses Hensel lifting.
    /// </remarks>
    /// <exception cref="NotSupportedException">The coefficient domain is not a finite field, or $D^n$ exceeds $2 \cdot 10^6$.</exception>
    public static Factored<MultivariatePolynomial<T>, T> Factor<T>(MultivariatePolynomial<T> f, int maxCandidates = 100_000)
        where T : IEquatable<T>
    {
        ArgumentNullException.ThrowIfNull(f);
        if (f.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no factorisation.", nameof(f));
        }

        var ring = f.Ring;
        var unit = f.LeadingCoefficient;
        if (f.IsConstant)
        {
            return new(unit, [], true);
        }

        bool complete = true;
        int n = ring.Variables.Count;
        int degreeBound = Enumerable.Range(0, n).Max(f.DegreeIn) + 1;
        long size = 1;
        for (int i = 0; i < n; i++)
        {
            if ((size *= degreeBound) > 2_000_000)
            {
                throw new NotSupportedException("The Kronecker image of the polynomial is too large.");
            }
        }

        var hensel = FiniteFieldHensel.Factor(f, maxCandidates, ref complete);
        if (hensel is not null)
        {
            return new(unit, [.. hensel.OrderBy(p => p.Factor.TotalDegree).Select(p => new FactorPower<MultivariatePolynomial<T>>(p.Factor, p.Multiplicity, complete))], complete);
        }

        var remaining = f.MakeMonic();
        var univariate = new PolynomialRing<T>(ring.Domain).Factor(Kronecker(remaining, degreeBound));
        var pool = univariate.Factors.SelectMany(fp => Enumerable.Repeat(fp.Factor, fp.Multiplicity)).ToList();
        var found = new List<MultivariatePolynomial<T>>();
        int tried = 0;
        for (int s = 1; s <= pool.Count && !remaining.IsConstant;)
        {
            var hit = KroneckerSubsets(pool.Count, s).FirstOrDefault(subset =>
            {
                if (++tried > maxCandidates)
                {
                    return true;
                }

                var product = subset.Select(i => pool[i]).Aggregate((a, b) => a * b);
                return InverseKronecker(product, ring, degreeBound) is { IsConstant: false } g
                    && Groebner.Divide(remaining, [g.MakeMonic()]).Remainder.IsZero;
            });
            if (tried > maxCandidates) { complete = false; break; }
            if (hit is null) { s++; continue; }
            var factor = InverseKronecker(hit.Select(i => pool[i]).Aggregate((a, b) => a * b), ring, degreeBound)!.MakeMonic();
            found.Add(factor);
            remaining = Groebner.Divide(remaining, [factor]).Quotients[0];
            foreach (var i in hit.OrderByDescending(i => i))
            {
                pool.RemoveAt(i);
            }
        }
        if (!remaining.IsConstant)
        {
            found.Add(remaining.MakeMonic());
        }

        var merged = found.GroupBy(g => g).Select(grp => new FactorPower<MultivariatePolynomial<T>>(grp.Key, grp.Count(), complete)).ToList();
        return new(unit, merged, complete);
    }

    private static Polynomial<T> Kronecker<T>(MultivariatePolynomial<T> f, int bound) where T : IEquatable<T>
    {
        var d = f.Ring.Domain;
        var terms = f.Terms.Select(t => (Exponent: KroneckerExponent(t.Monomial, bound), t.Coefficient)).ToList();
        var c = new T[terms.Max(t => t.Exponent) + 1];
        Array.Fill(c, d.Zero);
        foreach (var (e, a) in terms)
        {
            c[e] = a;
        }

        return Polynomial<T>.Create(d, c);
    }

    private static int KroneckerExponent(Monomial m, int bound)
    {
        int e = 0;
        for (int i = m.Count - 1; i >= 0; i--)
        {
            e = e * bound + m[i];
        }

        return e;
    }

    private static MultivariatePolynomial<T>? InverseKronecker<T>(Polynomial<T> h, MultivariatePolynomialRing<T> ring, int bound)
        where T : IEquatable<T>
    {
        int n = ring.Variables.Count;
        var terms = new List<(Monomial, T)>();
        for (int k = 0; k < h.Coefficients.Length; k++)
        {
            if (ring.Domain.IsZero(h.Coefficients[k]))
            {
                continue;
            }

            var e = new int[n];
            int rest = k;
            for (int i = 0; i < n; i++) { e[i] = rest % bound; rest /= bound; }
            if (rest != 0)
            {
                return null;
            }

            terms.Add((new Monomial(e), h.Coefficients[k]));
        }
        return ring.Create(terms);
    }

    private static IEnumerable<int[]> KroneckerSubsets(int count, int size)
    {
        var index = Enumerable.Range(0, size).ToArray();
        while (true)
        {
            yield return (int[])index.Clone();
            int i = size - 1;
            while (i >= 0 && index[i] == count - size + i)
            {
                i--;
            }

            if (i < 0)
            {
                yield break;
            }

            index[i]++;
            for (int j = i + 1; j < size; j++)
            {
                index[j] = index[j - 1] + 1;
            }
        }
    }
}
