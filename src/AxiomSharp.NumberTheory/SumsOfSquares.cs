using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// Representations of integers as sums of squares. The counts $r_k(n)$ count all integer tuples (signs and order) with
/// $x_1^2+\dots+x_k^2=n$; $r_k(0)=1$ and $r_k(n)=0$ for $n&lt;0$.
/// </summary>
/// <remarks>
/// The counts and <see cref="TwoSquares"/> need the factorization of $n$; <see cref="ThreeSquares"/> and
/// <see cref="FourSquares"/> only need primality tests for large $n$ and work for numbers of hundreds of digits.
/// </remarks>
public static class SumsOfSquares
{
    private static readonly BigInteger SmallBound = 1_000_000_000_000;

    /// <summary>$r_2(n) = 4\prod_{p\equiv1\,(4)}(e_p+1)$ if every $p\equiv3\pmod 4$ has an even exponent, otherwise $0$.</summary>
    public static BigInteger R2(BigInteger n)
    {
        if (n.Sign <= 0)
        {
            return n.IsZero ? 1 : 0;
        }

        BigInteger r = 4;
        foreach (var (p, e) in PrimeNumbers.PrimeFactorization(n))
        {
            var m = (int)(p % 4);
            if (m == 1)
            {
                r *= e + 1;
            }
            else if (m == 3 && (e & 1) == 1)
            {
                return 0;
            }
        }

        return r;
    }

    /// <summary>Jacobi: $r_4(n) = 8\sum_{d\mid n,\;4\nmid d} d$ for $n\ge1$.</summary>
    public static BigInteger R4(BigInteger n)
    {
        if (n.Sign <= 0)
        {
            return n.IsZero ? 1 : 0;
        }

        var sum = NumberTheoreticFunctions.DivisorSum(n);
        if ((n % 4).IsZero)
        {
            sum -= 4 * NumberTheoreticFunctions.DivisorSum(n / 4);
        }

        return 8 * sum;
    }

    /// <summary>Jacobi: $r_8(n) = 16\sum_{d\mid n} (-1)^{n+d} d^3$ for $n\ge1$.</summary>
    public static BigInteger R8(BigInteger n)
    {
        if (n.Sign <= 0)
        {
            return n.IsZero ? 1 : 0;
        }

        var cubes = NumberTheoreticFunctions.DivisorSumPower(n, 3);
        if (n.IsEven)
        {
            // Odd divisors count negatively: sum (-1)^d d^3 = sigma_3(n) - 2 sigma_3(odd part of n).
            var odd = n;
            while (odd.IsEven)
            {
                odd >>= 1;
            }

            cubes -= 2 * NumberTheoreticFunctions.DivisorSumPower(odd, 3);
        }

        return 16 * cubes;
    }

    /// <summary>
    /// Non-negative $a\ge b$ with $a^2+b^2=n$, or <c>null</c> if $n$ is negative or some prime $p\equiv3\pmod4$ divides $n$
    /// to an odd power. Needs the factorization of $n$.
    /// </summary>
    public static (BigInteger A, BigInteger B)? TwoSquares(BigInteger n)
    {
        if (n.Sign < 0)
        {
            return null;
        }

        if (n.IsZero)
        {
            return (0, 0);
        }

        BigInteger x = 1, y = 0;
        foreach (var (p, e) in PrimeNumbers.PrimeFactorization(n))
        {
            if (p % 4 == 3)
            {
                if ((e & 1) == 1)
                {
                    return null;
                }

                var f = BigInteger.Pow(p, e / 2);
                x *= f;
                y *= f;
                continue;
            }

            var (a, b) = p == 2 ? (BigInteger.One, BigInteger.One) : PrimeAsTwoSquares(p);
            for (var i = 0; i < e; i++)
            {
                (x, y) = (x * a - y * b, x * b + y * a);
            }
        }

        x = BigInteger.Abs(x);
        y = BigInteger.Abs(y);
        return x >= y ? (x, y) : (y, x);
    }

