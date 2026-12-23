using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.NumberTheory;

/// <summary>Lenstra's elliptic-curve factorization method (ECM).</summary>
public static partial class PrimeNumbers
{
    // (B1, number of curves) per level: each level is tuned for prime factors of about 15, 20, 25, 30, 35, 40 digits.
    private static readonly (long B1, int Curves)[] EcmLevels =
        [(2_000, 25), (11_000, 90), (50_000, 300), (250_000, 700), (1_000_000, 1_800), (3_000_000, 5_100)];

    private const long EcmMaxB2 = 50_000_000;

    /// <summary>
    /// Lenstra's elliptic-curve method: tries <paramref name="curves"/> Montgomery curves with stage-1 bound
    /// <paramref name="b1"/> and stage-2 bound <paramref name="b2"/> and returns a nontrivial factor of
    /// <paramref name="n"/>, or <paramref name="n"/> itself if none of the curves finds one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// For a prime $p \mid n$ the points of an elliptic curve modulo $p$ form a group of order $\#E(\mathbb F_p)$ in
    /// $[p+1-2\sqrt p,\ p+1+2\sqrt p]$. Computing $kQ$ modulo $n$ for $k = \prod_{\ell \le B_1} \ell^{\lfloor\log_\ell B_1\rfloor}$
    /// gives the neutral element modulo $p$ (but usually not modulo $n$) whenever $\#E(\mathbb F_p)$ is $B_1$-smooth; then
    /// $p \mid \gcd(Z_{kQ}, n)$. Different curves have different group orders, so another curve is tried when one fails.
    /// </para>
    /// <para>
    /// The curves are Montgomery curves $B y^2 = x^3 + A x^2 + x$ in Suyama's parametrisation: for $\sigma = 6, 7, \dots$
    /// let $u = \sigma^2 - 5$, $v = 4\sigma$, the start point is $(u^3 : v^3)$ and
    /// $\frac{A + 2}{4} = \frac{(v-u)^3(3u+v)}{16u^3v}$ (if $16u^3v$ is not invertible modulo $n$, its gcd with $n$ is
    /// already a factor). Points are kept projectively as $(X : Z)$; multiples are formed with the Montgomery ladder from
    /// $2P$: $X = (X+Z)^2(X-Z)^2$, $Z = 4XZ\bigl((X-Z)^2 + \tfrac{A+2}{4}\,4XZ\bigr)$ and $P+Q$ from $P$, $Q$, $P-Q$:
    /// $X = Z_{P-Q}\bigl[(X_P-Z_P)(X_Q+Z_Q) + (X_P+Z_P)(X_Q-Z_Q)\bigr]^2$,
    /// $Z = X_{P-Q}\bigl[(X_P-Z_P)(X_Q+Z_Q) - (X_P+Z_P)(X_Q-Z_Q)\bigr]^2$.
    /// </para>
    /// <para>
    /// Stage 2 catches a group order that is $B_1$-smooth apart from one prime $q \in (B_1, B_2]$: with $S_\delta = 2\delta\,Q$
    /// ($1 \le \delta \le D$) and $R = r\,Q$ for odd $r$ stepping by $2D$, every prime $q = r \pm 2\delta$ is covered by the
    /// factor $X_R Z_{S_\delta} - X_{S_\delta} Z_R$, which vanishes modulo $p$ iff $x(rQ) = x(2\delta Q)$ there. All factors are
    /// multiplied and one gcd with $n$ is taken. The sequence of $\sigma$ is fixed, so the result is deterministic.
    /// </para>
    /// </remarks>
    /// <param name="n">Integer to split; it should be composite and not a prime power of a small prime.</param>
    /// <param name="b1">Stage-1 bound $B_1 \ge 100$.</param>
    /// <param name="curves">Number of curves to try.</param>
    /// <param name="b2">Stage-2 bound (default $100 B_1$, at most $5 \cdot 10^7$).</param>
    /// <param name="firstSigma">Suyama parameter of the first curve ($\ge 6$).</param>
    public static BigInteger EllipticCurveFactor(BigInteger n, long b1 = 2_000, int curves = 25, long b2 = 0, long firstSigma = 6)
    {
        if (b1 < 100)
        {
            throw new ArgumentOutOfRangeException(nameof(b1), "B1 must be at least 100");
        }

        if (firstSigma < 6)
        {
            throw new ArgumentOutOfRangeException(nameof(firstSigma), "sigma must be at least 6");
        }

        if (n <= 3)
        {
            return n;
        }

        if (n.IsEven)
        {
            return 2;
        }

        if (b2 <= 0)
        {
            b2 = Math.Min(100 * b1, EcmMaxB2);
        }

        b2 = Math.Max(b2, b1);
        var primes = PrimesUpTo(b2 + 2 * EcmD(b1));
        for (int c = 0; c < curves; c++)
        {
            long sigma = firstSigma + c;
            var (d, stage) = EcmCurve(n, sigma, b1, b2, primes);
            if (!d.IsOne && d != n)
            {
                if (Steps.IsRecording)
                {
                    Steps.AddFormula("Split by Lenstra's elliptic-curve method",
                        $@"{n} = {d} \cdot {n / d}\quad(\sigma = {sigma},\ B_1 = {b1},\ \text{{stage {stage}}})", rule: "elliptic-curve method");
                }

                return d;
            }
        }
        return n;
    }

