using System.Numerics;

namespace AxiomSharp.NumberTheory;

public static partial class ModularArithmetic
{
    /// <summary>
    /// All solutions $x\in[0,m)$ of $x^k\equiv a\pmod m$, sorted. An empty list means that there is none.
    /// </summary>
    /// <remarks>
    /// Needs the factorization of $m$. Prime moduli use discrete logarithms in the subgroup of order
    /// $\prod_{q\mid\gcd(k,p-1)}q^{v_q(p-1)}$ only; prime powers are lifted digit by digit, which needs $p\le10^6$
    /// if $p\mid k$; the combined solutions come from the Chinese remainder theorem.
    /// </remarks>
    /// <param name="a">The right-hand side.</param>
    /// <param name="k">The exponent, at least $1$.</param>
    /// <param name="m">The modulus, at least $1$.</param>
    /// <param name="maxSolutions">Largest number of solutions that is materialised.</param>
    /// <exception cref="NotSupportedException">There are more than <paramref name="maxSolutions"/> solutions, or $p\mid k$ with $p>10^6$.</exception>
    public static IReadOnlyList<BigInteger> ModularRoots(BigInteger a, BigInteger k, BigInteger m, int maxSolutions = 10_000)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(k, BigInteger.One);
        ArgumentOutOfRangeException.ThrowIfLessThan(m, BigInteger.One);
        var solutions = new List<BigInteger> { 0 };
        if (m.IsOne)
        {
            return solutions;
        }

        var parts = new List<(List<BigInteger> Roots, BigInteger Modulus)>();
        BigInteger total = 1;
        NotSupportedException? tooMany = null;
        foreach (var (p, e) in PrimeNumbers.PrimeFactorization(m))
        {
            var q = BigInteger.Pow(p, e);
            List<BigInteger> roots;
            try
            {
                roots = RootsPrimePower(Mod(a, q), k, p, e, maxSolutions);
            }
            catch (NotSupportedException limit)
            {
                // A later prime power may have no root, which settles the answer despite the limit.
                tooMany ??= limit;
                continue;
            }

            if (roots.Count == 0)
            {
                return [];
            }

            total *= roots.Count;
            parts.Add((roots, q));
        }

        if (tooMany is not null)
        {
            throw tooMany;
        }

        if (total > maxSolutions)
        {
            throw new NotSupportedException($"There are {total} solutions, more than the limit {maxSolutions}.");
        }

        BigInteger modulus = 1;
        foreach (var (roots, q) in parts)
        {
            var inverse = ModInverse(Mod(modulus, q), q)!.Value;
            var next = new List<BigInteger>(solutions.Count * roots.Count);
            foreach (var x in solutions)
            {
                foreach (var y in roots)
                {
                    next.Add(x + modulus * Mod((y - x) * inverse, q));
                }
            }

            solutions = next;
            modulus *= q;
        }

