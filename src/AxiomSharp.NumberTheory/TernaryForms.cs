using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>The Hilbert symbol and rational points on $ax^2+by^2=cz^2$ (Hasse–Minkowski, Legendre).</summary>
public static class TernaryForms
{
    /// <summary>
    /// $(a,b)_p$ for non-zero rationals: $1$ if $z^2=ax^2+by^2$ has a non-trivial solution in $\mathbb{Q}_p$, otherwise $-1$.
    /// </summary>
    public static int HilbertSymbol(Rational a, Rational b, BigInteger p)
    {
        if (a.IsZero || b.IsZero)
        {
            throw new ArgumentException("The Hilbert symbol is defined for non-zero arguments.");
        }

        if (p < 2 || !PrimeNumbers.IsPrime(p))
        {
            throw new ArgumentException($"{p} is not a prime.", nameof(p));
        }

        // Numerator times denominator lies in the same square class.
        var (alpha, u) = Split(a.Numerator * a.Denominator, p);
        var (beta, v) = Split(b.Numerator * b.Denominator, p);
        if (p != 2)
        {
            var sign = (alpha & beta & 1) == 1 && p % 4 == 3 ? -1 : 1;
            if ((beta & 1) == 1)
            {
                sign *= ModularArithmetic.JacobiSymbol(u, p);
            }

            if ((alpha & 1) == 1)
            {
                sign *= ModularArithmetic.JacobiSymbol(v, p);
            }

            return sign;
        }

        var u8 = (int)ModularArithmetic.Mod(u, 8);
        var v8 = (int)ModularArithmetic.Mod(v, 8);
        static int Epsilon(int x) => (x - 1) / 2 & 1;
        static int Omega(int x) => (x * x - 1) / 8 & 1;
        var exponent = Epsilon(u8) * Epsilon(v8) + alpha * Omega(v8) + beta * Omega(u8);
        return (exponent & 1) == 0 ? 1 : -1;
    }

    /// <summary>$(a,b)_\infty$: $-1$ exactly if both are negative.</summary>
    public static int HilbertSymbolAtInfinity(Rational a, Rational b) => a.IsZero || b.IsZero
        ? throw new ArgumentException("The Hilbert symbol is defined for non-zero arguments.")
        : a < Rational.Zero && b < Rational.Zero ? -1 : 1;

    /// <summary>
    /// A solution $(x,y,z)\ne(0,0,0)$ in coprime integers of $ax^2+by^2=cz^2$, or <c>null</c> if only the trivial one exists.
    /// </summary>
    /// <remarks>
    /// Needs the factorizations of the coefficients. The equation is made squarefree and pairwise coprime; a shortest vector of a
    /// lattice of index $4|abc|$, found by LLL reduction, then solves it. The result is verified by substitution.
    /// </remarks>
    public static (BigInteger X, BigInteger Y, BigInteger Z)? Solve(Rational a, Rational b, Rational c)
    {
        if (a.IsZero)
        {
            return (1, 0, 0);
        }

        if (b.IsZero)
        {
            return (0, 1, 0);
        }

        if (c.IsZero)
        {
            return (0, 0, 1);
        }

        // a x^2 + b y^2 + (-c) z^2 = 0 with integer coefficients.
        BigInteger lcm = 1;
        foreach (var q in new[] { a, b, c })
        {
            lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, q.Denominator) * q.Denominator;
        }

        var k = new[] { a.Numerator * (lcm / a.Denominator), b.Numerator * (lcm / b.Denominator), -c.Numerator * (lcm / c.Denominator) };
        if (k.All(x => x.Sign > 0) || k.All(x => x.Sign < 0))
        {
            return null;
        }

        var content = BigInteger.GreatestCommonDivisor(BigInteger.GreatestCommonDivisor(k[0], k[1]), k[2]);
        var scale = new[] { Rational.One, Rational.One, Rational.One };
        var factors = new SortedSet<BigInteger>[3];
        for (var i = 0; i < 3; i++)
        {
            k[i] /= content;
            factors[i] = [];
            var s = BigInteger.One;
            foreach (var (p, e) in PrimeNumbers.PrimeFactorization(BigInteger.Abs(k[i])))
            {
                s *= BigInteger.Pow(p, e / 2);
                if ((e & 1) == 1)
                {
                    factors[i].Add(p);
                }
            }

            k[i] /= s * s;
            scale[i] = new Rational(1, s);
        }

        // p dividing two coefficients: a1 (p x)^2 + b1 (p y)^2 + (p c) z^2 = 0.
        for (var changed = true; changed;)
        {
            changed = false;
            for (var third = 0; third < 3; third++)
            {
                int i = (third + 1) % 3, j = (third + 2) % 3;
                foreach (var p in factors[i].Intersect(factors[j]).ToArray())
                {
                    k[i] /= p;
                    k[j] /= p;
                    scale[i] /= new Rational(p);
                    scale[j] /= new Rational(p);
                    factors[i].Remove(p);
                    factors[j].Remove(p);
                    if (factors[third].Remove(p))
                    {
                        // p in all three cannot happen after removing the content, but p * p would be a square.
                        k[third] /= p;
                        scale[third] /= new Rational(p);
                    }
                    else
                    {
                        k[third] *= p;
                        factors[third].Add(p);
                    }

                    changed = true;
                }
            }
        }