    /// <summary>Splits the composite <paramref name="n"/> by ECM with growing bounds (never gives up).</summary>
    private static BigInteger EcmSplit(BigInteger n)
    {
        long sigma = 6;
        for (int level = 0; ; level++)
        {
            var (b1, curves) = level < EcmLevels.Length
                ? EcmLevels[level]
                : (EcmLevels[^1].B1 * (long)Math.Pow(3, level - EcmLevels.Length + 1), EcmLevels[^1].Curves);
            var d = EllipticCurveFactor(n, b1, curves, 0, sigma);
            if (d != n)
            {
                return d;
            }

            sigma += curves;
        }
    }

    private static long EcmD(long b1) => Math.Max(16, Math.Min(500, b1 / 20));

    private static int[] PrimesUpTo(long limit)
    {
        var composite = new bool[limit + 1];
        var list = new List<int>();
        for (long i = 2; i <= limit; i++)
        {
            if (composite[i])
            {
                continue;
            }

            list.Add((int)i);
            for (long j = i * i; j <= limit; j += i)
            {
                composite[j] = true;
            }
        }
        return [.. list];
    }

    private static (BigInteger Factor, int Stage) EcmCurve(BigInteger n, long sigma, long b1, long b2, int[] primes)
    {
        BigInteger s = sigma, u = Mod(s * s - 5, n), v = Mod(4 * s, n);
        BigInteger u3 = u * u % n * u % n;
        var denominator = Mod(16 * u3 % n * v, n);
        var g = BigInteger.GreatestCommonDivisor(denominator, n);
        if (!g.IsOne)
        {
            return (g, 0);
        }

        var vu = Mod(v - u, n);
        var numerator = vu * vu % n * vu % n * Mod(3 * u + v, n) % n;
        var a24 = numerator * ModularArithmetic.ModInverse(denominator, n)!.Value % n;
        var q = (X: u3, Z: v * v % n * v % n);

        // stage 1: multiply by every prime power up to B1
        int index = 0;
        for (; index < primes.Length && primes[index] <= b1; index++)
        {
            long p = primes[index], pk = p;
            while (pk <= b1 / p)
            {
                pk *= p;
            }

            q = Ladder(pk, q, a24, n);
            if ((index & 63) == 63 && q.Z.IsZero)
            {
                return (n, 1);
            }
        }
        g = BigInteger.GreatestCommonDivisor(q.Z, n);
        if (!g.IsOne)
        {
            return (g, 1);
        }

        // stage 2: primes q in (B1, B2] as r ± 2δ with r odd, giant steps of 2D
        long dSteps = EcmD(b1);
        var baby = new (BigInteger X, BigInteger Z)[dSteps + 1];
        baby[1] = Double(q, a24, n);
        if (dSteps >= 2)
        {
            baby[2] = Double(baby[1], a24, n);
        }

        for (long k = 3; k <= dSteps; k++)
        {
            baby[k] = Add(baby[k - 1], baby[1], baby[k - 2], n);
        }

        long r = b1 | 1;
        var rPoint = Ladder(r, q, a24, n);
        var tPoint = Ladder(r - 2 * dSteps, q, a24, n);
        BigInteger accumulator = 1;
        while (index < primes.Length && primes[index] <= r)
        {
            index++;
        }

        while (r < b2)
        {
            long top = r + 2 * dSteps;
            for (; index < primes.Length && primes[index] <= top; index++)
            {
                var sd = baby[(primes[index] - r) / 2];
                accumulator = accumulator * Mod(rPoint.X * sd.Z - sd.X * rPoint.Z, n) % n;
            }
            var next = Add(rPoint, baby[dSteps], tPoint, n);
            tPoint = rPoint;
            rPoint = next;
            r = top;
        }
        g = BigInteger.GreatestCommonDivisor(accumulator, n);
        return (g, 2);
    }

    private static BigInteger Mod(BigInteger a, BigInteger n)
    {
        var r = a % n;
        return r.Sign < 0 ? r + n : r;
    }

    private static (BigInteger X, BigInteger Z) Double((BigInteger X, BigInteger Z) p, BigInteger a24, BigInteger n)
    {
        var sum = p.X + p.Z;
        var difference = p.X - p.Z;
        var ss = sum * sum % n;
        var dd = difference * difference % n;
        var c = ss - dd;
        return (ss * dd % n, Mod(c * ((dd + a24 * c) % n), n));
    }

    private static (BigInteger X, BigInteger Z) Add((BigInteger X, BigInteger Z) p, (BigInteger X, BigInteger Z) q,
        (BigInteger X, BigInteger Z) difference, BigInteger n)
    {
        var u = (p.X - p.Z) * (q.X + q.Z) % n;
        var v = (p.X + p.Z) * (q.X - q.Z) % n;
        var plus = (u + v) % n;
        var minus = (u - v) % n;
        return (Mod(difference.Z * (plus * plus % n), n), Mod(difference.X * (minus * minus % n), n));
    }

    private static (BigInteger X, BigInteger Z) Ladder(long k, (BigInteger X, BigInteger Z) p, BigInteger a24, BigInteger n)
    {
        if (k == 1)
        {
            return p;
        }

        var r0 = p;
        var r1 = Double(p, a24, n);
        for (int bit = 62 - (int)long.LeadingZeroCount(k); bit >= 0; bit--)
        {
            if (((k >> bit) & 1) != 0)
            {
                r0 = Add(r1, r0, p, n);
                r1 = Double(r1, a24, n);
            }
            else
            {
                r1 = Add(r1, r0, p, n);
                r0 = Double(r0, a24, n);
            }
        }
        return r0;
    }
}
