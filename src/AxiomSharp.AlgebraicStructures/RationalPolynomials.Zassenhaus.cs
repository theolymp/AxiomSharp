using AxiomSharp.Core.Solving;
using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>Factorisation over $\mathbb{Z}$ by modular factorisation, Hensel lifting and factor recombination.</summary>
public static partial class RationalPolynomials
{
    // Integer polynomials are BigInteger arrays, constant term first, without trailing zeros.

    /// <summary>
    /// Berlekamp–Zassenhaus–Hensel factorisation of a monic square-free polynomial $f \in \mathbb{Q}[x]$ of degree $\ge 2$
    /// into monic irreducible factors over $\mathbb{Q}$.
    /// </summary>
    /// <param name="ring">$\mathbb{Q}[x]$.</param>
    /// <param name="f">Monic, square-free, degree $\ge 2$.</param>
    /// <param name="maxCandidates">Maximal number of recombination candidates (products of modular factors) tested.</param>
    /// <param name="complete">Set to <c>false</c> if the candidate limit was reached.</param>
    private static List<Polynomial<Rational>> Zassenhaus(PolynomialRing<Rational> ring, Polynomial<Rational> f, int maxCandidates, ref bool complete)
    {
        // f -> primitive integer F0 with leading coefficient c > 0 -> monic F(x) = c^(n-1) F0(x / c)
        var f0 = PrimitiveIntegerCoefficients(f);
        int n = f0.Length - 1;
        var c = f0[^1];
        var monic = new BigInteger[n + 1];
        for (int i = 0; i <= n; i++)
        {
            monic[i] = i == n ? BigInteger.One : f0[i] * BigInteger.Pow(c, n - 1 - i);
        }

        if (Steps.IsRecording && !c.IsOne)
        {
            Steps.AddFormula("Make the polynomial monic by the substitution x -> x / c",
                $@"F(x) = {c}^{{{n - 1}}} f({{x}}/{{{c}}}) = {Format(monic)}", "monic transformation");
        }

        var irreducible = FactorMonicInteger(monic, maxCandidates, ref complete);

        // map every monic factor G(x) of F back: the primitive part of G(c x) divides F0
        var result = new List<Polynomial<Rational>>();
        foreach (var g in irreducible)
        {
            var back = new Rational[g.Length];
            for (int i = 0; i < g.Length; i++)
            {
                back[i] = new Rational(g[i] * BigInteger.Pow(c, i));
            }

            result.Add(ring.MakeMonic(ring.Create(back)));
        }
        return result;
    }

    private static List<BigInteger[]> FactorMonicInteger(BigInteger[] f, int maxCandidates, ref bool complete)
    {
        int n = f.Length - 1;
        // 1. A prime p for which F mod p stays square-free; among the first few such primes take the one with the fewest
        //    modular factors (fewer factors = fewer recombinations).
        int bestPrime = 0;
        List<BigInteger[]>? best = null;
        int good = 0;
        foreach (var p in SmallPrimes())
        {
            var factors = FactorModP(f, p);
            if (factors is null)
            {
                continue;                 // F mod p is not square-free
            }

            if (best is null || factors.Count < best.Count) { best = factors; bestPrime = p; }
            if (best.Count == 1 || ++good == 5)
            {
                break;
            }
        }
        if (best is null)
        {
            throw new InvalidOperationException("No prime keeps the polynomial square-free.");
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Factor modulo the prime p = {bestPrime}",
                $@"{Format(f)} \equiv " + string.Join("", best.Select(u => $@"\left({Format(u)}\right)")) + $@" \pmod{{{bestPrime}}}",
                "factorisation over a finite field");
        }

        if (best.Count == 1)
        {
            Steps.Add($"Irreducible modulo {bestPrime}, hence irreducible over Q", rule: "modular irreducibility");
            return [f];
        }

        // 2. Coefficient bound for factors (Mignotte): |g_j| <= C(m, j) ||F||_2 <= 2^n ||F||_2; lift until p^k > 2B.
        BigInteger normSquare = BigInteger.Zero;
        foreach (var a in f)
        {
            normSquare += a * a;
        }