        solutions.Sort();
        return solutions;
    }

    private static List<BigInteger> RootsPrimePower(BigInteger a, BigInteger k, BigInteger p, int e, int max)
    {
        var q = BigInteger.Pow(p, e);
        if (a.IsZero)
        {
            // x = 0 (mod p^ceil(e/k)).
            var h = k >= e ? 1 : (e + (int)k - 1) / (int)k;
            return Progression(0, BigInteger.Pow(p, h), BigInteger.Pow(p, e - h), max);
        }

        var s = 0;
        while ((a % p).IsZero)
        {
            a /= p;
            s++;
        }

        if (s == 0)
        {
            return UnitRoots(a, k, p, e, max);
        }

        // x = p^r y with r k = s and y^k = a' (mod p^(e-s)), y a unit modulo p^(e-r).
        if (s % k != 0)
        {
            return [];
        }

        var r = (int)(s / k);
        var units = UnitRoots(a, k, p, e - s, max);
        var lifts = BigInteger.Pow(p, s - r);
        if (units.Count * lifts > max)
        {
            throw new NotSupportedException($"There are more than {max} solutions.");
        }

        var factor = BigInteger.Pow(p, r);
        var step = BigInteger.Pow(p, e - s);
        var result = new List<BigInteger>();
        foreach (var y in units)
        {
            for (var i = BigInteger.Zero; i < lifts; i++)
            {
                result.Add(factor * (y + i * step) % q);
            }
        }

        return result;
    }

    private static List<BigInteger> Progression(BigInteger start, BigInteger step, BigInteger count, int max)
    {
        if (count > max)
        {
            throw new NotSupportedException($"There are {count} solutions, more than the limit {max}.");
        }

        var list = new List<BigInteger>((int)count);
        for (var i = 0; i < (int)count; i++)
        {
            list.Add(start + i * step);
        }

        return list;
    }

    // All unit roots modulo p^e: every root modulo p^(j+1) reduces to a root modulo p^j.
    private static List<BigInteger> UnitRoots(BigInteger a, BigInteger k, BigInteger p, int e, int max)
    {
        var roots = PrimeRoots(a % p, k, p, max);
        var q = p;
        for (var level = 2; level <= e && roots.Count > 0; level++)
        {
            var next = q * p;
            var target = a % next;
            var lifted = new List<BigInteger>();
            if (!(k % p).IsZero)
            {
                // Simple roots: one Newton step each.
                foreach (var r in roots)
                {
                    var f = Mod(BigInteger.ModPow(r, k, next) - target, next);
                    var derivative = k % p * BigInteger.ModPow(r, k - 1, p) % p;
                    var t = Mod(-(f / q) * ModInverse(derivative, p)!.Value, p);
                    lifted.Add(r + t * q);
                }
            }
            else
            {
                if (p > 1_000_000)
                {
                    throw new NotSupportedException("Lifting roots with p dividing the exponent is limited to p <= 1000000.");
                }

                foreach (var r in roots)
                {
                    for (var t = 0; t < (int)p; t++)
                    {
                        var candidate = r + t * q;
                        if (BigInteger.ModPow(candidate, k, next) == target)
                        {
                            lifted.Add(candidate);
                        }
                    }

                    if (lifted.Count > 2L * max * (long)BigInteger.Min(p, 1000))
                    {
                        throw new NotSupportedException($"There are more than {max} solutions.");
                    }
                }
            }

            roots = lifted;
            q = next;
        }

        return roots.Count <= max ? roots : throw new NotSupportedException($"There are more than {max} solutions.");
    }

    private static List<BigInteger> PrimeRoots(BigInteger a, BigInteger k, BigInteger p, int max)
    {
        if (p == 2)
        {
            return [BigInteger.One];
        }

        var order = p - 1;
        var d = BigInteger.GreatestCommonDivisor(k, order);
        if (!BigInteger.ModPow(a, order / d, p).IsOne)
        {
            return [];
        }

        if (d > max)
        {
            throw new NotSupportedException($"There are {d} solutions, more than the limit {max}.");
        }

        // order = h1 h2 where h1 collects the primes of d.
        BigInteger h2 = order;
        for (var g = BigInteger.GreatestCommonDivisor(h2, d); !g.IsOne; g = BigInteger.GreatestCommonDivisor(h2, d))
        {
            h2 /= g;
        }

        var h1 = order / h2;
        var x = BigInteger.One;
        var zeta = BigInteger.One;

        // Component of order dividing h2: k is invertible there.
        if (!h2.IsOne)
        {
            var c2 = BigInteger.ModPow(a, h1 * ModInverse(h1 % h2, h2)!.Value, p);
            x = BigInteger.ModPow(c2, ModInverse(k % h2, h2)!.Value, p);
        }

        if (!h1.IsOne)
        {
            var primes = PrimeNumbers.PrimeFactorization(d).Keys.ToArray();
            var z = new BigInteger(2);
            var generator = BigInteger.ModPow(z, h2, p);
            while (primes.Any(q => BigInteger.ModPow(generator, h1 / q, p).IsOne))
            {
                generator = BigInteger.ModPow(++z, h2, p);
            }

            var c1 = BigInteger.ModPow(a, h2 == 1 ? 1 : h2 * ModInverse(h2 % h1, h1)!.Value, p);
            var log = c1.IsOne ? BigInteger.Zero : DiscreteLog(generator, c1, p, h1)!.Value;
            // k t = log (mod h1) with gcd(k, h1) = d.
            var reduced = h1 / d;
            var t = reduced.IsOne ? BigInteger.Zero : Mod(log / d * ModInverse(Mod(k / d, reduced), reduced)!.Value, reduced);
            x = x * BigInteger.ModPow(generator, t, p) % p;
            zeta = BigInteger.ModPow(generator, reduced, p);
        }

        var result = new List<BigInteger>((int)d);
        for (var i = 0; i < (int)d; i++)
        {
            result.Add(x);
            x = x * zeta % p;
        }

        return result;
    }
}