        // Local solvability: (-a/c, -b/c)_v = 1 at every place.
        var first = new Rational(-k[0], k[2]);
        var second = new Rational(-k[1], k[2]);
        var places = factors.SelectMany(f => f).Append(2).Distinct();
        if (places.Any(p => HilbertSymbol(first, second, p) != 1))
        {
            return null;
        }

        var solution = SolveReduced(k, factors);
        var values = new Rational[3];
        for (var i = 0; i < 3; i++)
        {
            values[i] = new Rational(solution[i]) * scale[i];
        }

        BigInteger common = 1;
        foreach (var v in values)
        {
            common = common / BigInteger.GreatestCommonDivisor(common, v.Denominator) * v.Denominator;
        }

        var integers = values.Select(v => v.Numerator * (common / v.Denominator)).ToArray();
        var gcd = BigInteger.GreatestCommonDivisor(BigInteger.GreatestCommonDivisor(integers[0], integers[1]), integers[2]);
        var sign = integers.First(x => !x.IsZero).Sign;
        var (x0, y0, z0) = (integers[0] / gcd * sign, integers[1] / gcd * sign, integers[2] / gcd * sign);
        return a * new Rational(x0 * x0) + b * new Rational(y0 * y0) == c * new Rational(z0 * z0)
            ? (x0, y0, z0)
            : throw new InvalidOperationException("The computed point does not satisfy the equation.");
    }

    // k squarefree, pairwise coprime, of mixed sign and everywhere locally solvable.
    private static BigInteger[] SolveReduced(BigInteger[] k, SortedSet<BigInteger>[] factors)
    {
        var basis = new[] { new BigInteger[] { 1, 0, 0 }, [0, 1, 0], [0, 0, 1] };

        // Restrict to the sublattice on which the linear functional f vanishes modulo m.
        void Restrict(BigInteger[] f, BigInteger m)
        {
            var values = basis.Select(v => ModularArithmetic.Mod(v[0] * f[0] + v[1] * f[1] + v[2] * f[2], m)).ToArray();
            // Unimodular column operations collect the gcd of the values in one basis vector.
            for (var i = 1; i < 3; i++)
            {
                while (!values[i].IsZero)
                {
                    var q = values[0] / values[i];
                    var rest = values[0] - q * values[i];
                    var vector = basis[0].Select((x, c) => x - q * basis[i][c]).ToArray();
                    (values[0], values[i]) = (values[i], rest);
                    (basis[0], basis[i]) = (basis[i], vector);
                }
            }

            var multiple = m / BigInteger.GreatestCommonDivisor(values[0], m);
            basis[0] = basis[0].Select(x => x * multiple).ToArray();
        }

        for (var i = 0; i < 3; i++)
        {
            int j = (i + 1) % 3, l = (i + 2) % 3;
            foreach (var p in factors[i])
            {
                if (p == 2)
                {
                    continue;
                }

                // k_j y^2 + k_l z^2 = 0 (mod p): y = s z with s^2 = -k_l / k_j.
                var square = ModularArithmetic.Mod(-k[l] * ModularArithmetic.ModInverse(ModularArithmetic.Mod(k[j], p), p)!.Value, p);
                var s = PrimeNumbers.SqrtModPrime(square, p) ?? throw new InvalidOperationException("Missing square root although the symbol is 1.");
                var f = new BigInteger[3];
                f[j] = 1;
                f[l] = -s;
                Restrict(f, p);
            }
        }

        var even = Array.FindIndex(k, x => x.IsEven);
        if (even < 0)
        {
            // Two coefficients with sum 0 (mod 4): their variables agree modulo 2 and the third is even.
            var third = Enumerable.Range(0, 3).First(t => ((k[(t + 1) % 3] + k[(t + 2) % 3]) % 4).IsZero);
            var f = new BigInteger[3];
            f[(third + 1) % 3] = 1;
            f[(third + 2) % 3] = -1;
            Restrict(f, 2);
            var g = new BigInteger[3];
            g[third] = 1;
            Restrict(g, 2);
        }
        else
        {
            int i = (even + 1) % 3, j = (even + 2) % 3;
            var f = new BigInteger[3];
            f[i] = 1;
            f[j] = -1;
            Restrict(f, 4);
            var g = new BigInteger[3];
            g[even] = 1;
            if (((k[i] + k[j]) % 8).IsZero)
            {
                Restrict(g, 2);
            }
            else
            {
                g[i] = -1;
                Restrict(g, 2);
            }
        }

        var weights = k.Select(BigInteger.Abs).ToArray();
        LatticeReduction.Reduce(basis, weights, 3, 4);
        for (var radius = 1; radius <= 6; radius++)
        {
            for (var x = -radius; x <= radius; x++)
            {
                for (var y = -radius; y <= radius; y++)
                {
                    for (var z = -radius; z <= radius; z++)
                    {
                        if (x == 0 && y == 0 && z == 0)
                        {
                            continue;
                        }

                        var v = new BigInteger[3];
                        for (var i = 0; i < 3; i++)
                        {
                            v[i] = x * basis[0][i] + y * basis[1][i] + z * basis[2][i];
                        }

                        if ((k[0] * v[0] * v[0] + k[1] * v[1] * v[1] + k[2] * v[2] * v[2]).IsZero)
                        {
                            return v;
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException("No short solution was found in the reduced lattice.");
    }

    private static (int Valuation, BigInteger Unit) Split(BigInteger n, BigInteger p)
    {
        var v = 0;
        while ((n % p).IsZero)
        {
            n /= p;
            v++;
        }

        return (v, n);
    }
}