        var bound = (BigInteger.One << n) * (IntegerSqrtCeiling(normSquare) + 1);
        BigInteger modulus = bestPrime;
        int k = 1;
        while (modulus <= 2 * bound) { modulus *= bestPrime; k++; }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Coefficient bound of a factor and lifting exponent",
                $@"B = 2^{{{n}}}\lceil\lVert F\rVert_2\rceil + 2^{{{n}}} = {bound}, \quad {bestPrime}^{{{k}}} > 2B", "Mignotte bound");
        }
        // many modular factors: lift further so that the lattice recombination can use all n power sums
        bool lattice = best.Count > LatticeRecombinationThreshold;
        if (lattice)
        {
            int digits = LatticeDigits(f, bestPrime, best.Count, n);
            if (digits > k) { modulus = BigInteger.Pow(bestPrime, digits); k = digits; }
        }
        var lifted = HenselLift(f, best, bestPrime, k);
        Steps.Add($"Hensel lifting of the {lifted.Count} modular factors to modulus {bestPrime}^{k}", rule: "Hensel lifting");

        // 3a. Many factors: recombination by lattice reduction of the power sums.
        if (lattice)
        {
            using (Steps.Section("Recombination by lattice reduction"))
            {
                var byLattice = LatticeRecombination(f, lifted, bestPrime, k);
                if (byLattice is not null)
                {
                    return byLattice;
                }
            }
            Steps.Add("The lattice did not separate the factors; fall back to the subset search", rule: "factor recombination");
        }

        // 3b. Recombination: products of s lifted factors (symmetric residues) that divide F over Z.
        var remaining = Enumerable.Range(0, lifted.Count).ToList();
        var current = f;
        var found = new List<BigInteger[]>();
        int tested = 0;
        int size = 1;
        while (2 * size <= remaining.Count)
        {
            bool hit = false;
            foreach (var subset in Subsets(remaining, size))
            {
                WorkBudget.Current?.Charge(SearchStage.Factorisation, current.Length);
                if (++tested > maxCandidates)
                {
                    complete = false;
                    Steps.Add($"Recombination limit of {maxCandidates} candidates reached; the remaining factor may be reducible", rule: "factor recombination");
                    found.Add(current);
                    return found;
                }
                var g = new BigInteger[] { BigInteger.One };
                foreach (var i in subset)
                {
                    g = MulMod(g, lifted[i], modulus);
                }

                g = Symmetric(g, modulus);
                // quick test on the constant term, then exact division over Z
                if (!g[0].IsZero && !(current[0] % g[0]).IsZero)
                {
                    continue;
                }

                var quotient = DivideExactMonic(current, g);
                if (quotient is null)
                {
                    continue;
                }

                found.Add(g);
                if (Steps.IsRecording)
                {
                    Steps.AddFormula($"Product of {size} lifted factor(s) divides F", $@"{Format(g)} \mid F", "factor recombination");
                }

                current = quotient;
                remaining = remaining.Except(subset).ToList();
                hit = true;
                break;
            }
            if (!hit)
            {
                size++;
            }
        }
        found.Add(current);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("No product of fewer than half of the remaining factors divides: irreducible", $@"{Format(current)}", "factor recombination");
        }

        return found;
    }

    private static IEnumerable<int> SmallPrimes()
    {
        for (int p = 3; p < 50_000; p += 2)
        {
            bool prime = true;
            for (int d = 3; d * d <= p; d += 2)
            {
                if (p % d == 0) { prime = false; break; }
            }

            if (prime)
            {
                yield return p;
            }
        }
    }

    /// <summary>Monic irreducible factors of $F \bmod p$ (coefficients in $[0, p)$), or <c>null</c> if $F \bmod p$ is not square-free.</summary>
    private static List<BigInteger[]>? FactorModP(BigInteger[] f, int p)
    {
        var field = new PolynomialRing<int>(new FiniteField(p));
        var fp = field.Create(f.Select(a => (int)ModP(a, p)));
        if (fp.Degree != f.Length - 1)
        {
            return null;
        }

        using var quiet = Steps.Section("modular factorisation");   // keep the finite-field details in a sub-section
        if (!field.IsSquareFree(fp))
        {
            return null;
        }

        var factorisation = field.Factor(fp);
        return [.. factorisation.Factors.Select(x => x.Factor.Coefficients.Select(a => (BigInteger)a).ToArray())];
    }

    private static BigInteger ModP(BigInteger a, BigInteger p)
    {
        var r = a % p;
        return r.Sign < 0 ? r + p : r;
    }

    private static BigInteger IntegerSqrtCeiling(BigInteger n)
    {
        if (n.IsZero)
        {
            return n;
        }
        // Newton's iteration from a power of two above sqrt(n): decreases monotonically to floor(sqrt(n))
        var r = BigInteger.One << (int)((n.GetBitLength() + 1) / 2);
        while (true)
        {
            var next = (r + n / r) >> 1;
            if (next >= r)
            {
                break;
            }

            r = next;
        }
        return r * r == n ? r : r + 1;
    }

    // ---------------------------------------------------------------- Hensel lifting

    /// <summary>
    /// Lifts $F \equiv u_1 \cdots u_r \pmod p$ (monic, pairwise coprime modulo $p$) to monic $U_i$ with
    /// $F \equiv U_1 \cdots U_r \pmod{p^k}$, by splitting the factor list in halves and lifting the two products.
    /// </summary>
    private static List<BigInteger[]> HenselLift(BigInteger[] f, List<BigInteger[]> factors, int p, int k)
    {
        BigInteger mk = BigInteger.Pow(p, k);
        if (factors.Count == 1)
        {
            return [Mod(f, mk)];
        }

        int half = factors.Count / 2;
        var left = factors.Take(half).ToList();
        var right = factors.Skip(half).ToList();
        var g = left.Aggregate(new BigInteger[] { 1 }, (acc, u) => MulMod(acc, u, p));
        var h = right.Aggregate(new BigInteger[] { 1 }, (acc, u) => MulMod(acc, u, p));
        var (gk, hk) = HenselLiftTwo(f, g, h, p, k);
        var result = HenselLift(gk, left, p, k);
        result.AddRange(HenselLift(hk, right, p, k));
        return result;
    }

    /// <summary>
    /// Linear Hensel lifting of $F \equiv G H \pmod p$ ($G, H$ monic, coprime mod $p$): with $sG + tH \equiv 1 \pmod p$ and
    /// $e = (F - GH)/m$ the corrections $a = te \bmod G$, $b = se \bmod H$ (mod $p$) give $F \equiv (G + ma)(H + mb) \pmod{mp}$.
    /// </summary>
    private static (BigInteger[] G, BigInteger[] H) HenselLiftTwo(BigInteger[] f, BigInteger[] g0, BigInteger[] h0, int p, int k)
    {
        var field = new PolynomialRing<int>(new FiniteField(p));
        var gp = field.Create(g0.Select(a => (int)a));
        var hp = field.Create(h0.Select(a => (int)a));
        Polynomial<int> s, t;
        using (Steps.Section("Bezout cofactors modulo p"))
        {
            var (gcd, s0, t0) = field.ExtendedGcd(gp, hp);
            if (gcd.Degree != 0)
            {
                throw new InvalidOperationException("The modular factors are not coprime.");
            }

            (s, t) = (s0, t0);
        }
        var sArr = s.Coefficients.Select(a => (BigInteger)a).ToArray();
        var tArr = t.Coefficients.Select(a => (BigInteger)a).ToArray();
        var g = g0;
        var h = h0;
        BigInteger m = p;
        for (int step = 1; step < k; step++)
        {
            var diff = Sub(f, Mul(g, h));
            var e = Mod(diff.Select(x => x / m).ToArray(), p);   // F = GH (mod m): exact division
            var a = RemMonic(MulMod(tArr, e, p), g0, p);
            var b = RemMonic(MulMod(sArr, e, p), h0, p);
            g = Add(g, Scale(a, m));
            h = Add(h, Scale(b, m));
            m *= p;
        }
        return (g, h);
    }

    // ---------------------------------------------------------------- integer polynomial helpers

    private static BigInteger[] Trim(BigInteger[] a)
    {
        int n = a.Length;
        while (n > 0 && a[n - 1].IsZero)
        {
            n--;
        }

        return n == a.Length ? a : a[..n];
    }

    private static BigInteger[] Add(BigInteger[] a, BigInteger[] b)
    {
        var r = new BigInteger[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = (i < a.Length ? a[i] : 0) + (i < b.Length ? b[i] : 0);
        }

        return Trim(r);
    }

    private static BigInteger[] Sub(BigInteger[] a, BigInteger[] b)
    {
        var r = new BigInteger[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = (i < a.Length ? a[i] : 0) - (i < b.Length ? b[i] : 0);
        }

        return Trim(r);
    }

    private static BigInteger[] Scale(BigInteger[] a, BigInteger c) => Trim(a.Select(x => x * c).ToArray());

    private static BigInteger[] Mul(BigInteger[] a, BigInteger[] b)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return [];
        }

        var r = new BigInteger[a.Length + b.Length - 1];
        MulInto(a, b, r);
        return Trim(r);
    }

    // Adds a*b to r: schoolbook below the Karatsuba threshold, Karatsuba (three half products) above it.
    private static void MulInto(ReadOnlySpan<BigInteger> a, ReadOnlySpan<BigInteger> b, Span<BigInteger> r)
    {
        const int threshold = 24;
        if (a.Length < threshold || b.Length < threshold)
        {
            for (int i = 0; i < a.Length; i++)
            {
                if (!a[i].IsZero)
                {
                    for (int j = 0; j < b.Length; j++)
                    {
                        r[i + j] += a[i] * b[j];
                    }
                }
            }

            return;
        }
        if (a.Length < b.Length) { var t = a; a = b; b = t; }
        int h = (a.Length + 1) / 2;
        if (b.Length <= h)
        {
            for (int s = 0; s < a.Length; s += b.Length)
            {
                MulInto(a.Slice(s, Math.Min(b.Length, a.Length - s)), b, r[s..]);
            }

            return;
        }
        var z0 = new BigInteger[2 * h - 1];
        var z2 = new BigInteger[a.Length + b.Length - 2 * h - 1];
        MulInto(a[..h], b[..h], z0);
        MulInto(a[h..], b[h..], z2);
        var sa = a[..h].ToArray(); for (int i = h; i < a.Length; i++)
        {
            sa[i - h] += a[i];
        }

        var sb = b[..h].ToArray(); for (int i = h; i < b.Length; i++)
        {
            sb[i - h] += b[i];
        }

        var z1 = new BigInteger[2 * h - 1];
        MulInto(sa, sb, z1);
        for (int i = 0; i < z0.Length; i++) { z1[i] -= z0[i]; r[i] += z0[i]; }
        for (int i = 0; i < z2.Length; i++) { z1[i] -= z2[i]; r[2 * h + i] += z2[i]; }
        for (int i = 0; i < z1.Length && h + i < r.Length; i++)
        {
            r[h + i] += z1[i];
        }
    }

    private static BigInteger[] Mod(BigInteger[] a, BigInteger m) => Trim(a.Select(x => ModP(x, m)).ToArray());

    private static BigInteger[] MulMod(BigInteger[] a, BigInteger[] b, BigInteger m) => Mod(Mul(a, b), m);

    private static BigInteger[] Symmetric(BigInteger[] a, BigInteger m)
    {
        var half = m / 2;
        return Trim(a.Select(x => { var r = ModP(x, m); return r > half ? r - m : r; }).ToArray());
    }

    /// <summary>Remainder of $a$ modulo the monic $b$, coefficients reduced modulo $m$.</summary>
    private static BigInteger[] RemMonic(BigInteger[] a, BigInteger[] b, BigInteger m)
    {
        var r = Mod(a, m).ToArray();
        int db = b.Length - 1;
        for (int i = r.Length - 1; i >= db; i--)
        {
            var q = r[i];
            if (q.IsZero)
            {
                continue;
            }

            for (int j = 0; j <= db; j++)
            {
                r[i - db + j] = ModP(r[i - db + j] - q * b[j], m);
            }
        }
        return Trim(r.Length > db ? r[..db] : r);
    }

    /// <summary>$a / b$ over $\mathbb{Z}$ for a monic $b$, or <c>null</c> if the division leaves a remainder.</summary>
    private static BigInteger[]? DivideExactMonic(BigInteger[] a, BigInteger[] b)
    {
        int db = b.Length - 1;
        if (a.Length - 1 < db)
        {
            return null;
        }

        var r = (BigInteger[])a.Clone();
        var q = new BigInteger[a.Length - db];
        for (int i = a.Length - 1; i >= db; i--)
        {
            var c = r[i];
            q[i - db] = c;
            if (c.IsZero)
            {
                continue;
            }

            for (int j = 0; j <= db; j++)
            {
                r[i - db + j] -= c * b[j];
            }
        }
        for (int i = 0; i < db; i++)
        {
            if (!r[i].IsZero)
            {
                return null;
            }
        }

        return Trim(q);
    }

    private static IEnumerable<List<int>> Subsets(List<int> items, int size)
    {
        var index = new int[size];
        for (int i = 0; i < size; i++)
        {
            index[i] = i;
        }

        while (true)
        {
            yield return index.Select(i => items[i]).ToList();
            int k = size - 1;
            while (k >= 0 && index[k] == items.Count - size + k)
            {
                k--;
            }

            if (k < 0)
            {
                yield break;
            }

            index[k]++;
            for (int j = k + 1; j < size; j++)
            {
                index[j] = index[j - 1] + 1;
            }
        }
    }

    private static string Format(BigInteger[] a)
    {
        var parts = new List<string>();
        for (int i = a.Length - 1; i >= 0; i--)
        {
            if (a[i].IsZero)
            {
                continue;
            }

            string power = i == 0 ? "" : i == 1 ? "x" : $"x^{{{i}}}";
            string coefficient = i > 0 && BigInteger.Abs(a[i]).IsOne ? (a[i].Sign < 0 ? "-" : "") : a[i].ToString();
            parts.Add(parts.Count > 0 && !coefficient.StartsWith('-') ? "+ " + coefficient + power : coefficient + power);
        }
        return parts.Count == 0 ? "0" : string.Join(" ", parts);
    }
}
