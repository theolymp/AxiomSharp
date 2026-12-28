using System.Numerics;
using System.Text;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>Farey sequences, the Stern–Brocot tree, Egyptian fractions, Zeckendorf sums and the Frobenius number.</summary>
public static class Representations
{
    /// <summary>All reduced fractions in $[0,1]$ with denominator at most $n$, ascending ($1\le n\le5000$).</summary>
    public static IReadOnlyList<Rational> FareySequence(int n)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(n, 5000);
        var list = new List<Rational> { Rational.Zero };
        int a = 0, b = 1, c = 1, d = n;
        while (c <= n)
        {
            var k = (n + b) / d;
            (a, b, c, d) = (c, d, k * c - a, k * d - b);
            list.Add(new Rational(a, b));
        }

        return list;
    }

    /// <summary>The path from $1/1$ to the positive rational <paramref name="x"/> in the Stern–Brocot tree (<c>L</c>, <c>R</c>).</summary>
    /// <exception cref="NotSupportedException">The path is longer than $10^6$ steps.</exception>
    public static string SternBrocotPath(Rational x)
    {
        if (x <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "The Stern-Brocot tree contains the positive rationals.");
        }

        var terms = ContinuedFractions.Expand(x);
        var total = terms.Aggregate(BigInteger.Zero, (s, t) => s + t) - 1;
        if (total > 1_000_000)
        {
            throw new NotSupportedException("The path has more than 1000000 steps.");
        }

        var path = new StringBuilder((int)total);
        for (var i = 0; i < terms.Count; i++)
        {
            var run = (int)terms[i] - (i == terms.Count - 1 ? 1 : 0);
            path.Append(i % 2 == 0 ? 'R' : 'L', run);
        }

        return path.ToString();
    }

    /// <summary>The rational at the end of a Stern–Brocot path of <c>L</c> and <c>R</c> steps.</summary>
    public static Rational FromSternBrocotPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        BigInteger a = 0, b = 1, c = 1, d = 0;
        foreach (var step in path)
        {
            if (step == 'L')
            {
                (c, d) = (a + c, b + d);
            }
            else if (step == 'R')
            {
                (a, b) = (a + c, b + d);
            }
            else
            {
                throw new ArgumentException("A path consists of L and R.", nameof(path));
            }
        }

        return new Rational(a + c, b + d);
    }

    /// <summary>
    /// Distinct denominators $d_i$ with $x=\sum1/d_i$ by the greedy method (after $1, \tfrac12, \dots$ for $x\ge1$).
    /// The result is not the shortest one; $x=0$ gives the empty list, $0\le x\le4$
    /// (the denominators for $5$ are already too large to compute).
    /// </summary>
    /// <exception cref="NotSupportedException">A denominator exceeds 100000 bits.</exception>
    public static IReadOnlyList<BigInteger> EgyptianFraction(Rational x)
    {
        if (x < Rational.Zero || x > new Rational(4))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "x must lie in [0, 4].");
        }

        var result = new List<BigInteger>();
        var next = BigInteger.One;
        while (!x.IsZero)
        {
            var d = (x.Denominator + x.Numerator - 1) / x.Numerator;
            d = BigInteger.Max(d, next);
            if (d.GetBitLength() > 100_000)
            {
                throw new NotSupportedException("The greedy denominators exceed 100000 bits.");
            }

            result.Add(d);
            x -= new Rational(1, d);
            next = d + 1;
        }

        return result;
    }

    /// <summary>
    /// The non-consecutive Fibonacci numbers $F_k$ ($k\ge2$) with sum $n\ge0$, largest first (Zeckendorf); empty for $n=0$.
    /// </summary>
    public static IReadOnlyList<BigInteger> Zeckendorf(BigInteger n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n.Sign, nameof(n));
        var fib = new List<BigInteger> { 1, 2 };
        while (fib[^1] <= n)
        {
            fib.Add(fib[^1] + fib[^2]);
        }

        var result = new List<BigInteger>();
        for (var i = fib.Count - 1; i >= 0 && !n.IsZero; i--)
        {
            if (fib[i] <= n)
            {
                result.Add(fib[i]);
                n -= fib[i];
            }
        }

        return result;
    }

    /// <summary>
    /// The largest integer that is not a non-negative combination of the positive <paramref name="coins"/>: $-1$ if a coin is $1$,
    /// <c>null</c> if $\gcd>1$ (infinitely many integers are missed). The smallest coin is limited to $10^6$.
    /// </summary>
    public static BigInteger? FrobeniusNumber(params BigInteger[] coins)
    {
        ArgumentNullException.ThrowIfNull(coins);
        if (coins.Length == 0 || coins.Any(c => c.Sign <= 0))
        {
            throw new ArgumentException("Positive coins are required.", nameof(coins));
        }

        if (coins.Aggregate(BigInteger.GreatestCommonDivisor) != 1)
        {
            return null;
        }

        var sorted = coins.Distinct().Order().ToArray();
        if (sorted[0] > 1_000_000)
        {
            throw new NotSupportedException("The smallest coin is limited to 1000000.");
        }

        // Round robin: least[r] is the smallest representable number congruent to r modulo the smallest coin.
        var m = (int)sorted[0];
        var least = new BigInteger?[m];
        least[0] = 0;
        foreach (var coin in sorted.Skip(1))
        {
            var step = (int)(coin % m);
            var cycles = (int)BigInteger.GreatestCommonDivisor(step, m);
            for (var start = 0; start < cycles; start++)
            {
                var r = start;
                BigInteger? carried = null;
                // Twice around the cycle reaches every residue from the cycle minimum.
                for (var i = 0; i < 2 * (m / cycles); i++)
                {
                    if (least[r] is { } v && (carried is not { } c || v < c))
                    {
                        carried = v;
                    }
                    else if (carried is not null)
                    {
                        least[r] = carried;
                    }

                    r = (r + step) % m;
                    carried += coin;
                }
            }
        }

        return least.Max(v => v!.Value) - m;
    }
}
