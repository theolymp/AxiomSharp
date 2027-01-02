using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Algebra;

// Factorisation of a monic square-free integer polynomial F into irreducible factors:
// 1. distinct-degree factorisation modulo several primes p with F mod p square-free; a factor over Z is modulo every such p
//    a product of modular factors, so its degree is a sum of their degrees for every p (degree sets);
// 2. the prime with the fewest factors: Cantor-Zassenhaus, Hensel lifting to p^k > twice the Mignotte bound;
// 3. recombination of the lifted factors, restricted by the degree sets; with many of them the lattice of their power sums
//    (van Hoeij) instead of the subsets.
// Every factor is confirmed by exact division over Z, and the divisions chain to F.
internal static partial class IntegerFactorization
{
    // above this number of modular factors lattice reduction replaces the subset search
    private const int LatticeThreshold = 12;

    private const int PrimesTried = 7;

    // complete is set to false if the candidate limit was reached; the last factor may then be reducible
    public static List<BigInteger[]> FactorMonic(BigInteger[] f, int maxCandidates, out bool complete)
    {
        complete = true;
        int n = f.Length - 1;
        if (n <= 1)
        {
            return [f];
        }

        var allowed = (BigInteger.One << (n + 1)) - 1;
        var irreducibleSet = BigInteger.One | (BigInteger.One << n);
        int prime = 0;
        int count = int.MaxValue;
        List<(int[] Product, int Degree)>? best = null;
        int good = 0;
        foreach (var p in SmallPrimes())
        {
            var parts = DistinctDegreeFactors(f, p);
            if (parts is null)
            {
                continue;                 // F mod p is not square-free
            }

            var degrees = BigInteger.One;
            int factors = 0;
            foreach (var (product, d) in parts)
            {
                for (int i = (product.Length - 1) / d; i > 0; i--)
                {
                    degrees |= degrees << d;
                    factors++;
                }
            }

            allowed &= degrees;
            if (factors < count)
            {
                (count, best, prime) = (factors, parts, p);
            }

            if (allowed == irreducibleSet)
            {
                if (Steps.IsRecording)
                {
                    Steps.Add(factors == 1
                        ? $"Irreducible modulo {p}, hence irreducible over Q"
                        : $"The degrees of the factors modulo {good + 1} primes leave no degree for a proper factor: irreducible over Q",
                        rule: "modular irreducibility");
                }

                return [f];
            }

            if (++good == PrimesTried)
            {
                break;
            }
        }

        if (best is null)
        {
            throw new InvalidOperationException("No prime keeps the polynomial square-free.");
        }

        var modular = EqualDegreeFactors(best, prime);
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Factor modulo the prime p = {prime}",
                $@"{Format(f)} \equiv " + string.Join("", modular.Select(u => $@"\left({Format(Big(u))}\right)")) + $@" \pmod{{{prime}}}",
                "factorisation over a finite field");
        }

        // coefficient bound of a factor (Mignotte): |g_j| <= C(m, j) ||F||_2 <= 2^n ||F||_2; lift until p^k > 2B
        BigInteger normSquare = BigInteger.Zero;
        foreach (var c in f)
        {
            normSquare += c * c;
        }

        var bound = (BigInteger.One << n) * (IntegerSqrtCeiling(normSquare) + 1);
        BigInteger modulus = prime;
        int k = 1;
        while (modulus <= 2 * bound)
        {
            modulus *= prime;
            k++;
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula("Coefficient bound of a factor and lifting exponent",
                $@"B = 2^{{{n}}}\lceil\lVert F\rVert_2\rceil + 2^{{{n}}} = {bound}, \quad {prime}^{{{k}}} > 2B", "Mignotte bound");
        }

        bool lattice = modular.Count > LatticeThreshold;
        if (lattice)
        {
            // lift further so that the lattice can use all n power sums
            int digits = LatticeDigits(f, prime, modular.Count, n);
            if (digits > k)
            {
                modulus = BigInteger.Pow(prime, digits);
                k = digits;
            }
        }

        var lifted = HenselLift(f, modular, prime, k);
        Steps.Add($"Hensel lifting of the {lifted.Count} modular factors to modulus {prime}^{k}", rule: "Hensel lifting");
        return Recombine(f, lifted, allowed, modulus, prime, k, lattice, maxCandidates, out complete);
    }

    private static List<BigInteger[]> Recombine(BigInteger[] f, List<BigInteger[]> lifted, BigInteger allowed, BigInteger modulus, int prime, int k,
        bool lattice, int maxCandidates, out bool complete)
    {
        complete = true;
        var remaining = Enumerable.Range(0, lifted.Count).ToList();
        var current = f;
        var found = new List<BigInteger[]>();
        int tested = 0;
        int size = 1;
        if (lattice)
        {
            using (Steps.Section("Recombination by lattice reduction"))
            {
                var byLattice = LatticeRecombination(f, lifted, prime, k);
                if (byLattice is not null)
                {
                    return byLattice;
                }
            }

            Steps.Add("The lattice did not separate the factors; fall back to the subset search", rule: "factor recombination");
        }

        while (2 * size <= remaining.Count)
        {
            bool hit = false;
            foreach (var subset in Subsets(remaining, size))
            {
                WorkBudget.Current?.Charge(SearchStage.Factorisation, 1);
                int degree = 0;
                foreach (var i in subset)
                {
                    degree += lifted[i].Length - 1;
                }

                if ((allowed >> degree).IsEven)
                {
                    continue;
                }

                if (++tested > maxCandidates)
                {
                    complete = false;
                    Steps.Add($"Recombination limit of {maxCandidates} candidates reached; the remaining factor may be reducible", rule: "factor recombination");
                    found.Add(current);
                    return found;
                }

                // quick test on the constant term, then the product and exact division over Z
                var constant = BigInteger.One;
                foreach (var i in subset)
                {
                    constant = ModP(constant * (lifted[i].Length == 0 ? BigInteger.Zero : lifted[i][0]), modulus);
                }

                if (constant > modulus >> 1)
                {
                    constant -= modulus;
                }

                if (constant.IsZero ? !current[0].IsZero : !(current[0] % constant).IsZero)
                {
                    continue;
                }

                WorkBudget.Current?.Charge(SearchStage.Factorisation, current.Length);
                var g = new BigInteger[] { BigInteger.One };
                foreach (var i in subset)
                {
                    g = MulMod(g, lifted[i], modulus);
                }

                g = Symmetric(g, modulus);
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
            Steps.AddFormula("No product of fewer than half of the remaining factors divides: irreducible", Format(current), "factor recombination");
        }

        return found;
    }

    private static IEnumerable<int[]> Subsets(List<int> items, int size)
    {
        var index = new int[size];
        var chosen = new int[size];
        for (int i = 0; i < size; i++)
        {
            index[i] = i;
        }

        while (true)
        {
            for (int i = 0; i < size; i++)
            {
                chosen[i] = items[index[i]];
            }

            yield return chosen;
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
}