    /// <summary>
    /// Non-negative $a\ge b\ge c$ with $a^2+b^2+c^2=n$, or <c>null</c> if $n$ is negative or of the form $4^k(8m+7)$
    /// (Legendre: exactly these have no representation).
    /// </summary>
    /// <exception cref="NotSupportedException">The search for a suitable prime gave up (not observed in practice).</exception>
    public static (BigInteger A, BigInteger B, BigInteger C)? ThreeSquares(BigInteger n)
    {
        if (n.Sign < 0)
        {
            return null;
        }

        if (n.IsZero)
        {
            return (0, 0, 0);
        }

        var scale = BigInteger.One;
        while ((n % 4).IsZero)
        {
            n /= 4;
            scale *= 2;
        }

        if (n % 8 == 7)
        {
            return null;
        }

        var (a, b, c) = ThreeSquaresReduced(n);
        var v = new[] { a * scale, b * scale, c * scale };
        Array.Sort(v);
        return (v[2], v[1], v[0]);
    }

    /// <summary>Non-negative $a\ge b\ge c\ge d$ with $a^2+b^2+c^2+d^2=n$ (Lagrange), <c>null</c> only for $n&lt;0$.</summary>
    public static (BigInteger A, BigInteger B, BigInteger C, BigInteger D)? FourSquares(BigInteger n)
    {
        if (n.Sign < 0)
        {
            return null;
        }

        if (n.IsZero)
        {
            return (0, 0, 0, 0);
        }

        var scale = BigInteger.One;
        while ((n % 4).IsZero)
        {
            n /= 4;
            scale *= 2;
        }

        var first = n % 8 == 7 ? BigInteger.One : BigInteger.Zero;
        var (a, b, c) = ThreeSquares(n - first * first)!.Value;
        var v = new[] { a * scale, b * scale, c * scale, first * scale };
        Array.Sort(v);
        return (v[3], v[2], v[1], v[0]);
    }

    // n > 0, not divisible by 4 and not 7 mod 8.
    private static (BigInteger, BigInteger, BigInteger) ThreeSquaresReduced(BigInteger n)
    {
        var limit = RationalMath.IntegerSqrt(n);
        var mod8 = (int)(n % 8);
        var tries = 0;
        if (n > SmallBound)
        {
            for (var x = limit; x.Sign >= 0 && tries < 200_000; x--)
            {
                var m = n - x * x;
                if (mod8 == 3)
                {
                    // x odd, m = 2 p with p = 1 (mod 4) and p = a^2 + b^2: m = (a+b)^2 + (a-b)^2.
                    if (x.IsEven)
                    {
                        continue;
                    }

                    tries++;
                    var p = m / 2;
                    if (p % 4 == 1 && PrimeNumbers.IsPrime(p))
                    {
                        var (a, b) = PrimeAsTwoSquares(p);
                        return (x, a + b, BigInteger.Abs(a - b));
                    }
                }
                else
                {
                    if (m % 4 != 1)
                    {
                        continue;
                    }

                    tries++;
                    if (PrimeNumbers.IsPrime(m))
                    {
                        var (a, b) = PrimeAsTwoSquares(m);
                        return (x, a, b);
                    }
                }
            }

            throw new NotSupportedException("No prime of the required shape was found for the three-square representation.");
        }

        for (var x = limit; x.Sign >= 0; x--)
        {
            if (TwoSquares(n - x * x) is { } t)
            {
                return (x, t.A, t.B);
            }
        }

        throw new InvalidOperationException($"{n} has no representation as three squares.");
    }

    // Hermite–Serret: the Euclidean algorithm on p and a square root of -1.
    private static (BigInteger, BigInteger) PrimeAsTwoSquares(BigInteger p)
    {
        var r = PrimeNumbers.SqrtModPrime(p - 1, p) ?? throw new InvalidOperationException($"-1 has no square root modulo {p}.");
        BigInteger a = p, b = r;
        var root = RationalMath.IntegerSqrt(p);
        while (b > root)
        {
            (a, b) = (b, a % b);
        }

        var c = RationalMath.IntegerSqrt(p - b * b);
        if (b * b + c * c != p)
        {
            throw new InvalidOperationException($"{p} is not a sum of two squares.");
        }

        return (b, c);
    }

}
